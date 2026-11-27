using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class StratagemSystem : MonoBehaviour
    {
        public const string SequenceDisplay = "↑ → ↓ ↓ ↓";
        public const string SupplySequenceDisplay = "↓ ↓ ↑ ↑";

        public bool IsEnteringSequence { get; private set; }
        public bool BeaconEquipped { get; private set; }
        public bool ExtractionBeaconAvailable { get; private set; }
        public Collider PlayerCollider { get { return player != null ? player.GetComponent<Collider>() : null; } }
        public int SequenceIndex { get; private set; }
        public StratagemType CurrentStratagem { get; private set; }
        public string ExtractionSequenceDisplay
        {
            get { return BuildSequenceDisplay(extractionSequence); }
        }
        public string CurrentSequenceDisplay
        {
            get {return BuildSequenceDisplay(GetSequence(CurrentStratagem));}
        }
        public float CooldownRemaining { get; private set; }
        internal EagleAirstrikeBeacon LanBeacon => activeBeacon;
        public float ActiveCountdown
        {
            get { return activeBeacon != null ? activeBeacon.Countdown : 0f; }
        }

        private readonly KeyCode[] eagleSequence =
        {
            KeyCode.UpArrow,
            KeyCode.RightArrow,
            KeyCode.DownArrow,
            KeyCode.DownArrow,
            KeyCode.DownArrow
        };
        private readonly KeyCode[] supplySequence =
        {
            KeyCode.DownArrow,
            KeyCode.DownArrow,
            KeyCode.UpArrow,
            KeyCode.UpArrow
        };
        private KeyCode[] tacticalSequence =
        {
            KeyCode.LeftArrow,
            KeyCode.DownArrow,
            KeyCode.RightArrow,
            KeyCode.UpArrow
        };
        private readonly KeyCode[] extractionSequence = new KeyCode[5];
        private KeyCode[] activeSequence;
        private readonly List<KeyCode> enteredDirections = new List<KeyCode>(8);
        private readonly List<StratagemType> matchingStratagems = new List<StratagemType>(4);
        private readonly List<StratagemType> equippedSupports = new List<StratagemType>();
        private readonly Dictionary<StratagemType,KeyCode[]> supportSequences = new Dictionary<StratagemType,KeyCode[]>();
        public IReadOnlyList<StratagemType> MatchingStratagems { get { return matchingStratagems; } }
        public string SelectedTacticalSequenceDisplay { get { return BuildSequenceDisplay(tacticalSequence); } }

        public string GetSequenceDisplay(StratagemType type)
        {
            return BuildSequenceDisplay(GetSequence(type));
        }

        public static string GetDisplayName(StratagemType type)
        {
            return SupportCatalog.Name(type);
        }
        public static string SequenceText(StratagemType type) {return BuildSequenceDisplay(SupportCatalog.Sequence(type));}

        private KeyCode[] GetSequence(StratagemType type)
        {
            switch (type)
            {
                case StratagemType.SupplyPod: return supplySequence;
                case StratagemType.TacticalWeapon: return tacticalSequence;
                case StratagemType.ExtractionBeacon: return extractionSequence;
                default: return supportSequences.TryGetValue(type,out var sequence) ? sequence : eagleSequence;
            }
        }

        private void RefreshMatchingStratagems()
        {
            matchingStratagems.Clear();
            foreach(StratagemType type in System.Enum.GetValues(typeof(StratagemType)))
            {
                if (type == StratagemType.ExtractionBeacon && !ExtractionBeaconAvailable) continue;
                if(type!=StratagemType.SupplyPod && type!=StratagemType.TacticalWeapon && type!=StratagemType.ExtractionBeacon
                    && !equippedSupports.Contains(type)) continue;
                KeyCode[] sequence = GetSequence(type);
                if (enteredDirections.Count > sequence.Length) continue;
                bool matches = true;
                for (int key = 0; key < enteredDirections.Count; key++)
                    matches &= enteredDirections[key] == sequence[key];
                if (matches) matchingStratagems.Add(type);
            }
        }

        private KeyCode[] ActiveSequence
        {
            get {return GetSequence(CurrentStratagem);}
        }

        private PlayerController player;
        private WeaponSystem weapon;
        private GameManager game;
        private Transform missionRoot;
        private Terrain terrain;
        private GameObject heldBeacon;
        private EagleAirstrikeBeacon activeBeacon;
        private bool ctrlHeldLastFrame;
        private StratagemType equippedPayload;
        private bool throwQueued;

        public void RestoreCooldown(float remaining)
        {
            CooldownRemaining = Mathf.Max(0f, remaining);
        }

        public void TransferDeploymentTo(StratagemSystem replacement)
        {
            replacement.CooldownRemaining = CooldownRemaining;
            if (activeBeacon == null) return;
            replacement.activeBeacon = activeBeacon;
            activeBeacon.RebindOwner(replacement);
            activeBeacon = null;
        }

        public void Initialize(
            PlayerController owner,
            Transform missionRootTransform,
            Terrain missionTerrain, IEnumerable<StratagemType> supports = null)
        {
            player = owner;
            game = GameManager.Instance;
            weapon = owner.Weapon;
            missionRoot = missionRootTransform;
            terrain = missionTerrain;
            tacticalSequence = GameContent.GetTacticalSequence(owner.Loadout.Tactical);
            equippedSupports.Clear();equippedSupports.AddRange(supports ?? game.SelectedSupports);
            foreach(StratagemType type in SupportCatalog.Offensive) supportSequences[type]=SupportCatalog.Sequence(type);
            CurrentStratagem=equippedSupports.Count>0 ? equippedSupports[0] : StratagemType.SupplyPod;
            RefreshMatchingStratagems();
        }

        private void Update()
        {
            if (player == null || player.LanReplica) return;
            using (player.OwnerInput()) TickStratagem();
        }
        private void TickStratagem()
        {
            if (player == null || game == null || game.State != GameState.Playing || !player.IsAlive)
            {
                return;
            }

            CooldownRemaining = Mathf.Max(0f, CooldownRemaining - Time.deltaTime);
            if (player.BlocksInput) return;
            if(player.IsHandThrowing) return;
            bool ctrlHeld = GameSettings.Held(GameAction.Stratagem);

            if (!IsEnteringSequence
                && !BeaconEquipped
                && (activeBeacon == null || ExtractionBeaconAvailable)
                && (CooldownRemaining <= 0f || ExtractionBeaconAvailable)
                && ctrlHeld
                && !ctrlHeldLastFrame)
            {
                IsEnteringSequence = true;
                SequenceIndex = 0;
                activeSequence = null;
                enteredDirections.Clear();
                RefreshMatchingStratagems();
            }

            if (IsEnteringSequence)
            {
                if (ctrlHeld)
                {
                    HandleSequenceInput();
                }
                else
                {
                    IsEnteringSequence = false;
                    SequenceIndex = 0;
                    enteredDirections.Clear();
                    RefreshMatchingStratagems();
                }
            }
            if (BeaconEquipped && GameSettings.Down(GameAction.Fire)) throwQueued = true;
            // Completed sequences reserve their payload; later cooldowns cannot lock them.
            // Queue clicks during a dive until the player recovers.
            if (BeaconEquipped && throwQueued && !player.IsDiving) ThrowBeacon();

            ctrlHeldLastFrame = ctrlHeld;
        }

        private void LateUpdate()
        {
            if (!BeaconEquipped || heldBeacon == null || !heldBeacon.activeSelf)
            {
                return;
            }
            if (player.Avatar != null)
            {
                heldBeacon.transform.localRotation = Quaternion.identity;
                return;
            }

            Vector3 target = player.GetAimTarget(70f);
            Vector3 direction = target - heldBeacon.transform.position;
            if (direction.sqrMagnitude > 0.01f)
            {
                heldBeacon.transform.rotation = Quaternion.LookRotation(
                    direction.normalized,
                    Vector3.up);
            }
        }

        private void HandleSequenceInput()
        {
            foreach (KeyCode direction in new[] { KeyCode.UpArrow, KeyCode.LeftArrow,
                KeyCode.DownArrow, KeyCode.RightArrow })
                if (IsSequenceKeyDown(direction)) { EnterDirection(direction); break; }
        }

        internal void EnterDirection(KeyCode direction)
        {
            enteredDirections.Add(direction);
            RefreshMatchingStratagems();
            SequenceIndex = enteredDirections.Count;
            if (matchingStratagems.Count == 0)
            {
                enteredDirections.Clear();
                SequenceIndex = 0;
                activeSequence = null;
                RefreshMatchingStratagems();
                if (game != null && game.Hud != null) game.Hud.ShowBanner("指令错误，请重新输入", 0.8f);
                return;
            }
            // Shared prefixes remain ambiguous in both logic and HUD until a differing key arrives.
            if (matchingStratagems.Count == 1)
            {
                CurrentStratagem = matchingStratagems[0];
                activeSequence = GetSequence(CurrentStratagem);
                if (SequenceIndex == activeSequence.Length)
                {
                    CompleteSequence();
                    enteredDirections.Clear();
                }
            }
        }

        private static bool IsSequenceKeyDown(KeyCode expected)
        {
            if (GameSettings.RemoteInput.HasValue)
                return GameSettings.RemoteInput.Value.Direction(expected, expected == KeyCode.UpArrow ? GameAction.Forward
                    : expected == KeyCode.DownArrow ? GameAction.Backward : expected == KeyCode.LeftArrow ? GameAction.Left : GameAction.Right);
            return Input.GetKeyDown(expected)
                || Input.GetKeyDown(GetWasdEquivalent(expected));
        }

        private static KeyCode GetWasdEquivalent(KeyCode arrow)
        {
            switch (arrow)
            {
                case KeyCode.UpArrow:
                    return GameSettings.Binding(GameAction.Forward);
                case KeyCode.RightArrow:
                    return GameSettings.Binding(GameAction.Right);
                case KeyCode.DownArrow:
                    return GameSettings.Binding(GameAction.Backward);
                default:
                    return GameSettings.Binding(GameAction.Left);
            }
        }

        public void EnableExtractionBeacon()
        {
            // A completed code must not consume the prefix of another available call-in.
            for (int attempt = 0; attempt < 32; attempt++)
            {
                for (int i = 0; i < extractionSequence.Length; i++)
                    extractionSequence[i] = GetRandomDirection();
                bool conflict=HasPrefixConflict(extractionSequence,supplySequence) || HasPrefixConflict(extractionSequence,tacticalSequence);
                foreach(StratagemType type in equippedSupports) conflict|=HasPrefixConflict(extractionSequence,GetSequence(type));
                if(!conflict) break;
                if (attempt == 31)
                    for (int i = 0; i < extractionSequence.Length; i++) extractionSequence[i] = KeyCode.UpArrow;
            }

            ExtractionBeaconAvailable = true;
            CooldownRemaining = 0f;
            IsEnteringSequence = false;
            enteredDirections.Clear();
            // Extraction becoming available must preserve a supply beacon already in the hand.
            if (!BeaconEquipped)
            {
                SequenceIndex = 0;
                activeSequence = null;
                CurrentStratagem = StratagemType.ExtractionBeacon;
            }
            RefreshMatchingStratagems();

            if (game.Hud != null)
            {
                game.Hud.ShowBanner(
                    "撤离指令  Ctrl + " + ExtractionSequenceDisplay,
                    6f);
            }
        }

        private static bool HasPrefixConflict(KeyCode[] first, KeyCode[] second)
        {
            for (int i = 0; i < Mathf.Min(first.Length, second.Length); i++)
                if (first[i] != second[i]) return false;
            return true;
        }

        private static KeyCode GetRandomDirection()
        {
            switch (Random.Range(0, 4))
            {
                case 0:
                    return KeyCode.UpArrow;
                case 1:
                    return KeyCode.RightArrow;
                case 2:
                    return KeyCode.DownArrow;
                default:
                    return KeyCode.LeftArrow;
            }
        }

        private static string BuildSequenceDisplay(KeyCode[] sequence)
        {
            if (sequence == null || sequence.Length == 0)
            {
                return string.Empty;
            }

            string result = string.Empty;
            for (int i = 0; i < sequence.Length; i++)
            {
                if (i > 0)
                {
                    result += " ";
                }

                switch (sequence[i])
                {
                    case KeyCode.UpArrow:
                        result += "W";
                        break;
                    case KeyCode.RightArrow:
                        result += "D";
                        break;
                    case KeyCode.DownArrow:
                        result += "S";
                        break;
                    default:
                        result += "A";
                        break;
                }
            }
            return result;
        }

        private void CompleteSequence()
        {
            bool extraction = CurrentStratagem == StratagemType.ExtractionBeacon;
            if (extraction)
            {
                ExtractionBeaconAvailable = false;
            }
            IsEnteringSequence = false;
            BeaconEquipped = true;
            equippedPayload = CurrentStratagem;
            throwQueued = false;
            SequenceIndex = activeSequence != null
                ? activeSequence.Length
                : ActiveSequence.Length;
            if (weapon != null)
            {
                weapon.SetStratagemMode(true);
            }
            player.SetStratagemEquipped(true);
            CreateHeldBeacon();
            if (game.Hud != null)
            {
                string readyText;
                switch (CurrentStratagem)
                {
                    case StratagemType.SupplyPod:
                        readyText = "补给仓已就绪  |  左键投掷信标";
                        break;
                    case StratagemType.TacticalWeapon:
                        readyText = "战术武器仓已就绪  |  左键投掷信标";
                        break;
                    default:
                        readyText = SupportCatalog.Name(CurrentStratagem) + "已就绪  |  左键投掷信标";
                        break;
                }
                if (extraction)
                {
                    readyText = "撤离信标已就绪  |  左键投掷";
                }
                game.Hud.ShowBanner(readyText, 2.6f);
            }
        }

        private void ThrowBeacon()
        {
            if (!BeaconEquipped || player == null || player.IsDiving) return;
            player.BeginHandThrow(heldBeacon.transform,ReleaseBeacon);
        }

        private void ReleaseBeacon(Vector3 origin)
        {
            Vector3 launchVelocity = weapon != null ? weapon.GetThrowLaunchVelocity()
                : player.GetAimRay().direction * 16f;
            EagleAirstrikeBeacon thrown = EagleAirstrikeBeacon.Throw(
                missionRoot, origin, launchVelocity, this, terrain, equippedPayload);
            activeBeacon = thrown;
            BeaconEquipped = false;
            throwQueued = false;
            player.SetStratagemEquipped(false);
            if (weapon != null)
            {
                weapon.SetStratagemMode(false);
            }
            if (heldBeacon != null)
            {
                heldBeacon.SetActive(false);
            }

            if (game.Hud != null)
            {
                game.Hud.ShowBanner("信标已投出，等待落地", 1.8f);
            }
        }

        private void CreateHeldBeacon()
        {
            if (heldBeacon == null)
            {
                heldBeacon = new GameObject("Eagle Stratagem Beacon");
                heldBeacon.transform.SetParent(player.WeaponMount, false);
                Material glow = RuntimeAssets.GetMaterial(
                    CurrentStratagem == StratagemType.ExtractionBeacon
                        ? "extraction_beacon_glow"
                        : "stratagem_beacon_glow",
                    CurrentStratagem == StratagemType.ExtractionBeacon
                        ? new Color(0.3f, 1f, 0.42f)
                        : new Color(0.1f, 0.75f, 1f),
                    0f,
                    0.65f,
                    5f);
                GameObject heldOrb = RuntimeAssets.Primitive(
                    "Beacon Orb",
                    PrimitiveType.Sphere,
                    heldBeacon.transform,
                    Vector3.zero,
                    Vector3.one * 0.21f,
                    glow);
                Light light = heldOrb.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 2.2f;
                light.intensity = 1.2f;
                light.color = CurrentStratagem == StratagemType.ExtractionBeacon
                    ? new Color(0.3f, 1f, 0.42f)
                    : new Color(0.15f, 0.8f, 1f);
            }

            heldBeacon.transform.localPosition = new Vector3(0.02f, -0.04f, 0.06f);
            heldBeacon.transform.localRotation = Quaternion.identity;
            heldBeacon.SetActive(true);
        }

        public void NotifyBeaconDestroyed(EagleAirstrikeBeacon beacon, bool strikeCompleted)
        {
            // Ignore a previous beacon finishing during a different deployment.
            if (beacon == null || activeBeacon != beacon) return;
            activeBeacon = null;
            if (beacon.PayloadType == StratagemType.ExtractionBeacon) return;

            CooldownRemaining = strikeCompleted ? beacon.PayloadType==StratagemType.SupplyPod || beacon.PayloadType==StratagemType.TacticalWeapon
                ? 22f : SupportCatalog.Cooldown(beacon.PayloadType) : 8f;
            if (strikeCompleted && game != null && game.Hud != null)
            {
                string completionText;
                switch (beacon.PayloadType)
                {
                    case StratagemType.SupplyPod:
                        completionText = "补给仓已投放";
                        break;
                    case StratagemType.TacticalWeapon:
                        completionText = "战术武器仓已投放";
                        break;
                    default:
                        completionText = SupportCatalog.Name(beacon.PayloadType)+"完成";
                        break;
                }
                game.Hud.ShowBanner(completionText + "  |  战备冷却 "+Mathf.CeilToInt(CooldownRemaining)+" 秒", 2.2f);
            }
        }

        public void NotifyBeaconLanded(EagleAirstrikeBeacon beacon)
        {
            if (beacon != null
                && beacon.PayloadType == StratagemType.ExtractionBeacon
                && game != null
                && game.Mission != null)
            {
                game.Mission.NotifyExtractionBeaconLanded(beacon);
                return;
            }

            // Do not replace the current deployment with an old landing callback.
            if (activeBeacon == null) activeBeacon = beacon;
        }
    }

    [DisallowMultipleComponent]
    public sealed class EagleAirstrikeBeacon : MonoBehaviour
    {
        public float Countdown { get; private set; }
        public StratagemType PayloadType { get; private set; }

        private Rigidbody body;
        private SphereCollider sphereCollider;
        private Light beaconLight;
        private Material glowMaterial;
        private StratagemSystem owner;
        private Terrain terrain;
        private bool landed;
        private bool strikeStarted;
        private Vector3 strikeHeading;

        public void RebindOwner(StratagemSystem replacement)
        {
            owner = replacement;
            if (sphereCollider != null && replacement.PlayerCollider != null)
                Physics.IgnoreCollision(sphereCollider, replacement.PlayerCollider, true);
        }

        public static EagleAirstrikeBeacon Throw(
            Transform parent,
            Vector3 origin,
            Vector3 launchVelocity,
            StratagemSystem owner,
            Terrain terrain,
            StratagemType stratagemType)
        {
            GameObject root = new GameObject("Eagle Airstrike Beacon");
            root.transform.SetParent(parent, false);
            root.transform.position = origin;

            SphereCollider collider = root.AddComponent<SphereCollider>();
            collider.radius = 0.09f;
            Rigidbody rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.mass = 0.7f;
            rigidbody.drag = 0.08f;
            rigidbody.angularDrag = 0.4f;
            rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rigidbody.velocity = launchVelocity;
            rigidbody.angularVelocity = Random.onUnitSphere * 7f;
            if (owner.PlayerCollider != null) Physics.IgnoreCollision(collider, owner.PlayerCollider, true);

            bool extraction = stratagemType == StratagemType.ExtractionBeacon;
            Color beaconColor = extraction
                ? new Color(0.3f, 1f, 0.42f)
                : new Color(0.1f, 0.72f, 1f);
            Material glowMaterial = RuntimeAssets.GetMaterial(
                extraction ? "extraction_beacon_glow" : "eagle_beacon_glow",
                beaconColor,
                0f,
                0.68f,
                5f);
            GameObject orb = RuntimeAssets.Primitive(
                "Beacon Orb",
                PrimitiveType.Sphere,
                root.transform,
                Vector3.zero,
                Vector3.one * 0.24f,
                glowMaterial);
            Light light = orb.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = beaconColor;
            light.range = 5f;
            light.intensity = 1.8f;

            EagleAirstrikeBeacon beacon = root.AddComponent<EagleAirstrikeBeacon>();
            Vector3 heading=launchVelocity;heading.y=0f;
            beacon.strikeHeading=heading.sqrMagnitude>.01f ? heading.normalized : Vector3.forward;
            beacon.body = rigidbody;
            beacon.sphereCollider = collider;
            beacon.beaconLight = light;
            beacon.glowMaterial = glowMaterial;
            beacon.owner = owner;
            beacon.terrain = terrain;
            beacon.PayloadType = stratagemType;
            return beacon;
        }

        private void Update()
        {
            if (!landed)
            {
                transform.Rotate(160f * Time.deltaTime, 220f * Time.deltaTime, 90f * Time.deltaTime, Space.Self);
                return;
            }

            Countdown -= Time.deltaTime;
            float pulse = 1.5f + Mathf.Sin(Time.time * 10f) * 1f;
            if (beaconLight != null)
            {
                beaconLight.intensity = pulse;
            }
            if (glowMaterial != null)
            {
                glowMaterial.SetColor(
                    "_EmissionColor",
                    (PayloadType == StratagemType.ExtractionBeacon
                        ? new Color(0.3f, 1f, 0.42f)
                        : new Color(0.12f, 0.76f, 1f)) * pulse);
            }

            if (PayloadType == StratagemType.ExtractionBeacon)
            {
                return;
            }

            if (Countdown <= 0f && !strikeStarted)
            {
                strikeStarted = true;
                StartCoroutine(RunPayload());
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (landed)
            {
                return;
            }

            landed = true;
            Countdown = PayloadType != StratagemType.SupplyPod && PayloadType != StratagemType.TacticalWeapon && PayloadType != StratagemType.ExtractionBeacon
                ? 7f
                : PayloadType == StratagemType.ExtractionBeacon ? 0f : 5f;
            body.velocity = Vector3.zero;
            body.isKinematic = true;
            sphereCollider.enabled = false;
            Vector3 position = transform.position;
            position.y = MissionBuilder.GetSurfaceHeight(terrain, position.x, position.z) + 0.16f;
            transform.position = position;
            transform.rotation = Quaternion.LookRotation(strikeHeading);
            if (owner != null)
            {
                owner.NotifyBeaconLanded(this);
            }
            if (GameManager.Instance != null && GameManager.Instance.Hud != null)
            {
                if (PayloadType == StratagemType.ExtractionBeacon)
                {
                    GameManager.Instance.Hud.ShowBanner(
                        GameManager.Instance.Mission!=null && GameManager.Instance.Mission.Frontier!=null
                            ? "撤离信标已落地 · 守住撤离区等待接应" : "撤离信标已落地  |  靠近后按住 E 3 秒",
                        3f);
                    return;
                }
                GameManager.Instance.Hud.ShowBanner(
                    "信标已落地  |  "+SupportCatalog.Name(PayloadType)+"  "+Countdown+" 秒",
                    2.2f);
            }
        }

        private IEnumerator RunPayload()
        {
            if (PayloadType == StratagemType.ExtractionBeacon)
            {
                yield break;
            }

            if (PayloadType == StratagemType.SupplyPod)
            {
                SupplyPod.Spawn(transform.parent, transform.position + Vector3.up * 0.5f, owner);
                yield return new WaitForSeconds(4.2f);
                if (owner != null)
                {
                    owner.NotifyBeaconDestroyed(this, true);
                }
                Destroy(gameObject);
                yield break;
            }

            if (PayloadType == StratagemType.TacticalWeapon)
            {
                TacticalWeaponPod.Spawn(
                    transform.parent,
                    transform.position + Vector3.up * 0.5f,
                    owner);
                yield return new WaitForSeconds(4.2f);
                if (owner != null)
                {
                    owner.NotifyBeaconDestroyed(this, true);
                }
                Destroy(gameObject);
                yield break;
            }

            if(PayloadType!=StratagemType.EagleAirstrike)
            {
                yield return SupportStrike.Execute(PayloadType,transform.parent,transform.position,strikeHeading,terrain);
                if(owner!=null) owner.NotifyBeaconDestroyed(this,true);
                Destroy(gameObject);yield break;
            }
            SupportFlyover.Spawn(transform.parent,transform.position,strikeHeading);
            Vector3 lateral = Vector3.Cross(Vector3.up, strikeHeading).normalized;
            if (lateral.sqrMagnitude < 0.01f)
            {
                lateral = Vector3.right;
            }

            for (int i = 0; i < 7; i++)
            {
                float offset = (i - 3f) * 5.2f;
                Vector3 target = transform.position + lateral * offset;
                target.y = MissionBuilder.GetSurfaceHeight(terrain, target.x, target.z) + 0.18f;
                EagleBomb.Spawn(transform.parent, target);
                yield return new WaitForSeconds(0.13f);
            }

            yield return new WaitForSeconds(2.4f);
            if (owner != null)
            {
                owner.NotifyBeaconDestroyed(this, true);
            }
            Destroy(gameObject);
        }
    }

    [DisallowMultipleComponent]
    public sealed class EagleBomb : MonoBehaviour
    {
        private float blastRadius = 7f;
        private float blastDamage = 760f;
        private bool leavesFire;

        private Vector3 target;
        private Material material;

        public static void Spawn(Transform parent, Vector3 target)
        {Spawn(parent,target,7f,760f);}
        public static void Spawn(Transform parent,Vector3 target,float radius,float damage,bool fire=false,bool heavy=false)
        {
            GameObject root = new GameObject("Eagle Bomb");
            root.transform.SetParent(parent, false);
            root.transform.position = target + Vector3.up * 52f;
            Material material = RuntimeAssets.GetMaterial(
                "eagle_bomb",
                new Color(0.12f, 0.13f, 0.12f),
                0.76f,
                0.45f);
            SupportModels.Attach(root.transform,"SupportBomb");
            root.transform.rotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);
            Light light = root.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.2f, 0.03f);
            light.range = 8f;
            light.intensity = 2f;

            EagleBomb bomb = root.AddComponent<EagleBomb>();
            bomb.target = target;
            bomb.material = material;
            bomb.blastRadius=radius;bomb.blastDamage=damage;bomb.leavesFire=fire;
            if(heavy) root.transform.localScale=Vector3.one*2.5f;
            light.shadows=LightShadows.None;light.range=4f;light.intensity=.8f;
        }

        private void Update()
        {
            if(GameManager.Instance==null || GameManager.Instance.State!=GameState.Playing) return;
            transform.position = Vector3.MoveTowards(
                transform.position,
                target,
                58f * Time.deltaTime);
            if (Vector3.Distance(transform.position, target) < 0.25f)
            {
                Explode();
            }
        }

        private void Explode()
        {
            RuntimeEffects.Explosion(transform.position, new Color(1f, 0.42f, 0.04f), Mathf.Min(12f,blastRadius*.75f));
            RuntimeEffects.Explosion(
                transform.position + Vector3.up * 0.6f,
                new Color(0.22f, 0.25f, 0.2f),
                Mathf.Min(9f,blastRadius*.55f));
            if(leavesFire) AreaHazard.Spawn(transform.parent,transform.position,AreaHazardType.Fire,7f,12f);
            DestructibleCover.DamageBlast(transform.parent,transform.position,blastRadius,blastDamage);

            EnemyController[] enemies = EnemyController.Active.ToArray();
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyController enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                Vector3 offset = enemy.Position + Vector3.up * 0.6f - transform.position;
                float distance = offset.magnitude;
                if (distance > blastRadius)
                {
                    continue;
                }

                float falloff = Mathf.Lerp(1f, 0.32f, distance / blastRadius);
                enemy.TakeDamage(
                    blastDamage * falloff,
                    enemy.Position + Vector3.up * 0.6f,
                    offset.normalized,
                    ArmorClass.Heavy);
            }

            for (int i = NestObjective.Active.Count - 1; i >= 0; i--)
            {
                NestObjective nest = NestObjective.Active[i];
                if (nest != null)
                {
                    nest.TryDestroyByExplosion(
                        transform.position,
                        blastRadius*.93f,
                        blastDamage);
                }
            }

            var game = GameManager.Instance;
            if (game != null)
            {
                game.Lan.BroadcastEffect(4,0,transform.position,new Vector3(Mathf.Clamp(blastRadius*.55f,.5f,8f),0f,0f));
                if (game.Lan.Hosting) foreach (var player in game.Lan.Soldiers) DamagePlayer(player);
                else DamagePlayer(game.Player);
            }
            Destroy(gameObject);
        }
        private void DamagePlayer(PlayerController player)
        {
            if (player == null || !player.IsAlive || player.IsDiving) return;
            float distance = Vector3.Distance(player.transform.position + Vector3.up,transform.position);
            float radius = blastRadius * .52f;
            if (distance < radius) player.TakeDamage(Mathf.Lerp(blastRadius > 12f ? 95f : 48f,8f,distance/radius));
        }
    }

    [DisallowMultipleComponent]
    public sealed class SupplyPod : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<SupplyPod> Active =
            new System.Collections.Generic.List<SupplyPod>();

        public bool IsLanded { get { return landed; } }
        public bool IsDepleted { get { return remainingUses <= 0; } }
        public int RemainingUses { get { return remainingUses; } }

        private Vector3 target;
        private StratagemSystem owner;
        private bool landed;
        private float thrusterTimer;
        private float interactionProgress;
        private int remainingUses = 3;

        public static void Spawn(
            Transform parent,
            Vector3 target,
            StratagemSystem owner)
        {
            GameObject root = new GameObject("Resupply Pod");
            root.transform.SetParent(parent, false);
            root.transform.position = target + Vector3.up * 42f;

            Material hull = RuntimeAssets.GetMaterial(
                "supply_pod_hull",
                new Color(0.2f, 0.24f, 0.22f),
                0.68f,
                0.46f);
            Material dark = RuntimeAssets.GetMaterial(
                "supply_pod_dark",
                new Color(0.07f, 0.085f, 0.08f),
                0.76f,
                0.4f);
            Material glow = RuntimeAssets.GetMaterial(
                "supply_pod_glow",
                new Color(0.3f, 0.9f, 0.35f),
                0f,
                0.6f,
                3f);

            RuntimeAssets.Primitive(
                "Pod Body",
                PrimitiveType.Cylinder,
                root.transform,
                Vector3.zero,
                new Vector3(1.1f, 1.15f, 1.1f),
                hull);
            RuntimeAssets.Primitive(
                "Pod Base",
                PrimitiveType.Cylinder,
                root.transform,
                new Vector3(0f, -1.12f, 0f),
                new Vector3(1.35f, 0.12f, 1.35f),
                dark);
            Light light = RuntimeAssets.Primitive(
                "Pod Beacon",
                PrimitiveType.Sphere,
                root.transform,
                new Vector3(0f, 1.3f, 0f),
                Vector3.one * 0.18f,
                glow).AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.3f, 0.9f, 0.35f);
            light.range = 7f;
            light.intensity = 1.8f;

            SupplyPod pod = root.AddComponent<SupplyPod>();
            pod.target = target;
            pod.owner = owner;
        }

        private void Awake()
        {
            Active.Add(this);
        }

        private void OnDestroy()
        {
            Active.Remove(this);
        }

        private void Update()
        {
            if (landed)
            {
                return;
            }

            transform.position = Vector3.MoveTowards(
                transform.position,
                target,
                27f * Time.deltaTime);
            transform.Rotate(0f, 26f * Time.deltaTime, 0f, Space.Self);
            thrusterTimer -= Time.deltaTime;
            if (thrusterTimer <= 0f)
            {
                thrusterTimer = 0.07f;
                RuntimeEffects.DashTrail(
                    transform.position - Vector3.up * 1.2f,
                    new Color(0.28f, 0.82f, 0.32f),
                    0.42f);
            }

            if (Vector3.Distance(transform.position, target) < 0.2f)
            {
                Land();
            }
        }

        private void Land()
        {
            landed = true;
            transform.position = target;
            RuntimeEffects.Explosion(
                transform.position,
                new Color(0.34f, 0.78f, 0.35f),
                2.2f);

            BoxCollider collider = gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.5f, 0f);
            collider.size = new Vector3(1.5f, 2.6f, 1.5f);

            if (GameManager.Instance != null && GameManager.Instance.Hud != null)
            {
                GameManager.Instance.Hud.ShowBanner("补给仓已降落  |  靠近后按住 E 补给", 2.4f);
            }
        }

        public bool TickInteraction(
            float deltaTime,
            bool holdingInteract,
            PlayerController player)
        {
            if (!landed || IsDepleted)
            {
                interactionProgress = 0f;
                return false;
            }

            if (!holdingInteract)
            {
                interactionProgress = Mathf.Max(
                    0f,
                    interactionProgress - deltaTime * 0.8f);
                return true;
            }

            interactionProgress += deltaTime / 1.15f;
            if (interactionProgress < 1f)
            {
                return true;
            }

            interactionProgress = 0f;
            remainingUses--;
            player.Resupply();
            if (GameManager.Instance != null && GameManager.Instance.Hud != null)
            {
                GameManager.Instance.Hud.ShowBanner(
                    "补给完成  |  剩余使用次数 " + Mathf.Max(0, remainingUses),
                    2f);
            }
            return true;
        }

        public float InteractionProgress
        {
            get { return interactionProgress; }
        }
    }

    [DisallowMultipleComponent]
    public sealed class TacticalWeaponPod : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<TacticalWeaponPod> Active =
            new System.Collections.Generic.List<TacticalWeaponPod>();

        public bool IsLanded { get { return landed; } }
        public bool IsCollected { get { return collected; } }
        public float InteractionProgress { get { return interactionProgress; } }

        private Vector3 target;
        private StratagemSystem owner;
        private bool landed;
        private bool collected;
        private float thrusterTimer;
        private float interactionProgress;

        public static void Spawn(
            Transform parent,
            Vector3 target,
            StratagemSystem owner)
        {
            GameObject root = new GameObject("Tactical Weapon Pod");
            root.transform.SetParent(parent, false);
            root.transform.position = target + Vector3.up * 42f;

            Material hull = RuntimeAssets.GetMaterial(
                "weapon_pod_hull",
                new Color(0.22f, 0.25f, 0.26f),
                0.72f,
                0.5f);
            Material dark = RuntimeAssets.GetMaterial(
                "weapon_pod_dark",
                new Color(0.07f, 0.085f, 0.09f),
                0.78f,
                0.42f);
            Material glow = RuntimeAssets.GetMaterial(
                "weapon_pod_glow",
                new Color(0.18f, 0.72f, 1f),
                0f,
                0.6f,
                3.4f);

            RuntimeAssets.Primitive(
                "Pod Body",
                PrimitiveType.Cylinder,
                root.transform,
                Vector3.zero,
                new Vector3(1.15f, 1.1f, 1.15f),
                hull);
            RuntimeAssets.Primitive(
                "Pod Base",
                PrimitiveType.Cylinder,
                root.transform,
                new Vector3(0f, -1.08f, 0f),
                new Vector3(1.4f, 0.12f, 1.4f),
                dark);
            RuntimeAssets.Primitive(
                "Weapon Rack",
                PrimitiveType.Cube,
                root.transform,
                new Vector3(0f, 0.15f, 1.08f),
                new Vector3(1.0f, 0.18f, 0.35f),
                dark);
            Light light = RuntimeAssets.Primitive(
                "Pod Beacon",
                PrimitiveType.Sphere,
                root.transform,
                new Vector3(0f, 1.28f, 0f),
                Vector3.one * 0.18f,
                glow).AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.18f, 0.72f, 1f);
            light.range = 8f;
            light.intensity = 1.9f;

            TacticalWeaponPod pod = root.AddComponent<TacticalWeaponPod>();
            pod.target = target;
            pod.owner = owner;
            Material caution = RuntimeAssets.GetMaterial("pod_caution", new Color(.84f,.61f,.12f), .35f, .32f);
            for (int side = -1; side <= 1; side += 2)
            {
                RuntimeAssets.Primitive("Pod armour door", PrimitiveType.Cube, root.transform,
                    new Vector3(side*.66f,.12f,.2f), new Vector3(.13f,1.8f,.75f), hull);
                RuntimeAssets.Primitive("Hydraulic door brace", PrimitiveType.Cylinder, root.transform,
                    new Vector3(side*.69f,.2f,-.22f), new Vector3(.08f,.7f,.08f), dark);
                for (int stripe=0; stripe<4; stripe++)
                    RuntimeAssets.Primitive("Door warning stripe", PrimitiveType.Cube, root.transform,
                        new Vector3(side*.74f,-.6f+stripe*.36f,.28f), new Vector3(.025f,.11f,.6f), caution)
                        .transform.localRotation=Quaternion.Euler(18f,0,0);
            }
            RuntimeAssets.Primitive("Weapon inventory screen", PrimitiveType.Cube, root.transform,
                new Vector3(0,.75f,.58f), new Vector3(.37f,.22f,.04f), glow);
            if (GameManager.Instance != null && WeaponModelAsset.TryBuild(root.transform,
                GameManager.Instance.SelectedTactical, out GameObject display, out Transform magazine,
                out Transform bolt, out Transform muzzle))
            {
                display.name="Pod weapon preview";
                display.transform.localPosition=new Vector3(0,.28f,.72f);
                display.transform.localRotation=Quaternion.Euler(0,90f,-12f);
                display.transform.localScale=Vector3.one*.72f;
            }
        }

        private void Awake()
        {
            Active.Add(this);
        }

        private void OnDestroy()
        {
            Active.Remove(this);
        }

        private void Update()
        {
            if (landed)
            {
                return;
            }

            transform.position = Vector3.MoveTowards(
                transform.position,
                target,
                25f * Time.deltaTime);
            transform.Rotate(0f, -24f * Time.deltaTime, 0f, Space.Self);
            thrusterTimer -= Time.deltaTime;
            if (thrusterTimer <= 0f)
            {
                thrusterTimer = 0.075f;
                RuntimeEffects.DashTrail(
                    transform.position - Vector3.up * 1.2f,
                    new Color(0.2f, 0.7f, 1f),
                    0.44f);
            }

            if (Vector3.Distance(transform.position, target) < 0.2f)
            {
                Land();
            }
        }

        private void Land()
        {
            landed = true;
            transform.position = target;
            RuntimeEffects.Explosion(
                transform.position,
                new Color(0.2f, 0.72f, 1f),
                2.1f);
            BoxCollider collider = gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.45f, 0f);
            collider.size = new Vector3(1.6f, 2.5f, 1.6f);
            if (GameManager.Instance != null && GameManager.Instance.Hud != null)
            {
                GameManager.Instance.Hud.ShowBanner(
                    "战术武器仓已降落  |  靠近后按住 E 获取武器",
                    2.4f);
            }
        }

        public bool TickInteraction(
            float deltaTime,
            bool holdingInteract,
            PlayerController player)
        {
            if (!landed || collected)
            {
                interactionProgress = 0f;
                return false;
            }

            if (!holdingInteract)
            {
                interactionProgress = Mathf.Max(
                    0f,
                    interactionProgress - deltaTime * 0.9f);
                return true;
            }

            interactionProgress += deltaTime / 1.25f;
            if (interactionProgress < 1f)
            {
                return true;
            }

            collected = true;
            player.GrantTacticalWeapon();
            if (GameManager.Instance != null && GameManager.Instance.Hud != null)
            {
                GameManager.Instance.Hud.ShowBanner(
                    "已获取所选战术武器  |  按 3 装备",
                    2.4f);
            }
            Destroy(gameObject, 0.5f);
            return true;
        }
    }
}
