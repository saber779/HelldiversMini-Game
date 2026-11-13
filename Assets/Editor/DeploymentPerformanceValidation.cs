using System;
using System.Collections;
using System.Diagnostics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class DeploymentPerformanceValidation
    {
        private const string Key = "MiniHelldivers.DeploymentPerformance";
        public static void RunBaseline() { Run(true); }
        public static void Run() { Run(false); }
        private static void Run(bool baseline)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Key, true);
            SessionState.SetBool(Key + ".Baseline", baseline);
            Resume(); EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (!SessionState.GetBool(Key, false)) return;
            EditorApplication.update -= Begin; EditorApplication.update += Begin;
        }
        private static void Begin()
        {
            if (!EditorApplication.isPlaying) return;
            GameManager game = Object.FindObjectOfType<GameManager>();
            if (game == null) return;
            EditorApplication.update -= Begin;
            game.gameObject.AddComponent<DeploymentPerformanceDriver>().Initialize(game, SessionState.GetBool(Key + ".Baseline", false));
        }
        internal static void Finish(bool ok, string message)
        {
            SessionState.SetBool(Key, false);
            if (ok) Debug.Log(message); else Debug.LogError(message);
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
    internal sealed class DeploymentPerformanceDriver : MonoBehaviour
    {
        internal void Initialize(GameManager game, bool baseline) { StartCoroutine(Guarded(Check(game, baseline))); }
        private IEnumerator Guarded(IEnumerator check)
        {
            while (true)
            {
                object step;
                try { if (!check.MoveNext()) yield break; step = check.Current; }
                catch (Exception e) { DeploymentPerformanceValidation.Finish(false, "DEPLOYMENT_PERFORMANCE_FAIL " + e); yield break; }
                yield return step;
            }
        }
        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
        private IEnumerator Check(GameManager game, bool baseline)
        {
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
            foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                yield return null;
                game.SelectedFaction = faction; game.SelectedDifficulty = 5;
                if (baseline)
                {
                    Stopwatch measured = Stopwatch.StartNew();
                    game.StartMission(5, game.SelectedPrimary, game.SelectedSecondary, game.SelectedTactical, faction);
                    Debug.Log("DEPLOYMENT_BASELINE faction=" + faction + " blockedMilliseconds=" + measured.Elapsed.TotalMilliseconds.ToString("F1")
                        + " sceneObjects=" + Object.FindObjectsOfType<Transform>().Length);
                }
                else
                {
                    game.OpenMissionSelection(); game.OpenDeploymentMap(); game.SelectRandomLandingPoint();game.OpenLoadoutMenu();
                    Vector2 landing = game.SelectedLandingPoint;
                    Stopwatch measured = Stopwatch.StartNew();
                    game.ConfirmDeployment();
                    double click = measured.Elapsed.TotalMilliseconds;
                    Require(game.State == GameState.Deploying && click < 50d, "Confirm deployment still blocks the GUI: " + click);
                    game.ConfirmDeployment();
                    game.StartMissionAsync(1, WeaponType.PrimaryDiligence, game.SelectedSecondary, game.SelectedTactical, faction);
                    Require(game.SelectedDifficulty == 5 && game.SelectedPrimary == WeaponType.PrimaryLiberator,
                        "A duplicate confirmation changed the in-flight loadout");
                    int frames = 0; float previous = 0f;
                    while (game.State == GameState.Deploying)
                    {
                        Require(measured.Elapsed.TotalSeconds < 90d, "Deployment timed out");
                        Require(game.DeploymentProgress >= previous, "Loading progress went backwards");
                        previous = game.DeploymentProgress; frames++;
                        yield return null;
                    }
                    Require(game.State == GameState.Playing && game.Player != null && game.Mission != null, "Incomplete deployment");
                    Require(frames > 100 && game.DeploymentProgress == 1f, "Loading did not yield actual frames");
                    Require(game.DeploymentLongestStepMilliseconds < 100d, "Long loading step still freezes GUI: " + game.DeploymentLongestStepMilliseconds);
                    Require(game.DeploymentLongestBatchMilliseconds < 100d, "Loading frame budget exceeded: " + game.DeploymentLongestBatchMilliseconds);
                    // The preview cannot see generated obstacle colliders. Preserve an
                    // unobstructed request exactly; otherwise verify the established
                    // nearby safe-landing behavior instead of rejecting that fallback.
                    EnemySpawner landingOwner = Object.FindObjectOfType<EnemySpawner>();
                    var safeProbe = typeof(MissionBuilder).GetMethod("TryBuildSafeTerrainSpawn",
                        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                    CharacterController landingCapsule = game.Player.GetComponent<CharacterController>();
                    bool capsuleEnabled = landingCapsule.enabled, requestedClear = false, actualClear = false;
                    landingCapsule.enabled = false; Physics.SyncTransforms();
                    try
                    {
                        requestedClear = (bool)safeProbe.Invoke(null, new object[] { landingOwner.Terrain, landing, faction,
                            GameContent.GetDifficulty(5).ObjectiveCount, true, Vector3.zero });
                        actualClear = (bool)safeProbe.Invoke(null, new object[] { landingOwner.Terrain, game.SelectedLandingPoint, faction,
                            GameContent.GetDifficulty(5).ObjectiveCount, true, Vector3.zero });
                    }
                    finally { landingCapsule.enabled = capsuleEnabled; }
                    float landingShift = Vector2.Distance(landing, game.SelectedLandingPoint);
                    Require(actualClear && landingShift < (requestedClear ? .5f : 14f),
                        "Landing ignored a clear request or did not choose nearby clear terrain: shift=" + landingShift
                            + " requestedClear=" + requestedClear + " actualClear=" + actualClear);
                    Require(MissionBuilder.GetWaterDepth(game.Player.transform.position) < .2f, "Deployment started in deep water");
                    Require(game.Player.Loadout.Primary == game.SelectedPrimary && game.Player.Health == game.Player.MaxHealth, "Loadout or health changed while loading");
                    EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
                    Require(spawner.PatrolSectorCount > 20 && spawner.Roads.Roads.Count >= 8, "Patrol network missing after loading");
                    Require(Object.FindObjectsOfType<NestObjective>().Length == GameContent.GetDifficulty(5).ObjectiveCount, "Wrong objective count");
                    Debug.Log("DEPLOYMENT_PERFORMANCE faction=" + faction + " confirmMs=" + click.ToString("F2")
                        + " frames=" + frames + " totalSeconds=" + measured.Elapsed.TotalSeconds.ToString("F2")
                        + " longestStepMs=" + game.DeploymentLongestStepMilliseconds.ToString("F2")
                        + " longestBatchMs=" + game.DeploymentLongestBatchMilliseconds.ToString("F2")
                        + " selectedLanding=PASS landingShift=" + landingShift.ToString("F2") + " requestedClear=" + requestedClear
                        + " loadout=PASS objectives=PASS roads=" + spawner.Roads.Roads.Count + " duplicateClick=IGNORED");
                    yield return new WaitForSeconds(2.8f);
                    Require(spawner.AliveEnemies > 0, "Initial enemies did not spawn after loading");
                    foreach (EnemyController enemy in EnemyController.Active)
                        Require(enemy.AnimationRig.UsesAuthoredAnimations, "Enemy skeleton missing after deployment");
                }
                game.ReturnToMenu();
                yield return null; yield return null;
                if (!baseline) Require(EnemySkeletalAnimation.LiveGraphCount == 0, "Returning to menu leaked enemy animation graphs");
            }
            if (!baseline)
            {
                // Cancel a partially generated mission and verify that its native geometry is released.
                game.OpenMissionSelection(); game.OpenDeploymentMap();game.SelectRandomLandingPoint();game.OpenLoadoutMenu(); game.ConfirmDeployment();
                while (game.DeploymentProgress < .4f) yield return null;
                Terrain terrain = Object.FindObjectOfType<Terrain>(); TerrainData partial = terrain.terrainData;
                game.ReturnToMenu(); yield return null; yield return null;
                Require(game.State == GameState.MainMenu && Object.FindObjectOfType<Terrain>() == null && partial == null,
                    "Cancelling loading left a partial mission or TerrainData alive");
                Debug.Log("DEPLOYMENT_CANCEL cleanup=PASS menu=PASS graphs=PASS");
                // Cancellation must also work between avatar creation and the
                // final weapon batch, when context.Player has not been published.
                game.OpenMissionSelection();game.OpenDeploymentMap();game.SelectRandomLandingPoint();game.OpenLoadoutMenu();game.ConfirmDeployment();
                PlayerController partialPlayer=null;
                while(game.State==GameState.Deploying && partialPlayer==null)
                {yield return null;partialPlayer=Object.FindObjectOfType<PlayerController>();}
                Require(game.State==GameState.Deploying && partialPlayer!=null,"No asynchronous player construction boundary");
                Require(partialPlayer.Camera.cullingMask==0,"Partially built avatar renders the world behind loading UI");
                ShootingEffects partialEffects=partialPlayer.transform.parent.GetComponent<ShootingEffects>();
                Require(partialEffects!=null,"Partial construction omitted its effects service");
                var fields=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                Material chipMaterial=(Material)typeof(ShootingEffects).GetField("fragmentMaterial",fields).GetValue(partialEffects);
                Mesh chipMesh=(Mesh)typeof(ShootingEffects).GetField("fragmentMesh",fields).GetValue(partialEffects);
                game.ReturnToMenu();yield return null;yield return null;
                Require(partialPlayer==null && partialEffects==null && chipMaterial==null && chipMesh==null
                    && Object.FindObjectOfType<Terrain>()==null,"Cancelling the player/weapon batch leaks native resources");
                Debug.Log("DEPLOYMENT_PLAYER_BATCH_CANCEL_PASS partialAvatar=DESTROYED effectsAndChipAssets=RELEASED loadingCamera=HIDDEN");
            }
            DeploymentPerformanceValidation.Finish(true, baseline ? "DEPLOYMENT_BASELINE_COMPLETE" : "DEPLOYMENT_PERFORMANCE_PASS");
        }
    }
}
