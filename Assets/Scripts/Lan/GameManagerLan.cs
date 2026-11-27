using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class GameManager
    {
        internal LanSession Lan { get; private set; }
        internal bool LanPaused { get; private set; }
        private int lanSeed;

        private void PublishLanPlan()
        {
            Lan.PublishPlan(new LanDeployment { seed = System.Guid.NewGuid().GetHashCode(), difficulty = SelectedDifficulty,
                faction = (int)SelectedFaction, mission = (int)SelectedMissionType });
        }

        private LanKit SelectedLanKit() => new LanKit { landing = SelectedLandingPoint,
            primary = (int)SelectedPrimary, secondary = (int)SelectedSecondary, tactical = (int)SelectedTactical,
            supports = SelectedSupports.ConvertAll(type => (int)type).ToArray() };

        internal static bool ValidLanPlan(LanDeployment value) => value != null && value.difficulty >= 1 && value.difficulty <= 5
            && System.Enum.IsDefined(typeof(MissionType), value.mission) && System.Enum.IsDefined(typeof(MissionFaction), value.faction);

        internal static bool ValidLanKit(LanKit kit, LanDeployment plan)
        {
            if (kit == null || !ValidLanPlan(plan) || kit.supports?.Length > 4
                || System.Array.IndexOf(GameContent.PrimaryWeapons,(WeaponType)kit.primary) < 0
                || System.Array.IndexOf(GameContent.SecondaryWeapons,(WeaponType)kit.secondary) < 0
                || System.Array.IndexOf(GameContent.TacticalWeapons,(WeaponType)kit.tactical) < 0
                || !(Mathf.Abs(kit.landing.x) <= MissionBuilder.MapHalfExtent && Mathf.Abs(kit.landing.y) <= MissionBuilder.MapHalfExtent)) return false;
            if (kit.supports != null) for (int i = 0; i < kit.supports.Length; i++)
                if (System.Array.IndexOf(SupportCatalog.Offensive,(StratagemType)kit.supports[i]) < 0
                    || System.Array.IndexOf(kit.supports,kit.supports[i]) != i) return false;
            return MissionBuilder.IsValidLandingPoint(kit.landing,(MissionFaction)plan.faction,GameContent.GetDifficulty(plan.difficulty).ObjectiveCount);
        }

        internal void OpenLanPlan(LanDeployment plan, bool resetLanding)
        {
            if (resetLanding) HasSelectedLandingPoint = false;
            SelectedDifficulty = plan.difficulty; SelectedFaction = (MissionFaction)plan.faction;
            SelectedMissionType = (MissionType)plan.mission;
            State = GameState.DeploymentMap;
            hud.ResetDeploymentMenu();
        }

        internal void ShowLanLobby(bool keepBattlefield = false)
        {
            if (keepBattlefield && Player != null) Player.Camera.cullingMask = 0;
            LanPaused = false; State = GameState.MainMenu;
            hud.ResetPauseMenu(); hud.OpenLanMenu();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        internal void StartLanClientDeployment(LanDeployment value, LanKit kit)
        {
            lanSeed = value.seed; SelectedMissionType = (MissionType)value.mission;
            SelectedSupports.Clear();
            if (kit.supports != null) foreach (int support in kit.supports) SelectedSupports.Add((StratagemType)support);
            StartMissionAsync(value.difficulty,(WeaponType)kit.primary,(WeaponType)kit.secondary,
                (WeaponType)kit.tactical,(MissionFaction)value.faction,kit.landing);
        }
        // Each iterator step owns its random stream; loading visuals and different frame rates
        // cannot consume world-generation random values between yields.
        internal static IEnumerable<object> WithMapSeed(IEnumerable<object> steps, int seed)
        {
            var previous = Random.state;
            Random.InitState(seed); var world = Random.state; Random.state = previous;
            using (var iterator = steps.GetEnumerator())
            {
                while (true)
                {
                    previous = Random.state; Random.state = world;
                    bool more;
                    try { more = iterator.MoveNext(); }
                    finally { world = Random.state; Random.state = previous; }
                    if (!more) yield break;
                    yield return iterator.Current;
                }
            }
        }
        internal void EndLanSession(string status)
        {
            if (State == GameState.MainMenu) Lan.Stop(status);
            else { ReturnToMenu(); Lan.Stop(status); }
        }
        internal void FinishLanDeployment()
        {
            EnterBattlefield();
            hud.ShowBanner("局域网行动开始 · " + Lan.Count + " 人小队", 3.2f);
        }
        private void EnterBattlefield()
        {
            Player.Camera.cullingMask = -1; State = GameState.Playing;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            hud.ShowBanner("行动开始：" + MissionOperation.Name(SelectedMissionType), 3.2f);
        }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        internal System.Func<LanInput> TestInput;
#endif
        internal LanInput CaptureLanInput()
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (TestInput != null) return TestInput();
#endif
            if (FieldInterfaceOpen || Player == null || !Player.IsAlive || !Application.isFocused) return default;
            var input = new LanInput { crouchHold = PlayerStanceSettings.CrouchHold, proneHold = PlayerStanceSettings.ProneHold };
            foreach (GameAction action in GameSettings.Actions)
            {
                if (GameSettings.Held(action)) input.held |= 1 << (int)action;
                if (GameSettings.Down(action)) input.down |= 1 << (int)action;
            }
            if (Input.GetKeyDown(KeyCode.UpArrow)) input.arrows |= 1;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) input.arrows |= 2;
            if (Input.GetKeyDown(KeyCode.DownArrow)) input.arrows |= 4;
            if (Input.GetKeyDown(KeyCode.RightArrow)) input.arrows |= 8;
            float multiplier = (input.Held(GameAction.Aim) ? AimSensitivity : NormalSensitivity) * 4.5f;
            input.yaw = Input.GetAxisRaw("Mouse X") * multiplier; input.pitch = Input.GetAxisRaw("Mouse Y") * multiplier;
            input.scroll = Input.GetAxisRaw("Mouse ScrollWheel");
            return input;
        }
        internal void ApplyLanResult(GameState state)
        {
            if (State != GameState.Playing || (state != GameState.Victory && state != GameState.Evacuated)) return;
            LanPaused = false; State = state; Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
    }
}
