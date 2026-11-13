using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class InterfaceFieldValidation
    {
        private const string Session = "MiniHelldivers.InterfaceFieldValidation";
        public static void Run()
        {
            if (!Application.isBatchMode)
            {
                Type viewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                EditorWindow view = EditorWindow.GetWindow(viewType); view.Show(); view.Focus(); view.maximized = true;
            }
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Session, true); Resume(); EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        {
            if (!SessionState.GetBool(Session, false)) return;
            EditorApplication.update -= Begin; EditorApplication.update += Begin;
        }
        private static void Begin()
        {
            if (!EditorApplication.isPlaying) return;
            GameManager game = Object.FindObjectOfType<GameManager>(); if (game == null) return;
            EditorApplication.update -= Begin;
            new GameObject("Interface and field validation").AddComponent<InterfaceFieldValidationDriver>().Begin(game);
        }
        internal static void Finish(bool success, string message)
        {
            SessionState.SetBool(Session, false);
            if (success) Debug.Log(message); else Debug.LogError("INTERFACE_FIELD_FAIL " + message);
            EditorApplication.Exit(success ? 0 : 1);
        }
    }

    internal sealed class InterfaceFieldValidationDriver : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private GameManager game;
        private readonly Dictionary<string, int?> savedBindings = new Dictionary<string, int?>();
        private float savedNormal, savedAim, savedVolume, savedEffects, savedAmbience, savedMusic;
        private bool savedCrouch, savedProne;
        private string folder;
        private double started;
        private int guiErrors;
        internal void Begin(GameManager manager)
        {
            Time.captureDeltaTime = 1f / 60f;
            game = manager; started = EditorApplication.timeSinceStartup;
            folder = Path.GetFullPath("Art/Interface/Previews"); Directory.CreateDirectory(folder);
            foreach (GameAction action in GameSettings.Actions)
            {
                string key = "MiniHelldivers.Binding." + action;
                savedBindings[key] = PlayerPrefs.HasKey(key) ? (int?)PlayerPrefs.GetInt(key) : null;
            }
            savedNormal = game.NormalSensitivity; savedAim = game.AimSensitivity; savedVolume = CombatAudio.MasterVolume;
            savedEffects=CombatAudio.EffectsVolume;savedAmbience=CombatAudio.AmbienceVolume;savedMusic=OperationMusic.MusicVolume;
            savedCrouch = PlayerStanceSettings.CrouchHold; savedProne = PlayerStanceSettings.ProneHold;
            Application.logMessageReceived += Log;
            StartCoroutine(Guard(Check()));
        }
        private void Log(string message, string stack, LogType type)
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) guiErrors++; }
        private void Restore()
        {
            Time.captureDeltaTime = 0f;
            foreach (var item in savedBindings)
                if (item.Value.HasValue) PlayerPrefs.SetInt(item.Key, item.Value.Value); else PlayerPrefs.DeleteKey(item.Key);
            GameSettings.Reload(); game.NormalSensitivity = savedNormal; game.AimSensitivity = savedAim;
            CombatAudio.MasterVolume = savedVolume; PlayerStanceSettings.CrouchHold = savedCrouch; PlayerStanceSettings.ProneHold = savedProne;
            CombatAudio.EffectsVolume=savedEffects;CombatAudio.AmbienceVolume=savedAmbience;OperationMusic.MusicVolume=savedMusic;
            GameSettings.Save(); Application.logMessageReceived -= Log;
        }
        private IEnumerator Guard(IEnumerator work)
        {
            while (true)
            {
                object step;
                try
                {
                    Require(EditorApplication.timeSinceStartup - started < 240d, "Validation timeout");
                    if (!work.MoveNext()) yield break; step = work.Current;
                }
                catch (Exception error) { Restore(); InterfaceFieldValidation.Finish(false, error.ToString()); yield break; }
                yield return step;
            }
        }
        private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        private static void Set(object owner, string name, object value) { owner.GetType().GetField(name, Private).SetValue(owner, value); }
        private static object Invoke(object owner, string name, params object[] args) { return owner.GetType().GetMethod(name, Private).Invoke(owner, args); }
        private IEnumerator Preview(string name)
        {
            for (int i = 0; i < 5; i++) yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            for (int i = 0; i < 5; i++) yield return null;
        }
        private IEnumerator Check()
        {
            GameSettings.ResetBindings(); string message;
            Require(GameSettings.TryBind(GameAction.Forward, KeyCode.I, out message), "Movement rebind rejected");
            Require(!GameSettings.TryBind(GameAction.Dive, KeyCode.I, out message), "Duplicate binding accepted");
            Require(!GameSettings.TryBind(GameAction.Dive, KeyCode.RightShift, out message), "Modifier alias conflict accepted");
            Require(!GameSettings.TryBind(GameAction.Fire, KeyCode.Escape, out message), "Escape accepted as a game binding");
            Require(GameSettings.TryBind(GameAction.Fire, KeyCode.Mouse4, out message), "Mouse binding rejected");
            Require(GameSettings.TryBind(GameAction.Dive, KeyCode.J, out message), "Dive rebind rejected");
            Require(GameSettings.TryBind(GameAction.Backward, KeyCode.B, out message), "Backward rebind rejected");
            Require(GameSettings.FormatHints("按 Space 跳跃").Contains("空格"), "S binding corrupts Space hint");
            GameSettings.Reload();
            Require(GameSettings.Binding(GameAction.Forward) == KeyCode.I && GameSettings.Binding(GameAction.Fire) == KeyCode.Mouse4
                && GameSettings.Binding(GameAction.Dive) == KeyCode.J, "Bindings lost after reload");
            var mapping = (KeyCode)typeof(StratagemSystem).GetMethod("GetWasdEquivalent", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { KeyCode.UpArrow });
            Require(mapping == KeyCode.I, "Stratagem directions ignore remapped movement");
            Require(GameSettings.FormatHints("按 Z 飞扑，左键投掷").Contains("按 J")
                && GameSettings.FormatHints("按 Z 飞扑，左键投掷").Contains("鼠标侧键 2"), "UI hints ignore bindings");
            game.NormalSensitivity = .73f; game.AimSensitivity = .42f; CombatAudio.MasterVolume = .27f;
            PlayerStanceSettings.CrouchHold = true; PlayerStanceSettings.ProneHold = true; GameSettings.Save();
            Require(Mathf.Abs(PlayerPrefs.GetFloat("MiniHelldivers.NormalSensitivity") - .73f) < .001f
                && Mathf.Abs(PlayerPrefs.GetFloat("CombatVolume") - .27f) < .001f, "Settings not persisted");
            game.Hud.RestoreSettingsDefaults();
            Require(GameSettings.Binding(GameAction.Forward) == KeyCode.W && Mathf.Abs(game.NormalSensitivity - .55f) < .001f
                && !PlayerStanceSettings.ProneHold, "Default restoration incomplete");
            Debug.Log("SETTINGS_BINDING_PASS keyboard=PASS mouse=PASS persistence=PASS aliases=PASS conflicts=PASS stratagemRemap=PASS");

            yield return Preview("MainMenu");
            game.OpenMissionSelection();game.OpenDeploymentMap();game.SelectRandomLandingPoint();game.OpenLoadoutMenu();
            for (int page = 0; page < 3; page++)
            {
                Set(game.Hud, "loadoutPage", page); yield return Preview("Loadout" + page);
            }
            Require(game.State == GameState.LoadoutMenu, "Loadout rendering changed game state");

            foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMission(3, game.SelectedPrimary, game.SelectedSecondary, game.SelectedTactical, faction);
                EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>(); spawner.enabled = false; spawner.StopAllCoroutines();
                foreach (EnemyController enemy in Object.FindObjectsOfType<EnemyController>()) Object.DestroyImmediate(enemy.gameObject);
                var counts = new Dictionary<string, int>();
                foreach (BattlefieldSite site in Object.FindObjectsOfType<BattlefieldSite>())
                    foreach (BattlefieldPlacement prop in site.Props)
                    {
                        if (!counts.ContainsKey(prop.Model)) counts[prop.Model] = 0; counts[prop.Model]++;
                        Require(MissionBuilder.GetWaterDepth(prop.Position) < .03f, "Prop overlaps water " + prop.Model);
                    }
                string[] newProps = faction == MissionFaction.Terminids ? new[] { "ReedCluster", "FungalBloom", "DeadwoodRoot" }
                    : new[] { "CableSpool", "PumpStation", "ServiceGantry" };
                foreach (string name in newProps)
                    Require(counts.ContainsKey(name) && counts[name] > 0, "New prop absent from generated map: " + name);
                foreach (string name in new[] { "ReedCluster", "FungalBloom" })
                    Require(GameObject.Find("Battlefield Collision " + name) == null, "Soft vegetation blocks traversal");
                BattlefieldRegionValidation.Validate(game, spawner.Terrain, spawner.transform, false);
                Debug.Log("FIELD_VARIETY_PASS faction=" + faction + " props=" + string.Join(",", newProps) + " regions=PASS waterAndLandingClear=PASS");

                PlayerController player = game.Player;
                TacticalWeaponPod.Spawn(player.transform.parent, player.transform.position + Vector3.right * 8f, player.Stratagem);
                TacticalWeaponPod pod = TacticalWeaponPod.Active[TacticalWeaponPod.Active.Count - 1];
                Require(!HudController.ShowTacticalPodOnMap(pod), "Falling weapon pod shown as landed");
                for (int frame = 0; frame < 180 && !pod.IsLanded; frame++) yield return null;
                Require(pod.IsLanded && HudController.ShowTacticalPodOnMap(pod), "Landed pod missing map marker");
                Require(pod.transform.Find("Pod weapon preview") != null, "Pod lacks selected weapon model");
                yield return Preview(faction + "_PodMiniMap");
                Set(game.Hud, "tacticalMapOpen", true); yield return Preview(faction + "_PodFullMap"); Set(game.Hud, "tacticalMapOpen", false);
                Vector3 podPosition = pod.transform.position;
                player.TakeDamage(10000f); Require(game.State == GameState.Defeat, "Death fixture failed");
                game.RedeployPlayer(); player = game.Player;
                Require(HudController.ShowTacticalPodOnMap(pod) && pod.transform.position == podPosition, "Redeployment lost pod marker");
                Require(pod.TickInteraction(1.3f, true, player) && pod.IsCollected && player.Weapon.TacticalUnlocked,
                    "Weapon pickup failed after redeployment");
                Require(!HudController.ShowTacticalPodOnMap(pod), "Collected pod leaves map marker");
                game.PauseGame();
                Require(!game.Hud.HandlePauseEscape(), "Pause root intercepts resume escape");
                Set(game.Hud, "settingsOpen", true);
                for (int tab = 0; tab < 3; tab++) { Set(game.Hud, "settingsTab", tab); yield return Preview(faction + "_Settings" + tab); }
                Set(game.Hud, "capturingBinding", (GameAction?)GameAction.Reload);
                Require(game.Hud.HandlePauseEscape() && game.State == GameState.Paused, "Escape during rebind resumes game");
                Require(game.Hud.HandlePauseEscape() && game.State == GameState.Paused, "Settings escape resumes instead of going back");
                game.ResumeGame(); game.ReturnToMenu(); yield return null; yield return null;
                Require(TacticalWeaponPod.Active.Count == 0, "Mission exit leaks pod registry");
                Debug.Log("TACTICAL_POD_MAP_PASS faction=" + faction + " drop=PASS landed=PASS redeploy=PASS pickup=PASS cleanup=PASS pauseNavigation=PASS");
            }
            Require(guiErrors == 0, "Runtime/GUI errors occurred: " + guiErrors);
            Restore(); InterfaceFieldValidation.Finish(true, "INTERFACE_FIELD_PASS factions=2 settings=PASS maps=PASS models=PASS lifecycle=PASS");
        }
    }
}
