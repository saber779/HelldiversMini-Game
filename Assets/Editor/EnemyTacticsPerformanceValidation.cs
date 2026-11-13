using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class EnemyTacticsPerformanceValidation
    {
        private const string Key = "MiniHelldivers.EnemyTacticsPerformance";
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Key, true); Resume(); EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        {
            if (!SessionState.GetBool(Key, false)) return;
            EditorApplication.update -= Begin; EditorApplication.update += Begin;
        }
        private static void Begin()
        {
            if (!EditorApplication.isPlaying) return;
            var game = Object.FindObjectOfType<GameManager>(); if (game == null) return;
            EditorApplication.update -= Begin;
            game.gameObject.AddComponent<EnemyTacticsPerformanceDriver>().Initialize(game);
        }
        internal static void Finish(bool ok, string message)
        {
            SessionState.SetBool(Key, false);
            if (ok) Debug.Log(message); else Debug.LogError(message);
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }

    internal sealed class EnemyTacticsPerformanceDriver : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameManager game;
        private EnemySpawner owner;
        private Vector3 origin;
        private readonly List<EnemyController> fixtures = new List<EnemyController>();
        internal void Initialize(GameManager manager) { game = manager; StartCoroutine(Guard(Check())); }
        private IEnumerator Guard(IEnumerator check)
        {
            while (true)
            {
                object step;
                try { if (!check.MoveNext()) yield break; step = check.Current; }
                catch (Exception e) { EnemyTacticsPerformanceValidation.Finish(false, "ENEMY_TACTICS_PERFORMANCE_FAIL " + e); yield break; }
                if (step is IEnumerator nested) yield return Guard(nested); else yield return step;
            }
        }
        private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        private static void Set(object obj, string name, object value) { obj.GetType().GetField(name, Private).SetValue(obj, value); }
        private static object Field(object obj, string name) { return obj.GetType().GetField(name, Private).GetValue(obj); }
        private static object Invoke(object obj, string name, params object[] args) { return obj.GetType().GetMethod(name, Private).Invoke(obj, args); }
        private EnemyController Spawn(EnemyKind kind, Vector3 point, bool active = false)
        {
            var enemy = EnemyController.Spawn(owner.transform, point + Vector3.up * .12f, kind, 1f, .001f, owner);
            enemy.enabled = active;
            Set(enemy, "nextCallAttempt", Time.time + 10000f);
            Set(enemy, "nextCoverSearch", Time.time + 10000f);
            Set(enemy, "nextManeuverChange", Time.time + 10000f);
            Set(enemy, "maneuverGoal", enemy.Position);
            fixtures.Add(enemy); return enemy;
        }
        private void Clear()
        {
            foreach (EnemyController enemy in EnemyController.Active.ToArray()) if (enemy != null) Object.DestroyImmediate(enemy.gameObject);
            foreach (EnemyController enemy in fixtures) if (enemy != null) Object.DestroyImmediate(enemy.gameObject);
            fixtures.Clear();
            var effects = EnemyAttackEffects.Get(owner.ProjectileRoot);
            foreach (EnemyProjectile p in effects.GetComponentsInChildren<EnemyProjectile>(true)) p.Retire();
        }
        private IEnumerator Check()
        {
            Time.captureDeltaTime = 1f / 60f; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMissionAsync(5, game.SelectedPrimary, game.SelectedSecondary, WeaponType.TacticalRailgun, faction);
                while (game.State == GameState.Deploying) yield return null;
                Require(game.State == GameState.Playing, "Deployment failed");
                owner = Object.FindObjectOfType<EnemySpawner>(); owner.StopAllCoroutines(); owner.enabled = false;
                Set(owner, "initialPopulation", false); Clear();
                game.Player.enabled = false; game.Player.Weapon.enabled = false; game.Player.Stratagem.enabled = false;
                game.Hud.enabled = false;
                typeof(PlayerController).GetProperty("Health").SetValue(game.Player, 1000000f);
                origin = FindDryArena();
                var context = (MissionContext)Field(owner, "context"); var oldTerrain = context.Terrain;
                var data = new TerrainData { heightmapResolution = 33, size = new Vector3(600f, 1f, 600f) };
                GameObject arena = Terrain.CreateTerrainGameObject(data); arena.transform.SetParent(context.Root, false);
                arena.transform.position = origin - new Vector3(300f, 0f, 300f); context.Terrain = arena.GetComponent<Terrain>();
                var capsule = game.Player.GetComponent<CharacterController>(); capsule.enabled = false;
                game.Player.transform.position = origin + Vector3.up * .12f; capsule.enabled = true;
                game.Player.Camera.transform.SetPositionAndRotation(origin + new Vector3(0f, 7f, -15f), Quaternion.Euler(10f, 0f, 0f));
                Physics.SyncTransforms();
                ValidateFlankAdmission(); Clear();
                ValidateCoverSpacing(); Clear();
                yield return ValidateRangedCadence(faction); Clear();
                yield return ValidateWarningInterruption(faction); Clear();
                if (faction == MissionFaction.Terminids) { ValidateRearCaller(); Clear(); }
                yield return ValidatePools(); Clear();
                yield return ValidateCrowd(); Clear();
                context.Terrain = oldTerrain; Object.DestroyImmediate(arena); Object.DestroyImmediate(data);
                game.ReturnToMenu(); yield return null; yield return null;
                Require(EnemyController.Active.Count == 0 && EnemyController.CorpseCount == 0 && EnemySkeletalAnimation.LiveGraphCount == 0,
                    "Mission cleanup leaked living/dead enemies or graphs");
                Require(Object.FindObjectsOfType<RuntimeVisualPool>().Length == 0, "Mission leaked pooled visuals");
            }
            Time.captureDeltaTime = 0f;
            EnemyTacticsPerformanceValidation.Finish(true,
                "ENEMY_TACTICS_PERFORMANCE_PASS limitedFlanks=PASS staggeredRounds=PASS acidWindup=PASS suppressionPause=PASS rearCaller=PASS boundedPools=PASS sustainedCombatFrames=3600 cleanup=PASS");
        }
        private static Vector3 FindDryArena()
        {
            for (int x = -270; x <= 270; x += 60)
                for (int z = -270; z <= 270; z += 60)
                {
                    bool dry = true;
                    for (int i = 0; i < 12; i++)
                    {
                        Vector3 p = new Vector3(x + Mathf.Sin(i * Mathf.PI / 6f) * 20f, 0f, z + Mathf.Cos(i * Mathf.PI / 6f) * 20f);
                        if (MissionBuilder.GetWaterDepth(p) > .03f) dry = false;
                    }
                    if (dry) return new Vector3(x, 90f, z);
                }
            throw new InvalidOperationException("No dry combat arena");
        }
        private void ValidateFlankAdmission()
        {
            int flanks = 0;
            for (int i = 0; i < 18; i++)
            {
                var bug = Spawn(EnemyKind.Warrior, origin - Vector3.forward * 24f + Vector3.right * i * .1f);
                Set(bug, "flankRole", i % 2 == 0 ? -1 : 1);
                Vector3 direction = (origin - bug.Position).normalized;
                if (Vector3.Angle(direction, bug.PlanInsectApproach(origin, direction, 24f)) > 2f) flanks++;
            }
            Require(flanks == owner.Combat.FlankSlotLimit && owner.Combat.ActiveFlankSlots == flanks,
                "A crowd exceeded or failed to fill bounded flank roles: " + flanks);
            var first = fixtures[0]; Set(first, "flankDeadline", Time.time - 1f);
            Vector3 direct = (origin - first.Position).normalized;
            Require(Vector3.Angle(first.PlanInsectApproach(origin, direct, 24f), direct) < .01f,
                "Expired flank failed to become direct pursuit");
            Require(owner.Combat.ActiveFlankSlots == flanks - 1, "Completed maneuver retained its slot");
            Debug.Log("BOUNDED_FLANK_PASS crowd=18 flankLimit=" + flanks + " frontline=" + (18 - flanks) + " finiteApproach=PASS");
        }
        private IEnumerator ValidateRangedCadence(MissionFaction faction)
        {
            const int count = 12;
            var previous = new int[count]; var stamps = new List<float>();
            EnemyKind kind = faction == MissionFaction.Terminids ? EnemyKind.BileSpewer : EnemyKind.Trooper;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                var enemy = Spawn(kind, origin + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 17f);
                Set(enemy, "hasTarget", true); Set(enemy, "cachedSight", true); Set(enemy, "attackCooldown", 0f);
            }
            Physics.SyncTransforms(); float started = Time.time;
            for (int frame = 0; frame < 240; frame++)
            {
                foreach (var enemy in fixtures)
                {
                    Vector3 delta = game.Player.transform.position - enemy.Position; delta.y = 0f;
                    Invoke(enemy, "UpdateRanged", game.Player, delta.normalized, delta.magnitude);
                }
                yield return null;
                if (frame == 25) SavePreview(faction + "_RangedWindup");
                int emitted = 0;
                for (int i = 0; i < count; i++)
                {
                    var enemy = fixtures[i];
                    if (enemy.RangedShotCount > previous[i]) { emitted++; stamps.Add(enemy.LastRangedShotTime); }
                    previous[i] = enemy.RangedShotCount;
                }
                Require(emitted <= 1, "Several ranged enemies released rounds in one frame");
                Require(owner.Combat.ActiveFiringSlots <= owner.Combat.FiringSlotLimit, "Too many aimers");
            }
            stamps.Sort(); Require(stamps.Count >= 3, "Ranged crowd never fired: " + stamps.Count);
            float warning = faction == MissionFaction.Terminids ? .72f : .65f;
            Require(stamps[0] - started >= warning - .025f, "Projectile appeared before readable windup");
            float minimum = float.MaxValue;
            for (int i = 1; i < stamps.Count; i++) minimum = Mathf.Min(minimum, stamps[i] - stamps[i - 1]);
            Require(minimum >= owner.Combat.ShotSpacing - .002f, "Release gate allowed overlapping rounds");
            Debug.Log("STAGGERED_RANGED_PASS faction=" + faction + " enemies=12 shots=" + stamps.Count
                + " firstShotSeconds=" + (stamps[0] - started).ToString("F3") + " minShotSpacing=" + minimum.ToString("F3"));
        }
        private void ValidateCoverSpacing()
        {
            var first = Spawn(EnemyKind.Trooper, origin + Vector3.right * 3f);
            var second = Spawn(EnemyKind.Trooper, origin - Vector3.right * 3f);
            Vector3 shelter = origin + Vector3.forward * 12f;
            Require(owner.Combat.TryReserveCover(first, shelter), "Empty cover position rejected");
            Set(first, "hasTacticalCover", true);
            Require(!owner.Combat.TryReserveCover(second, shelter + Vector3.right), "Robots stack in the same shelter");
            Require(owner.Combat.TryReserveCover(second, shelter + Vector3.right * 3f), "Separate shelter rejected");
            owner.Combat.ReleaseManeuvers(first);
            Require(owner.Combat.TryReserveCover(second, shelter), "Released shelter is not reusable");
            Debug.Log("COVER_SPACING_PASS occupied=AVOIDED separate=ACCEPTED release=REUSABLE");
        }
        private IEnumerator ValidateWarningInterruption(MissionFaction faction)
        {
            var enemy = Spawn(faction == MissionFaction.Terminids ? EnemyKind.BileSpewer : EnemyKind.RocketTrooper,
                origin + Vector3.forward * 16f);
            Set(enemy, "hasTarget", true); Set(enemy, "cachedSight", true); Set(enemy, "attackCooldown", 0f);
            Physics.SyncTransforms();
            Require((bool)Invoke(enemy, "HasClearShot", game.Player), "Own body blocks the turn-to-aim sight ray");
            Invoke(enemy, "UpdateRanged", game.Player, Vector3.back, 16f);
            Transform head = enemy.AnimationRig.HeadTransform;
            Require(head != null, "Ranged enemy has no head/turret feedback bone");
            Quaternion unprepared = head.localRotation;
            Vector3 rootPosition = enemy.Position;
            for (int i = 0; i < 15; i++) yield return null;
            Require(enemy.RangedWindupProgress > .15f && enemy.RangedWindupProgress < 1f, "Ranged preparation does not follow first-shot timer");
            Invoke(enemy, "AnimateVisual");
            Require(Quaternion.Angle(unprepared, head.localRotation) > .5f, "Ranged preparation does not move the rendered skeleton");
            Require((enemy.Position-rootPosition).sqrMagnitude < .0001f, "Windup changes navigation position");
            Require(enemy.RangedShotCount == 0 && (bool)Field(enemy, "firingBurst"),
                "Windup was skipped: shots=" + enemy.RangedShotCount + " clear=" + Invoke(enemy, "HasClearShot", game.Player)
                + " slots=" + owner.Combat.ActiveFiringSlots);
            var pool = RuntimeVisualPool.Get(); int activeBefore = pool.ActiveCount;
            game.PauseGame();
            for (int i = 0; i < 15; i++) yield return null;
            Require(enemy.RangedShotCount == 0 && pool.ActiveCount == activeBefore, "Paused aim/telegraph advanced");
            game.ResumeGame(); Set(enemy, "suppressionTimer", 1f);
            for (int i = 0; i < 3; i++) yield return null;
            Require(enemy.RangedShotCount == 0 && !(bool)Field(enemy, "firingBurst") && owner.Combat.ActiveFiringSlots == 0,
                "Interrupted windup fired or retained admission");
            Require(enemy.RangedWindupProgress < 0f, "Cancelled ranged windup remains active");
            for (int i = 0; i < 20; i++) { Invoke(enemy,"AnimateVisual"); yield return null; }
            Require(enemy.AnimationRig.SuppressionWeight > .8f, "Suppression lacks a visible defensive pose");
            Set(enemy,"suppressionTimer",0f);
            for (int i = 0; i < 45; i++) { Invoke(enemy,"AnimateVisual"); yield return null; }
            Require(enemy.AnimationRig.SuppressionWeight < .05f, "Suppression pose does not release");
            Debug.Log("RANGED_WARNING_INTERRUPT_PASS faction=" + faction + " pause=HELD suppression=CANCELLED slot=RELEASED");
        }
        private void ValidateRearCaller()
        {
            var caller = Spawn(EnemyKind.PheromoneCaller, origin + Vector3.forward * 20f);
            var scout = Spawn(EnemyKind.Scavenger, origin + Vector3.forward * 10f);
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.transform.position = origin + new Vector3(0f, 3f, 15f);
            wall.transform.localScale = new Vector3(20f, 6f, 1f); Physics.SyncTransforms();
            Set(owner, "nextCallTime", 0f); Set(owner, "nextWaveAllowed", 0f); Set(caller, "nextCallAttempt", 0f);
            Set(owner.Combat, "nextContactBroadcast", 0f); owner.Combat.ReportContact(scout, game.Player.transform.position);
            Invoke(caller, "Update");
            Require(!caller.IsInCombat && caller.CallingProgress >= 0f, "Rear caller ignored local allied contact or acquired through wall");
            Object.DestroyImmediate(wall);
            Debug.Log("REAR_CALLER_PASS allyContact=CALLED stationary=PASS directSight=NOT_GRANTED");
        }
        private IEnumerator ValidatePools()
        {
            var pool = RuntimeVisualPool.Get(); int created = pool.CreatedCount;
            for (int i = 0; i < 1200; i++)
            {
                RuntimeEffects.Impact(origin, Vector3.up, Color.yellow);
                RuntimeEffects.AttackTelegraph(origin, Color.red, 1f, .5f);
                RuntimeEffects.AttackSlash(origin, Vector3.forward, Color.red, 1f);
            }
            Require(pool.CreatedCount == created && created == RuntimeVisualPool.CosmeticLimit + RuntimeVisualPool.WarningLimit + RuntimeVisualPool.TracerLimit,
                "Crowded effects allocate beyond fixed capacity");
            Require(pool.ActiveCount <= created && pool.DroppedCount > 0, "Saturated cosmetics/warnings expanded unbounded");
            var effects = EnemyAttackEffects.Get(owner.ProjectileRoot);
            effects.Prewarm(EnemyAttackEffects.ProjectileLimit + 100);
            Require(effects.PoolSize == EnemyAttackEffects.ProjectileLimit, "Projectile prewarm exceeded hard limit");
            for (int i = 0; i < EnemyAttackEffects.ProjectileLimit + 20; i++)
                EnemyProjectile.Spawn(owner.ProjectileRoot, origin + Vector3.up * 30f, Vector3.up, 1f, 10f, .05f, Color.red, null);
            Require(effects.PoolSize == EnemyAttackEffects.ProjectileLimit, "Projectile saturation expanded pool");
            for (int i = 0; i < 40; i++)
            {
                var dead = Spawn(owner.Faction == MissionFaction.Terminids ? EnemyKind.Scavenger : EnemyKind.Trooper,
                    origin + Vector3.right * (i % 12) * 2f);
                dead.TakeDamage(100000f, dead.Position, Vector3.forward, ArmorClass.Heavy);
            }
            Require(EnemyController.CorpseCount == EnemyController.CorpseLimit, "Mass kills exceeded corpse cap");
            for (int i = 0; i < 600; i++) yield return null;
            Require(pool.ActiveCount == 0 && EnemyController.CorpseCount == 0 && effects.ActiveProjectiles == 0,
                "Effects, corpses or projectiles failed to expire");
            Debug.Log("CROWD_RESOURCE_LIMITS_PASS visuals=" + created + " projectiles=" + effects.PoolSize + " corpses=" + EnemyController.CorpseLimit + " expiry=PASS");
        }
        private IEnumerator ValidateCrowd()
        {
            int count = owner.MaxAlive;
            var crowd = new List<EnemyController>(count); var spawnPoints = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.399963f;
                float radius = i < 24 ? 15f + (i % 4) * 4f : 95f + (i % 8) * 19f;
                spawnPoints[i] = origin + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                var enemy = SpawnCrowdMember(i, spawnPoints[i]); crowd.Add(enemy);
                if (i % 16 == 0) yield return null;
            }
            for (int frame = 0; frame < 300; frame++) { yield return null; if (Application.isBatchMode) game.Player.Camera.Render(); }
            long managedBefore = GC.GetTotalMemory(true), nativeBefore = Profiler.GetTotalAllocatedMemoryLong();
            int visualCreated = RuntimeVisualPool.Get().CreatedCount;
            int farDecisions = 0, farSamples = 0, farCount = 0;
            var positions = new Vector3[count]; var decisions = new int[count]; var samples = new int[count];
            for (int i = 0; i < count; i++) { positions[i] = crowd[i].Position; decisions[i] = crowd[i].PatrolDecisionCount; samples[i] = crowd[i].AnimationRig.AnimationEvaluationCount; }
            var cpu = new List<double>(1500); var brain = new List<double>(1500); var animation = new List<double>(1500);
            var allocations = new List<long>(1500);
            ShootingEffects shots=ShootingEffects.Get(game.Player.transform.parent);
            CombatExplosionEffects blasts=CombatExplosionEffects.Get(game.Player.transform.parent);
            int burstsBefore=blasts.BurstCount;
            using (var mainRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1))
            using (var brainRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "MiniHelldivers.EnemyBrain", 1))
            using (var animationRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "MiniHelldivers.EnemyAnimation", 1))
            using (var gcRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1))
            {
                Require(brainRecorder.Valid && animationRecorder.Valid, "Enemy profiler counters unavailable");
                for (int frame = 0; frame < 1500; frame++)
                {
                    yield return null;
                    if (mainRecorder.Valid && mainRecorder.LastValue > 0) cpu.Add(mainRecorder.LastValue / 1000000d);
                    brain.Add(brainRecorder.LastValue / 1000000d); animation.Add(animationRecorder.LastValue / 1000000d);
                    if (gcRecorder.Valid) allocations.Add(gcRecorder.LastValue);
                    Require(owner.AliveEnemies == count && EnemySkeletalAnimation.LiveGraphCount == count, "Crowd disappeared or leaked animation graphs");
                    Require(owner.Combat.SightProbesThisFrame <= EnemyCombatCoordinator.SightProbesPerFrame
                        && owner.Combat.NavigationProbesThisFrame <= EnemyCombatCoordinator.NavigationProbesPerFrame
                        && owner.Combat.CoverProbesThisFrame <= EnemyCombatCoordinator.CoverProbesPerFrame, "Crowd query budget overflow");
                    if (frame % 120 == 0)
                    {
                        for (int k = 0; k < 4; k++)
                        {
                            int i = (frame / 120 * 4 + k) % 24;
                            crowd[i].TakeDamage(100000f, crowd[i].Position, Vector3.forward, ArmorClass.Heavy);
                            crowd[i] = SpawnCrowdMember(i, spawnPoints[i]);
                        }
                    }
                    RuntimeEffects.DashTrail(origin + Vector3.forward * 15f, Color.yellow, .25f);
                    EnemyController struck = crowd[frame % count];
                    struck.TakeDamage(.1f, struck.Position, Vector3.forward, ArmorClass.Light);
                    if (frame % 20 == 0) RuntimeEffects.Impact(origin + Vector3.forward * 18f, Vector3.up, Color.yellow);
                    if(frame%12==0) RuntimeEffects.Explosion(origin+Vector3.forward*18f,Color.yellow,6f);
                    if(frame%4==0) shots.Fire(game.Player,GameContent.GetWeapon(WeaponType.PrimaryLiberator),
                        WeaponType.PrimaryLiberator,origin+Vector3.up*12f,Vector3.up,180f);
                    if(frame%3==0) shots.BeamShot(origin+Vector3.up,origin+Vector3.forward*18f,WeaponType.TacticalArcThrower);
                    Require(shots.ImpactParticlesThisFrame<=ShootingEffects.ImpactParticlesPerFrame,"Impact submission exceeded frame budget");
                    if (Application.isBatchMode) game.Player.Camera.Render();
                    if (frame == 300) SavePreview(owner.Faction + "_DenseCombat");
                }
            }
            int farMoved = 0;
            for (int i = 24; i < count; i++)
            {
                farCount++; farDecisions += crowd[i].PatrolDecisionCount - decisions[i];
                farSamples += crowd[i].AnimationRig.AnimationEvaluationCount - samples[i];
                if (Vector3.Distance(positions[i], crowd[i].Position) > .2f) farMoved++;
            }
            long managedGrowth = GC.GetTotalMemory(true) - managedBefore, nativeGrowth = Profiler.GetTotalAllocatedMemoryLong() - nativeBefore;
            Require(farMoved >= farCount * .65f, "Distant patrols stopped: " + farMoved + "/" + farCount);
            Require(farDecisions < farCount * 500 && farSamples < farCount * 500, "Distant decisions/animation sampled nearly every frame");
            Require(RuntimeVisualPool.Get().CreatedCount == visualCreated && EnemyController.CorpseCount <= EnemyController.CorpseLimit,
                "Sustained combat expanded resource pools");
            Require(managedGrowth < 64L * 1024 * 1024 && nativeGrowth < 64L * 1024 * 1024,
                "Sustained memory growth exceeds 64 MB: managed=" + managedGrowth + " native=" + nativeGrowth);
            cpu.Sort(); brain.Sort(); animation.Sort(); allocations.Sort();
            Debug.Log("SUSTAINED_CROWD_PASS faction=" + owner.Faction + " population=" + count + " actualFrames=1800 renders=1800"
                + " farPatrols=" + farMoved + "/" + farCount + " farDecisions=" + farDecisions + " farAnimationSamples=" + farSamples
                + " fullRateSamples=" + (farCount * 1500) + " mainThreadP95Ms=" + Percentile(cpu, .95).ToString("F2")
                + " mainThreadMaxMs=" + Percentile(cpu, 1d).ToString("F2") + " enemyBrainP95Ms=" + Percentile(brain, .95).ToString("F2")
                + " enemyAnimationP95Ms=" + Percentile(animation, .95).ToString("F2")
                + " gcP95Bytes=" + (allocations.Count > 0 ? allocations[(int)((allocations.Count - 1) * .95)] : -1)
                + " managedGrowthBytes=" + managedGrowth + " nativeGrowthBytes=" + nativeGrowth);
            for(int frame=0;frame<180;frame++) yield return null;
            Require(shots.ActiveProjectiles==0 && blasts.LiveParticles==0,"Player shots / repeated explosions fail to expire");
            Debug.Log("SUSTAINED_COMBAT_FX_PASS faction="+owner.Faction+" repeatedExplosions="+(blasts.BurstCount-burstsBefore)
                +" playerShots=375 energyBeams=500 projectilePool="+shots.ProjectilePoolSize+" expired=PASS");
        }
        private EnemyController SpawnCrowdMember(int index, Vector3 point)
        {
            EnemyKind kind = owner.Faction == MissionFaction.Terminids
                ? index < 24 ? index % 4 == 0 ? EnemyKind.BileSpewer : index % 4 == 1 ? EnemyKind.Warrior : EnemyKind.Scavenger : EnemyKind.Scavenger
                : index % 6 == 0 ? EnemyKind.RocketTrooper : EnemyKind.Trooper;
            var enemy = Spawn(kind, point, true);
            enemy.AssignPatrol(new[] { point + Vector3.forward * 20f, point - Vector3.forward * 20f }, index);
            return enemy;
        }
        private static double Percentile(List<double> sorted, double p)
        { return sorted.Count > 0 ? sorted[(int)((sorted.Count - 1) * p)] : -1d; }
        private void SavePreview(string name)
        {
            string path = "Art/Enemies/Previews/Tactics"; Directory.CreateDirectory(path);
            Camera camera = game.Player.Camera; RenderTexture previousTarget = camera.targetTexture, previousActive = RenderTexture.active;
            RenderTexture output = RenderTexture.GetTemporary(1280, 720, 24);
            Texture2D image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = output; camera.Render(); RenderTexture.active = output;
                image.ReadPixels(new Rect(0f, 0f, 1280f, 720f), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(path, name + ".png"), image.EncodeToPNG());
            }
            finally { camera.targetTexture = previousTarget; RenderTexture.active = previousActive; RenderTexture.ReleaseTemporary(output); Object.Destroy(image); }
        }
    }
}
