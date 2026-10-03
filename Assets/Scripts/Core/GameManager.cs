using UnityEngine;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public GameState State { get; private set; }
        public DifficultySpec CurrentDifficulty { get; private set; }
        public PlayerController Player { get; private set; }
        public MissionManager Mission { get; private set; }
        public int SelectedDifficulty = 1;
        public WeaponType SelectedPrimary = WeaponType.PrimaryLiberator;
        public WeaponType SelectedSecondary = WeaponType.SecondaryPeacemaker;
        public WeaponType SelectedTactical = WeaponType.TacticalMachineGun;
        public MissionFaction SelectedFaction = MissionFaction.Terminids;
        public float NormalSensitivity = 0.55f;
        public float AimSensitivity = 0.35f;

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

        public string ObjectiveText
        {
            get
            {
                if (Mission == null)
                {
                    return string.Empty;
                }

                return Mission.ObjectiveText;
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
            hud = gameObject.AddComponent<HudController>();
            hud.Initialize(this);
            ReturnToMenu();
        }

        private void Update()
        {
            if (State == GameState.Playing && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (State == GameState.Playing)
                {
                    PauseGame();
                }
                else if (State == GameState.Paused)
                {
                    ResumeGame();
                }
                else if (State == GameState.LoadoutMenu)
                {
                    BackToMainMenu();
                }
            }
        }

        public void OpenLoadoutMenu()
        {
            if (State != GameState.MainMenu)
            {
                return;
            }

            State = GameState.LoadoutMenu;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void BackToMainMenu()
        {
            if (State != GameState.LoadoutMenu)
            {
                return;
            }

            State = GameState.MainMenu;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void StartMission(
            int difficultyLevel,
            WeaponType primary,
            WeaponType secondary,
            WeaponType tactical,
            MissionFaction faction)
        {
            SelectedDifficulty = Mathf.Clamp(difficultyLevel, 1, 5);
            SelectedPrimary = primary;
            SelectedSecondary = secondary;
            SelectedTactical = tactical;
            SelectedFaction = faction;
            CurrentDifficulty = GameContent.GetDifficulty(SelectedDifficulty);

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
                this);
            Player = context.Player;
            Mission = context.Mission;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            hud.ShowBanner(
                "行动开始：摧毁" + GameContent.GetObjectiveName(faction),
                3.2f);
        }

        public void PauseGame()
        {
            if (State != GameState.Playing)
            {
                return;
            }

            State = GameState.Paused;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void ResumeGame()
        {
            if (State != GameState.Paused)
            {
                return;
            }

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

            State = GameState.Victory;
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

            State = GameState.Defeat;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void ReturnToMenu()
        {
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
            get { return hud; }
        }

        private void DestroyWorldRoots()
        {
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
    }
}
