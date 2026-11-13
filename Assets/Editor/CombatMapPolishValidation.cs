using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class CombatMapPolishValidation
    {
        private const string Key = "MiniHelldivers.CombatMapPolishValidation";
        public static void Run()
        {
            ValidateRules();
            LandmarkEliteArtValidation.Run();
            PlayerActionAssetSetup.Prepare();
            PlayerActionValidation.ValidateClipQuality();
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
            game.gameObject.AddComponent<CombatMapPolishDriver>().Initialize(game);
        }
        internal static void Require(bool ok, string message)
        { if (!ok) throw new InvalidOperationException(message); }
        internal static void Finish(bool ok, string message)
        {
            SessionState.SetBool(Key, false);
            if (ok) Debug.Log(message); else Debug.LogError(message);
            EditorApplication.Exit(ok ? 0 : 1);
        }
        private static void ValidateRules()
        {
            Vector3 p = Vector3.zero;
            Require(EnemyAttackGeometry.Contains(p, p, Vector3.forward, Vector3.forward * 1.5f, 2f, 1.4f, .2f), "Frontal melee rejected");
            Require(!EnemyAttackGeometry.Contains(p, p, Vector3.forward, Vector3.back, 2f, 1.4f, .2f), "Melee hits behind attacker");
            Require(!EnemyAttackGeometry.Contains(p, p, Vector3.forward, Vector3.up * 3f, 2f, 1.4f, .2f), "Melee hits elevated player");
            Require(EnemyAttackGeometry.Contains(p, Vector3.forward * 5f, Vector3.forward,
                new Vector3(.5f, 0, 2.5f), 1f, 1.4f, -.05f), "Swept charge misses between frames");
            Require(!EnemyAttackGeometry.Contains(p, Vector3.forward * 5f, Vector3.forward,
                new Vector3(3f, 0, 2.5f), 1f, 1.4f, -.05f), "Charge hits outside its lane");
            foreach (WeaponType type in Enum.GetValues(typeof(WeaponType)))
            {
                WeaponSpec spec = GameContent.GetWeapon(type);
                float effective = WeaponBallistics.EffectiveRange(type), last = 1f;
                Require(effective > 0 && effective <= spec.Range, "Invalid effective range " + type);
                for (int i = 0; i <= 100; i++)
                {
                    float multiplier = WeaponBallistics.DamageMultiplier(type, spec.Range * i / 100f);
                    Require(multiplier >= .28f && multiplier <= last + .00001f, "Damage curve increases or is unbounded " + type);
                    last = multiplier;
                }
                Require(WeaponBallistics.DamageMultiplier(type, effective) == 1f, "Close damage changed " + type);
            }
            Require(WeaponBallistics.DamageMultiplier(WeaponType.PrimaryPunisher, 65f)
                < WeaponBallistics.DamageMultiplier(WeaponType.PrimaryDiligence, 65f), "Shotgun has no range tradeoff");
            Debug.Log("COMBAT_POLISH_RULES_PASS committedCone=PASS sweptCharge=PASS height=PASS weapons=ALL falloff=MONOTONIC");
        }
    }

    internal sealed class CombatMapPolishDriver : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameManager game;
        private EnemySpawner spawner;
        private readonly Vector3 origin = new Vector3(1000f, 30f, 1000f);
        private double started;
        internal void Initialize(GameManager value)
        { game = value; started = EditorApplication.timeSinceStartup; StartCoroutine(Guard(Check())); }
        private static object Get(object obj, string field) { return obj.GetType().GetField(field, Private).GetValue(obj); }
        private static void Set(object obj, string field, object value) { obj.GetType().GetField(field, Private).SetValue(obj, value); }
        private static object Invoke(object obj, string method, params object[] args)
        { return obj.GetType().GetMethod(method, Private).Invoke(obj, args); }
        private IEnumerator Guard(IEnumerator check)
        {
            while (true)
            {
                object step;
                try
                {
                    CombatMapPolishValidation.Require(EditorApplication.timeSinceStartup - started < 300d, "Validation timed out");
                    if (!check.MoveNext()) yield break; step = check.Current;
                }
                catch (Exception e) { CombatMapPolishValidation.Finish(false, "COMBAT_MAP_POLISH_FAIL " + e); yield break; }
                if (step is IEnumerator nested) yield return Guard(nested); else yield return step;
            }
        }
        private void PlacePlayer(Vector3 point)
        {
            var capsule = game.Player.GetComponent<CharacterController>(); capsule.enabled = false;
            game.Player.transform.position = point; capsule.enabled = true; Physics.SyncTransforms();
        }
        private EnemyController Spawn(EnemyKind kind)
        {
            var enemy = EnemyController.Spawn(spawner.transform, origin, kind, 1f, .01f, spawner);
            enemy.enabled = false; Set(enemy, "nextCallAttempt", Time.time + 1000f);
            Set(enemy, "attackCooldown", 0f);
            Set(enemy, "nextCoverSearch", Time.time + 1000f); Set(enemy, "nextManeuverChange", Time.time + 1000f);
            Set(enemy, "maneuverGoal", enemy.Position); return enemy;
        }
        private IEnumerator Check()
        {
            Time.captureDeltaTime = 1f / 60f; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMissionAsync(3, game.SelectedPrimary, game.SelectedSecondary, game.SelectedTactical, faction);
                while (game.State == GameState.Deploying) yield return null;
                CombatMapPolishValidation.Require(game.State == GameState.Playing, "Deployment failed");
                spawner = Object.FindObjectOfType<EnemySpawner>(); spawner.StopAllCoroutines(); spawner.enabled = false;
                Set(spawner, "initialPopulation", false);
                foreach (var enemy in EnemyController.Active.ToArray()) if (enemy != null) Object.DestroyImmediate(enemy.gameObject);
                game.Player.enabled = false; game.Player.Weapon.enabled = false; game.Player.Stratagem.enabled = false;
                var layout = Object.FindObjectOfType<BattlefieldRegionLayout>();
                CombatMapPolishValidation.Require(layout != null && layout.ShoreDetails >= 8 && layout.Links.Count >= 24,
                    "Shore habitat or scene connections missing");
                Debug.Log("COMBAT_MAP_SHORES_PASS faction=" + faction + " details=" + layout.ShoreDetails + " links=" + layout.Links.Count);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Polish validation arena";
                floor.transform.SetParent(spawner.transform, false); floor.transform.position = origin - Vector3.up * .5f;
                floor.transform.localScale = new Vector3(80f, 1f, 80f);
                PlacePlayer(origin + Vector3.forward * 1.4f);
                CheckMeleeSlots(faction);
                if (faction == MissionFaction.Terminids)
                {
                    yield return CheckMelee(); yield return CheckCharge();
                }
                yield return CheckRanged(faction == MissionFaction.Terminids ? EnemyKind.BileSpewer : EnemyKind.Trooper);
                game.ReturnToMenu(); yield return null; yield return null;
                CombatMapPolishValidation.Require(EnemySkeletalAnimation.LiveGraphCount == 0, "Enemy animation graphs leaked");
            }
            CombatMapPolishValidation.Finish(true, "COMBAT_MAP_POLISH_PASS factions=2 realFrameMelee=PASS cover=PASS lockedCharge=PASS committedBurst=PASS shoreHabitat=PASS coreAssets=PASS cleanup=PASS");
        }
        private void CheckMeleeSlots(MissionFaction faction)
        {
            int limit = spawner.Combat.MeleeSlotLimit;
            var fixtures = new EnemyController[limit + 1];
            for (int i = 0; i < fixtures.Length; i++)
            {
                fixtures[i] = Spawn(faction == MissionFaction.Terminids ? EnemyKind.Warrior : EnemyKind.Berserker);
                bool reserved = spawner.Combat.TryReserveMelee(fixtures[i], 1f);
                CombatMapPolishValidation.Require(reserved == (i < limit), "Simultaneous melee exceeds its difficulty limit");
            }
            spawner.Combat.ReleaseMelee(fixtures[0]);
            CombatMapPolishValidation.Require(spawner.Combat.TryReserveMelee(fixtures[limit], 1f), "Released melee slot was not reusable");
            foreach (var enemy in fixtures) Object.DestroyImmediate(enemy.gameObject);
            CombatMapPolishValidation.Require(spawner.Combat.ActiveMeleeSlots == 0, "Destroyed attackers retain melee slots");
            Debug.Log("COMBAT_MELEE_SLOTS_PASS faction=" + faction + " limit=" + limit + " release=PASS cleanup=PASS");
        }
        private IEnumerator CheckMelee()
        {
            var enemy = Spawn(EnemyKind.Warrior);
            for (int scenario = 0; scenario < 3; scenario++)
            {
                Set(enemy, "attackTimer", 0f); Set(enemy, "attackCooldown", 0f);
                PlacePlayer(origin + Vector3.forward * 1.4f);
                float before = game.Player.Health;
                Invoke(enemy, "UpdateMelee", game.Player, Vector3.forward, 1.4f);
                GameObject wall = null;
                if (scenario == 0) PlacePlayer(origin + Vector3.back * 1.4f);
                if (scenario == 1)
                {
                    wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.transform.position = origin + new Vector3(0, 1.1f, .8f);
                    wall.transform.localScale = new Vector3(2.2f, 2.2f, .12f); Physics.SyncTransforms();
                }
                for (int frame = 0; frame < 50; frame++)
                {
                    Vector3 direction = game.Player.transform.position - enemy.Position; direction.y = 0;
                    Invoke(enemy, "UpdateMelee", game.Player, direction.normalized, direction.magnitude);
                    yield return null;
                }
                CombatMapPolishValidation.Require(scenario == 2 ? game.Player.Health < before : game.Player.Health == before,
                    "Melee scenario failed: dodge / wall / frontal hit " + scenario);
                if (wall != null) Object.DestroyImmediate(wall);
            }
            Object.DestroyImmediate(enemy.gameObject);
            Debug.Log("COMBAT_MELEE_LIVE_PASS dodge=PASS solidCover=PASS frontalImpact=PASS");
        }
        private IEnumerator CheckCharge()
        {
            var enemy = Spawn(EnemyKind.Charger); PlacePlayer(origin + Vector3.forward * 10f);
            Invoke(enemy, "UpdateHeavyCharge", game.Player, Vector3.forward, 10f);
            Vector3 committed = (Vector3)Get(enemy, "chargeDirection");
            PlacePlayer(origin + Vector3.right * 9f);
            float health = game.Player.Health;
            for (int frame = 0; frame < 100; frame++)
            {
                Vector3 before = enemy.Position, delta = game.Player.transform.position - before; delta.y = 0;
                Invoke(enemy, "UpdateHeavyCharge", game.Player, delta.normalized, delta.magnitude);
                CombatMapPolishValidation.Require(Vector3.Dot((Vector3)Get(enemy, "chargeDirection"), committed) > .999f,
                    "Charge retargets after the warning");
                CombatMapPolishValidation.Require(Vector3.Distance(before, enemy.Position) < .35f, "Charge teleported");
                yield return null;
            }
            CombatMapPolishValidation.Require(game.Player.Health == health, "Dodged charge still damages player");
            Object.DestroyImmediate(enemy.gameObject); Debug.Log("COMBAT_CHARGE_LIVE_PASS warningDirection=LOCKED movement=CONTINUOUS dodge=PASS");
            enemy = Spawn(EnemyKind.Charger); PlacePlayer(origin + Vector3.forward * 10f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = origin + new Vector3(0, 2f, 2.4f);
            wall.transform.localScale = new Vector3(8f, 4f, .35f); Physics.SyncTransforms();
            Invoke(enemy, "UpdateHeavyCharge", game.Player, Vector3.forward, 10f);
            bool recovering = false;
            for (int frame = 0; frame < 150; frame++)
            {
                Invoke(enemy, "UpdateHeavyCharge", game.Player, Vector3.forward, 10f);
                if ((int)Get(enemy, "specialState") == 3) { recovering = true; break; }
                yield return null;
            }
            CombatMapPolishValidation.Require(recovering && enemy.Position.z < origin.z + 2.3f
                && Mathf.Abs(enemy.Position.x - origin.x) < .1f, "Rush detours around or passes through solid cover");
            Object.DestroyImmediate(enemy.gameObject); Object.DestroyImmediate(wall);
            Debug.Log("COMBAT_CHARGE_COVER_PASS collision=STOPS recovery=PASS detours=NONE");
        }
        private IEnumerator CheckRanged(EnemyKind kind)
        {
            var enemy = Spawn(kind); PlacePlayer(origin + Vector3.forward * 18f);
            Set(enemy, "hasTarget", true); Set(enemy, "cachedSight", true); Set(enemy, "attackCooldown", 0f);
            Invoke(enemy, "UpdateRanged", game.Player, Vector3.forward, 18f);
            CombatMapPolishValidation.Require((bool)Get(enemy, "firingBurst"), "Ranged warning never starts " + kind);
            for (int i = 0; i < 30; i++) yield return null;
            Vector3 committed = (Vector3)Get(enemy, "committedAimPoint");
            PlacePlayer(origin + new Vector3(6f, 0, 18f));
            int shotBefore = enemy.RangedShotCount;
            float deadline = Time.time + 2f;
            while (enemy.RangedShotCount == shotBefore && Time.time < deadline) yield return null;
            CombatMapPolishValidation.Require(enemy.RangedShotCount > shotBefore, "Ranged attack stalled " + kind);
            CombatMapPolishValidation.Require(Vector3.Distance(committed, (Vector3)Get(enemy, "committedAimPoint")) < .001f,
                "Ranged shot reaimed at dodging player " + kind);
            Object.DestroyImmediate(enemy.gameObject);
            Debug.Log("COMBAT_RANGED_LIVE_PASS kind=" + kind + " finalWindup=LOCKED actualProjectile=PASS");
        }
    }
}
