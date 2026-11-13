using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class SixUpgradesEnemyValidation
    {
        private const string Key = "MiniHelldivers.SixUpgradesEnemies";
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Key, true);
            Resume();
            EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        {
            if (!SessionState.GetBool(Key, false)) return;
            EditorApplication.update -= Begin;
            EditorApplication.update += Begin;
        }
        private static void Begin()
        {
            if (!EditorApplication.isPlaying) return;
            GameManager game = Object.FindObjectOfType<GameManager>();
            if (game == null) return;
            EditorApplication.update -= Begin;
            game.gameObject.AddComponent<SixUpgradesEnemyDriver>().Initialize(game);
        }
        internal static void Finish(bool ok, string message)
        {
            SessionState.SetBool(Key, false);
            if (ok) Debug.Log(message); else Debug.LogError(message);
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }

    internal sealed class SixUpgradesEnemyDriver : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameManager game;
        private readonly List<EnemyController> fixtures = new List<EnemyController>();
        internal void Initialize(GameManager manager) { game = manager; StartCoroutine(Guard(Check())); }
        private IEnumerator Guard(IEnumerator steps)
        {
            while (true)
            {
                object current;
                try { if (!steps.MoveNext()) yield break; current = steps.Current; }
                catch (Exception e) { SixUpgradesEnemyValidation.Finish(false, "SIX_UPGRADES_ENEMY_FAIL " + e); yield break; }
                if (current is IEnumerator nested) yield return Guard(nested); else yield return current;
            }
        }
        private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        private static object Field(object obj, string name) { return obj.GetType().GetField(name, Private).GetValue(obj); }
        private static void Set(object obj, string name, object value) { obj.GetType().GetField(name, Private).SetValue(obj, value); }
        private static object Invoke(object obj, string name, params object[] args)
        { return obj.GetType().GetMethod(name, Private).Invoke(obj, args); }
        private EnemyController Spawn(EnemySpawner owner, Vector3 point, EnemyKind kind)
        {
            EnemyController enemy = EnemyController.Spawn(owner.transform, point, kind, 1f, .01f, owner);
            enemy.enabled = false;
            Set(enemy, "nextCallAttempt", Time.time + 1000f);
            fixtures.Add(enemy);
            return enemy;
        }
        private void ClearEnemies()
        {
            foreach (EnemyController enemy in EnemyController.Active.ToArray())
                if (enemy != null) Object.DestroyImmediate(enemy.gameObject);
            fixtures.Clear();
        }

        private IEnumerator Check()
        {
            Time.captureDeltaTime = 1f / 60f;
            QualitySettings.vSyncCount = 0;
            foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMissionAsync(5, game.SelectedPrimary, game.SelectedSecondary, WeaponType.TacticalRecoillessRifle, faction);
                while (game.State == GameState.Deploying) yield return null;
                Require(game.State == GameState.Playing, "Mission deployment failed");
                ValidateHudCacheAndSettings();
                EnemySpawner owner = Object.FindObjectOfType<EnemySpawner>();
                owner.StopAllCoroutines(); owner.enabled = false;
                Set(owner, "initialPopulation", false); Set(owner, "nextSectorCheck", Time.time + 10000f);
                ClearEnemies();
                game.Player.enabled = false; game.Player.Weapon.enabled = false; game.Player.Stratagem.enabled = false;
                MissionContext context = (MissionContext)Field(owner, "context");
                Terrain originalTerrain = context.Terrain;
                TerrainData flatData = new TerrainData { heightmapResolution = 33, size = new Vector3(128f, 1f, 128f) };
                GameObject arena = Terrain.CreateTerrainGameObject(flatData);
                Vector3 origin = FindDryArena();
                arena.transform.position = origin - new Vector3(64f, 0f, 64f);
                arena.transform.SetParent(context.Root, true);
                context.Terrain = arena.GetComponent<Terrain>();
                CharacterController playerCapsule = game.Player.GetComponent<CharacterController>();
                playerCapsule.enabled = false;
                game.Player.transform.position = origin + Vector3.forward * 20f + Vector3.up * .12f;
                playerCapsule.enabled = true;
                Physics.SyncTransforms();

                yield return ValidateCrowdBudget(owner, origin);
                ValidateFireSlots(owner, origin);
                ClearEnemies();
                if (faction == MissionFaction.Automatons) yield return ValidateActualCover(owner, origin);
                else ValidateSurroundAndAlert(owner, origin);
                ClearEnemies();
                ValidateDirectorRecovery(owner, origin);
                ValidatePatrolCache(owner);
                ClearEnemies();
                context.Terrain = originalTerrain;
                Object.DestroyImmediate(arena);
                Object.DestroyImmediate(flatData);
                game.ReturnToMenu();
                yield return null;
                Require(EnemyController.Active.Count == 0 && EnemySkeletalAnimation.LiveGraphCount == 0,
                    "Mission cleanup leaked enemies or skeletal graphs");
            }
            Time.captureDeltaTime = 0f;
            SixUpgradesEnemyValidation.Finish(true,
                "SIX_UPGRADES_ENEMY_PASS factionTactics=2 realCover=PASS continuousMove=PASS sharedFireSlots=PASS sightCoverNavBudget=PASS localAlert=PASS recovery=PASS roadCache=PASS cleanup=PASS");
        }

        private static Vector3 FindDryArena()
        {
            for (int x = -270; x <= 270; x += 60)
                for (int z = -270; z <= 270; z += 60)
                {
                    bool dry = true;
                    for (int side = -1; side <= 1; side++)
                        for (int forward = -1; forward <= 2; forward++)
                            if (MissionBuilder.GetWaterDepth(new Vector3(x + side * 12f, 0f, z + forward * 12f)) > .03f) dry = false;
                    if (dry) return new Vector3(x, 90f, z);
                }
            throw new InvalidOperationException("No dry tactical fixture region");
        }

        private void ValidateHudCacheAndSettings()
        {
            HudController hud = game.Hud;
            GUIStyle basis = new GUIStyle { fontSize = 14, wordWrap = true };
            basis.normal.textColor = Color.white;
            int count = hud.CachedStyleCount;
            GUIStyle first = hud.CachedStyle(900, basis, fontSize: 13, color: Color.red);
            for (int i = 0; i < 64; i++)
            {
                Color color = i % 2 == 0 ? Color.green : Color.cyan;
                GUIStyle cached = hud.CachedStyle(900, basis, fontSize: 13, color: color);
                Require(ReferenceEquals(first, cached) && cached.fontSize == 13 && cached.normal.textColor == color,
                    "HUD cache allocates per draw, changes type size or loses dynamic colors");
            }
            Require(hud.CachedStyleCount <= count + 1 && basis.normal.textColor == Color.white,
                "HUD style cache grows per draw or mutates its shared base");
            foreach (Vector2 screen in new[] { new Vector2(640f, 360f), new Vector2(960f, 540f), new Vector2(1920f, 1080f) })
            {
                Rect panel = HudController.GetPausePanelRect(screen);
                Require(panel.xMin >= 0f && panel.yMin >= 0f && panel.xMax <= screen.x && panel.yMax <= screen.y,
                    "Small-screen pause settings extend beyond the viewport");
            }
            float volume = CombatAudio.MasterVolume, normal = game.NormalSensitivity, aiming = game.AimSensitivity;
            CombatAudio.MasterVolume = .1f; game.NormalSensitivity = .1f; game.AimSensitivity = .1f;
            hud.RestoreSettingsDefaults();
            Require(Mathf.Abs(CombatAudio.MasterVolume - .72f) < .001f && Mathf.Abs(game.NormalSensitivity - .55f) < .001f
                && Mathf.Abs(game.AimSensitivity - .35f) < .001f, "Restore defaults omits combat audio or changes sensitivity defaults");
            CombatAudio.MasterVolume = volume; game.NormalSensitivity = normal; game.AimSensitivity = aiming;
            Require(HudController.StratagemPanelTop > 72f + HudController.ObjectivePanelHeight,
                "New pacing line overlaps the stratagem panel");
            Debug.Log("HUD_STYLE_AUDIO_SETTINGS_PASS cachedVariants=STABLE colors=DYNAMIC pauseBounds=640_960_1920 defaultAudio=72% pacingSpacing=PASS");
        }

        private IEnumerator ValidateCrowdBudget(EnemySpawner owner, Vector3 origin)
        {
            EnemyKind kind = owner.Faction == MissionFaction.Automatons ? EnemyKind.Trooper : EnemyKind.Warrior;
            for (int i = 0; i < 64; i++)
            {
                EnemyController enemy = Spawn(owner, origin + new Vector3((i % 8 - 4) * 1.2f, .15f, -(i / 8) * 1.2f), kind);
                Set(enemy, "attackCooldown", 100f);
                Set(enemy, "nextSightTime", 0f);
                Set(enemy, "nextCoverSearch", Time.time + 1000f);
            }
            Physics.SyncTransforms();
            yield return null;
            foreach (EnemyController enemy in fixtures) Invoke(enemy, "Update");
            var served = new HashSet<EnemyController>();
            foreach (EnemyController enemy in fixtures)
                if ((float)Field(enemy, "nextSightTime") > Time.time) served.Add(enemy);
            Require(owner.Combat.SightProbesThisFrame == EnemyCombatCoordinator.SightProbesPerFrame,
                "Crowd perception did not share the global ray budget");
            Require(owner.Combat.NavigationProbesThisFrame <= EnemyCombatCoordinator.NavigationProbesPerFrame,
                "Crowd obstacle lookahead exceeded its shared budget");
            Require(!owner.Combat.TrySightProbe(), "Exhausted sight budget allowed an extra ray");
            int coverAccepted = 0;
            while (owner.Combat.TryCoverProbe()) coverAccepted++;
            Require(coverAccepted == EnemyCombatCoordinator.CoverProbesPerFrame,
                "Cover queries are not independently bounded");
            yield return null;
            Require(owner.Combat.TrySightProbe() && owner.Combat.TryCoverProbe(), "Next-frame budgets did not recover");
            for (int round = 0; round < 5; round++)
            {
                yield return null;
                foreach (EnemyController enemy in fixtures)
                {
                    Set(enemy, "nextSightTime", 0f);
                    Invoke(enemy, "Update");
                    if ((float)Field(enemy, "nextSightTime") > Time.time) served.Add(enemy);
                }
                Require(owner.Combat.SightProbesThisFrame <= EnemyCombatCoordinator.SightProbesPerFrame,
                    "Fair queuing exceeded the crowd sight budget");
            }
            Require(served.Count == fixtures.Count, "Stable Update order starves later enemies of perception");
            ClearEnemies();
            Debug.Log("TACTICAL_CROWD_BUDGET_PASS faction=" + owner.Faction + " crowd=64 sight=16 cover=8 obstacleLookahead<=32 fairness=PASS");
        }

        private void ValidateFireSlots(EnemySpawner owner, Vector3 origin)
        {
            var robots = new List<EnemyController>();
            for (int i = 0; i < 5; i++) robots.Add(Spawn(owner, origin + Vector3.right * (i * 4f), EnemyKind.Trooper));
            int cap = owner.Combat.FiringSlotLimit;
            for (int i = 0; i < cap; i++) Require(owner.Combat.TryReserveFire(robots[i], 5f), "Available fire slot rejected");
            Require(!owner.Combat.TryReserveFire(robots[cap], 5f), "Concurrent firing limit exceeded");
            owner.Combat.ReleaseFire(robots[0]);
            Require(owner.Combat.TryReserveFire(robots[cap], 5f), "Finished burst did not release another robot");
            Object.DestroyImmediate(robots[cap].gameObject);
            Require(owner.Combat.ActiveFiringSlots == cap - 1, "Destroyed robot kept a fire slot");
            foreach (EnemyController enemy in robots) if (enemy != null) owner.Combat.ReleaseFire(enemy);
            Debug.Log("TACTICAL_FIRE_SLOTS_PASS limit=" + cap + " release=PASS destruction=PASS");
        }

        private IEnumerator ValidateActualCover(EnemySpawner owner, Vector3 origin)
        {
            yield return null;
            EnemyController robot = Spawn(owner, origin + Vector3.up * .12f, EnemyKind.Trooper);
            Set(robot, "flankRole", 1); Set(robot, "hasTarget", true);
            GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cover.name = "Tactical cover fixture";
            cover.transform.position = origin + new Vector3(3f, 1.5f, 1f);
            cover.transform.localScale = new Vector3(1.8f, 3f, .8f);
            Physics.SyncTransforms();
            Require((bool)Invoke(robot, "FindTacticalCover", game.Player, Vector3.forward),
                "Robot failed to locate reachable real cover with a clear side peek");
            Set(robot, "hasTacticalCover", true); Set(robot, "coverExpires", Time.time + 100f);
            Set(robot, "nextManeuverChange", Time.time + 100f); Set(robot, "attackCooldown", 100f);
            Vector3 saved = robot.Position;
            Vector3 destination = robot.TacticalCoverPosition;
            float largestStep = 0f;
            for (int frame = 0; frame < 180; frame++)
            {
                Vector3 before = robot.Position;
                Vector3 direction = game.Player.transform.position - robot.Position; direction.y = 0f;
                Invoke(robot, "UpdateRanged", game.Player, direction.normalized, direction.magnitude);
                largestStep = Mathf.Max(largestStep, Vector3.Distance(before, robot.Position));
                yield return null;
            }
            Require(Vector2.Distance(new Vector2(robot.Position.x, robot.Position.z), new Vector2(destination.x, destination.z)) < .8f,
                "Robot cover goal did not produce actual movement: position=" + robot.Position + " destination="
                    + destination + " keptCover=" + robot.HasTacticalCover + " largestStep=" + largestStep);
            Require(largestStep < .22f && Vector3.Distance(saved, robot.Position) > 1f,
                "Cover maneuver teleported or remained static");
            Require(!(bool)Invoke(robot, "HasClearShot", game.Player), "Robot still has a firing line behind full-height cover");
            Set(robot, "firingBurst", true);
            Vector3 planted = robot.Position;
            for (int i = 0; i < 15; i++)
            {
                Invoke(robot, "UpdateRanged", game.Player, Vector3.forward, 20f);
                yield return null;
            }
            Require(Vector2.Distance(new Vector2(planted.x, planted.z), new Vector2(robot.Position.x, robot.Position.z)) < .02f,
                "Robot moves while its aimed burst is firing");
            Set(robot, "firingBurst", false);
            Object.DestroyImmediate(cover);
            Debug.Log("TACTICAL_REAL_COVER_PASS continuousStep=" + largestStep.ToString("F3") + " reachedCover=PASS occlusion=PASS firingPlanted=PASS");
        }

        private void ValidateSurroundAndAlert(EnemySpawner owner, Vector3 origin)
        {
            Vector3 left = EnemyCombatCoordinator.FlankWaypoint(Vector3.zero, Vector3.forward*22f, -1, .5f).normalized;
            Vector3 right = EnemyCombatCoordinator.FlankWaypoint(Vector3.zero, Vector3.forward*22f, 1, .5f).normalized;
            Require(left.x < -.2f && right.x > .2f && left.z > .5f && right.z > .5f,
                "Insect roles do not produce distinct advancing flanks");
            Require(Vector3.Distance(EnemyCombatCoordinator.FlankWaypoint(Vector3.zero, Vector3.forward*3f, 1, 1f), Vector3.forward*3f) < .001f,
                "Surround role prevents close-range striking");
            EnemyController source = Spawn(owner, origin, EnemyKind.Warrior);
            EnemyController near = Spawn(owner, origin + Vector3.right * 12f, EnemyKind.Scavenger);
            EnemyController far = Spawn(owner, origin + Vector3.right * 46f, EnemyKind.Scavenger);
            Set(owner.Combat, "nextContactBroadcast", 0f);
            owner.Combat.ReportContact(source, game.Player.transform.position);
            Require((float)Field(near, "investigationTimer") > 0f && !near.IsInCombat,
                "Nearby alert failed or granted sight through walls");
            Require((float)Field(far, "investigationTimer") == 0f, "Contact broadcast wakes distant population");
            Debug.Log("TACTICAL_INSECT_SURROUND_PASS leftRight=PASS nearStrike=PASS localLastKnownAlert=PASS");
        }

        private void ValidateDirectorRecovery(EnemySpawner owner, Vector3 origin)
        {
            for (int i = 0; i < 10; i++)
            {
                EnemyController enemy = Spawn(owner, origin + Vector3.right * i, owner.Faction == MissionFaction.Terminids ? EnemyKind.Warrior : EnemyKind.Trooper);
                Set(enemy, "hasTarget", true);
            }
            Set(owner, "combatPressure", .85f);
            for(int tick=0;tick<320 && !owner.IsRecoveryPeriod;tick++)Invoke(owner,"UpdateDirector",.25f);
            Require(owner.IsRecoveryPeriod && owner.RecoverySeconds >= 10f && owner.RecoverySeconds <= 31f,
                "Sustained pressure failed to provide a bounded respite");
            int survivors = owner.AliveEnemies;
            Set(owner, "nextWaveAllowed", 0f);
            Require(!owner.TryBeginReinforcementWave() && !owner.ReserveReinforcementCall(fixtures[0]),
                "Rest period still admits reinforcements");
            Require(owner.AliveEnemies == survivors, "Director respite removed living enemies");
            Set(owner, "recoveryUntil", 0f);
            Require(owner.TryBeginReinforcementWave(), "Director failed to resume after recovery");
            Invoke(owner, "FinishReinforcementWave");
            Require(EnemySpawner.PopulationLimit(owner.Faction, 5) > EnemySpawner.PopulationLimit(owner.Faction, 1),
                "Difficulty population scaling was lost");
            Debug.Log("TACTICAL_DIRECTOR_RECOVERY_PASS survivors=KEPT callsAndWaves=DEFERRED resumed=PASS");
        }

        private static void ValidatePatrolCache(EnemySpawner owner)
        {
            Require(owner.Roads.Roads.Count > 0, "Patrol roads missing");
            EnemyRoadNetwork.Road road = owner.Roads.Roads[0];
            Vector3[] forward = road.PatrolRoute(), reverse = road.PatrolRoute(true);
            Require(ReferenceEquals(forward, road.PatrolRoute()) && ReferenceEquals(reverse, road.PatrolRoute(true)),
                "Every squad member allocates a duplicate road patrol route");
            Require(!ReferenceEquals(forward, reverse) && forward.Length == reverse.Length,
                "Cached road direction is not independent");
        }
    }
}
