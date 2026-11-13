using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class WorldPolishValidation
    {
        internal const string SessionKey = "MiniHelldivers.WorldPolishValidation";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string CorpseTestKey = "MiniHelldivers.CorpseCleanupTest";
        private static int corpseTestStage;
        private static double corpseTestStarted;
        private static float corpsesKilledAt;
        private static int firstMissionSeed;
        private static Vector3[] firstMissionCenters;
        private static readonly List<EnemyController> testCorpses = new List<EnemyController>();
        private static readonly List<Mesh> corpseMeshes = new List<Mesh>();
        private static readonly List<Mesh> sharedCorpseMeshes = new List<Mesh>();
        private static Mesh importedCorpseMesh;
        private static readonly List<Mesh> previousEnvironmentMeshes = new List<Mesh>();

        public static void RunCorpseCleanupTest()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(CorpseTestKey, true);
            ResumeCorpseCleanupTest();
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void ResumeCorpseCleanupTest()
        {
            if (!SessionState.GetBool(CorpseTestKey, false)) return;
            corpseTestStage = 0;
            corpseTestStarted = EditorApplication.timeSinceStartup;
            testCorpses.Clear();
            corpseMeshes.Clear();
            sharedCorpseMeshes.Clear();
            importedCorpseMesh = null;
            previousEnvironmentMeshes.Clear();
            EditorApplication.update -= CorpseCleanupTestUpdate;
            EditorApplication.update += CorpseCleanupTestUpdate;
        }

        private static void CorpseCleanupTestUpdate()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup - corpseTestStarted < 120d, "Corpse lifecycle test timed out");
                if (!EditorApplication.isPlaying) return;
                GameManager game = Object.FindObjectOfType<GameManager>();
                if (game == null) return;
                if (corpseTestStage == 0)
                {
                    game.StartMission(3, game.SelectedPrimary, game.SelectedSecondary, game.SelectedTactical, MissionFaction.Automatons);
                    EnemySpawner first = Object.FindObjectOfType<EnemySpawner>();
                    first.StopAllCoroutines();
                    first.enabled = false;
                    firstMissionSeed = (int)typeof(EnemySpawner).GetProperty("RandomSeed", Private).GetValue(first);
                    firstMissionCenters = GetPatrolCenters(first);
                    foreach (EnvironmentMeshOwner owner in first.GetComponentsInChildren<EnvironmentMeshOwner>())
                        previousEnvironmentMeshes.AddRange(owner.OwnedMeshes);
                    corpseTestStage = 1;
                    return;
                }
                if (corpseTestStage == 1)
                {
                    game.StartMission(3, game.SelectedPrimary, game.SelectedSecondary, game.SelectedTactical, MissionFaction.Automatons);
                    EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
                    spawner.StopAllCoroutines();
                    spawner.enabled = false;
                    int seed = (int)typeof(EnemySpawner).GetProperty("RandomSeed", Private).GetValue(spawner);
                    Vector3[] second = GetPatrolCenters(spawner);
                    Require(seed != firstMissionSeed, "Same mission difficulty reused the previous random seed");
                    int matching = 0;
                    foreach (Vector3 point in second)
                        foreach (Vector3 previous in firstMissionCenters)
                            if (Vector3.Distance(point, previous) < 2f) { matching++; break; }
                    Require(matching < second.Length / 4, "A new mission repeated the previous enemy layout");
                    Debug.Log("MISSION_RANDOMNESS sameFactionAndDifficulty=PASS seedChanged=PASS repeatedCenters=" + matching);
                    game.Player.enabled = false;
                    game.Player.Weapon.enabled = false;
                    game.Player.Stratagem.enabled = false;
                    Require(game.Player.MaxStamina == 200f && game.Player.Stamina == 200f, "New deployment lacks full 200 stamina");
                    EnemyKind[] kinds = { EnemyKind.Trooper, EnemyKind.Berserker, EnemyKind.Hulk,
                        EnemyKind.AnnihilatorTank, EnemyKind.Gunship, EnemyKind.Scavenger, EnemyKind.Titan };
                    MethodInfo find = typeof(EnemySpawner).GetMethod("FindValidSpawnPosition", Private);
                    for (int i = 0; i < kinds.Length; i++)
                    {
                        Vector3 desired = game.Player.transform.position + new Vector3(30f + i * 14f, 0f, 35f);
                        Vector3 point = (Vector3)find.Invoke(spawner, new object[] { desired, kinds[i] });
                        Require(!float.IsNaN(point.x), "No valid corpse test position for " + kinds[i]);
                        EnemyController enemy = EnemyController.Spawn(spawner.transform, point, kinds[i], 1f, 1f, spawner);
                        corpseMeshes.AddRange((List<Mesh>)typeof(EnemyController).GetField("modelMeshes", Private).GetValue(enemy));
                        foreach (SkinnedMeshRenderer skin in enemy.GetComponentsInChildren<SkinnedMeshRenderer>())
                            sharedCorpseMeshes.Add(skin.sharedMesh);
                        if (kinds[i] == EnemyKind.Scavenger)
                        {
                            Require(enemy.AnimationRig.UsesImportedSkin, "Corpse fixture lost the imported scavenger model");
                            importedCorpseMesh = enemy.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
                        }
                        enemy.TakeDamage(100000f, enemy.Position, Vector3.forward, ArmorClass.Heavy);
                        Require(enemy.IsDead && enemy.gameObject.activeInHierarchy, "Dead model vanished before its fall animation");
                        Require(!EnemyController.Active.Contains(enemy), "Dead enemy still counts toward the alive cap");
                        foreach (Collider collider in enemy.GetComponentsInChildren<Collider>())
                            Require(!collider.enabled, "Corpse still blocks movement or projectiles");
                        testCorpses.Add(enemy);
                    }
                    corpsesKilledAt = Time.time;
                    corpseTestStage = 2;
                    return;
                }
                float elapsed = Time.time - corpsesKilledAt;
                if (corpseTestStage == 2 && elapsed >= 1f)
                {
                    Require(previousEnvironmentMeshes.Count >= 100, "Mission replacement has no generated woodland mesh fixture");
                    foreach (Mesh mesh in previousEnvironmentMeshes)
                        Require(mesh == null, "Replacing the mission leaked generated environment geometry");
                    Require(EnvironmentArt.Mesh("Broadleaf", "Wood", 0) != null && EnvironmentArt.Mesh("Boulder0", "Stone", 0) != null,
                        "Mission cleanup destroyed shared environment source meshes");
                    Debug.Log("ENVIRONMENT_CLEANUP_TEST_PASS missionReplacement=PASS generatedMeshesReleased=" + previousEnvironmentMeshes.Count
                        + " sharedSourceMeshes=KEPT");
                    foreach (EnemyController corpse in testCorpses) Require(corpse != null, "Corpse disappeared too early");
                    testCorpses[0].StopAllCoroutines();
                    testCorpses[1].enabled = false;
                    testCorpses[2].gameObject.SetActive(false);
                    MethodInfo show = typeof(HudController).GetMethod("ShowEnemyHealthBar", BindingFlags.Static | BindingFlags.NonPublic);
                    Require(!(bool)show.Invoke(null, new object[] { testCorpses[0], testCorpses[0].Position, false }),
                        "Dead robot retains its health bar");
                    corpseTestStage = 3;
                }
                if (corpseTestStage == 3 && elapsed >= 10f)
                {
                    foreach (EnemyController corpse in testCorpses) Require(corpse == null, "Corpse survived its cleanup deadline");
                    foreach (Mesh mesh in corpseMeshes) Require(mesh == null, "Destroyed corpse leaked its generated meshes");
                    Require(importedCorpseMesh != null && importedCorpseMesh.vertexCount > 0,
                        "Corpse cleanup destroyed the shared scavenger mesh asset");
                    foreach (Mesh shared in sharedCorpseMeshes)
                        Require(shared != null && shared.vertexCount > 0, "Corpse cleanup destroyed a shared enemy skin");
                    Debug.Log("CORPSE_CLEANUP_TEST_PASS types=7 fallAndRetention=PASS scheduledLifetime9s=PASS stoppedCoroutine=PASS disabledBehaviour=PASS inactiveObject=PASS meshesReleased=PASS");
                    FinishCorpseCleanupTest(true);
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("CORPSE_CLEANUP_TEST_FAIL: " + exception);
                FinishCorpseCleanupTest(false);
            }
        }

        private static void FinishCorpseCleanupTest(bool passed)
        {
            EditorApplication.update -= CorpseCleanupTestUpdate;
            SessionState.SetBool(CorpseTestKey, false);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(passed ? 0 : 1);
        }

        public static void Run()
        {
            SessionState.SetBool(SessionKey, true);
            ProjectValidator.RunSmokeTest();
        }

        internal static void ValidateAndCapture(GameManager game)
        {
            Require(game != null && game.Player != null, "Player missing");
            ValidateRiver();
            ValidateShaders();
            ValidateWeapons(game.Player);
            RoadEncounterValidation.ValidatePlayerHolding(game.Player);
            PlayerActionValidation.Validate(game.Player);
            ValidateWeaponRecoilProfiles(game.Player);
            ValidateBallistics(game.Player);
            ValidateReload(game.Player);
            ValidateCover(game.Player);
            ValidateWaterExposure(game.Player);
            ValidateStratagems(game.Player);
            ValidateSupplyThrow(game.Player);
            ValidatePlayerActions(game.Player);
            ValidatePacing();
            ValidateModels(game);
            AnimationPolishValidation.Validate(game);
            ScavengerAssetValidation.ValidateRuntime(game);
            ArtRosterValidation.Validate(game);
            CaptureWater(game);
            CaptureStudio(game);
            ValidateMapsPopulationAndMovement(game);
            ValidateFallAndRedeployment(game);
            ValidateDrowningDeath(game);
            Debug.Log("POLISH_TEST_PASS: 780m landscapes, adaptive encounters, continuous distant patrols, local/full maps, per-weapon recoil, progress-preserving fall redeployments, 3-7 objectives, stable idle/aim camera, firing-only sway, reticle targeting, Tokai Teio poses, water, ballistics and post-attack robot movement.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void ValidateRiver()
        {
            foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                float shallow = float.MaxValue, deep = 0f, largestStep = 0f;
                Vector3 previous = Vector3.zero;
                float riverEnd = MissionBuilder.MapHalfExtent - 2f;
                for (float z = -riverEnd; z <= riverEnd; z += 0.5f)
                {
                    float x = MissionBuilder.GetPreviewRiverCenter(z, faction);
                    float depth = MissionBuilder.GetPreviewWaterDepth(new Vector2(x, z), faction);
                    float bed = MissionBuilder.GetPreviewSurfaceHeight(new Vector2(x, z), faction);
                    Require(depth > 0.25f, faction + " river dry gap at z=" + z + " depth=" + depth);
                    Vector3 point = new Vector3(x, bed + depth, z);
                    if (z > -riverEnd) largestStep = Mathf.Max(largestStep, Mathf.Abs(point.y - previous.y));
                    previous = point;
                    shallow = Mathf.Min(shallow, depth);
                    deep = Mathf.Max(deep, depth);
                }
                Require(largestStep < 0.035f, faction + " water terrace: step=" + largestStep);
                Require(shallow < PlayerController.SafeWadingDepth && deep > 1.8f, "River needs shallow fords and deep channel");
                Debug.Log("RIVER_CONTINUITY faction=" + faction + " length=" + (riverEnd * 2f) + " depth=" + shallow.ToString("F3")
                    + "/" + deep.ToString("F3") + " maxHalfMeterStep=" + largestStep.ToString("F4"));
            }
        }

        private static void ValidateShaders()
        {
            foreach (string name in new[] { "MiniHelldivers/WaterSurface", "MiniHelldivers/NaturalGround", "MiniHelldivers/IndustrialSmoke" })
            {
                Shader shader = Shader.Find(name);
                Require(shader != null && shader.isSupported, name + " unsupported");
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    Require(message.severity.ToString() != "Error", name + ": " + message.message);
            }
            Material material = GameObject.Find("Continuous River").GetComponent<Renderer>().sharedMaterial;
            Texture2D normal = (Texture2D)material.GetTexture("_NormalMap1");
            float green = 0f;
            foreach (Color pixel in normal.GetPixels()) green += pixel.g;
            green /= normal.width * normal.height;
            Require(Mathf.Abs(green - 0.5f) < 0.08f, "Water normal green channel is not centered: " + green);
            Debug.Log("WATER_NORMAL greenMean=" + green.ToString("F4"));
        }

        private static void ValidateWeapons(PlayerController player)
        {
            WeaponSystem weapon = player.Weapon;
            weapon.SetWeapon(WeaponType.PrimaryLiberator, true);
            MethodInfo sway = typeof(WeaponSystem).GetMethod("UpdateAimSway", Private);
            MethodInfo fire = typeof(WeaponSystem).GetMethod("Fire", Private);
            MethodInfo updateCamera = typeof(PlayerController).GetMethod("UpdateCamera", Private);
            FieldInfo recoil = typeof(PlayerController).GetField("recoilPitch", Private);
            float savedRecoil = (float)recoil.GetValue(player);
            bool savedAiming = player.IsAiming;
            CharacterController controller = player.GetComponent<CharacterController>();
            Vector3 savedPosition = player.transform.position;
            Vector3 cameraPosition = player.Camera.transform.position;
            Quaternion cameraRotation = player.Camera.transform.rotation;
            controller.enabled = false;
            player.transform.position = new Vector3(1200f, 20f, 1200f);
            player.Camera.transform.position = player.transform.position + new Vector3(0.6f, 1.4f, -3f);
            player.Camera.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player, false);
            recoil.SetValue(player, 0f);
            FieldInfo yawRecoil = typeof(PlayerController).GetField("recoilYaw", Private);
            float savedYaw = (float)yawRecoil.GetValue(player);
            yawRecoil.SetValue(player, 0f);
            updateCamera.Invoke(player, null);
            Quaternion stableRotation = player.Camera.transform.rotation;
            for (int frame = 0; frame < 120; frame++)
            {
                sway.Invoke(weapon, new object[] { 1f / 60f });
                updateCamera.Invoke(player, null);
                Require(weapon.AimCameraOffset == Vector2.zero
                    && Quaternion.Angle(stableRotation, player.Camera.transform.rotation) < 0.001f,
                    "Idle hip-fire view has random sway");
            }
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player, true);
            updateCamera.Invoke(player, null);
            stableRotation = player.Camera.transform.rotation;
            for (int frame = 0; frame < 120; frame++)
            {
                sway.Invoke(weapon, new object[] { 1f / 60f });
                updateCamera.Invoke(player, null);
                Require(weapon.AimCameraOffset == Vector2.zero
                    && Quaternion.Angle(stableRotation, player.Camera.transform.rotation) < 0.001f,
                    "Aiming without firing still has random sway");
            }
            Vector3 minimum = Vector3.one, maximum = -Vector3.one;
            Vector2 minimumSway = Vector2.one * 100f, maximumSway = Vector2.one * -100f;
            for (int i = 0; i < 120; i++)
            {
                sway.Invoke(weapon, new object[] { 1f / 60f });
                updateCamera.Invoke(player, null);
                Ray ray = player.GetAimRay();
                Vector2 reticle = weapon.AimViewportPosition;
                Require(reticle == new Vector2(0.5f, 0.5f), "Reticle moved away from screen center");
                Vector3 projected = player.Camera.WorldToViewportPoint(ray.GetPoint(80f));
                Require(Vector2.Distance(reticle, projected) * player.Camera.pixelHeight < 1f, "HUD aim and camera ray disagree: reticle="
                    + reticle.ToString("F6") + " projected=" + projected.ToString("F6"));
                minimum = Vector3.Min(minimum, player.Camera.transform.forward);
                maximum = Vector3.Max(maximum, player.Camera.transform.forward);
                minimumSway = Vector2.Min(minimumSway, weapon.AimCameraOffset);
                maximumSway = Vector2.Max(maximumSway, weapon.AimCameraOffset);
                weapon.ResupplyAll();
                fire.Invoke(weapon, null);
                Vector3 expected = ray.GetPoint(weapon.CurrentSpec.Range);
                Require(Vector3.Distance(expected, weapon.LastShotTarget) < 0.01f, "Single shot has hidden random spread");
                Require(Vector3.Angle((weapon.LastShotTarget - weapon.LastShotOrigin).normalized,
                    weapon.LastShotDirection) < 0.02f, "Muzzle does not point at actual reticle target");
                Vector3 first = weapon.LastShotTarget;
                fire.Invoke(weapon, null);
                Require(Vector3.Distance(first, weapon.LastShotTarget) < 0.001f,
                    "Two shots with unchanged reticle diverged");
            }
            float cameraSwayDegrees = (maximum - minimum).magnitude * Mathf.Rad2Deg;
            Require(cameraSwayDegrees > 0.2f && (maximumSway - minimumSway).magnitude > 0.1f,
                "Centered reticle has no visible camera sway: degrees=" + cameraSwayDegrees + " offsetRange=" + (maximumSway - minimumSway).magnitude + " stratagem=" + weapon.StratagemMode);
            for (int frame = 0; frame < 120; frame++)
                sway.Invoke(weapon, new object[] { 1f / 60f });
            Require(weapon.AimCameraOffset == Vector2.zero, "Firing shake persists after shot recovery");
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player, false);
            sway.Invoke(weapon, new object[] { 1f / 60f });
            Require(weapon.AimCameraOffset == Vector2.zero, "ADS sway persists after releasing aim");
            FieldInfo velocity = typeof(PlayerController).GetField("horizontalVelocity", Private);
            Vector3 savedVelocity = (Vector3)velocity.GetValue(player);
            velocity.SetValue(player, Vector3.zero);
            float still = weapon.CurrentSpread;
            velocity.SetValue(player, Vector3.forward * 7f);
            float moving = weapon.CurrentSpread;
            velocity.SetValue(player, savedVelocity);
            Require(moving > still, "Movement does not increase visible aim instability");
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player, false);
            recoil.SetValue(player, 0f);
            weapon.ResupplyAll();
            fire.Invoke(weapon, null);
            float hipKick = -(float)recoil.GetValue(player);
            Require(Mathf.Abs(hipKick / (weapon.CurrentSpec.Recoil * 14f) - 0.7f) < 0.001f,
                "Hip-fire recoil did not decrease by 30 percent");
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player, true);
            recoil.SetValue(player, 0f);
            fire.Invoke(weapon, null);
            float aimKick = -(float)recoil.GetValue(player);
            Require(Mathf.Abs(aimKick / (weapon.CurrentSpec.Recoil * 9f) - 0.7f) < 0.001f,
                "Aimed recoil did not decrease by 30 percent");
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player, savedAiming);
            recoil.SetValue(player, savedRecoil);
            yawRecoil.SetValue(player, savedYaw);
            player.transform.position = savedPosition;
            controller.enabled = true;
            player.Camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            weapon.SetWeapon(player.Loadout.Primary, true);
            weapon.ResupplyAll();
            Debug.Log("RETICLE_SHOTS samples=240 fixedCenter=PASS cameraSwayDegrees=" + cameraSwayDegrees.ToString("F2")
                + " idle120Frames=STABLE quietADS120Frames=STABLE firing=SWAY shotRecovery=STABLE aimRelease=STABLE rayMatchesHUD=PASS hiddenRandomSpread=NONE recoilScale=0.70 hipKick=" + hipKick.ToString("F3")
                + " aimedKick=" + aimKick.ToString("F3"));
        }


        private static void ValidateWeaponRecoilProfiles(PlayerController player)
        {
            MethodInfo fire = typeof(WeaponSystem).GetMethod("Fire", Private);
            FieldInfo recoil = typeof(PlayerController).GetField("recoilPitch", Private);
            bool aiming = player.IsAiming;
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player, true);
            player.Weapon.SetStratagemMode(false);
            Dictionary<WeaponType, float> measured = new Dictionary<WeaponType, float>();
            foreach (WeaponType type in Enum.GetValues(typeof(WeaponType)))
            {
                player.Weapon.SetWeapon(type, true);
                player.Weapon.ResupplyAll();
                recoil.SetValue(player, 0f);
                // Guided launchers require a real, unobstructed armour lock.
                // A blocked shot has zero kick and cannot measure weapon recoil.
                EnemyController lockTarget = null;
                Vector3 cameraPosition = player.Camera.transform.position;
                Quaternion cameraRotation = player.Camera.transform.rotation;
                try
                {
                    if (type == WeaponType.TacticalSpear)
                    {
                        player.Camera.transform.SetPositionAndRotation(new Vector3(1100f, 80f, 1100f), Quaternion.identity);
                        Ray ray = player.GetAimRay();
                        EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
                        lockTarget = EnemyController.Spawn(spawner.transform, ray.origin + ray.direction * 45f - Vector3.up * .8f,
                            EnemyKind.Charger, 1f, 1f, spawner);
                        lockTarget.enabled = false; Physics.SyncTransforms();
                        Require(ArsenalExpansion.LockTarget(ray.origin, ray.direction) == lockTarget, "Recoil test failed to establish guided lock");
                    }
                    int before = player.Weapon.MagazineAmmo;
                    fire.Invoke(player.Weapon, null);
                    Require(player.Weapon.MagazineAmmo == before - 1, "Recoil test did not fire: " + type);
                }
                finally
                {
                    if (lockTarget != null) Object.DestroyImmediate(lockTarget.gameObject);
                    player.Camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
                }
                float kick = -(float)recoil.GetValue(player);
                float stanceScale = WeaponBallistics.RecoilMultiplier(player);
                float firstShotScale = WeaponHandling.BurstImpulse(type, 1);
                float peakKick = kick / (stanceScale * firstShotScale);
                float expected = GameContent.GetWeapon(type).Recoil * WeaponSystem.RecoilScale * 9f;
                Require(Mathf.Abs(peakKick - expected) < 0.001f, "Weapon recoil differs from selection card: " + type
                    + " measuredPeak=" + peakKick + " expected=" + expected);
                string display = GameContent.GetRecoilDisplay(type);
                Require(!display.Contains("°") && !display.Contains("/发"), "Weapon card still shows recoil angles");
                float strength = GameContent.GetRecoilBarValue(type);
                Require(strength > 0f && strength <= 1f, "Recoil bar is outside its display scale");
                // Cards compare the standing sustained recoil; the first belt
                // round and low stances intentionally reduce the measured kick.
                Require(Mathf.Abs(strength * 0.075f * WeaponSystem.RecoilScale * 9f - peakKick) < 0.001f,
                    "Recoil bar does not represent measured weapon kick");
                measured[type] = peakKick;
            }
            Require(measured[WeaponType.TacticalMachineGun] > measured[WeaponType.PrimaryDiligence]
                && measured[WeaponType.PrimaryDiligence] > measured[WeaponType.PrimaryLiberator]
                && measured[WeaponType.PrimaryLiberator] > measured[WeaponType.TacticalLaserCannon],
                "Machine gun/rifle/energy recoil hierarchy missing");
            recoil.SetValue(player, 0f);
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player, aiming);
            player.Weapon.SetWeapon(player.Loadout.Primary, true);
            player.Weapon.ResupplyAll();
            Debug.Log("WEAPON_RECOIL_PROFILES weapons=" + measured.Count + " measuredVsCard=PASS MG=" + measured[WeaponType.TacticalMachineGun]
                + " rifle=" + measured[WeaponType.PrimaryLiberator] + " DMR=" + measured[WeaponType.PrimaryDiligence]
                + " laser=" + measured[WeaponType.TacticalLaserCannon]);
        }

        private static void ValidateLandscape(GameManager game, EnemySpawner spawner)
        {
            Type type = typeof(MissionBuilder);
            Vector4[] hills = (Vector4[])type.GetField("LandscapeHills", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            Vector4[] lakes = (Vector4[])type.GetField("LandscapeLakes", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            MethodInfo rise = type.GetMethod("LandscapeHillRise", BindingFlags.Static | BindingFlags.NonPublic);
            int raised = 0;
            foreach (Vector4 hill in hills)
                if ((float)rise.Invoke(null, new object[] { hill.x, hill.y }) > 4f) raised++;
            Require(raised >= 6, "Added hills are flat");
            foreach (Vector4 lake in lakes)
            {
                Vector3 center = new Vector3(lake.x, 0f, lake.y);
                Require(MissionBuilder.GetWaterDepth(center) > 2f, "Landscape lake has no deep center");
                Transform surface = spawner.transform.Find("Landscape Lake " + Array.IndexOf(lakes, lake));
                Require(surface != null && surface.GetComponent<MeshFilter>().sharedMesh.vertexCount > 0,
                    "Landscape lake has no visible surface");
                Mesh mesh = surface.GetComponent<MeshFilter>().sharedMesh;
                Vector3[] vertices = mesh.vertices;
                foreach (int index in new HashSet<int>(mesh.triangles))
                {
                    Vector3 vertex = vertices[index];
                    Require(vertex.y + 0.03f >= BattlefieldArt.TriangleGround(spawner.Terrain, vertex),
                        "Landscape water is below its bank mesh at " + vertex);
                }
            }
            int groves = 0, trees = 0;
            foreach (Transform item in spawner.GetComponentsInChildren<Transform>())
            {
                if (item.name.StartsWith("Woodland Grove", StringComparison.Ordinal)) groves++;
                if (item.name == "Tree Trunk Collider") trees++;
            }
            Require(groves == 12 && trees >= 220, "Expanded map has too few woodland trees");
            EnvironmentArtValidation.ValidateAndCapture(game, Object.FindObjectOfType<Terrain>(), spawner.transform);
            Camera panorama = CreateCamera();
            panorama.transform.position = new Vector3(255f, 48f, 105f);
            panorama.transform.LookAt(new Vector3(185f, 0f, 35f));
            Save(panorama, "Landscape_" + game.SelectedFaction);
            Object.DestroyImmediate(panorama.gameObject);
            Debug.Log("LANDSCAPE faction=" + game.SelectedFaction + " map=780x780 hills=" + raised
                + " lakes=" + lakes.Length + " groves=" + groves + " trees=" + trees + " visibleAndCollision=PASS");
        }

        private static void ValidatePatrolDirector(GameManager game, EnemySpawner spawner, List<EnemyController> live)
        {
            Require(spawner.Roads.Roads.Count >= 10 && spawner.ActiveSpawnSources == 5, "Director lacks patrol areas or spawn sources");
            EnemyController remote = live.Find(enemy => enemy.Kind != EnemyKind.PheromoneCaller && !enemy.IsInCombat && enemy.IsPatrolling
                && (enemy.Position - game.Player.transform.position).sqrMagnitude > 130f * 130f);
            Require(remote != null, "No distant patrol squad available");
            Vector3 start = remote.Position;
            MethodInfo patrol = typeof(EnemyController).GetMethod("UpdatePatrol", Private);
            for (int frame = 0; frame < 180; frame++)
            {
                // This synchronous loop advances deltaTime, but Unity's Time.time
                // remains fixed. Release the scheduled steering gates at their
                // real distant-patrol cadence instead of freezing the initial pose.
                if (frame % 30 == 0) typeof(EnemyController).GetField("nextPatrolDecision", Private).SetValue(remote, 0f);
                if (frame % 27 == 0) typeof(EnemyController).GetField("nextPatrolNavigation", Private).SetValue(remote, 0f);
                patrol.Invoke(remote, new object[] { 1f / 60f, true });
            }
            Require(Vector3.Distance(start, remote.Position) > 0.6f, "Distant noncombat enemy remains frozen");
            Vector3 investigation = remote.Position + Vector3.forward * 14f;
            typeof(EnemyController).GetMethod("Investigate", Private).Invoke(remote, new object[] { investigation });
            Require((float)typeof(EnemyController).GetField("investigationTimer", Private).GetValue(remote) > 0f,
                "Patrol cannot investigate noise");
            Vector3 playerPosition = game.Player.transform.position;
            spawner.ReportGunfire(playerPosition, 200f);
            MethodInfo tick = typeof(EnemySpawner).GetMethod("UpdateDirector", Private);
            for (int i = 0; i < 20; i++) tick.Invoke(spawner, new object[] { 0.1f });
            Require(spawner.CombatPressure > 0.1f, "Gunfire does not raise combat pressure");
            var sectorList = (System.Collections.IList)typeof(EnemySpawner).GetField("patrolSectors", Private).GetValue(spawner);
            object candidate = null;
            foreach (object sector in sectorList)
            {
                Vector3 center = (Vector3)sector.GetType().GetField("Center", Private).GetValue(sector);
                if ((center - playerPosition).sqrMagnitude > 130f * 130f) { candidate = sector; break; }
            }
            Require(candidate != null, "No remote replenishment sector");
            Vector3 sectorPosition = (Vector3)candidate.GetType().GetField("Center", Private).GetValue(candidate);
            foreach (EnemyController enemy in live)
                if ((enemy.Position - sectorPosition).sqrMagnitude < 48f * 48f) enemy.gameObject.SetActive(false);
            candidate.GetType().GetField("NextArrival", Private).SetValue(candidate, 0f);
            var cooldowns = (Dictionary<NestObjective, float>)typeof(EnemySpawner).GetField("sourceCooldowns", Private).GetValue(spawner);
            foreach (NestObjective source in new List<NestObjective>(cooldowns.Keys)) cooldowns[source] = 0f;
            foreach (EnemyController enemy in live)
                foreach (NestObjective source in cooldowns.Keys)
                    if ((enemy.Position - source.SpawnPosition).sqrMagnitude < 32f * 32f) enemy.gameObject.SetActive(false);
            int before = spawner.AliveEnemies;
            typeof(EnemySpawner).GetField("nextWaveAllowed", Private).SetValue(spawner, 0f);
            typeof(EnemySpawner).GetMethod("ReplenishWorldPatrol", Private).Invoke(spawner, null);
            Require(spawner.AliveEnemies > before, "World patrol population is never replenished away from the player");
            foreach (EnemyController enemy in live) enemy.gameObject.SetActive(true);
            Quaternion cameraRotation = game.Player.Camera.transform.rotation;
            Vector3 cameraPosition = game.Player.Camera.transform.position;
            game.Player.Camera.transform.SetPositionAndRotation(new Vector3(1200f, 100f, 1200f), Quaternion.identity);
            Vector3 visible = game.Player.Camera.transform.position + Vector3.forward * 70f;
            MethodInfo visibility = typeof(EnemySpawner).GetMethod("IsSpawnVisible", Private);
            Require((bool)visibility.Invoke(spawner, new object[] { visible }),
                "Visible spawn check does not detect an unobstructed point");
            game.Player.Camera.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Require(!(bool)visibility.Invoke(spawner, new object[] { visible }), "Off-camera spawn is incorrectly marked visible");
            game.Player.Camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            Debug.Log("PATROL_DIRECTOR faction=" + game.SelectedFaction + " sectors=" + spawner.PatrolSectorCount
                + " remoteTravel=" + Vector3.Distance(start, remote.Position).ToString("F2")
                + " investigation=PASS pressure=" + spawner.CombatPressure.ToString("F2")
                + " remoteReplenishment=PASS visibleSpawnGuard=PASS");
        }

        private static void ValidateFallAndRedeployment(GameManager game)
        {
            EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
            MissionManager mission = game.Mission;
            Terrain terrain = spawner.Terrain;
            NestObjective target = NestObjective.Active.Find(goal => goal != null && !goal.IsDestroyed && goal.gameObject.activeInHierarchy);
            Require(target != null && target.TryDestroyByExplosion(target.InteractionPosition, 4f, 1000f),
                "Unable to complete a target before fall regression");
            int destroyed = (int)typeof(MissionManager).GetField("destroyedNests", Private).GetValue(mission);
            MissionPhase phase = mission.Phase;
            int enemies = spawner.AliveEnemies;
            PlayerController old = game.Player;
            EagleAirstrikeBeacon pending = EagleAirstrikeBeacon.Throw(spawner.transform,
                old.transform.position + Vector3.up * 8f, Vector3.forward * 16f, old.Stratagem,
                terrain, StratagemType.SupplyPod);
            typeof(StratagemSystem).GetField("activeBeacon", Private).SetValue(old.Stratagem, pending);
            old.Stratagem.RestoreCooldown(4f);
            MethodInfo fall = typeof(PlayerController).GetMethod("CheckFatalFall", Private);
            CharacterController controller = old.GetComponent<CharacterController>();
            Vector3 safe = old.transform.position;
            float surface = MissionBuilder.GetSurfaceHeight(terrain, safe.x, safe.z);
            controller.enabled = false;
            old.transform.position = new Vector3(safe.x, surface - 0.4f, safe.z);
            Require(!(bool)fall.Invoke(old, new object[] { 0.02f }), "Normal ground tolerance kills the player");
            old.transform.position = new Vector3(safe.x, surface - 1.2f, safe.z);
            typeof(PlayerController).GetProperty("IsDiving").SetValue(old, true);
            Require((bool)fall.Invoke(old, new object[] { 0.02f }) && !old.IsAlive && game.State == GameState.Defeat,
                "Falling below terrain leaves player stuck or dive invincibility bypasses fall death");
            game.RedeployPlayer();
            Require(game.State == GameState.Playing && game.Player.IsAlive && game.Player != old,
                "Fall death cannot redeploy");
            Require(game.Player.MaxStamina == 200f && game.Player.Stamina == 200f, "Redeployment did not restore 200 stamina");
            Require(game.Mission == mission && Object.FindObjectOfType<Terrain>() == terrain
                && (int)typeof(MissionManager).GetField("destroyedNests", Private).GetValue(mission) == destroyed
                && mission.Phase == phase && target.IsDestroyed && spawner.AliveEnemies == enemies,
                "Redeployment rebuilt the world or reset task progress");
            Require(typeof(StratagemSystem).GetField("activeBeacon", Private).GetValue(game.Player.Stratagem) == pending
                && (StratagemSystem)typeof(EagleAirstrikeBeacon).GetField("owner", Private).GetValue(pending) == game.Player.Stratagem
                && game.Player.Stratagem.CooldownRemaining == 4f, "Pending support or cooldown was lost during redeployment");
            game.Player.Stratagem.NotifyBeaconDestroyed(pending, true);
            Require(game.Player.Stratagem.CooldownRemaining == 22f, "Transferred support cannot complete after death");
            Object.DestroyImmediate(pending.gameObject);
            float ground = MissionBuilder.GetSurfaceHeight(terrain, game.Player.transform.position.x, game.Player.transform.position.z);
            Require(game.Player.transform.position.y >= ground - 0.1f
                && MissionBuilder.GetWaterDepth(game.Player.transform.position) < 0.05f, "Redeployment returned to a hole or deep water");
            foreach (EnemyController enemy in EnemyController.Active)
                if (enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy)
                    Require((Transform)typeof(EnemyController).GetField("target", Private).GetValue(enemy) == game.Player.transform,
                        "Enemy still targets the dead character");
            Debug.Log("FALL_REDEPLOY immediateDeath=PASS diveBypass=NONE worldIdentity=KEPT objectiveProgress=" + destroyed
                + " phase=KEPT enemies=KEPT drySpawn=PASS enemyRebind=PASS pendingSupportAndCooldown=KEPT");
        }


        private static void ValidateBallistics(PlayerController player)
        {
            Vector3 origin = new Vector3(1200f, 40f, 1200f);
            GrenadeProjectile.LaunchRound(null, player, origin, Vector3.forward * 34f, 95f);
            GrenadeProjectile round = null;
            foreach (GrenadeProjectile item in Object.FindObjectsOfType<GrenadeProjectile>())
                if (item.name == "GL-21 Explosive Round" && Vector3.Distance(item.transform.position, origin) < 0.01f) round = item;
            Require(round != null && round.GetComponent<Rigidbody>().useGravity, "Grenade launcher lacks physical gravity");
            Physics.SyncTransforms();
            SimulationMode savedMode = Physics.simulationMode;
            try
            {
                Physics.simulationMode = SimulationMode.Script;
                for (int i = 0; i < 50; i++) Physics.Simulate(0.02f);
            }
            finally
            {
                Physics.simulationMode = savedMode;
            }
            float drop = origin.y - round.transform.position.y;
            Require(drop > 4f && round.transform.position.z > origin.z + 30f, "Grenade round does not visibly drop in flight");
            Object.DestroyImmediate(round.gameObject);
            player.Weapon.SetStratagemMode(true);
            player.SetStratagemEquipped(true);
            typeof(WeaponSystem).GetMethod("SetGrenadeAim", Private).Invoke(player.Weapon, new object[] { true });
            Require(player.Weapon.GrenadeAimVisible, "Beacon cannot use grenade aiming mode");
            GameObject arc = (GameObject)typeof(WeaponSystem).GetField("throwArcObject", Private).GetValue(player.Weapon);
            Require(arc.activeSelf && arc.GetComponent<LineRenderer>().positionCount > 1, "Beacon throw preview missing");
            Vector3 previewOrigin = arc.GetComponent<LineRenderer>().GetPosition(0);
            Require(Vector3.Distance(previewOrigin, ThrowTrajectory.GetOrigin(player)) < 0.001f, "Beacon and grenade origins disagree");
            Require(Vector3.Angle(player.Weapon.GetThrowLaunchVelocity(), player.GetAimRay().direction) < 0.02f,
                "Beacon throw does not follow aim");
            player.SetStratagemEquipped(false);
            player.Weapon.SetStratagemMode(false);
            Debug.Log("BALLISTICS grenadeDropAt1Second=" + drop.ToString("F3") + " beaconGrenadeAim=SHARED");
        }

        private static void ValidateWaterExposure(PlayerController player)
        {
            MethodInfo exposure = typeof(PlayerController).GetMethod("UpdateWaterExposure", Private);
            float initial = player.Health;
            exposure.Invoke(player, new object[] { 0f, 10f });
            for (int i = 0; i < 120; i++) exposure.Invoke(player, new object[] { 1.2f, 0.5f });
            Require(player.Health == initial && player.DrowningProgress == 0f, "Shallow water damages or drowns player");
            for (int i = 0; i < 8; i++) exposure.Invoke(player, new object[] { 2.2f, 0.5f });
            Require(player.Health < initial && player.Health > 0f && player.DrowningProgress > 0.3f,
                "Deep water must gradually consume oxygen and health");
            float deepHealth = player.Health;
            exposure.Invoke(player, new object[] { 1.1f, 2f });
            Require(player.Health == deepHealth && player.DrowningProgress == 0f, "Shallow-water recovery failed");
            // A second entry must receive a fresh grace period.
            exposure.Invoke(player, new object[] { 2.2f, 1f });
            Require(player.Health == deepHealth && player.DrowningProgress == 0f, "Drowning timer survived a shallow-water exit");
            exposure.Invoke(player, new object[] { 0f, 10f });
            Debug.Log("WATER_EXPOSURE shallow60Seconds=noDamage deep4Seconds=gradualDamage exit=oxygenRecovered");
        }

        private static void ValidateDrowningDeath(GameManager game)
        {
            PlayerController player = game.Player;
            MethodInfo exposure = typeof(PlayerController).GetMethod("UpdateWaterExposure", Private);
            // Diving must not bypass environmental exposure.
            typeof(PlayerController).GetProperty("IsDiving").SetValue(player, true);
            exposure.Invoke(player, new object[] { 1.2f, 60f });
            Require(player.IsAlive, "Shallow water killed a diving player");
            for (int i = 0; i < 80 && player.IsAlive; i++) exposure.Invoke(player, new object[] { 2.2f, 0.1f });
            Require(!player.IsAlive && game.State == GameState.Defeat,
                "Sustained deep water did not drown player or diving bypasses exposure");
            Debug.Log("DROWNING_DEATH deepWater=PASS diveDoesNotBypass=PASS");
        }

        private static void ValidateReload(PlayerController player)
        {
            WeaponSystem weapon = player.Weapon;
            weapon.SetWeapon(player.Loadout.Primary, true);
            int index = (int)player.Loadout.Primary;
            int[] magazines = (int[])typeof(WeaponSystem).GetField("magazines", Private).GetValue(weapon);
            int[] reserves = (int[])typeof(WeaponSystem).GetField("reserves", Private).GetValue(weapon);
            int capacity = weapon.CurrentSpec.MagazineSize;
            magazines[index] = capacity - 7;
            reserves[index] = 5;
            var routine = (System.Collections.IEnumerator)typeof(WeaponSystem).GetMethod("ReloadRoutine", Private).Invoke(weapon, null);
            int steps = 0;
            while (routine.MoveNext() && ++steps < 10000) { }
            Require(steps < 10000 && !weapon.IsReloading && weapon.ReloadProgress == 0f,
                "Reload did not finish or clear animation state");
            Require(magazines[index] == capacity - 2 && reserves[index] == 0,
                "Reload did not conserve available ammunition");
            reserves[index] = 8;
            typeof(WeaponSystem).GetMethod("TryReload", Private).Invoke(weapon, null);
            Require(weapon.IsReloading, "Reload did not start");
            weapon.SetWeapon(player.Loadout.Secondary, true);
            Require(!weapon.IsReloading && magazines[index] == capacity - 2 && reserves[index] == 8,
                "Switching weapon did not cancel reload without transferring ammunition");
            weapon.ResupplyAll();
            weapon.SetWeapon(player.Loadout.Primary, true);
            Debug.Log("RELOAD completion=PASS limitedReserve=PASS switchCancellation=PASS");
        }

        private static void ValidateCover(PlayerController player)
        {
            CharacterController controller = player.GetComponent<CharacterController>();
            Vector3 savedPosition = player.transform.position;
            bool savedController = controller.enabled;
            bool savedDiving = player.IsDiving;
            typeof(PlayerController).GetProperty("IsDiving").SetValue(player, false);
            controller.enabled = false;
            player.transform.position = new Vector3(1200f, 10f, 1200f);
            controller.enabled = true;
            Physics.SyncTransforms();
            Vector3 origin = controller.bounds.center - Vector3.forward * 4f;
            GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cover.name = "Validation Bullet Cover";
            cover.transform.position = origin + Vector3.forward * 2f;
            cover.transform.localScale = new Vector3(2f, 3f, 0.25f);
            Physics.SyncTransforms();
            MethodInfo cast = typeof(WeaponSystem).GetMethod("FindBulletHit", Private);
            object[] args = { origin, Vector3.forward, 5f, default(RaycastHit) };
            Require((bool)cast.Invoke(player.Weapon, args) && ((RaycastHit)args[3]).collider.gameObject == cover,
                "Player bullet ignored the closest cover");
            float initialHealth = player.Health;
            float speed = 5f / Mathf.Max(0.000001f, Time.deltaTime);
            EnemyProjectile projectile = EnemyProjectile.Spawn(null, origin, Vector3.forward,
                8f, speed, 0.1f, Color.red, null);
            typeof(EnemyProjectile).GetMethod("Update", Private).Invoke(projectile, null);
            Require(player.Health == initialHealth, "Enemy projectile damaged player through cover");
            Object.DestroyImmediate(projectile.gameObject);
            Object.DestroyImmediate(cover);
            Physics.SyncTransforms();
            projectile = EnemyProjectile.Spawn(null, origin, Vector3.forward, 8f, speed, 0.1f, Color.red, null);
            typeof(EnemyProjectile).GetMethod("Update", Private).Invoke(projectile, null);
            Require(player.Health < initialHealth, "Unobstructed enemy projectile did not hit the player");
            Object.DestroyImmediate(projectile.gameObject);
            controller.enabled = false;
            player.transform.position = savedPosition;
            controller.enabled = savedController;
            typeof(PlayerController).GetProperty("IsDiving").SetValue(player, savedDiving);
            Debug.Log("BULLET_COVER playerRay=PASS enemyProjectile=PASS unobstructedHit=PASS");
        }

        private static void ValidateStratagems(PlayerController player)
        {
            HashSet<string> codes = new HashSet<string>();
            StratagemSystem stratagem = player.Stratagem;
            // Fire support is now empty until the player explicitly equips it.
            // This fixture exercises Eagle input, so equip it only for this check.
            var equipped = (List<StratagemType>)typeof(StratagemSystem).GetField("equippedSupports", Private).GetValue(stratagem);
            var previousSupports = new List<StratagemType>(equipped);
            equipped.Clear(); equipped.Add(StratagemType.EagleAirstrike);
            try
            {
            PropertyInfo extraction = typeof(StratagemSystem).GetProperty("ExtractionBeaconAvailable");
            extraction.SetValue(stratagem, false);
            MethodInfo enter = typeof(StratagemSystem).GetMethod("EnterDirection", Private);
            FieldInfo typed = typeof(StratagemSystem).GetField("enteredDirections", Private);
            FieldInfo sequence = typeof(StratagemSystem).GetField("tacticalSequence", Private);
            foreach (WeaponType weapon in GameContent.TacticalWeapons)
            {
                Require(codes.Add(GameContent.GetTacticalSequenceDisplay(weapon)), "Duplicate support code");
                ((System.Collections.IList)typed.GetValue(stratagem)).Clear();
                KeyCode[] keys = GameContent.GetTacticalSequence(weapon);
                sequence.SetValue(stratagem, keys);
                foreach (KeyCode key in keys) enter.Invoke(stratagem, new object[] { key });
                Require(stratagem.BeaconEquipped && stratagem.CurrentStratagem == StratagemType.TacticalWeapon
                    && stratagem.SequenceIndex == keys.Length, "Support input failed for " + weapon);
                typeof(StratagemSystem).GetProperty("BeaconEquipped").SetValue(stratagem, false);
                // All call-ins must remain reachable while a random extraction code is available.
                for (int sample = 0; sample < 16; sample++)
                {
                    stratagem.EnableExtractionBeacon();
                    KeyCode[][] paths = {
                        (KeyCode[])typeof(StratagemSystem).GetField("eagleSequence", Private).GetValue(stratagem),
                        (KeyCode[])typeof(StratagemSystem).GetField("supplySequence", Private).GetValue(stratagem),
                        keys, (KeyCode[])typeof(StratagemSystem).GetField("extractionSequence", Private).GetValue(stratagem)
                    };
                    StratagemType[] types = { StratagemType.EagleAirstrike, StratagemType.SupplyPod,
                        StratagemType.TacticalWeapon, StratagemType.ExtractionBeacon };
                    for (int path = 0; path < paths.Length; path++)
                    {
                        foreach (KeyCode key in paths[path]) enter.Invoke(stratagem, new object[] { key });
                        Require(stratagem.BeaconEquipped && stratagem.CurrentStratagem == types[path],
                            "Extraction code consumed another call-in prefix for " + weapon + " / " + types[path]);
                        typeof(StratagemSystem).GetProperty("BeaconEquipped").SetValue(stratagem, false);
                    }
                }
            }
            // AAWSD / AADSW remain visible together after A and AA; the third key selects one.
            KeyCode[] extract = (KeyCode[])typeof(StratagemSystem).GetField("extractionSequence", Private).GetValue(stratagem);
            sequence.SetValue(stratagem, new[] { KeyCode.LeftArrow, KeyCode.LeftArrow, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.RightArrow });
            KeyCode[] alternate = { KeyCode.LeftArrow, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.DownArrow, KeyCode.UpArrow };
            Array.Copy(alternate, extract, 5);
            extraction.SetValue(stratagem, true);
            foreach (KeyCode key in new[] { KeyCode.LeftArrow, KeyCode.LeftArrow })
            {
                enter.Invoke(stratagem, new object[] { key });
                Require(stratagem.MatchingStratagems.Count == 2,
                    "Shared prefix hid a candidate before its first different key");
            }
            enter.Invoke(stratagem, new object[] { KeyCode.UpArrow });
            Require(stratagem.MatchingStratagems.Count == 1 && stratagem.MatchingStratagems[0] == StratagemType.TacticalWeapon,
                "Differing third key did not narrow the candidates");
            enter.Invoke(stratagem, new object[] { KeyCode.DownArrow });
            enter.Invoke(stratagem, new object[] { KeyCode.RightArrow });
            Require(stratagem.BeaconEquipped, "Selected shared-prefix support code failed to complete");
            typeof(StratagemSystem).GetProperty("BeaconEquipped").SetValue(stratagem, false);
            alternate = new[] { KeyCode.DownArrow, KeyCode.DownArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow };
            Array.Copy(alternate, extract, 5);
            foreach (KeyCode key in new[] { KeyCode.DownArrow, KeyCode.DownArrow })
            {
                enter.Invoke(stratagem, new object[] { key });
                Require(stratagem.MatchingStratagems.Count == 2, "Supply prefix hid extraction code");
            }
            enter.Invoke(stratagem, new object[] { KeyCode.DownArrow });
            Require(stratagem.MatchingStratagems.Count == 1 && stratagem.CurrentStratagem == StratagemType.ExtractionBeacon,
                "Extraction candidate was not selected at its differing key");
            enter.Invoke(stratagem, new object[] { KeyCode.LeftArrow });
            enter.Invoke(stratagem, new object[] { KeyCode.RightArrow });
            typeof(StratagemSystem).GetProperty("BeaconEquipped").SetValue(stratagem, false);
            // Wrong input resets, including when codes share their first direction.
            ((System.Collections.IList)typed.GetValue(stratagem)).Clear();
            foreach (KeyCode wrong in new[] { KeyCode.RightArrow, KeyCode.RightArrow, KeyCode.RightArrow })
                enter.Invoke(stratagem, new object[] { wrong });
            Require(stratagem.SequenceIndex == 0 && !stratagem.BeaconEquipped, "Wrong code did not reset");
            sequence.SetValue(stratagem, GameContent.GetTacticalSequence(player.Loadout.Tactical));
            player.SetStratagemEquipped(false);
            player.Weapon.SetStratagemMode(false);
            GameObject held = (GameObject)typeof(StratagemSystem).GetField("heldBeacon", Private).GetValue(stratagem);
            if (held != null) held.SetActive(false);
            Debug.Log("SUPPORT_CODES unique=" + codes.Count + " allInputPaths=PASS randomExtractionSets=" + (GameContent.TacticalWeapons.Length * 16) + " sharedPrefixCandidates=2/2/1 supplyExtraction=PASS");
            }
            finally { equipped.Clear(); equipped.AddRange(previousSupports); }
        }

        private static void ValidateSupplyThrow(PlayerController player)
        {
            StratagemSystem stratagem = player.Stratagem;
            Type type = typeof(StratagemSystem);
            FieldInfo active = type.GetField("activeBeacon", Private);
            FieldInfo typed = type.GetField("enteredDirections", Private);
            MethodInfo enter = type.GetMethod("EnterDirection", Private);
            MethodInfo throwBeacon = type.GetMethod("ThrowBeacon", Private);
            MethodInfo update = type.GetMethod("Update", Private);
            bool savedDiving = player.IsDiving;
            for (int sample = 0; sample < 12; sample++)
            {
                type.GetProperty("ExtractionBeaconAvailable").SetValue(stratagem, false);
                type.GetProperty("CooldownRemaining").SetValue(stratagem, 0f);
                ((System.Collections.IList)typed.GetValue(stratagem)).Clear();
                foreach (KeyCode key in new[] { KeyCode.DownArrow, KeyCode.DownArrow, KeyCode.UpArrow, KeyCode.UpArrow })
                    enter.Invoke(stratagem, new object[] { key });
                Require(stratagem.BeaconEquipped && stratagem.CurrentStratagem == StratagemType.SupplyPod,
                    "Supply sequence did not reserve a beacon");
                stratagem.EnableExtractionBeacon();
                Require(stratagem.BeaconEquipped && player.StratagemEquipped
                    && stratagem.CurrentStratagem == StratagemType.SupplyPod,
                    "Extraction availability discarded a held supply beacon");
                typeof(WeaponSystem).GetMethod("SetGrenadeAim", Private).Invoke(player.Weapon, new object[] { sample % 2 == 0 });
                EagleAirstrikeBeacon old = EagleAirstrikeBeacon.Throw(null, new Vector3(1200f, 40f, 1200f),
                    Vector3.forward * 16f, stratagem, null, StratagemType.EagleAirstrike);
                active.SetValue(stratagem, old);
                stratagem.NotifyBeaconDestroyed(old, true);
                Require(stratagem.CooldownRemaining > 0f, "Cooldown regression was not exercised");
                // Candidate changes and old completion callbacks must not mutate the reserved payload.
                type.GetProperty("CurrentStratagem").SetValue(stratagem, StratagemType.ExtractionBeacon);
                typeof(PlayerController).GetProperty("IsDiving").SetValue(player, sample == 0);
                if (sample == 0)
                {
                    type.GetField("throwQueued", Private).SetValue(stratagem, true);
                    update.Invoke(stratagem, null);
                    Require(stratagem.BeaconEquipped, "Dive cleared the held supply beacon");
                    typeof(PlayerController).GetProperty("IsDiving").SetValue(player, false);
                    update.Invoke(stratagem, null);
                }
                else throwBeacon.Invoke(stratagem, null);
                // This older synchronous check exercises the release callback;
                // CombatBalanceValidation separately checks the delay and hand origin over real frames.
                typeof(PlayerController).GetField("handThrowElapsed",Private).SetValue(player,.3f);
                typeof(PlayerController).GetMethod("LateUpdate",Private).Invoke(player,null);
                typeof(PlayerController).GetField("handThrowElapsed",Private).SetValue(player,.8f);
                typeof(PlayerController).GetMethod("LateUpdate",Private).Invoke(player,null);
                EagleAirstrikeBeacon thrown = (EagleAirstrikeBeacon)active.GetValue(stratagem);
                Require(thrown != null && thrown != old && thrown.PayloadType == StratagemType.SupplyPod
                    && !stratagem.BeaconEquipped && !player.StratagemEquipped && !player.Weapon.StratagemMode,
                    "Ready supply beacon was locked, lost or changed payload");
                Rigidbody body = thrown.GetComponent<Rigidbody>();
                Require(!body.isKinematic && body.velocity.magnitude > 10f,
                    "Supply beacon was created without a throw");
                float cooldown = stratagem.CooldownRemaining;
                stratagem.NotifyBeaconDestroyed(old, false);
                stratagem.NotifyBeaconLanded(old);
                Require(active.GetValue(stratagem) == thrown && stratagem.CooldownRemaining == cooldown,
                    "Old beacon callback stole the current deployment");
                SimulationMode previousMode = Physics.simulationMode;
                Vector3 origin = thrown.transform.position;
                try
                {
                    Physics.SyncTransforms();
                    Physics.simulationMode = SimulationMode.Script;
                    for (int step = 0; step < 5; step++) Physics.Simulate(0.02f);
                }
                finally { Physics.simulationMode = previousMode; }
                Require(Vector3.Distance(origin, thrown.transform.position) > 0.25f,
                    "Supply beacon did not move after release");
                if (sample == 0)
                {
                    HashSet<SupplyPod> existing = new HashSet<SupplyPod>(SupplyPod.Active);
                    var payload = (System.Collections.IEnumerator)typeof(EagleAirstrikeBeacon)
                        .GetMethod("RunPayload", Private).Invoke(thrown, null);
                    Require(payload.MoveNext(), "Supply payload did not start");
                    SupplyPod delivered = SupplyPod.Active.Find(pod => !existing.Contains(pod));
                    Require(delivered != null, "Released supply beacon failed to deliver a pod");
                    typeof(SupplyPod).GetMethod("Land", Private).Invoke(delivered, null);
                    Require(delivered.IsLanded && delivered.RemainingUses > 0, "Supply pod was unusable");
                    Object.DestroyImmediate(delivered.gameObject);
                }
                Object.DestroyImmediate(old.gameObject);
                Object.DestroyImmediate(thrown.gameObject);
                active.SetValue(stratagem, null);
            }
            type.GetProperty("CooldownRemaining").SetValue(stratagem, 0f);
            type.GetProperty("CurrentStratagem").SetValue(stratagem, StratagemType.EagleAirstrike);
            typeof(PlayerController).GetProperty("IsDiving").SetValue(player, savedDiving);
            Debug.Log("SUPPLY_THROW samples=12 hipAndAim=PASS oldCooldown=PASS immutablePayload=PASS diveQueued=PASS extractionUnlockPreservesSupply=PASS physicalRelease=PASS podDelivery=PASS");
        }

        private static void ValidatePlayerActions(PlayerController player)
        {
            Type type = typeof(PlayerController);
            PropertyInfo stamina = type.GetProperty("Stamina");
            PropertyInfo diving = type.GetProperty("IsDiving");
            PropertyInfo landing = type.GetProperty("IsDiveLanding");
            float savedStamina = player.Stamina;
            Require(player.MaxStamina == 200f, "Stamina capacity did not double to 200");
            bool savedDive = player.IsDiving, savedLanding = player.IsDiveLanding;
            FieldInfo exhausted = type.GetField("sprintExhausted", Private);
            FieldInfo recovery = type.GetField("staminaRecoveryDelay", Private);
            bool savedExhausted = (bool)exhausted.GetValue(player);
            float savedRecovery = (float)recovery.GetValue(player);
            MethodInfo beginDive = type.GetMethod("BeginDive", Private);
            MethodInfo sprint = type.GetMethod("UpdateSprintStamina", Private);
            float minimum = 100f, maximum = 0f;
            for (int sample = 0; sample < 32; sample++)
            {
                stamina.SetValue(player, player.MaxStamina);
                diving.SetValue(player, false);
                beginDive.Invoke(player, new object[] { player.transform.forward, true });
                float spent = player.MaxStamina - player.Stamina;
                Require(player.IsDiving && spent >= 15f && spent <= 20f, "Dive stamina outside 15-20: " + spent);
                beginDive.Invoke(player, new object[] { player.transform.forward, true });
                Require(Mathf.Abs(player.MaxStamina - player.Stamina - spent) < 0.001f, "Dive charged twice");
                minimum = Mathf.Min(minimum, spent);
                maximum = Mathf.Max(maximum, spent);
            }
            Require(maximum - minimum > 2f, "Dive cost never varies");
            diving.SetValue(player, false);
            stamina.SetValue(player, 14f);
            beginDive.Invoke(player, new object[] { player.transform.forward, true });
            Require(!player.IsDiving && player.Stamina == 14f, "Low stamina dive was allowed or charged");
            WeaponSystem weapon = player.Weapon;
            FieldInfo meleeTimer = typeof(WeaponSystem).GetField("nextMeleeTime", Private);
            float savedMelee = (float)meleeTimer.GetValue(weapon);
            MethodInfo melee = typeof(WeaponSystem).GetMethod("MeleeAttack", Private);
            meleeTimer.SetValue(weapon, 0f);
            stamina.SetValue(player, player.MaxStamina);
            melee.Invoke(weapon, null);
            Require(player.Stamina == player.MaxStamina - 5f, "Melee did not cost five stamina");
            melee.Invoke(weapon, null);
            Require(player.Stamina == player.MaxStamina - 5f, "Melee cooldown charged stamina again");
            meleeTimer.SetValue(weapon, 0f);
            stamina.SetValue(player, 4f);
            melee.Invoke(weapon, null);
            Require(player.Stamina == 4f && (float)meleeTimer.GetValue(weapon) == 0f, "Unaffordable melee was charged");
            meleeTimer.SetValue(weapon, savedMelee);
            exhausted.SetValue(player, false);
            stamina.SetValue(player, player.MaxStamina);
            for (int frame = 0; frame < 60; frame++) sprint.Invoke(player, new object[] { true, 1f / 60f });
            Require(Mathf.Abs(player.Stamina - (player.MaxStamina - 19.2f)) < 0.01f, "Sprint cost was not reduced by twenty percent");
            stamina.SetValue(player, 0.1f);
            sprint.Invoke(player, new object[] { true, 1f / 60f });
            int switches = 0, walkingStreak = 0, longestWalk = 0;
            bool previousRunning = false;
            PlayerAvatar avatar = player.GetComponentInChildren<PlayerAvatar>();
            List<Transform> bones = new List<Transform>();
            foreach (string name in new[] { "hips", "spine", "chest", "thighLeft", "thighRight", "kneeLeft", "kneeRight", "armLeft", "armRight", "elbowLeft", "elbowRight" })
            {
                Transform bone = (Transform)typeof(PlayerAvatar).GetField(name, Private).GetValue(avatar);
                if (bone != null) bones.Add(bone);
            }
            Vector3 aim = player.transform.position + player.transform.forward * 100f + Vector3.up * 1.5f;
            for (int frame = 0; frame < 60; frame++)
                avatar.SetPose(0.6f, false, false, false, false, aim, true, 0f, 1f / 60f);
            Quaternion[] previous = new Quaternion[bones.Count];
            for (int i = 0; i < bones.Count; i++) previous[i] = bones[i].localRotation;
            float largestJointStep = 0f;
            string largestStepDetails = "";
            for (int frame = 0; frame < 360; frame++)
            {
                bool running = (bool)sprint.Invoke(player, new object[] { true, 1f / 60f });
                if (running != previousRunning) switches++;
                previousRunning = running;
                walkingStreak = running ? 0 : walkingStreak + 1;
                longestWalk = Mathf.Max(longestWalk, walkingStreak);
                avatar.SetPose(running ? 1f : 0.6f, running, frame % 70 == 0, false, false,
                    aim, true, 0f, 1f / 60f);
                for (int i = 0; i < bones.Count; i++)
                {
                    float step = Quaternion.Angle(previous[i], bones[i].localRotation);
                    Require(!float.IsNaN(step), "Avatar has invalid bone rotation");
                    if (step > largestJointStep)
                    {
                        largestJointStep = step;
                        largestStepDetails = " bone=" + bones[i].name + " frame=" + frame + " running=" + running
                            + " airborne=" + (frame % 70 == 0) + " authored=" + avatar.ActionAnimation.Active;
                    }
                    previous[i] = bones[i].localRotation;
                }
            }
            Require(switches <= 8 && longestWalk >= 60, "Stamina depletion still alternates run/walk every frame");
            Require(largestJointStep < 22f, "Running avatar snaps between frames: " + largestJointStep + largestStepDetails);
            stamina.SetValue(player, savedStamina);
            diving.SetValue(player, savedDive);
            landing.SetValue(player, savedLanding);
            exhausted.SetValue(player, savedExhausted);
            recovery.SetValue(player, savedRecovery);
            Debug.Log("PLAYER_ACTIONS staminaCapacity=200 diveSamples=32 cost=" + minimum.ToString("F2") + "-" + maximum.ToString("F2")
                + " melee=5 sprintPerSecond=19.2 insufficientAndDoubleCharge=PASS fatigueSwitches=" + switches
                + " longestWalkFrames=" + longestWalk + " jointMaxDegreesPerFrame=" + largestJointStep.ToString("F2"));
        }

        private static void ValidateMiniMap(GameManager game, List<EnemyController> live)
        {
            Type type = typeof(HudController);
            BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            MethodInfo project = type.GetMethod("MapWorldToScreen", flags);
            Rect rect = new Rect(0f, 0f, 200f, 200f);
            Vector2 center = (Vector2)project.Invoke(null, new object[] { rect, Vector2.zero });
            Vector2 north = (Vector2)project.Invoke(null, new object[] { rect, Vector2.up * 100f });
            Vector2 east = (Vector2)project.Invoke(null, new object[] { rect, Vector2.right * 100f });
            Require(Vector2.Distance(center, rect.center) < 0.001f && north.y < center.y && east.x > center.x,
                "Minimap axes do not match world orientation");
            MethodInfo heading = type.GetMethod("MapHeading", flags);
            Require(Mathf.Abs((float)heading.Invoke(null, new object[] { Vector3.forward })) < 0.01f
                && Mathf.Abs((float)heading.Invoke(null, new object[] { Vector3.right }) - 90f) < 0.01f
                && Mathf.Abs(Mathf.Abs((float)heading.Invoke(null, new object[] { Vector3.back })) - 180f) < 0.01f
                && Mathf.Abs((float)heading.Invoke(null, new object[] { Vector3.left }) + 90f) < 0.01f,
                "Player arrow points in the wrong direction");
            MethodInfo enemyVisible = type.GetMethod("ShowEnemyOnMap", flags);
            int visible = 0;
            foreach (EnemyController enemy in live)
                if ((bool)enemyVisible.Invoke(null, new object[] { enemy })) visible++;
            Require(visible == live.Count, "Living enemies missing from minimap");
            EnemyController sample = live[0];
            sample.gameObject.SetActive(false);
            Require(!(bool)enemyVisible.Invoke(null, new object[] { sample }), "Inactive enemy remains on minimap");
            sample.gameObject.SetActive(true);
            MethodInfo targetVisible = type.GetMethod("ShowObjectiveOnMap", flags);
            int goals = 0;
            foreach (NestObjective target in NestObjective.Active)
                if ((bool)targetVisible.Invoke(null, new object[] { target })) goals++;
            Require(goals == game.CurrentDifficulty.ObjectiveCount, "Factory/nest minimap markers are incomplete");
            Rect actualRect = (Rect)type.GetMethod("GetMiniMapRect", Private).Invoke(game.Hud, null);
            float uiScale = (float)type.GetField("uiScale", Private).GetValue(game.Hud);
            Require(actualRect.x > Screen.width / uiScale * 0.5f && actualRect.y >= 58f
                && actualRect.yMax + 38f + 112f < Screen.height / uiScale - 98f, "Minimap overlaps the objective or bottom HUD");
            MethodInfo localVisible = type.GetMethod("ShowEnemyOnMiniMap", flags);
            int nearby = 0;
            foreach (EnemyController enemy in live)
                if ((bool)localVisible.Invoke(null, new object[] { enemy, game.Player.transform.position })) nearby++;
            Require(nearby > 0 && nearby < visible / 2, "Minimap shows all enemies or no local enemies");
            Vector3 samplePosition = sample.Position;
            CharacterController sampleController = sample.GetComponent<CharacterController>();
            sampleController.enabled = false;
            sample.transform.position = game.Player.transform.position + Vector3.forward * 96f;
            Require(!(bool)localVisible.Invoke(null, new object[] { sample, game.Player.transform.position })
                && (bool)enemyVisible.Invoke(null, new object[] { sample }), "Distant enemy not separated between minimap and full map");
            sample.transform.position = game.Player.transform.position + Vector3.forward * 94f;
            Require((bool)localVisible.Invoke(null, new object[] { sample, game.Player.transform.position }), "Nearby enemy missing on minimap");
            sample.transform.position = samplePosition;
            sampleController.enabled = true;
            Debug.Log("MINIMAP_LOCAL nearby=" + nearby + " fullMap=" + visible + " range95m=PASS nearFarBoundary=PASS");
            Debug.Log("MINIMAP faction=" + game.SelectedFaction + " redEnemies=" + visible + " targets=" + goals
                + " player=Cyan headingCardinals=PASS northUpProjection=PASS inactiveFilter=PASS hudLayout=PASS");
        }

        private static void ValidateFactoryTargets(GameManager game, EnemySpawner spawner)
        {
            int factories = 0;
            NestObjective sample = null;
            foreach (NestObjective goal in NestObjective.Active)
            {
                if (goal == null || goal.IsDestroyed || !goal.gameObject.activeInHierarchy) continue;
                Require(goal.Faction == MissionFaction.Automatons, "Wrong target faction");
                Transform building = goal.transform.Find("Automaton Industrial Factory");
                Require(building != null && building.Find("Factory Main Hall").GetComponent<Collider>() != null,
                    "Factory is scenery instead of a destructible objective");
                Require(Vector3.Distance(goal.SpawnPosition, goal.Position) > 7f
                    && goal.IsNear(goal.InteractionPosition), "Factory spawn/interaction point is inside the hall");
                sample = goal;
                factories++;
            }
            Require(factories == game.CurrentDifficulty.ObjectiveCount, "Factory target count differs from mission goals");
            GameObject obstacle = GameObject.Find("Abandoned Drop Pod Obstacle");
            Require(obstacle != null && obstacle.GetComponent<NestObjective>() == null
                && obstacle.GetComponentInChildren<Collider>() != null, "Round pod is not an ordinary obstacle");
            foreach (Transform part in spawner.transform.GetComponentsInChildren<Transform>())
                if (part.name == "Automaton Industrial Factory")
                    Require(part.GetComponentInParent<NestObjective>() != null, "An unmarked decorative factory remains");
            MethodInfo spawn = typeof(EnemySpawner).GetMethod("SpawnFromObjective", Private);
            HashSet<EnemyController> before = new HashSet<EnemyController>(EnemyController.Active);
            Quaternion savedCamera = game.Player.Camera.transform.rotation;
            game.Player.Camera.transform.rotation = Quaternion.LookRotation(game.Player.transform.position - sample.SpawnPosition);
            Require((bool)spawn.Invoke(spawner, new object[] { sample, EnemyKind.Trooper }), "Factory exit did not spawn a robot");
            game.Player.Camera.transform.rotation = savedCamera;
            EnemyController produced = EnemyController.Active.Find(enemy => !before.Contains(enemy));
            Require(produced != null && Vector3.Distance(produced.Position, sample.SpawnPosition) < 30f,
                "Factory robot appeared away from its exit");
            produced.enabled = false;
            Camera camera = CreateCamera();
            Vector3 focus = sample.Position + Vector3.up * 8f;
            camera.transform.position = sample.Position + sample.transform.forward * 28f + sample.transform.right * 22f + Vector3.up * 15f;
            camera.transform.LookAt(focus);
            Save(camera, "Automaton_Factory_Target");
            Object.DestroyImmediate(camera.gameObject);
            Vector3 explosion = sample.InteractionPosition;
            Require(sample.TryDestroyByExplosion(explosion, 3f, 240f), "A grenade at the factory entrance cannot destroy it");
            MethodInfo visible = typeof(HudController).GetMethod("ShowObjectiveOnMap", BindingFlags.Static | BindingFlags.NonPublic);
            Require(!(bool)visible.Invoke(null, new object[] { sample }), "Destroyed factory still appears on minimap");
            Require(!(bool)spawn.Invoke(spawner, new object[] { sample, EnemyKind.Trooper }), "Destroyed factory still produces robots");
            Debug.Log("FACTORY_TARGETS count=" + factories + " markedAndDestructible=PASS exitSpawn=PASS entranceExplosion=PASS destroyStopsSpawnAndMarker=PASS cylindricalObstacle=PASS");
        }

        private static void ValidatePacing()
        {
            float previous = float.MaxValue;
            for (int level = 1; level <= 5; level++)
            {
                DifficultySpec spec = GameContent.GetDifficulty(level);
                Require(spec.ObjectiveCount == level + 2 && spec.ObjectiveCount <= MissionBuilder.ObjectiveCoordinateCount,
                    "Objective count does not scale from three to seven");
                foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
                    for (int objective = 0; objective < spec.ObjectiveCount; objective++)
                    {
                        Vector2 point = MissionBuilder.GetObjectiveCoordinate(objective);
                        Require(MissionBuilder.GetPreviewWaterDepth(point, faction) <= 0.25f,
                            "Objective site is submerged: " + faction + " objective=" + objective);
                    }
                float lateInterval = spec.SpawnInterval * 0.95f;
                Require(lateInterval >= 15f && lateInterval <= previous, "Wave interval too short or difficulty order reversed");
                Require(spec.RangedAccuracy <= 0.2f && spec.EnemyAttackCooldownMultiplier >= 1.9f, "Ranged pacing too aggressive");
                previous = lateInterval;
                Debug.Log("DIFFICULTY_PACING level=" + level + " lateWaveInterval=" + lateInterval
                    + " objectives=" + spec.ObjectiveCount + " budget=" + spec.WaveBudget + " accuracy=" + spec.RangedAccuracy);
            }
        }

        private static Vector3[] GetPatrolCenters(EnemySpawner spawner)
        {
            var sectors = (System.Collections.IList)typeof(EnemySpawner).GetField("patrolSectors", Private).GetValue(spawner);
            Vector3[] result = new Vector3[sectors.Count];
            for (int i = 0; i < sectors.Count; i++)
                result[i] = (Vector3)sectors[i].GetType().GetField("Center", Private).GetValue(sectors[i]);
            return result;
        }

        private static void ValidateRandomPatrolLayout(EnemySpawner spawner)
        {
            Vector3[] centers = GetPatrolCenters(spawner);
            int alignedPairs = 0, pairs = 0;
            for (int i = 0; i < centers.Length; i++)
                for (int j = i + 1; j < centers.Length; j++)
                {
                    pairs++;
                    if (Mathf.Abs(centers[i].x - centers[j].x) < 1f || Mathf.Abs(centers[i].z - centers[j].z) < 1f) alignedPairs++;
                }
            Require(centers.Length > 20, "Hidden road network has too few patrol locations");
            var sectors = (System.Collections.IList)typeof(EnemySpawner).GetField("patrolSectors", Private).GetValue(spawner);
            HashSet<int> lengths = new HashSet<int>();
            float shortest = float.MaxValue, longest = 0f;
            foreach (object sector in sectors)
            {
                Vector3 center = (Vector3)sector.GetType().GetField("Center", Private).GetValue(sector);
                Vector3[] route = (Vector3[])sector.GetType().GetField("Route", Private).GetValue(sector);
                lengths.Add(route.Length);
                foreach (Vector3 point in route)
                {
                    float radius = Vector2.Distance(new Vector2(center.x, center.z), new Vector2(point.x, point.z));
                    shortest = Mathf.Min(shortest, radius);
                    longest = Mathf.Max(longest, radius);
                    Require(MissionBuilder.GetWaterDepth(point) <= 0.71f, "Hidden road crosses deep water");
                }
            }
            Require(lengths.Count >= 3 && longest - shortest > 15f, "Patrol routes retain fixed lengths or radii");
            MethodInfo group = typeof(EnemySpawner).GetMethod("GetPatrolGroupSize", Private);
            MethodInfo budget = typeof(EnemySpawner).GetMethod("GetCurrentWaveBudget", Private);
            MethodInfo delay = typeof(EnemySpawner).GetMethod("GetFirstWaveDelay", Private);
            HashSet<int> groupSizes = new HashSet<int>(), budgets = new HashSet<int>();
            float earliest = float.MaxValue, latest = 0f;
            for (int i = 0; i < 40; i++)
            {
                groupSizes.Add((int)group.Invoke(spawner, null));
                budgets.Add((int)budget.Invoke(spawner, null));
                float wait = (float)delay.Invoke(spawner, null);
                earliest = Mathf.Min(earliest, wait);
                latest = Mathf.Max(latest, wait);
            }
            Require(groupSizes.Count >= 3 && budgets.Count >= 3 && latest - earliest > 10f,
                "Group size, encounter budget or arrival delay is still fixed");
            Debug.Log("RANDOM_PATROLS faction=" + spawner.Faction + " areas=" + centers.Length
                + " alignedPairs=" + alignedPairs + "/" + pairs + " routeLengths=" + lengths.Count
                + " groupSizes=" + groupSizes.Count + " budgets=" + budgets.Count + " randomArrival=PASS");
        }

        private static void ValidateHealthBarRange(GameManager game, List<EnemyController> live)
        {
            MethodInfo show = typeof(HudController).GetMethod("ShowEnemyHealthBar", BindingFlags.Static | BindingFlags.NonPublic);
            EnemyController sample = live[0];
            CharacterController controller = sample.GetComponent<CharacterController>();
            Vector3 original = sample.Position;
            bool controllerEnabled = controller.enabled;
            controller.enabled = false;
            try
            {
                sample.transform.position = game.Player.transform.position + Vector3.forward * 34.9f;
                Require((bool)show.Invoke(null, new object[] { sample, game.Player.transform.position, false }), "Nearby health bar is missing");
                Require(!(bool)show.Invoke(null, new object[] { sample, game.Player.transform.position, true }), "World health bars remain visible over M map");
                sample.transform.position = game.Player.transform.position + Vector3.forward * 35.1f;
                Require(!(bool)show.Invoke(null, new object[] { sample, game.Player.transform.position, false }), "Distant health bar remains visible");
                sample.transform.position = game.Player.transform.position;
                sample.gameObject.SetActive(false);
                Require(!(bool)show.Invoke(null, new object[] { sample, game.Player.transform.position, false }), "Inactive enemy displays a health bar");
                sample.gameObject.SetActive(true);
            }
            finally
            {
                sample.transform.position = original;
                controller.enabled = controllerEnabled;
            }
            Debug.Log("HEALTH_BAR_RANGE faction=" + game.SelectedFaction + " near34.9m=SHOWN far35.1m=HIDDEN Mmap=HIDDEN inactive=HIDDEN");
        }

        private static void ValidateMapsPopulationAndMovement(GameManager game)
        {
            int bugCount = 0, robotCount = 0;
            foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMission(3, game.SelectedPrimary, game.SelectedSecondary, game.SelectedTactical, faction);
                EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
                spawner.StopAllCoroutines();
                ValidateRandomPatrolLayout(spawner);
                var initial = (System.Collections.IEnumerator)typeof(EnemySpawner).GetMethod("InitialSpawn", Private).Invoke(spawner, null);
                int steps = 0;
                while (initial.MoveNext() && ++steps < 800) Physics.SyncTransforms();
                Require(steps < 800 && spawner.AliveEnemies <= spawner.MaxAlive, "Initial spawn exceeded cap");
                List<EnemyController> live = EnemyController.Active.FindAll(e => e != null && e.gameObject.activeInHierarchy);
                int near = 0;
                foreach (EnemyController enemy in live)
                {
                    enemy.enabled = false;
                    if (Vector3.Distance(enemy.Position, game.Player.transform.position) < 70f) near++;
                    Require(MissionBuilder.GetWaterDepth(enemy.Position) <= 0.26f, "Reinforcement spawned in water");
                }
                Require(live.Count >= spawner.MaxAlive*.75f, "Initial map population is below its bounded target");
                Require(near >= (faction == MissionFaction.Terminids ? 4 : 3), "Starting area has no nearby patrols");
                Require(Object.FindObjectsOfType<NestObjective>().Length == 5, "Difficulty three did not create five objectives");
                RoadEncounterValidation.ValidateNetworkAndPopulation(game, spawner, live);
                ValidateMiniMap(game, live);
                ValidateHealthBarRange(game, live);
                ValidatePatrolDirector(game, spawner, live);
                ValidateLandscape(game, spawner);
                RoadEncounterValidation.ValidateCallsAndClimbing(game, spawner);
                Require(spawner.Terrain.terrainData.size.x == 780f && spawner.Terrain.terrainData.size.z == 780f,
                    "Both map dimensions did not double");
                int outerScenery = 0;
                foreach (Collider scenery in spawner.transform.GetComponentsInChildren<Collider>())
                    if (!(scenery is TerrainCollider) && !(scenery is CharacterController)
                        && Mathf.Max(Mathf.Abs(scenery.transform.position.x), Mathf.Abs(scenery.transform.position.z)) > 150f)
                        outerScenery++;
                Require(outerScenery >= 30, "Expanded map perimeter has no obstacles or landmarks");
                if (faction == MissionFaction.Terminids)
                {
                    bugCount = live.Count;
                    foreach (NestObjective nest in Object.FindObjectsOfType<NestObjective>())
                        typeof(NestObjective).GetMethod("DestroyObjective", Private).Invoke(nest, null);
                    int before = spawner.AliveEnemies;
                    for (int attempt = 0; attempt < 8 && spawner.AliveEnemies == before; attempt++)
                    {
                        typeof(EnemySpawner).GetMethod("SpawnAtGroupEdge", Private).Invoke(spawner, new object[] { EnemyKind.Scavenger });
                        Physics.SyncTransforms();
                    }
                    Require(spawner.AliveEnemies == before, "Ordinary enemies spawned after all nests were destroyed");
                    EnemyController fallen = live[0];
                    Vector3 originalScale = fallen.transform.localScale;
                    fallen.TakeDamage(100000f, fallen.Position, Vector3.forward, ArmorClass.Heavy);
                    Require(fallen.IsDead && fallen.gameObject.activeInHierarchy, "Enemy vanished on death");
                    Require(Vector3.Distance(fallen.transform.localScale, originalScale) < 0.001f,
                        "Death squashes enemy into invisible geometry");
                    var death = (System.Collections.IEnumerator)typeof(EnemyController).GetMethod("DeathRoutine", Private).Invoke(fallen, new object[] { Vector3.forward });
                    object wait = null;
                    for (int step = 0; step < 10000 && death.MoveNext(); step++)
                        if (death.Current is WaitForSeconds) { wait = death.Current; break; }
                    Require(wait != null && fallen.gameObject.activeInHierarchy, "Corpse has no retention phase");
                }
                else
                {
                    robotCount = live.Count;
                    ValidateFactoryTargets(game, spawner);
                    Require(Object.FindObjectsOfType<ParticleSystem>().Length >= 4, "Industrial chimney smoke missing");
                    int tallChimneys = 0;
                    foreach (Transform part in spawner.transform.GetComponentsInChildren<Transform>())
                        if (part.name == "Factory Chimney" && part.GetComponent<Renderer>().bounds.size.y >= 9f) tallChimneys++;
                    Require(tallChimneys >= 4, "Factories lack tall landmark chimneys");
                    EnemyController robot = live.Find(e => e.Kind == EnemyKind.Trooper)
                        ?? live.Find(e => e.Kind == EnemyKind.Devastator || e.Kind == EnemyKind.ScoutStrider
                            || e.Kind == EnemyKind.RocketTrooper || e.Kind == EnemyKind.RocketDevastator);
                    Require(robot != null, "No robot available for attack movement regression");
                    Vector3 savedPlayerPosition = game.Player.transform.position;
                    PlaceRobotForAttackRegression(robot, game.Player, spawner);
                    Require(robot.Position.y < -2.5f, "Robot regression does not cover dry terrain below the old recovery threshold");
                    typeof(EnemyController).GetField("hasTarget", Private).SetValue(robot, true);
                    int projectilesBefore = robot.RangedShotCount;
                    Vector3 start = robot.Position;
                    // Timed bursts require real frames (covered by EnemyTacticsPerformanceValidation).
                    // This synchronous fixture checks the shot and recovery transforms only.
                    typeof(EnemyController).GetField("firingBurst", Private).SetValue(robot, true);
                    typeof(EnemyController).GetMethod("ShootPlayer", Private).Invoke(robot, new object[] { game.Player });
                    for (int shotFrame = 0; shotFrame < 8; shotFrame++)
                    {
                        typeof(EnemyController).GetMethod("UpdateStuckRecovery", Private).Invoke(robot, null);
                        Require(Vector3.Distance(robot.Position, start) < 0.001f, "Robot teleported during its own attack");
                    }
                    typeof(EnemyController).GetField("firingBurst", Private).SetValue(robot, false);
                    int shotsFired = robot.RangedShotCount - projectilesBefore;
                    Require(shotsFired > 0, "Robot never actually fired at the player in attack movement regression");
                    MethodInfo recover = typeof(EnemyController).GetMethod("UpdateStuckRecovery", Private);
                    MethodInfo move = typeof(EnemyController).GetMethod("Move", Private);
                    typeof(EnemyController).GetField("movementIntent", Private).SetValue(robot, robot.transform.forward * 3f);
                    float largest = 0f;
                    for (int frame = 0; frame < 240; frame++)
                    {
                        Vector3 before = robot.Position;
                        typeof(EnemyController).GetField("stuckTimer", Private).SetValue(robot, 3f);
                        typeof(EnemyController).GetField("lastStuckPosition", Private).SetValue(robot, before);
                        recover.Invoke(robot, null);
                        Require(Vector3.Distance(before, robot.Position) < 0.001f, "Post-attack recovery warps position");
                        move.Invoke(robot, new object[] { robot.transform.forward * 3f });
                        largest = Mathf.Max(largest, Vector3.Distance(before, robot.Position));
                    }
                    Require(largest < 0.6f, "Post-attack robot movement is discontinuous: " + largest);
                    Require(Vector3.Distance(start, robot.Position) > 0.05f, "Robot stopped moving after its attack");
                    CharacterController playerController = game.Player.GetComponent<CharacterController>();
                    playerController.enabled = false;
                    game.Player.transform.position = savedPlayerPosition;
                    playerController.enabled = true;
                    Physics.SyncTransforms();
                    Camera camera = CreateCamera();
                    camera.transform.position = new Vector3(97f, 25f, -20f);
                    camera.transform.LookAt(new Vector3(84f, 10f, 12f));
                    foreach (ParticleSystem smoke in Object.FindObjectsOfType<ParticleSystem>())
                        if (smoke.name == "Factory Chimney Smoke") smoke.Simulate(6f, true, true);
                    Save(camera, "Automatons_Factory");
                    Object.DestroyImmediate(camera.gameObject);
                    Debug.Log("ROBOT_ATTACK_MOVEMENT actualShots=" + shotsFired + " dryGroundY=" + start.y.ToString("F3")
                        + " duringBurst=CONTINUOUS afterBurstFrames=240 maxFrameMove=" + largest.ToString("F3"));
                }
                Debug.Log("MAP_POPULATION faction=" + faction + " map=780x780 outerScenery=" + outerScenery
                    + " initial=" + live.Count + " cap=" + spawner.MaxAlive + " nearPlayer=" + near + " sourceReinforcements=PASS objectives=5");
            }
            Require(bugCount >= robotCount * 1.25f, "Terminid population should remain denser than robots");
        }

        private static void ValidateRoamingDensity(List<EnemyController> enemies, MissionFaction faction)
        {
            int leastEncounters = int.MaxValue;
            float farthestNearest = 0f;
            for (int route = 0; route < 3; route++)
            {
                HashSet<EnemyController> encountered = new HashSet<EnemyController>();
                float z = -150f + route * 150f;
                for (float x = -320f; x <= 320f; x += 45f)
                {
                    if (MissionBuilder.GetWaterDepth(new Vector3(x, 0f, z)) > 0.25f) continue;
                    float nearest = float.MaxValue;
                    foreach (EnemyController enemy in enemies)
                    {
                        Vector2 offset = new Vector2(enemy.Position.x - x, enemy.Position.z - z);
                        float distance = offset.magnitude;
                        nearest = Mathf.Min(nearest, distance);
                        if (distance <= 60f) encountered.Add(enemy);
                    }
                    farthestNearest = Mathf.Max(farthestNearest, nearest);
                    Require(nearest <= 85f, "Long unoccupied travel segment: " + faction + " x=" + x + " z=" + z);
                }
                Require(encountered.Count >= (faction == MissionFaction.Terminids ? 15 : 10),
                    "420m route encounters too few enemies: " + faction + " count=" + encountered.Count);
                leastEncounters = Mathf.Min(leastEncounters, encountered.Count);
            }
            Debug.Log("ROAMING_DENSITY faction=" + faction + " routes=3 lengthEach=420 minimumEncountered=" + leastEncounters
                + " farthestNearestEnemy=" + farthestNearest.ToString("F1"));
        }

        private static void PlaceRobotForAttackRegression(EnemyController robot, PlayerController player, EnemySpawner spawner)
        {
            MethodInfo find = typeof(EnemySpawner).GetMethod("FindValidSpawnPosition", Private);
            MethodInfo clearShot = typeof(EnemyController).GetMethod("HasClearShot", Private);
            CharacterController robotController = robot.GetComponent<CharacterController>();
            CharacterController playerController = player.GetComponent<CharacterController>();
            robotController.enabled = false;
            playerController.enabled = false;
            bool placed = false;
            try
            {
                // Use actual dry, unobstructed terrain. Negative world height is normal in this valley.
                for (int seed = 0; seed < 82 && !placed; seed++)
                {
                    Vector3 desired = seed == 0 ? new Vector3(-12f, 0f, 16f)
                        : new Vector3(-32f + (seed - 1) % 9 * 8f, 0f, -32f + (seed - 1) / 9 * 8f);
                    Vector3 position = (Vector3)find.Invoke(spawner, new object[] { desired, robot.Kind });
                    if (float.IsNaN(position.x) || position.y >= -2.7f) continue;
                    robot.transform.position = position;
                    Physics.SyncTransforms();
                    for (int side = 0; side < 8 && !placed; side++)
                    {
                        Vector3 direction = Quaternion.Euler(0f, side * 45f, 0f) * Vector3.forward;
                        Vector3 playerPosition = (Vector3)find.Invoke(spawner,
                            new object[] { position + direction * 5f, EnemyKind.Trooper });
                        if (float.IsNaN(playerPosition.x)) continue;
                        float distance = Vector3.Distance(position, playerPosition);
                        if (distance < 3f || distance > 9f || Mathf.Abs(position.y - playerPosition.y) > 2f) continue;
                        player.transform.position = playerPosition;
                        Vector3 facing = playerPosition - position;
                        facing.y = 0f;
                        robot.transform.rotation = Quaternion.LookRotation(facing);
                        playerController.enabled = true;
                        Physics.SyncTransforms();
                        placed = (bool)clearShot.Invoke(robot, new object[] { player });
                        if (!placed) playerController.enabled = false;
                    }
                }
            }
            finally
            {
                robotController.enabled = true;
                playerController.enabled = true;
                Physics.SyncTransforms();
            }
            Require(placed, "No safe negative-height ground with a clear robot-to-player shot found");
        }

        private static void ValidateModels(GameManager game)
        {
            foreach (EnemyKind kind in Enum.GetValues(typeof(EnemyKind)))
            {
                EnemyController enemy = EnemyController.Active.Find(e => e != null && e.Kind == kind);
                Require(enemy != null, "Enemy variant missing " + kind);
                Require(enemy.Faction == GameContent.GetEnemyFaction(kind), "Enemy variant assigned wrong faction");
                Require(enemy.GetComponentsInChildren<Renderer>().Length > 0, "Enemy model empty " + kind);
            }
            PlayerAvatar avatar = game.Player.GetComponentInChildren<PlayerAvatar>();
            Require(avatar != null && avatar.name == "Tokai Teio Avatar", "Original Tokai Teio avatar missing");
            HashSet<string> parts = new HashSet<string>();
            foreach (Transform part in avatar.GetComponentsInChildren<Transform>()) parts.Add(part.name);
            Require(!parts.Contains("Enclosed Combat Helmet") && !parts.Contains("Beveled Front Breastplate"),
                "Generated soldier armor is still replacing the imported model");
            SkinnedMeshRenderer[] skins = avatar.GetComponentsInChildren<SkinnedMeshRenderer>();
            Require(skins.Length == 8, "Original avatar meshes were replaced or lost");
            foreach (SkinnedMeshRenderer skin in skins)
            {
                Require(skin.enabled && skin.sharedMesh != null && skin.bones.Length > 0, "Original skin is hidden or unbound");
                foreach (Material material in skin.sharedMaterials)
                    Require(material.mainTexture != null && material.name.StartsWith("TokaiTeio_", StringComparison.Ordinal),
                        "Original avatar texture is missing");
            }
            var secondary = (System.Collections.ICollection)typeof(PlayerAvatar).GetField("secondaryBones", Private).GetValue(avatar);
            Require(secondary.Count >= 8, "Hair, ears and outfit secondary motion missing");
            Transform pelvis = (Transform)typeof(PlayerAvatar).GetField("hips", Private).GetValue(avatar);
            Require(pelvis != null, "Pelvis mapping missing");
            Debug.Log("TOKAI_TEIO_AVATAR originalSkins=" + skins.Length + " textures=PASS secondaryBones=" + secondary.Count
                + " pelvis=" + pelvis.name + " weaponAnchor=" + avatar.RightHandAnchor.name);
            Debug.Log("ENEMY_MODELS kinds=" + Enum.GetValues(typeof(EnemyKind)).Length);
        }

        private static Camera CreateCamera()
        {
            Camera camera = new GameObject("Polish Validation Camera").AddComponent<Camera>();
            UniversalAdditionalCameraData data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.requiresDepthTexture = true;
            data.requiresColorTexture = true;
            data.renderPostProcessing = true;
            camera.nearClipPlane = 0.06f;
            camera.farClipPlane = 800f;
            camera.fieldOfView = 50f;
            return camera;
        }

        private static void Save(Camera camera, string name)
        {
            LODGroup[] previewLods = Object.FindObjectsOfType<LODGroup>();
            foreach (LODGroup lod in previewLods)
                if (lod.enabled && lod.gameObject.activeInHierarchy) lod.ForceLOD(0);
            List<SkinnedMeshRenderer> previewSkins = new List<SkinnedMeshRenderer>();
            List<GameObject> bakedObjects = new List<GameObject>();
            List<Mesh> bakedMeshes = new List<Mesh>();
            if (name.StartsWith("TokaiTeio_", StringComparison.Ordinal) || name.StartsWith("Enemy_", StringComparison.Ordinal))
                foreach (SkinnedMeshRenderer skin in Object.FindObjectsOfType<SkinnedMeshRenderer>())
                {
                    if (!skin.enabled) continue;
                    // These six poses are rendered in one editor callback, before the skinning player loop.
                    Mesh baked = new Mesh();
                    skin.BakeMesh(baked, false);
                    GameObject snapshot = new GameObject("Baked Avatar Pose Preview");
                    // Bone matrices already contain the fitted character scale; do not apply it twice.
                    snapshot.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                    snapshot.layer = skin.gameObject.layer;
                    snapshot.AddComponent<MeshFilter>().sharedMesh = baked;
                    MeshRenderer renderer = snapshot.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = skin.sharedMaterials;
                    skin.enabled = false;
                    previewSkins.Add(skin);
                    bakedObjects.Add(snapshot);
                    bakedMeshes.Add(baked);
                }
            string directory = Path.Combine(Application.dataPath, "..", "Logs", "Polish");
            Directory.CreateDirectory(directory);
            RenderTexture rt = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            camera.targetTexture = rt;
            camera.Render(); camera.Render();
            RenderTexture.active = rt;
            Texture2D image = new Texture2D(1280, 800, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); image.Apply();
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = previous;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(rt);
            foreach (SkinnedMeshRenderer skin in previewSkins) skin.enabled = true;
            foreach (GameObject snapshot in bakedObjects) Object.DestroyImmediate(snapshot);
            foreach (Mesh baked in bakedMeshes) Object.DestroyImmediate(baked);
            foreach (LODGroup lod in previewLods)
                if (lod != null && lod.enabled && lod.gameObject.activeInHierarchy) lod.ForceLOD(-1);
        }

        private static void CaptureWater(GameManager game)
        {
            Transform mission = (Transform)typeof(GameManager).GetField("missionRoot", Private).GetValue(game);
            mission.gameObject.SetActive(false);
            Camera camera = CreateCamera();
            foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                GameObject root = new GameObject("Polish Water Preview " + faction);
                MissionBuilder.BuildTerrainPreview(root.transform, faction);
                float x = MissionBuilder.GetPreviewRiverCenter(-25f, faction);
                float y = MissionBuilder.GetPreviewSurfaceHeight(new Vector2(x, -25f), faction)
                    + MissionBuilder.GetPreviewWaterDepth(new Vector2(x, -25f), faction);
                Vector3 focus = new Vector3(x, y, -15f);
                camera.transform.position = focus + new Vector3(18f, 19f, -31f);
                camera.transform.LookAt(focus + Vector3.forward * 15f);
                Save(camera, faction + "_LongRiver");
                camera.transform.position = new Vector3(x + 8f, y + 2.5f, -34f);
                camera.transform.LookAt(new Vector3(x, y, -18f));
                Save(camera, faction + "_Shore");
                root.SetActive(false);
                Object.DestroyImmediate(root);
            }
            Object.DestroyImmediate(camera.gameObject);
            mission.gameObject.SetActive(true);
        }

        private static void CaptureStudio(GameManager game)
        {
            EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
            Transform mission = (Transform)typeof(GameManager).GetField("missionRoot", Private).GetValue(game);
            PlayerController player = game.Player;
            Transform savedParent = player.transform.parent;
            player.transform.SetParent(null, true);
            mission.gameObject.SetActive(false);
            foreach (Light sun in Object.FindObjectsOfType<Light>())
                if (sun.name == "Mission Sun") sun.gameObject.SetActive(false);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.4f, 0.43f, 0.47f);
            Vector3 studio = new Vector3(300f, 0f, 300f);
            GameObject floor = RuntimeAssets.ScenePrimitive("Preview Studio Floor", PrimitiveType.Plane, null,
                studio, new Vector3(3f, 1f, 3f), RuntimeAssets.GetMaterial("polish_studio", new Color(0.22f, 0.24f, 0.25f)));
            floor.layer = 31;
            Dictionary<GameObject, int> savedLayers = new Dictionary<GameObject, int>();
            foreach (Transform part in player.GetComponentsInChildren<Transform>(true))
            { savedLayers[part.gameObject] = part.gameObject.layer; part.gameObject.layer = 31; }
            Light light = new GameObject("Preview Studio Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.5f;
            light.transform.rotation = Quaternion.Euler(35f, -25f, 0f);
            RenderSettings.sun = light;
            Camera camera = CreateCamera();
            camera.cullingMask = 1 << 31;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.15f, 0.18f, 0.21f);
            foreach (EnemyKind kind in Enum.GetValues(typeof(EnemyKind)))
            {
                EnemyController enemy = EnemyController.Spawn(null, studio, kind, 1f, 1f, spawner);
                enemy.enabled = false;
                foreach (Transform part in enemy.GetComponentsInChildren<Transform>()) part.gameObject.layer = 31;
                Bounds bounds = VisibleBounds(enemy.gameObject);
                camera.transform.position = bounds.center + new Vector3(1.05f, 0.45f, 1.4f).normalized
                    * Mathf.Max(2.8f, bounds.size.magnitude * 1.2f);
                camera.transform.LookAt(bounds.center);
                Save(camera, "Enemy_" + kind);
                if (kind == EnemyKind.Scavenger || kind == EnemyKind.Warrior || kind == EnemyKind.Berserker || kind == EnemyKind.Trooper
                    || kind == EnemyKind.Hunter || kind == EnemyKind.Shrieker)
                {
                    object rig = typeof(EnemyController).GetProperty("AnimationRig", Private).GetValue(enemy);
                    MethodInfo tick = rig.GetType().GetMethod("Tick", Private);
                    foreach (string action in new[] { "Patrol", "Windup", "Strike" })
                    {
                        for (int frame = 0; frame < 35; frame++)
                        {
                            float progress = action == "Windup" ? 0.43f : action == "Strike" ? 0.7f : -1f;
                            tick.Invoke(rig, new object[] { action == "Patrol" ? Vector3.forward * 2f : Vector3.zero,
                                1f / 60f, action != "Patrol", kind == EnemyKind.Trooper && action == "Strike",
                                progress, kind == EnemyKind.Hunter && action == "Windup" ? 1 : 0,
                                false, null, false });
                        }
                        Save(camera, "Enemy_" + kind + "_" + action);
                    }
                }
                Object.DestroyImmediate(enemy.gameObject);
            }
            CharacterController controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = studio;
            player.transform.rotation = Quaternion.identity;
            player.Camera.transform.position = studio + new Vector3(0.2f, 1.4f, -3f);
            player.Camera.transform.rotation = Quaternion.identity;
            PlayerAvatar avatar = player.GetComponentInChildren<PlayerAvatar>();
            avatar.SetThrowAimMode(false);
            typeof(PlayerAvatar).GetField("throwGestureTimer", Private).SetValue(avatar, 0f);
            typeof(PlayerAvatar).GetField("meleeGestureTimer", Private).SetValue(avatar, 0f);
            typeof(WeaponSystem).GetField("lastShotTime", Private).SetValue(player.Weapon, -100f);
            player.Weapon.SetWeapon(WeaponType.PrimaryLiberator, true);
            string[] poses = { "Idle", "Walk", "Run", "Aim", "Reload", "ReloadInsert", "ThrowableHold", "ThrowReady", "Throw", "ThrowFollow", "JumpAscent", "JumpDescent", "Dive", "Landing", "GetUp" };
            foreach (string pose in poses)
            {
                bool dive = pose == "Dive" || pose == "Landing" || pose == "GetUp";
                bool jumping = pose.StartsWith("Jump", StringComparison.Ordinal);
                bool throwable = pose == "ThrowableHold" || pose == "ThrowReady" || pose == "Throw" || pose == "ThrowFollow";
                if (throwable && !player.Weapon.GrenadeEquipped)
                    typeof(WeaponSystem).GetMethod("ToggleGrenade", Private).Invoke(player.Weapon, null);
                if (!throwable && player.Weapon.GrenadeEquipped) player.Weapon.SetWeapon(WeaponType.PrimaryLiberator, true);
                avatar.SetThrowAimMode(pose == "ThrowReady");
                if (pose == "Throw" || pose == "ThrowFollow") avatar.PlayBeaconThrowGesture();
                float movement = pose == "Run" ? 1f : pose == "Walk" ? 4.35f / 7.2f : 0f;
                typeof(PlayerController).GetProperty("IsDiving").SetValue(player, dive);
                typeof(PlayerController).GetProperty("IsDiveLanding").SetValue(player, pose == "Landing" || pose == "GetUp");
                typeof(PlayerController).GetField("diveLandTimer", Private).SetValue(player, pose == "GetUp" ? 0.1f : 0.62f);
                typeof(PlayerController).GetProperty("IsRunning").SetValue(player, pose == "Run");
                typeof(PlayerController).GetField("horizontalVelocity", Private).SetValue(player,
                    Vector3.forward * (movement * 7.2f));
                typeof(PlayerController).GetField("verticalVelocity", Private).SetValue(player, pose == "JumpAscent" ? 5.5f : -6f);
                if (pose.StartsWith("Reload", StringComparison.Ordinal))
                {
                    var reload = (System.Collections.IEnumerator)typeof(WeaponSystem).GetMethod("ReloadRoutine", Private).Invoke(player.Weapon, null);
                    float progress = pose == "Reload" ? 0.44f : 0.68f;
                    int steps = 0;
                    while (reload.MoveNext() && player.Weapon.ReloadProgress < progress && ++steps < 10000) { }
                }
                int poseFrames = pose == "Throw" ? 12 : pose == "ThrowFollow" ? 28 : 35;
                for (int frame = 0; frame < poseFrames; frame++)
                {
                    avatar.SetPose(movement, pose == "Run", pose == "Dive" || jumping, dive,
                        pose == "Aim", studio + Vector3.forward * 30f + Vector3.up * 1.4f, !throwable,
                        pose == "Landing" || pose == "GetUp" ? 78f : 30f, 1f / 60f);
                    typeof(WeaponSystem).GetMethod("LateUpdate", Private).Invoke(player.Weapon, null);
                    foreach (MonoBehaviour cape in avatar.GetComponentsInChildren<MonoBehaviour>())
                        if (cape.GetType().Name == "CapeMotion") cape.GetType().GetMethod("LateUpdate", Private).Invoke(cape, null);
                }
                Bounds bounds = VisibleBounds(player.gameObject);
                camera.transform.position = bounds.center + new Vector3(1.5f, 0.8f, 2.8f).normalized
                    * Mathf.Max(3.5f, bounds.size.magnitude * 1.1f);
                camera.transform.LookAt(bounds.center);
                Save(camera, "TokaiTeio_" + pose);
                if (player.Weapon.IsReloading) typeof(WeaponSystem).GetMethod("StopReload", Private).Invoke(player.Weapon, null);
            }
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(light.gameObject);
            Object.DestroyImmediate(floor);
            foreach (var entry in savedLayers) if (entry.Key != null) entry.Key.layer = entry.Value;
            typeof(WeaponSystem).GetProperty("IsReloading").SetValue(player.Weapon, false);
            player.transform.SetParent(savedParent, true);
            mission.gameObject.SetActive(true);
        }

        private static Bounds VisibleBounds(GameObject root)
        {
            Bounds result = new Bounds(root.transform.position + Vector3.up, Vector3.one * 0.1f);
            bool first = true;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                Bounds visible = renderer.bounds;
                if (renderer is SkinnedMeshRenderer skin)
                {
                    Mesh baked = new Mesh(); skin.BakeMesh(baked, false);
                    bool vertexFirst = true;
                    foreach (Vector3 v in baked.vertices)
                    {
                        Vector3 world = skin.transform.position + skin.transform.rotation * v;
                        if (vertexFirst) { visible = new Bounds(world, Vector3.zero); vertexFirst = false; }
                        else visible.Encapsulate(world);
                    }
                    Object.DestroyImmediate(baked);
                }
                if (first) { result = visible; first = false; }
                else result.Encapsulate(visible);
            }
            return result;
        }
    }
}
