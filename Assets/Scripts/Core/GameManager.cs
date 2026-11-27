using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed partial class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public GameState State { get; private set; }
        public DifficultySpec CurrentDifficulty { get; private set; }
        public PlayerController Player { get; private set; }
        public MissionManager Mission { get; private set; }
        public bool FieldInterfaceOpen { get { return State == GameState.Playing && (LanPaused || Lan.Reconnecting || Lan.Leaving || hud != null && hud.TacticalMapOpen
            || Mission != null && Mission.Expedition != null && Mission.Expedition.OpenBench != null); } }
        public int SelectedDifficulty = 1;
        public WeaponType SelectedPrimary = WeaponType.PrimaryLiberator;
        public WeaponType SelectedSecondary = WeaponType.SecondaryPeacemaker;
        public WeaponType SelectedTactical = WeaponType.TacticalMachineGun;
        public readonly List<StratagemType> SelectedSupports = new List<StratagemType>();
        public MissionFaction SelectedFaction = MissionFaction.Terminids;
        public MissionType SelectedMissionType = MissionType.Demolition;
        public float NormalSensitivity { get { return GameSettings.NormalSensitivity; } set { GameSettings.NormalSensitivity = value; } }
        public float AimSensitivity { get { return GameSettings.AimSensitivity; } set { GameSettings.AimSensitivity = value; } }
        public Vector2 SelectedLandingPoint { get; private set; }
        public bool HasSelectedLandingPoint { get; private set; }
        public float DeploymentProgress { get; private set; }
        public string DeploymentStatus { get; private set; }
        public string DeploymentTip { get; private set; }
        private int previousDeploymentTip = -1;
        internal static readonly string[] DeploymentTips =
        {
            "按 Z 飞扑\n落地后保持匍匐；按 Shift + W 起身冲刺，消耗 15–20 点体力。",
            "按住 Shift 奔跑\n留意体力，松开 Shift 后可恢复。",
            "按 R 换弹\n装填期间移动变慢，切换武器会中断装填。",
            "按住鼠标右键瞄准\n准星位于屏幕中心，开火时视角会产生轻微后坐。",
            "按 G 肘击\n近距离击退敌人，每次消耗 5 点体力。",
            "按 M 打开战术地图\n查看全图敌人与目标；右上角小地图显示附近敌人。",
            "按住 Ctrl 输入战备指令\nW / A / S / D 对应上 / 左 / 下 / 右。",
            "按 4 切换手雷\n按住右键查看投掷轨迹，左键投出。信标操作相同。",
            "按 1 / 2 / 3 切换武器\n战术武器需要先呼叫武器仓，再靠近按 E 获取。",
            "按 F 使用急救针\n受伤时及时治疗，补给仓可补充急救针。",
            "按 Space 跳跃\n浅水可以涉渡，深水会逐渐耗尽氧气。",
            "靠近补给仓按住 E\n补满弹药、手雷与急救针，再继续行动。",
            "按 C 蹲姿 / X 匍匐\n在 ESC → 设置中选择切换或按住；低矮掩体下无法直接起身。",
            "瞄准敌人部位射击\n断腿会减速，摧毁机械武器可阻止射击，打破甲壳可暴露弱点。"
        };
        internal double DeploymentLongestStepMilliseconds { get; private set; }
        internal double DeploymentLongestBatchMilliseconds { get; private set; }
        internal int DeploymentStepCount { get; private set; }
        private Coroutine deploymentRoutine;

        public WeaponType GetSelectedWeapon(WeaponSlot slot)
        {
            switch (slot)
            {
                case WeaponSlot.Secondary:
                    return SelectedSecondary;
                case WeaponSlot.Tactical:
                    return SelectedTactical;
                default:
                    return SelectedPrimary;
            }
        }

        public void SetSelectedWeapon(WeaponSlot slot, WeaponType type)
        {
            switch (slot)
            {
                case WeaponSlot.Secondary:
                    SelectedSecondary = type;
                    break;
                case WeaponSlot.Tactical:
                    SelectedTactical = type;
                    break;
                default:
                    SelectedPrimary = type;
                    break;
            }
        }

        private HudController hud;
        private Transform menuRoot;
        private Transform missionRoot;
        private MissionContext missionContext;
#if UNITY_EDITOR
        internal int? ReviewMapSeed;
#endif

        public string ObjectiveText
        {
            get
            {
                if (Mission == null)
                {
                    return string.Empty;
                }

                return GameSettings.FormatHints(Mission.ObjectiveText);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Lan = gameObject.AddComponent<LanSession>();
            Lan.Initialize(this);
            hud = gameObject.AddComponent<HudController>();
            hud.Initialize(this);
            DisplaySettings.RestoreSaved();
            ReturnToMenu();
        }

        private void Update()
        {
            if (State == GameState.Playing && FieldInterfaceOpen)
            {
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            }
            else if (State == GameState.Playing && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (Lan.Reconnecting || Lan.Leaving) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (LanPaused) { if (!hud.HandlePauseEscape()) ResumeGame(); return; }
                if (State == GameState.Playing && Mission != null && Mission.Expedition != null && Mission.Expedition.OpenBench != null)
                { Mission.Expedition.CloseWorkbench(); return; }
                if (State == GameState.Playing && hud.CloseTacticalMap()) return;
                if(State!=GameState.Paused && hud.HandlePauseEscape())return;
                if (State == GameState.Playing)
                {
                    PauseGame();
                }
                else if (State == GameState.Paused)
                {
                    if (!hud.HandlePauseEscape()) ResumeGame();
                }
                else if (State == GameState.LoadoutMenu)
                {
                    OpenDeploymentMap();
                }
                else if (State == GameState.DeploymentMap)
                {
                    if (Lan.Client) ShowLanLobby(); else OpenMissionSelection();
                }
                else if(State==GameState.MissionSelection)BackToMainMenu();
            }
        }

        public void OpenMissionSelection()
        {
            if (Lan.Client || Lan.Connecting) return;
            if(State!=GameState.MainMenu && State!=GameState.DeploymentMap)return;
            if (Lan.Hosting && !Lan.InMission) Lan.PublishPlan(null);
            State = GameState.MissionSelection;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void OpenLoadoutMenu()
        {
            if(State!=GameState.DeploymentMap || !HasSelectedLandingPoint)return;
            State=GameState.LoadoutMenu;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }

        public void SelectFrontierPreset()
        {
            if(State!=GameState.MainMenu)return;
            SelectedFaction=MissionFaction.Terminids;SelectedDifficulty=3;SelectedMissionType=MissionType.FrontierOperation;
            SelectedPrimary=WeaponType.PrimaryLiberator;SelectedSecondary=WeaponType.SecondaryPeacemaker;
            SelectedTactical=WeaponType.TacticalMachineGun;
            SetSelectedLandingPoint(FrontierOperation.RecommendedLanding);
            OpenMissionSelection();
        }

        public void BackToMainMenu()
        {
            if (State != GameState.MissionSelection)
            {
                return;
            }

            State = GameState.MainMenu;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void OpenDeploymentMap()
        {
            if (State != GameState.MissionSelection && State != GameState.LoadoutMenu)
            {
                return;
            }

            if (HasSelectedLandingPoint
                && !MissionBuilder.IsValidLandingPoint(
                    SelectedLandingPoint,
                    SelectedFaction,
                    GameContent.GetDifficulty(
                        SelectedDifficulty).ObjectiveCount))
            {
                HasSelectedLandingPoint = false;
            }
            if (Lan.Hosting && State == GameState.MissionSelection) PublishLanPlan();
            if (State == GameState.MissionSelection) hud.ResetDeploymentMenu();
            State = GameState.DeploymentMap;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void BackToLoadoutMenu()
        {
            OpenLoadoutMenu();
        }

        public bool SetSelectedLandingPoint(Vector2 worldPoint)
        {
            int objectiveCount = GameContent.GetDifficulty(
                SelectedDifficulty).ObjectiveCount;
            if (!MissionBuilder.IsValidLandingPoint(
                worldPoint,
                SelectedFaction,
                objectiveCount))
            {
                return false;
            }

            SelectedLandingPoint = worldPoint;
            HasSelectedLandingPoint = true;
            return true;
        }

        public void SelectRandomLandingPoint()
        {
            int objectiveCount = GameContent.GetDifficulty(
                SelectedDifficulty).ObjectiveCount;
            SelectedLandingPoint = MissionBuilder.GetRandomValidLandingPoint(
                SelectedFaction,
                objectiveCount,
                System.Environment.TickCount);
            HasSelectedLandingPoint = true;
        }

        public void ConfirmDeployment()
        {
            if (State != GameState.LoadoutMenu || !HasSelectedLandingPoint) return;
            if (Lan.Client) { Lan.SubmitKit(SelectedLanKit()); return; }
            if (Lan.Hosting)
            {
                if (Lan.Count < 2 && !Lan.AllowLateJoin) { hud.ShowBanner("独自部署前请开启中途加入，或等待队友入房。", 3f); return; }
                if (Lan.PreparedCount < Lan.Count-1) { hud.ShowBanner("等待队友确认落点和配装。",3f); return; }
                lanSeed = Lan.StartDeployment(SelectedLandingPoint);
            }
            StartMissionAsync(
                SelectedDifficulty,
                SelectedPrimary,
                SelectedSecondary,
                SelectedTactical,
                SelectedFaction,
                SelectedLandingPoint);
        }

        public void StartMissionAsync(int difficultyLevel, WeaponType primary, WeaponType secondary,
            WeaponType tactical, MissionFaction faction, Vector2? landingPoint = null)
        {
            if (State == GameState.Deploying) return;
            SelectedDifficulty = Mathf.Clamp(difficultyLevel, 1, 5);
            SelectedPrimary = primary; SelectedSecondary = secondary; SelectedTactical = tactical; SelectedFaction = faction;
            CurrentDifficulty = GameContent.GetDifficulty(SelectedDifficulty);
            HasSelectedLandingPoint = landingPoint.HasValue;
            if (landingPoint.HasValue) SelectedLandingPoint = landingPoint.Value;
            State = GameState.Deploying; Time.timeScale = 1f;
            DeploymentProgress = 0f; DeploymentStatus = "准备部署";
            int tip = Random.Range(0, DeploymentTips.Length - (previousDeploymentTip >= 0 ? 1 : 0));
            if (previousDeploymentTip >= 0 && tip >= previousDeploymentTip) tip++;
            previousDeploymentTip = tip;
            DeploymentTip = GameSettings.FormatHints(DeploymentTips[tip]);
            DeploymentLongestStepMilliseconds = 0d; DeploymentLongestBatchMilliseconds = 0d; DeploymentStepCount = 0;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            deploymentRoutine = StartCoroutine(GuardDeployment(DeployMission(new WeaponLoadout
                { Primary = primary, Secondary = secondary, Tactical = tactical }, faction, landingPoint)));
        }

        private IEnumerator GuardDeployment(IEnumerator work)
        {
            while (true)
            {
                object step;
                try { if (!work.MoveNext()) yield break; step = work.Current; }
                catch (System.Exception exception)
                {
                    deploymentRoutine = null;
                    Debug.LogException(exception);
                    ReturnToMenu();
                    yield break;
                }
                yield return step;
            }
        }

        private IEnumerator DeployMission(WeaponLoadout loadout, MissionFaction faction, Vector2? landingPoint)
        {
            // Let the GUI display loading feedback before starting any expensive work.
            yield return null;
            var total = System.Diagnostics.Stopwatch.StartNew();
            foreach (Camera camera in GetComponentsInChildren<Camera>()) camera.cullingMask = 0;
            foreach (object step in RunDeploymentSteps(DeploymentAssets.Preload(faction, loadout, SetDeploymentProgress))) yield return step;
            DestroyWorldRoots(); Player = null; Mission = null;
            yield return null;
            GameObject root = new GameObject("Generated Mission"); root.transform.SetParent(transform, false);
            missionRoot = root.transform;
            MissionContext context = new MissionContext { SharedMapSeed = Lan.InMission ? lanSeed : (int?)null };
#if UNITY_EDITOR
            if (!Lan.InMission && ReviewMapSeed.HasValue) context.SharedMapSeed = ReviewMapSeed;
#endif
            var build = MissionBuilder.BuildMissionSteps(missionRoot, CurrentDifficulty, loadout, faction, this,
                landingPoint, context, SetDeploymentProgress, Lan.InMission ? Lan.WorldLanding : null);
            if (Lan.InMission) build = WithMapSeed(build, lanSeed);
            foreach (object step in RunDeploymentSteps(build)) yield return step;
            missionContext = context; Player = context.Player; Mission = context.Mission;
            SelectedLandingPoint = new Vector2(Player.transform.position.x, Player.transform.position.z);
            HasSelectedLandingPoint = true;
            DeploymentProgress = 1f; deploymentRoutine = null;
            if (Lan.InMission)
            {
                DeploymentStatus = "等待小队部署完成";
                Lan.MapReady(context);
            }
            else EnterBattlefield();
            Debug.Log("DEPLOYMENT_READY faction=" + faction + " seconds=" + total.Elapsed.TotalSeconds.ToString("F2")
                + " longestStepMs=" + DeploymentLongestStepMilliseconds.ToString("F1")
                + " longestBatchMs=" + DeploymentLongestBatchMilliseconds.ToString("F1") + " steps=" + DeploymentStepCount);
        }

        private IEnumerable<object> RunDeploymentSteps(IEnumerable<object> steps)
        {
            using (IEnumerator<object> iterator = steps.GetEnumerator())
            {
                var timer = new System.Diagnostics.Stopwatch();
                var frameBudget = System.Diagnostics.Stopwatch.StartNew();
                while (true)
                {
                    timer.Restart();
                    bool more = iterator.MoveNext();
                    double milliseconds = timer.Elapsed.TotalMilliseconds;
                    DeploymentLongestStepMilliseconds = System.Math.Max(DeploymentLongestStepMilliseconds, milliseconds);
                    DeploymentStepCount++;
                    if (milliseconds > 50d) Debug.Log("DEPLOYMENT_STEP status=" + DeploymentStatus + " ms=" + milliseconds.ToString("F1"));
                    if (!more)
                    {
                        DeploymentLongestBatchMilliseconds = System.Math.Max(DeploymentLongestBatchMilliseconds, frameBudget.Elapsed.TotalMilliseconds);
                        yield break;
                    }
                    // Small geometry/pathfinding batches share an 8 ms budget;
                    // yielding every batch would take minutes at a capped frame rate.
                    if (iterator.Current != null || frameBudget.Elapsed.TotalMilliseconds >= 8d)
                    {
                        DeploymentLongestBatchMilliseconds = System.Math.Max(DeploymentLongestBatchMilliseconds, frameBudget.Elapsed.TotalMilliseconds);
                        yield return iterator.Current;
                        frameBudget.Restart();
                    }
                }
            }
        }

        private void SetDeploymentProgress(float value, string status)
        {
            DeploymentProgress = Mathf.Max(DeploymentProgress, value); DeploymentStatus = status;
        }

        public void StartMission(
            int difficultyLevel,
            WeaponType primary,
            WeaponType secondary,
            WeaponType tactical,
            MissionFaction faction)
        {
            Vector2? landingPoint = HasSelectedLandingPoint
                ? SelectedLandingPoint
                : (Vector2?)null;
            StartMission(
                difficultyLevel,
                primary,
                secondary,
                tactical,
                faction,
                landingPoint);
        }

        public void StartMission(
            int difficultyLevel,
            WeaponType primary,
            WeaponType secondary,
            WeaponType tactical,
            MissionFaction faction,
            Vector2? landingPoint)
        {
            CancelDeployment();
            SelectedDifficulty = Mathf.Clamp(difficultyLevel, 1, 5);
            SelectedPrimary = primary;
            SelectedSecondary = secondary;
            SelectedTactical = tactical;
            SelectedFaction = faction;
            CurrentDifficulty = GameContent.GetDifficulty(SelectedDifficulty);
            HasSelectedLandingPoint = landingPoint.HasValue;
            if (landingPoint.HasValue)
            {
                SelectedLandingPoint = landingPoint.Value;
            }

            DestroyWorldRoots();
            Time.timeScale = 1f;
            State = GameState.Playing;

            GameObject root = new GameObject("Generated Mission");
            root.transform.SetParent(transform, false);
            missionRoot = root.transform;

            MissionContext context = MissionBuilder.BuildMission(
                missionRoot,
                CurrentDifficulty,
                new WeaponLoadout
                {
                    Primary = primary,
                    Secondary = secondary,
                    Tactical = tactical
                },
                faction,
                this,
                landingPoint);
            Player = context.Player;
            Mission = context.Mission;
            missionContext = context;
            SelectedLandingPoint = new Vector2(
                Player.transform.position.x,
                Player.transform.position.z);
            HasSelectedLandingPoint = true;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            hud.ShowBanner(
                "行动开始：" + MissionOperation.Name(SelectedMissionType),
                3.2f);
        }

        public void PauseGame()
        {
            if (State != GameState.Playing)
            {
                return;
            }

            Mission?.Expedition?.CloseWorkbench();
            hud.ResetPauseMenu();
            if (Lan.InMission) LanPaused = true;
            else { State = GameState.Paused; Time.timeScale = 0f; }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void RedeployPlayer()
        {
            if (State != GameState.Defeat || missionContext == null) return;
            PlayerController oldPlayer = Player;
            WeaponLoadout loadout = oldPlayer.Loadout;
            bool tacticalUnlocked = oldPlayer.Weapon.TacticalUnlocked;
            oldPlayer.gameObject.SetActive(false);
            Physics.SyncTransforms();
            Vector3 spawn = MissionBuilder.FindRedeploymentSpawn(missionContext, CurrentDifficulty.Level,
                SelectedLandingPoint);
            Player = MissionBuilder.CreatePlayer(missionContext, loadout, spawn);
            if (tacticalUnlocked) Player.Weapon.UnlockTacticalWeapon();
            oldPlayer.Stratagem.TransferDeploymentTo(Player.Stratagem);
            Mission.RestorePlayerCallIns();
            Mission.Expedition?.RefreshModuleVisual();
            foreach (EnemyController enemy in EnemyController.Active)
                if (enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy) enemy.RebindPlayer(Player);
            Destroy(oldPlayer.gameObject);
            SelectedLandingPoint = new Vector2(spawn.x, spawn.z);
            State = GameState.Playing;
            Time.timeScale = 1f;
            hud.SetHazard(null);
            hud.SetDrowningProgress(false, 0f);
            hud.ShowBanner("增援已部署，任务进度保留", 2.5f);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void ResumeGame()
        {
            if (State != GameState.Paused && !LanPaused)
            {
                return;
            }

            LanPaused = false;
            hud.ResetPauseMenu();
            GameSettings.Save();
            State = GameState.Playing;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void CompleteMission()
        {
            if (State != GameState.Playing)
            {
                return;
            }

            bool completed = Mission == null || Mission.MainObjectiveComplete;
            Mission?.Expedition?.Settle(completed);
            hud.RefreshArchive();
            LanPaused = false;
            State = completed ? GameState.Victory : GameState.Evacuated;
            if (Lan.Hosting) Lan.PublishResult();
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void FailMission()
        {
            if (State != GameState.Playing)
            {
                return;
            }

            Mission?.Expedition?.OnDeath(Player != null ? Player.transform.position : Vector3.zero);
            State = GameState.Defeat;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void ReturnToMenu()
        {
            CancelDeployment();
            LanPaused = false;
            Lan?.Stop();
            hud.ResetPauseMenu();
            GameSettings.Save();
            DestroyWorldRoots();
            Time.timeScale = 1f;
            State = GameState.MainMenu;
            Player = null;
            Mission = null;

            GameObject root = new GameObject("Menu Diorama");
            root.transform.SetParent(transform, false);
            menuRoot = root.transform;
            MissionBuilder.BuildMenuScene(menuRoot);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public HudController Hud
        {
            get { return GameSettings.RemoteInput.HasValue ? null : hud; }
        }

        private void DestroyWorldRoots()
        {
            missionContext = null;
            if (missionRoot != null)
            {
                missionRoot.gameObject.SetActive(false);
                Destroy(missionRoot.gameObject);
                missionRoot = null;
            }

            if (menuRoot != null)
            {
                menuRoot.gameObject.SetActive(false);
                Destroy(menuRoot.gameObject);
                menuRoot = null;
            }
        }

        private void CancelDeployment()
        {
            if (deploymentRoutine == null) return;
            StopCoroutine(deploymentRoutine); deploymentRoutine = null;
        }
    }
}
