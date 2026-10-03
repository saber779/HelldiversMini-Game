using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed class PlayerController : MonoBehaviour
    {
        public const float DiveLaunchAngleDegrees = 40f;

        public float MaxHealth = 100f;
        public float MaxArmor = 100f;
        public float MaxStamina = 100f;

        public float Health { get; private set; }
        public float Armor { get; private set; }
        public float Stamina { get; private set; }
        public Camera Camera { get; private set; }
        public WeaponSystem Weapon { get; private set; }
        public StratagemSystem Stratagem { get; private set; }
        public WeaponLoadout Loadout { get; private set; }
        public Transform WeaponMount { get; private set; }
        public bool IsAlive { get { return Health > 0f; } }
        public bool IsRunning { get; private set; }
        public bool IsDiving { get; private set; }
        public bool IsDiveLanding { get; private set; }
        public bool IsAiming { get; private set; }
        public bool StratagemEquipped { get; private set; }
        public float LastDiveHorizontalSpeed { get; private set; }
        public float DiveVisualPitch { get; private set; }

        private GameManager game;
        private CharacterController controller;
        private PlayerAvatar avatar;
        private Transform cameraPivot;
        private Transform visualRoot;
        private Transform leftLeg;
        private Transform rightLeg;
        private Transform leftArm;
        private Transform rightArm;
        private Vector3 leftLegBase;
        private Vector3 rightLegBase;
        private Vector3 leftArmBase;
        private Vector3 rightArmBase;
        private float pitch;
        private float verticalVelocity;
        private Vector3 horizontalVelocity;
        private float movementTime;
        private float visualBob;
        private float recoilPitch;
        private float recoilReturnSpeed;
        private Vector3 cameraPositionVelocity;
        private float diveTimer;
        private float diveLandTimer;
        private float diveCooldown;
        private float diveHorizontalSpeed;
        private float diveVerticalSpeed;
        private float diveGravityMultiplier;
        private Vector3 diveDirection;
        private float waterSubmergedTime;
        private float drowningProgress;
        private DrowningEffect drowningEffect;
        private float groundedGraceTimer;
        private float diveInputBuffer;
        private float nextWaterRippleTime;
        private Vector3 lastWaterRipplePosition;
        private int stimCharges = 3;

        public void Initialize(
            GameManager manager,
            CharacterController characterController,
            WeaponSystem weaponSystem,
            Vector3 spawnPosition,
            WeaponLoadout loadout)
        {
            game = manager;
            controller = characterController;
            Weapon = weaponSystem;
            Loadout = loadout;

            controller.height = 1.82f;
            controller.radius = 0.37f;
            controller.center = new Vector3(0f, 0.91f, 0f);
            controller.skinWidth = 0.04f;
            controller.stepOffset = 0.38f;
            controller.slopeLimit = 48f;

            transform.position = spawnPosition;
            Health = MaxHealth;
            Armor = MaxArmor;
            Stamina = MaxStamina;

            BuildHelldiverVisual();
            BuildThirdPersonCamera();

            pitch = -4f;
            cameraPositionVelocity = Vector3.zero;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            if (game == null || game.State != GameState.Playing || !IsAlive)
            {
                return;
            }

            IsAiming = Input.GetMouseButton(1) && !IsDiving && !StratagemEquipped;
            HandleLook();
            HandleMovement();
            HandleStim();
            HandleEnvironmentalHazards();
            UpdateVisualAnimation();
            UpdateCamera();
        }

        public Ray GetAimRay()
        {
            if (Camera == null)
            {
                return new Ray(transform.position + Vector3.up * 1.55f, transform.forward);
            }

            return new Ray(Camera.transform.position, Camera.transform.forward);
        }

        public Vector3 GetAimTarget(float maxDistance)
        {
            Ray ray = GetAimRay();
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, maxDistance, ~0, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform))
            {
                return hit.point;
            }

            return ray.origin + ray.direction * maxDistance;
        }

        public void TakeDamage(float amount)
        {
            if (!IsAlive || IsDiving)
            {
                return;
            }

            float armorAbsorbed = Mathf.Min(Armor, amount * 0.62f);
            Armor -= armorAbsorbed;
            Health -= Mathf.Max(1f, amount - armorAbsorbed);

            if (game != null && game.Hud != null)
            {
                game.Hud.FlashDamage();
            }

            if (Health <= 0f)
            {
                KillPlayer();
            }
        }

        public void AddRecoil(float amount)
        {
            recoilPitch -= amount;
            recoilReturnSpeed = amount > 0.05f ? 8f : 13f;
        }

        public void AttachStratagem(StratagemSystem stratagem)
        {
            Stratagem = stratagem;
        }

        public void SetStratagemEquipped(bool equipped)
        {
            StratagemEquipped = equipped;
        }

        public void Resupply()
        {
            stimCharges = 3;
            if (Weapon != null)
            {
                Weapon.ResupplyAll();
            }
            if (game != null && game.Hud != null)
            {
                game.Hud.ShowBanner("补给完成  |  弹药与急救针已补满", 2.2f);
            }
        }

        public void GrantTacticalWeapon()
        {
            if (Weapon != null)
            {
                Weapon.UnlockTacticalWeapon();
            }
        }

        public void PlayBeaconThrowGesture()
        {
            if (avatar != null)
            {
                avatar.PlayBeaconThrowGesture();
            }
        }

        public void PlayMeleeGesture()
        {
            if (avatar != null)
            {
                avatar.PlayMeleeGesture();
            }
        }

        public void SetThrowAimMode(bool active)
        {
            if (avatar != null)
            {
                avatar.SetThrowAimMode(active);
            }
        }

        private void HandleLook()
        {
            float sensitivity = game != null
                ? IsAiming ? game.AimSensitivity : game.NormalSensitivity
                : IsAiming ? 0.35f : 0.55f;
            float sensitivityMultiplier = Mathf.Clamp01(sensitivity) * 4.5f;
            float mouseX = Input.GetAxisRaw("Mouse X") * sensitivityMultiplier;
            float mouseY = Input.GetAxisRaw("Mouse Y") * sensitivityMultiplier;
            pitch = Mathf.Clamp(pitch - mouseY, -62f, 62f);

            transform.Rotate(0f, mouseX, 0f);
            recoilPitch = Mathf.MoveTowards(recoilPitch, 0f, recoilReturnSpeed * Time.deltaTime);
        }

        private void HandleMovement()
        {
            diveCooldown = Mathf.Max(0f, diveCooldown - Time.deltaTime);
            groundedGraceTimer = controller.isGrounded
                ? 0.18f
                : Mathf.Max(0f, groundedGraceTimer - Time.deltaTime);
            diveInputBuffer = WasDiveKeyTapped()
                ? 0.45f
                : Mathf.Max(0f, diveInputBuffer - Time.deltaTime);
            if (IsDiving)
            {
                UpdateDive();
                return;
            }

            if (Stratagem != null && Stratagem.IsEnteringSequence)
            {
                IsRunning = false;
                verticalVelocity = controller.isGrounded
                    ? -2f
                    : verticalVelocity + Physics.gravity.y * Time.deltaTime;
                controller.Move(Vector3.up * verticalVelocity * Time.deltaTime);
                return;
            }

            float horizontal = 0f;
            float vertical = 0f;
            if (Input.GetKey(KeyCode.A))
            {
                horizontal -= 1f;
            }
            if (Input.GetKey(KeyCode.D))
            {
                horizontal += 1f;
            }
            if (Input.GetKey(KeyCode.S))
            {
                vertical -= 1f;
            }
            if (Input.GetKey(KeyCode.W))
            {
                vertical += 1f;
            }

            Vector3 input = new Vector3(horizontal, 0f, vertical);
            input = Vector3.ClampMagnitude(input, 1f);
            bool moving = input.sqrMagnitude > 0.01f;
            bool shiftHeld = ShiftHeld();
            bool sprinting = shiftHeld && moving && Stamina > 0f;
            bool diveFromRun = shiftHeld && moving;
            IsRunning = sprinting;

            bool canDive = groundedGraceTimer > 0f || diveFromRun;
            if (diveInputBuffer > 0f
                && canDive
                && diveCooldown <= 0f)
            {
                diveInputBuffer = 0f;
                BeginDive(
                    moving ? transform.TransformDirection(input.normalized) : transform.forward,
                    diveFromRun);
                return;
            }

            if (sprinting)
            {
                Stamina = Mathf.Max(0f, Stamina - 24f * Time.deltaTime);
            }
            else
            {
                Stamina = Mathf.Min(MaxStamina, Stamina + 16f * Time.deltaTime);
            }

            float weaponMultiplier = 1f;
            if (Weapon != null && !string.IsNullOrEmpty(Weapon.CurrentSpec.Name))
            {
                weaponMultiplier = Weapon.CurrentSpec.MoveSpeedMultiplier;
            }

            float speed = (sprinting ? 7.2f : 4.35f) * weaponMultiplier;
            Vector3 worldDirection = transform.TransformDirection(input.normalized);
            if (controller.isGrounded)
            {
                Vector3 targetVelocity = worldDirection * speed;
                horizontalVelocity = Vector3.MoveTowards(
                    horizontalVelocity,
                    targetVelocity,
                    34f * Time.deltaTime);
            }
            else
            {
                if (moving)
                {
                    horizontalVelocity += worldDirection * (17f * Time.deltaTime);
                    horizontalVelocity = Vector3.ClampMagnitude(
                        horizontalVelocity,
                        Mathf.Max(3f, speed * 1.2f));
                }
                else
                {
                    horizontalVelocity = Vector3.MoveTowards(
                        horizontalVelocity,
                        Vector3.zero,
                        1.2f * Time.deltaTime);
                }
            }

            if (controller.isGrounded)
            {
                verticalVelocity = -2f;
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    verticalVelocity = 5.5f;
                }
            }
            else
            {
                verticalVelocity += Physics.gravity.y * Time.deltaTime;
            }

            Vector3 velocity = horizontalVelocity;
            velocity.y = verticalVelocity;
            controller.Move(velocity * Time.deltaTime);

            if (moving && controller.isGrounded)
            {
                movementTime += Time.deltaTime * (sprinting ? 12f : 8.5f);
            }
            else
            {
                movementTime += Time.deltaTime * 3.2f;
            }
        }

        private void BeginDive(Vector3 direction, bool sprinting)
        {
            IsDiving = true;
            IsDiveLanding = false;
            IsRunning = false;
            diveDirection = direction.normalized;
            horizontalVelocity = Vector3.zero;
            diveTimer = 1.05f;
            diveLandTimer = 0f;
            diveCooldown = 1.5f;
            diveHorizontalSpeed = sprinting ? 9.8f : 7.5f;
            LastDiveHorizontalSpeed = diveHorizontalSpeed;
            diveVerticalSpeed = diveHorizontalSpeed
                * Mathf.Tan(DiveLaunchAngleDegrees * Mathf.Deg2Rad);
            diveGravityMultiplier = sprinting ? 2.8f : 2.2f;
            verticalVelocity = diveVerticalSpeed;
            DiveVisualPitch = -40f;
            if (game != null && game.Hud != null)
            {
                game.Hud.ShowBanner("战术飞扑", 0.8f);
            }
        }

        private void UpdateDive()
        {
            if (IsDiveLanding)
            {
                bool fastRecovery = ShiftHeld();
                float recoveryMultiplier = fastRecovery ? 2.4f : 1f;
                DiveVisualPitch = Mathf.MoveTowards(
                    DiveVisualPitch,
                    78f,
                    Time.deltaTime * 360f * recoveryMultiplier);
                diveLandTimer -= Time.deltaTime * recoveryMultiplier;
                verticalVelocity = -2f;
                Vector3 landingVelocity = diveDirection * Mathf.Max(0f, diveLandTimer * 2.9f);
                landingVelocity.y = verticalVelocity;
                controller.Move(landingVelocity * Time.deltaTime);
                if (diveLandTimer <= 0f)
                {
                    IsDiving = false;
                    IsDiveLanding = false;
                }
                return;
            }

            diveTimer -= Time.deltaTime;
            verticalVelocity += Physics.gravity.y * diveGravityMultiplier * Time.deltaTime;
            Vector3 velocity = diveDirection * diveHorizontalSpeed;
            velocity.y = verticalVelocity;
            controller.Move(velocity * Time.deltaTime);

            float verticalRatio = Mathf.InverseLerp(-diveVerticalSpeed, diveVerticalSpeed, verticalVelocity);
            DiveVisualPitch = Mathf.Lerp(76f, -40f, verticalRatio);

            if (diveTimer < 0.96f && controller.isGrounded && verticalVelocity <= 0f)
            {
                IsDiveLanding = true;
                diveLandTimer = 0.62f;
                verticalVelocity = -2f;
                DiveVisualPitch = 78f;
                if (game != null && game.Hud != null)
                {
                    game.Hud.ShowBanner("快速起身", 0.6f);
                }
            }
            else if (diveTimer <= 0f && controller.isGrounded)
            {
                IsDiving = false;
                IsDiveLanding = false;
            }
        }

        private void HandleStim()
        {
            if (!Input.GetKeyDown(KeyCode.F) || stimCharges <= 0 || Health >= MaxHealth)
            {
                return;
            }

            stimCharges--;
            Health = Mathf.Min(MaxHealth, Health + 48f);
            Armor = Mathf.Min(MaxArmor, Armor + 20f);
            if (game.Hud != null)
            {
                game.Hud.ShowBanner("急救针已使用  |  剩余 " + stimCharges, 1.5f);
            }
        }

        private void HandleEnvironmentalHazards()
        {
            float waterDepth = MissionBuilder.GetWaterDepth(transform.position);
            UpdateWaterInteraction(waterDepth);
            if (IsDiving)
            {
                ApplyDrowningVisual();
                return;
            }

            if (waterDepth < 0.65f)
            {
                waterSubmergedTime = Mathf.Max(0f, waterSubmergedTime - Time.deltaTime);
                drowningProgress = Mathf.Max(
                    0f,
                    drowningProgress - Time.deltaTime / 18f);
                if (game != null && game.Hud != null)
                {
                    game.Hud.SetHazard(null);
                    game.Hud.SetDrowningProgress(false, drowningProgress);
                }
                ApplyDrowningVisual();
                return;
            }

            waterSubmergedTime += Time.deltaTime;
            float activeDrowningTime = Mathf.Max(
                0f,
                waterSubmergedTime - 2f);
            drowningProgress = Mathf.Clamp01(activeDrowningTime / 4f);
            if (game != null && game.Hud != null)
            {
                game.Hud.SetHazard("深水区：氧气正在耗尽，立即离开");
                game.Hud.SetDrowningProgress(true, drowningProgress);
            }

            ApplyDrowningVisual();
            if (drowningProgress >= 1f)
            {
                KillPlayer();
            }
        }

        private void UpdateWaterInteraction(float waterDepth)
        {
            if (waterDepth < 0.06f || Time.time < nextWaterRippleTime)
            {
                return;
            }

            float speed = horizontalVelocity.magnitude;
            float positionDelta = Vector3.Distance(
                transform.position,
                lastWaterRipplePosition);
            if (speed < 0.25f && positionDelta < 0.05f)
            {
                return;
            }

            float size = Mathf.Clamp01(
                0.25f
                + waterDepth / 2.2f
                + speed / 9f);
            WaterInteraction.EmitFootstep(transform.position, size);
            nextWaterRippleTime = Time.time
                + Mathf.Lerp(0.40f, 0.18f, size);
            lastWaterRipplePosition = transform.position;
        }

        private void ApplyDrowningVisual()
        {
            if (drowningEffect != null)
            {
                drowningEffect.SetProgress(drowningProgress);
            }
        }

        private void KillPlayer()
        {
            Health = 0f;
            controller.enabled = false;
            if (game != null)
            {
                game.FailMission();
            }
        }

        private static bool ShiftHeld()
        {
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        }

        private static bool WasDiveKeyTapped()
        {
            if (Input.GetKeyDown(KeyCode.Z))
            {
                return true;
            }

            string input = Input.inputString;
            for (int i = 0; i < input.Length; i++)
            {
                if (input[i] == 'z' || input[i] == 'Z')
                {
                    return true;
                }
            }

            return false;
        }

        private void UpdateCamera()
        {
            if (Camera == null || cameraPivot == null)
            {
                return;
            }

            cameraPivot.localRotation = Quaternion.Euler(pitch + recoilPitch, 0f, 0f);
            bool grenadeAim = Weapon != null && Weapon.GrenadeAimVisible;
            Vector3 desiredLocal = IsAiming
                ? grenadeAim
                    ? new Vector3(0.66f, 0.30f + visualBob, -2.25f)
                    : new Vector3(0.64f, 0.27f + visualBob, -2.38f)
                : new Vector3(0.18f, 0.25f + visualBob, -4.15f);
            Vector3 pivotPosition = cameraPivot.position;
            Vector3 desiredWorld = cameraPivot.TransformPoint(desiredLocal);
            Vector3 direction = desiredWorld - pivotPosition;
            float distance = direction.magnitude;

            if (distance > 0.01f)
            {
                RaycastHit hit;
                if (Physics.SphereCast(
                    pivotPosition,
                    0.15f,
                    direction.normalized,
                    out hit,
                    distance,
                    ~0,
                    QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(transform))
                {
                    desiredWorld = pivotPosition + direction.normalized * Mathf.Max(0.35f, hit.distance - 0.12f);
                }
            }

            float positionSmoothTime = IsAiming ? 0.085f : 0.12f;
            Camera.transform.position = Vector3.SmoothDamp(
                Camera.transform.position,
                desiredWorld,
                ref cameraPositionVelocity,
                positionSmoothTime);
            Camera.transform.rotation = cameraPivot.rotation;
            Camera.fieldOfView = Mathf.Lerp(
                Camera.fieldOfView,
                IsDiving
                    ? 74f
                    : IsAiming
                        ? grenadeAim ? 51f : 47f
                        : 62f,
                Time.deltaTime * 12f);
        }

        private void UpdateVisualAnimation()
        {
            if (avatar != null)
            {
                float speed = horizontalVelocity.magnitude / 7.2f;
                bool twoHanded = Weapon != null
                    && !Weapon.GrenadeEquipped
                    && !StratagemEquipped;
                Vector3 aimPoint = GetAimTarget(120f);
                avatar.SetPose(
                    speed,
                    IsRunning,
                    !controller.isGrounded,
                    IsDiving,
                    IsAiming,
                    aimPoint,
                    twoHanded,
                    DiveVisualPitch,
                    Time.deltaTime);
                visualBob = 0f;
                return;
            }

            if (visualRoot == null)
            {
                return;
            }

            float walkAmount = controller.velocity.magnitude > 0.2f && controller.isGrounded ? 1f : 0f;
            float legSwing = Mathf.Sin(movementTime) * 31f * walkAmount;
            float armSwing = Mathf.Sin(movementTime + Mathf.PI) * 10f * walkAmount;

            leftLeg.localRotation = Quaternion.Euler(leftLegBase + Vector3.right * legSwing);
            rightLeg.localRotation = Quaternion.Euler(rightLegBase - Vector3.right * legSwing);
            leftArm.localRotation = Quaternion.Euler(leftArmBase + Vector3.right * armSwing);
            rightArm.localRotation = Quaternion.Euler(rightArmBase - Vector3.right * armSwing * 0.35f);

            visualBob = Mathf.Lerp(visualBob, Mathf.Sin(movementTime * 2f) * 0.018f * walkAmount, Time.deltaTime * 10f);
            visualRoot.localPosition = new Vector3(0f, visualBob, 0f);
        }

        private void BuildThirdPersonCamera()
        {
            GameObject pivotObject = new GameObject("Camera Pivot");
            pivotObject.transform.SetParent(transform, false);
            pivotObject.transform.localPosition = new Vector3(0f, 1.36f, 0f);
            cameraPivot = pivotObject.transform;

            GameObject cameraObject = new GameObject("Third Person Camera");
            cameraObject.transform.SetParent(cameraPivot, false);
            cameraObject.transform.localPosition = new Vector3(0.18f, 0.25f, -4.15f);
            Camera = cameraObject.AddComponent<Camera>();
            Camera.fieldOfView = 62f;
            Camera.nearClipPlane = 0.035f;
            Camera.farClipPlane = 230f;
            Camera.clearFlags = CameraClearFlags.Skybox;
            Camera.backgroundColor = new Color(0.12f, 0.16f, 0.18f);
            Camera.depthTextureMode = DepthTextureMode.Depth;
            UniversalAdditionalCameraData cameraData =
                cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing =
                AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraObject.AddComponent<AudioListener>();
            drowningEffect = cameraObject.AddComponent<DrowningEffect>();
            drowningEffect.Initialize();
        }

        private void BuildHelldiverVisual()
        {
            Transform avatarWeaponMount;
            if (PlayerAvatar.TryCreate(transform, this, out avatar, out avatarWeaponMount))
            {
                visualRoot = avatar.transform;
                WeaponMount = avatarWeaponMount;
                return;
            }

            visualRoot = new GameObject("Helldiver Visual").transform;
            visualRoot.SetParent(transform, false);

            Material armor = RuntimeAssets.GetMaterial(
                "helldiver_armor",
                new Color(0.34f, 0.37f, 0.32f),
                0.45f,
                0.38f);
            Material dark = RuntimeAssets.GetMaterial(
                "helldiver_dark",
                new Color(0.075f, 0.085f, 0.078f),
                0.55f,
                0.32f);
            Material fabric = RuntimeAssets.GetMaterial(
                "helldiver_fabric",
                new Color(0.115f, 0.13f, 0.105f),
                0.05f,
                0.18f);
            Material visor = RuntimeAssets.GetMaterial(
                "helldiver_visor",
                new Color(0.82f, 0.9f, 0.26f),
                0.1f,
                0.65f,
                3.5f);

            RuntimeAssets.Primitive("Pelvis", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.92f, 0f), new Vector3(0.58f, 0.24f, 0.34f), fabric);
            RuntimeAssets.Primitive("Torso", PrimitiveType.Cube, visualRoot, new Vector3(0f, 1.28f, 0f), new Vector3(0.67f, 0.64f, 0.34f), armor);
            RuntimeAssets.Primitive("Chest Plate", PrimitiveType.Cube, visualRoot, new Vector3(0f, 1.31f, 0.205f), new Vector3(0.58f, 0.48f, 0.09f), armor);
            RuntimeAssets.Primitive("Backpack", PrimitiveType.Cube, visualRoot, new Vector3(0f, 1.28f, -0.31f), new Vector3(0.54f, 0.57f, 0.25f), dark);
            RuntimeAssets.Primitive("Helmet", PrimitiveType.Sphere, visualRoot, new Vector3(0f, 1.79f, 0.02f), new Vector3(0.48f, 0.47f, 0.48f), armor);
            RuntimeAssets.Primitive("Visor", PrimitiveType.Cube, visualRoot, new Vector3(0f, 1.79f, 0.25f), new Vector3(0.33f, 0.14f, 0.055f), visor);
            RuntimeAssets.Primitive("Shoulder L", PrimitiveType.Sphere, visualRoot, new Vector3(-0.43f, 1.47f, 0f), new Vector3(0.26f, 0.2f, 0.31f), armor);
            RuntimeAssets.Primitive("Shoulder R", PrimitiveType.Sphere, visualRoot, new Vector3(0.43f, 1.47f, 0f), new Vector3(0.26f, 0.2f, 0.31f), armor);

            leftLeg = BuildLimb("Left Leg", new Vector3(-0.20f, 0.87f, 0f), new Vector3(0f, 0f, 2f), new Vector3(0.18f, 0.72f, 0.18f), fabric);
            rightLeg = BuildLimb("Right Leg", new Vector3(0.20f, 0.87f, 0f), new Vector3(0f, 0f, -2f), new Vector3(0.18f, 0.72f, 0.18f), fabric);
            leftArm = BuildLimb("Left Arm", new Vector3(-0.43f, 1.44f, 0.02f), new Vector3(48f, 0f, 0f), new Vector3(0.14f, 0.61f, 0.14f), armor);
            rightArm = BuildLimb("Right Arm", new Vector3(0.43f, 1.44f, 0.02f), new Vector3(52f, 0f, 0f), new Vector3(0.14f, 0.61f, 0.14f), armor);

            leftLegBase = leftLeg.localEulerAngles;
            rightLegBase = rightLeg.localEulerAngles;
            leftArmBase = leftArm.localEulerAngles;
            rightArmBase = rightArm.localEulerAngles;

            GameObject mount = new GameObject("Weapon Mount");
            mount.transform.SetParent(visualRoot, false);
            mount.transform.localPosition = new Vector3(0.33f, 1.24f, 0.33f);
            WeaponMount = mount.transform;
        }

        private Transform BuildLimb(
            string name,
            Vector3 position,
            Vector3 rotation,
            Vector3 scale,
            Material material)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(visualRoot, false);
            pivot.transform.localPosition = position;
            pivot.transform.localRotation = Quaternion.Euler(rotation);
            RuntimeAssets.Primitive(
                name + " Mesh",
                PrimitiveType.Capsule,
                pivot.transform,
                new Vector3(0f, -0.36f, 0f),
                scale,
                material);
            return pivot.transform;
        }
    }
}
