using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class GameManager
    {
        internal LanSession Lan { get; private set; }
        internal bool LanPaused { get; private set; }
        private int lanSeed;

        private LanDeployment CreateLanDeployment()
        {
            lanSeed = System.Guid.NewGuid().GetHashCode();
            return new LanDeployment { seed = lanSeed, count = Lan.Count, difficulty = SelectedDifficulty,
                faction = (int)SelectedFaction, mission = (int)SelectedMissionType, landing = SelectedLandingPoint,
                primary = (int)SelectedPrimary, secondary = (int)SelectedSecondary, tactical = (int)SelectedTactical,
                supports = SelectedSupports.ConvertAll(type => (int)type).ToArray() };
        }
        internal void StartLanClientDeployment(LanDeployment value)
        {
            if (value.count < 1 || value.count > 4 || value.difficulty < 1 || value.difficulty > 5
                || !System.Enum.IsDefined(typeof(MissionType), value.mission) || !System.Enum.IsDefined(typeof(MissionFaction), value.faction)
                || !System.Enum.IsDefined(typeof(WeaponType), value.primary) || !System.Enum.IsDefined(typeof(WeaponType), value.secondary)
                || !System.Enum.IsDefined(typeof(WeaponType), value.tactical) || value.supports?.Length > 8
                || !(Mathf.Abs(value.landing.x) <= MissionBuilder.MapHalfExtent && Mathf.Abs(value.landing.y) <= MissionBuilder.MapHalfExtent))
            { EndLanSession("房主的行动配置无效。"); return; }
            lanSeed = value.seed; SelectedMissionType = (MissionType)value.mission;
            SelectedSupports.Clear();
            if (value.supports != null) foreach (int support in value.supports)
                if (System.Enum.IsDefined(typeof(StratagemType), support)) SelectedSupports.Add((StratagemType)support);
            StartMissionAsync(value.difficulty,(WeaponType)value.primary,(WeaponType)value.secondary,
                (WeaponType)value.tactical,(MissionFaction)value.faction,value.landing);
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
