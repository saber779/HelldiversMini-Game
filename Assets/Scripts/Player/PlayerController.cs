using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public sealed partial class PlayerController : MonoBehaviour
    {
        public const float DiveLaunchAngleDegrees = 40f;
        public const float SafeWadingDepth = 1.45f;
        public const float SprintStaminaPerSecond = 19.2f;
        public const float MeleeStaminaCost = 5f;
        public const float MinDiveStaminaCost = 15f;
        public const float MaxDiveStaminaCost = 20f;
        public float LastDiveStaminaCost { get; private set; }
        public float DrowningProgress { get { return drowningProgress; } }
        public float WaterImmersionDepth { get; private set; }
        public float MovementSpeed { get { return horizontalVelocity.magnitude; } }
        public bool IsAirborne { get { return controller != null && !controller.isGrounded; } }
        public float VerticalSpeed { get { return verticalVelocity; } }
        internal Vector3 LocalDiveDirection { get { return transform.InverseTransformDirection(diveDirection); } }
        internal float DiveLandingProgress { get { return IsDiveLanding ? 1f - Mathf.Clamp01(diveLandTimer / 0.62f) : 0f; } }
        internal bool UseGroundFootIk { get { return controller != null && controller.enabled && missionTerrain != null; } }
        public Vector3 LocalMovementVelocity
        {
            get
            {
                Vector3 velocity = controller != null && controller.enabled ? controller.velocity : horizontalVelocity;
                velocity.y = 0f;
                return transform.InverseTransformDirection(velocity);
            }
        }

        public float MaxHealth = 100f;
        public float MaxArmor = 100f;
        public float MaxStamina = 200f;

        public float Health { get; private set; }
        public float Armor { get; private set; }
        public float Stamina { get; private set; }
        public Camera Camera { get; private set; }
        public WeaponSystem Weapon { get; private set; }
        public StratagemSystem Stratagem { get; private set; }
        public WeaponLoadout Loadout { get; private set; }
        public Transform WeaponMount { get; private set; }
        public bool IsAlive { get { return Health > 0f && gameObject.activeInHierarchy; } }
        public bool IsRunning { get; private set; }
        public bool IsDiving { get; private set; }
        public bool IsDiveLanding { get; private set; }
        public bool IsAiming { get; private set; }
        public bool StratagemEquipped { get; private set; }
        public float LastDiveHorizontalSpeed { get; private set; }
        public float DiveVisualPitch { get; private set; }
        public PlayerStance Stance { get; private set; }
        public bool IsCrouching { get { return Stance == PlayerStance.Crouching; } }
        public bool IsProne { get { return Stance == PlayerStance.Prone; } }
        public Vector3 CombatTargetPosition { get { return transform.position + Vector3.up * (IsProne || IsDiveLanding ? .42f : IsCrouching ? .78f : 1.05f); } }
        public const float StandingHeight = 1.82f;
        public const float CrouchingHeight = 1.20f;
        public const float ProneHeight = .76f;
        private readonly Collider[] stanceObstacles = new Collider[32];
        private bool crouchFromHold, proneFromHold;
        private PlayerEnemyCollision enemyCollision;
        private float cameraStanceHeight = 1.36f;

        private GameManager game;
        private CharacterController controller;
        private PlayerAvatar avatar;
        internal PlayerAvatar Avatar { get { return avatar; } }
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
        private float recoilYaw;
        private float recoilReturnSpeed;
        private readonly RaycastHit[] aimHits = new RaycastHit[64];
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
        private bool sprintExhausted;
        private float staminaRecoveryDelay;
        private Terrain missionTerrain;
        private float trappedPitTimer;

        public void Initialize(
            GameManager manager,
            CharacterController characterController,
            WeaponSystem weaponSystem,
            Vector3 spawnPosition,
            WeaponLoadout loadout, bool squadmate = false)
        {
            game = manager;
            controller = characterController;
            Weapon = weaponSystem;
            Loadout = loadout;
            missionTerrain = GetComponentInParent<EnemySpawner>() != null
                ? GetComponentInParent<EnemySpawner>().Terrain : GetComponentInParent<Terrain>();
            if (missionTerrain == null) missionTerrain = transform.parent.GetComponentInChildren<Terrain>();

            controller.enabled = false;
            controller.height = 1.82f;
            controller.radius = 0.37f;
            controller.center = new Vector3(0f, 0.91f, 0f);
            controller.skinWidth = 0.04f;
            controller.stepOffset = GroundTraversal.StepHeight;
            controller.slopeLimit = GroundTraversal.SlopeLimit;

            transform.position = spawnPosition;
            controller.enabled = true;
            Stance = PlayerStance.Standing;
            enemyCollision = new PlayerEnemyCollision(this, controller);
            Health = MaxHealth;
            Armor = MaxArmor;
            Stamina = MaxStamina;

            BuildHelldiverVisual();
            BuildThirdPersonCamera(squadmate);

            pitch = -4f;
            cameraPositionVelocity = Vector3.zero;
            if (!squadmate) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        private void Update()
        {
            if (LanReplica) { UpdateReplica(); return; }
            using (OwnerInput()) TickPlayer();
        }
        private void TickPlayer()
        {
            if (game == null || game.State != GameState.Playing || !IsAlive)
            {
                return;
            }

            if (BlocksInput)
            {
                IsAiming=false; IsRunning=false; horizontalVelocity=Vector3.zero;
                if (IsDiving) UpdateDive();
                else
                {
                    verticalVelocity=controller.isGrounded ? -2f : verticalVelocity+Physics.gravity.y*Time.deltaTime;
                    MovePlayer(Vector3.up*verticalVelocity*Time.deltaTime);
                    UpdateSprintStamina(false,Time.deltaTime);
                }
                HandleEnvironmentalHazards(); UpdateCamera(); return;
            }
            IsAiming = GameSettings.Held(GameAction.Aim) && !IsDiving;
            HandleLook();
            HandleMovement();
            HandleStim();
            HandleEnvironmentalHazards();
            if (Weapon != null) Weapon.UpdateAimSway(Time.deltaTime);
            UpdateCamera();
        }

        private void LateUpdate()
        {
            if (LanReplica) { if (IsAlive && game.State == GameState.Playing) UpdateVisualAnimation(); return; }
            using (OwnerInput()) LateTickPlayer();
        }
        private void LateTickPlayer()
        {
            if (game == null || game.State != GameState.Playing || !IsAlive) return;
            // Unity evaluates Animators between Update and LateUpdate. Sample the
            // manual body/hand graph afterwards, using this frame's weapon actions,
            // so the pose, ground IK and hand-mounted gun survive until rendering.
            UpdateVisualAnimation();
            if(IsHandThrowing)
            {
                handThrowElapsed+=Time.deltaTime;
                if(handThrowRelease!=null && handThrowElapsed>=.27f)
                {
                    var release=handThrowRelease;handThrowRelease=null;
                    release(handThrowItem!=null ? handThrowItem.position : ThrowTrajectory.GetOrigin(this));
                }
                if(handThrowElapsed>=.75f) {IsHandThrowing=false;handThrowItem=null;}
            }
        }

        public bool IsHandThrowing { get; private set; }
        private float handThrowElapsed;
        private Transform handThrowItem;
        private System.Action<Vector3> handThrowRelease;
        internal bool BeginHandThrow(Transform item,System.Action<Vector3> release)
        {
            if(IsHandThrowing || !IsAlive || IsDiving) return false;
            handThrowItem=item;handThrowRelease=release;handThrowElapsed=0f;IsHandThrowing=true;
            PlayBeaconThrowGesture();return true;
        }

        public Ray GetAimRay()
        {
            if (Camera == null)
            {
                return new Ray(transform.position + Vector3.up * (IsProne ? .42f : IsCrouching ? .92f : 1.55f), transform.forward);
            }

            // Center of a perspective camera is its forward axis. Building this directly
            // avoids near-plane matrix precision loss as the world grows larger.
            Vector3 forward = Camera.transform.forward;
            return new Ray(Camera.transform.position + forward * Camera.nearClipPlane, forward);
        }

        public Vector3 GetAimTarget(float maxDistance)
        {
            Ray ray = GetAimRay();
            int count = Physics.RaycastNonAlloc(ray, aimHits, maxDistance, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            Vector3 point = ray.origin + ray.direction * maxDistance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = aimHits[i];
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest) continue;
                nearest = hit.distance;
                point = hit.point;
            }
            return point;
        }

        public void TakeDamage(float amount)
        {
            if (LanReplica || !isActiveAndEnabled || !IsAlive || IsDiving)
            {
                return;
            }

            if (game != null && game.Mission != null && game.Mission.Expedition != null) amount *= game.Mission.Expedition.DamageMultiplier;
            float armorAbsorbed = Mathf.Min(Armor, amount * 0.62f);
            Armor -= armorAbsorbed;
            Health -= Mathf.Max(1f, amount - armorAbsorbed);
            if (avatar != null) avatar.PlayDamageGesture(amount);

            if (game != null && game.Hud != null)
            {
                if (!LanRemote) game.Hud.FlashDamage();
            }

            if (Health <= 0f)
            {
                KillPlayer();
            }
        }

        public void AddRecoil(float amount,float returnSpeed=3.8f,float lateral=.22f)
        {
            float kick = amount * (IsAiming ? 9f : 14f);
            recoilPitch = Mathf.Max(-2.8f * WeaponSystem.RecoilScale, recoilPitch - kick);
            recoilYaw = Mathf.Clamp(recoilYaw + Random.Range(-kick, kick) * lateral,
                -0.65f * WeaponSystem.RecoilScale, 0.65f * WeaponSystem.RecoilScale);
            recoilReturnSpeed = returnSpeed;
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
            float mouseX = GameSettings.RemoteInput?.yaw ?? Input.GetAxisRaw("Mouse X") * sensitivityMultiplier;
            float mouseY = GameSettings.RemoteInput?.pitch ?? Input.GetAxisRaw("Mouse Y") * sensitivityMultiplier;
            pitch = Mathf.Clamp(pitch - mouseY, -62f, 62f);

            transform.Rotate(0f, mouseX, 0f);
            recoilPitch = Mathf.MoveTowards(recoilPitch, 0f, recoilReturnSpeed * Time.deltaTime);
            recoilYaw = Mathf.MoveTowards(recoilYaw, 0f, 2.8f * Time.deltaTime);
        }

        private void HandleMovement()
        {
            UpdateStanceInput(GameSettings.Down(GameAction.Crouch), GameSettings.Held(GameAction.Crouch),
                GameSettings.Down(GameAction.Prone), GameSettings.Held(GameAction.Prone), ShiftHeld(), GameSettings.Held(GameAction.Forward));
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
                horizontalVelocity = Vector3.zero;
                verticalVelocity = controller.isGrounded
                    ? -2f
                    : verticalVelocity + Physics.gravity.y * Time.deltaTime;
                MovePlayer(Vector3.up * verticalVelocity * Time.deltaTime);
                return;
            }

            float horizontal = 0f;
            float vertical = 0f;
            if (GameSettings.Held(GameAction.Left))
            {
                horizontal -= 1f;
            }
            if (GameSettings.Held(GameAction.Right))
            {
                horizontal += 1f;
            }
            if (GameSettings.Held(GameAction.Backward))
            {
                vertical -= 1f;
            }
            if (GameSettings.Held(GameAction.Forward))
            {
                vertical += 1f;
            }

            Vector3 input = new Vector3(horizontal, 0f, vertical);
            input = Vector3.ClampMagnitude(input, 1f);
            bool moving = input.sqrMagnitude > 0.01f;
            bool shiftHeld = ShiftHeld();
            bool sprinting = shiftHeld && moving && Stance == PlayerStance.Standing && !sprintExhausted && Stamina > 0f;
            bool diveFromRun = shiftHeld && moving && Stance == PlayerStance.Standing;
            IsRunning = sprinting;

            bool canDive = Stance != PlayerStance.Prone && (groundedGraceTimer > 0f || diveFromRun);
            if (diveInputBuffer > 0f
                && canDive
                && diveCooldown <= 0f)
            {
                diveInputBuffer = 0f;
                BeginDive(
                    moving ? transform.TransformDirection(input.normalized) : transform.forward,
                    diveFromRun);
                if (IsDiving) return;
            }

            sprinting = UpdateSprintStamina(shiftHeld && moving && Stance == PlayerStance.Standing, Time.deltaTime);
            IsRunning = sprinting;
            float weaponMultiplier = 1f;
            if (Weapon != null && !string.IsNullOrEmpty(Weapon.CurrentSpec.Name))
            {
                weaponMultiplier = Weapon.CurrentSpec.MoveSpeedMultiplier;
            }

            float immersion = Mathf.Max(0f,
                MissionBuilder.GetWaterSurfaceHeight(transform.position) - transform.position.y);
            float postureSpeed = IsProne ? 1.25f : IsCrouching ? 2.3f : sprinting ? 7.2f : 4.35f;
            float speed = postureSpeed * weaponMultiplier * WaterMovementMultiplier(immersion);
            if (game.Mission != null && game.Mission.Expedition != null) speed *= game.Mission.Expedition.MovementMultiplier;
            if (Weapon != null && Weapon.IsReloading) speed *= 0.82f;
            if (IsAiming) speed *= 0.72f;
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
                if (GameSettings.Down(GameAction.Jump) && TrySetStance(PlayerStance.Standing))
                {
                    verticalVelocity = 5.5f;
                    if (avatar != null) avatar.PlayJumpGesture();
                }
            }
            else
            {
                verticalVelocity += Physics.gravity.y * Time.deltaTime;
            }

            Vector3 velocity = horizontalVelocity;
            velocity.y = verticalVelocity;
            MovePlayer(velocity * Time.deltaTime);

            if (moving && controller.isGrounded)
            {
                movementTime += Time.deltaTime * (sprinting ? 12f : 8.5f);
            }
            else
            {
                movementTime += Time.deltaTime * 3.2f;
            }
        }

        public bool TrySpendStamina(float amount)
        {
            if (amount <= 0f || Stamina + 0.0001f < amount) return false;
            Stamina = Mathf.Max(0f, Stamina - amount);
            staminaRecoveryDelay = 0.6f;
            if (Stamina <= 0f) sprintExhausted = true;
            return true;
        }

        public bool CanSetStance(PlayerStance desired)
        {
            if (controller == null || !controller.enabled) return false;
            float height = StanceHeight(desired);
            if (height <= controller.height + .001f) return true;
            // Inset the volume slightly so the floor/contact skin is not mistaken
            // for an overhead obstruction. Real ceilings and cover still block rise.
            float radius = Mathf.Max(.1f, controller.radius - .035f);
            Vector3 bottom = transform.position + Vector3.up * (radius + .045f);
            Vector3 top = transform.position + Vector3.up * (height - radius - .025f);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, stanceObstacles,
                ~0, QueryTriggerInteraction.Ignore);
            if (count == stanceObstacles.Length) return false;
            for (int i = 0; i < count; i++)
            {
                Collider obstacle = stanceObstacles[i];
                if (obstacle == null || obstacle.transform.IsChildOf(transform)
                    || obstacle.GetComponentInParent<EnemyController>() != null) continue;
                return false;
            }
            return true;
        }

        public bool TrySetStance(PlayerStance desired)
        {
            if (IsDiving && desired != PlayerStance.Prone) return false;
            if (!CanSetStance(desired)) return false;
            Stance = desired;
            SetCapsuleHeight(StanceHeight(desired));
            if (desired != PlayerStance.Crouching) crouchFromHold = false;
            if (desired != PlayerStance.Prone) proneFromHold = false;
            if (desired != PlayerStance.Standing) IsRunning = false;
            return true;
        }

        internal static float StanceHeight(PlayerStance stance)
        { return stance == PlayerStance.Prone ? ProneHeight : stance == PlayerStance.Crouching ? CrouchingHeight : StandingHeight; }

        private void SetCapsuleHeight(float height)
        {
            controller.height = height;
            controller.center = Vector3.up * (height * .5f);
            controller.stepOffset = Mathf.Min(GroundTraversal.StepHeight,
                height <= ProneHeight + .001f ? .12f : height <= CrouchingHeight + .001f ? .24f : GroundTraversal.StepHeight);
        }

        // Input is sampled once by gameplay; validation drives the same routine to
        // exercise both hold/toggle modes without manufacturing platform key events.
        internal void UpdateStanceInput(bool crouchPressed, bool crouchHeld,
            bool pronePressed, bool proneHeld, bool shiftHeld, bool forwardHeld)
        {
            if (IsDiving || Stratagem != null && Stratagem.IsEnteringSequence) return;
            if (shiftHeld && forwardHeld && Stance != PlayerStance.Standing)
            { TrySetStance(PlayerStance.Standing); return; }
            if (pronePressed)
            {
                if (GameSettings.RemoteInput?.proneHold ?? PlayerStanceSettings.ProneHold)
                { if (TrySetStance(PlayerStance.Prone)) proneFromHold = true; }
                else TrySetStance(IsProne ? PlayerStance.Standing : PlayerStance.Prone);
                crouchFromHold = false;
            }
            else if (proneFromHold && !proneHeld)
            {
                // A blocked rise remains prone and retries while the hold key is
                // released. A dive is not associated with a held X and stays prone.
                if (TrySetStance(PlayerStance.Standing)) proneFromHold = false;
            }
            if (crouchPressed)
            {
                if (GameSettings.RemoteInput?.crouchHold ?? PlayerStanceSettings.CrouchHold)
                { if (TrySetStance(PlayerStance.Crouching)) crouchFromHold = true; }
                else TrySetStance(IsCrouching ? PlayerStance.Standing : PlayerStance.Crouching);
                proneFromHold = false;
            }
            else if (crouchFromHold && !crouchHeld)
            {
                if (TrySetStance(PlayerStance.Standing)) crouchFromHold = false;
            }
        }

        internal CollisionFlags MovePlayer(Vector3 movement)
        { return enemyCollision != null ? enemyCollision.Move(movement) : controller.Move(movement); }

        private void OnDestroy()
        { if (enemyCollision != null) enemyCollision.Dispose(); }

        internal static float WaterMovementMultiplier(float immersion)
        {
            // Ankle-deep water starts to resist movement; deeper wading gradually
            // reduces speed without changing the existing drowning threshold.
            return Mathf.Lerp(1f, .52f, Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(.12f, SafeWadingDepth, immersion)));
        }

        internal bool UpdateSprintStamina(bool wantsSprint, float deltaTime)
        {
            staminaRecoveryDelay = Mathf.Max(0f, staminaRecoveryDelay - deltaTime);
            // A recovery threshold prevents run/walk flicker at zero stamina.
            if (sprintExhausted && Stamina >= MaxStamina * 0.2f) sprintExhausted = false;
            bool sprinting = wantsSprint && !sprintExhausted && Stamina > 0f;
            if (sprinting)
            {
                float fieldCost = game != null && game.Mission != null && game.Mission.Expedition != null ? game.Mission.Expedition.StaminaMultiplier : 1f;
                Stamina = Mathf.Max(0f, Stamina - SprintStaminaPerSecond * fieldCost * deltaTime);
                staminaRecoveryDelay = 0.6f;
                if (Stamina <= 0f) sprintExhausted = true;
            }
            else if (staminaRecoveryDelay <= 0f)
            {
                Stamina = Mathf.Min(MaxStamina, Stamina + 16f * deltaTime);
            }
            return sprinting;
        }

        private void BeginDive(Vector3 direction, bool sprinting)
        {
            if (IsDiving) return;
            if (Stance == PlayerStance.Prone || !TrySetStance(PlayerStance.Standing)) return;
            if (Stamina < MinDiveStaminaCost) return;
            float cost = Random.Range(MinDiveStaminaCost, Mathf.Min(MaxDiveStaminaCost, Stamina));
            if (!TrySpendStamina(cost)) return;
            LastDiveStaminaCost = cost;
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
            // A slim capsule follows the diving silhouette without turning enemy
            // bodies into stepping stones. Root height remains the feet reference.
            SetCapsuleHeight(ProneHeight);
            if (game != null && game.Hud != null)
            {
                game.Hud.ShowBanner("战术飞扑", 0.8f);
            }
        }

        private void UpdateDive()
        {
            if (IsDiveLanding)
            {
                bool fastRecovery = ShiftHeld() && GameSettings.Held(GameAction.Forward);
                float recoveryMultiplier = fastRecovery ? 2.4f : 1f;
                DiveVisualPitch = Mathf.MoveTowards(
                    DiveVisualPitch,
                    82f,
                    Time.deltaTime * 360f * recoveryMultiplier);
                diveLandTimer -= Time.deltaTime * recoveryMultiplier;
                verticalVelocity = -2f;
                Vector3 landingVelocity = diveDirection * Mathf.Max(0f, diveLandTimer * 2.9f);
                landingVelocity.y = verticalVelocity;
                MovePlayer(landingVelocity * Time.deltaTime);
                if (diveLandTimer <= 0f)
                {
                    IsDiving = false;
                    IsDiveLanding = false;
                    TrySetStance(PlayerStance.Prone);
                }
                return;
            }

            diveTimer -= Time.deltaTime;
            verticalVelocity += Physics.gravity.y * diveGravityMultiplier * Time.deltaTime;
            Vector3 velocity = diveDirection * diveHorizontalSpeed;
            velocity.y = verticalVelocity;
            MovePlayer(velocity * Time.deltaTime);

            float verticalRatio = Mathf.InverseLerp(-diveVerticalSpeed, diveVerticalSpeed, verticalVelocity);
            DiveVisualPitch = Mathf.Lerp(76f, -40f, verticalRatio);

            if (diveTimer < 0.96f && controller.isGrounded && verticalVelocity <= 0f)
            {
                IsDiveLanding = true;
                Stance = PlayerStance.Prone;
                crouchFromHold = proneFromHold = false;
                diveLandTimer = 0.62f;
                verticalVelocity = -2f;
                DiveVisualPitch = 78f;
                if (game != null && game.Hud != null)
                {
                    game.Hud.ShowBanner("保持匍匐  |  Shift + W 起身冲刺", 1.2f);
                }
            }
            else if (diveTimer <= 0f && controller.isGrounded)
            {
                IsDiving = false;
                IsDiveLanding = false;
                TrySetStance(PlayerStance.Prone);
            }
        }

        private void HandleStim()
        {
            if (!GameSettings.Down(GameAction.Stim) || stimCharges <= 0 || Health >= MaxHealth)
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
            if (CheckFatalFall(Time.deltaTime)) return;
            float waterDepth = MissionBuilder.GetWaterDepth(transform.position);
            UpdateWaterInteraction(waterDepth);
            WaterImmersionDepth = waterDepth > 0.015f
                ? Mathf.Max(0f, MissionBuilder.GetWaterSurfaceHeight(transform.position) - transform.position.y)
                : 0f;
            UpdateWaterExposure(WaterImmersionDepth, Time.deltaTime);
        }

        internal bool CheckFatalFall(float deltaTime)
        {
            if (!IsAlive || missionTerrain == null) return !IsAlive;
            Vector3 position = transform.position;
            float ground = MissionBuilder.GetSurfaceHeight(missionTerrain, position.x, position.z);
            bool fatal = position.y < ground - 0.8f || position.y < -14f;
            // Catch dry depressions that hold the controller without letting it fall through.
            // Use the lowest rim so a slope or an open valley never counts as a closed pit.
            if (!fatal && controller.isGrounded && !IsDiving
                && MissionBuilder.GetWaterDepth(position) < 0.05f)
            {
                float lowestRim = float.MaxValue;
                for (int side = 0; side < 8; side++)
                {
                    float angle = side * Mathf.PI * 0.25f;
                    lowestRim = Mathf.Min(lowestRim, MissionBuilder.GetSurfaceHeight(missionTerrain,
                        position.x + Mathf.Sin(angle) * 5f, position.z + Mathf.Cos(angle) * 5f));
                }
                trappedPitTimer = lowestRim - ground > 3.5f ? trappedPitTimer + deltaTime : 0f;
                fatal = trappedPitTimer >= 0.1f;
            }
            else trappedPitTimer = 0f;
            if (!fatal) return false;
            IsDiving = false;
            IsDiveLanding = false;
            KillPlayer();
            return true;
        }

        internal void UpdateWaterExposure(float immersion, float deltaTime)
        {
            if (immersion <= SafeWadingDepth)
            {
                waterSubmergedTime = 0f;
                drowningProgress = Mathf.MoveTowards(drowningProgress, 0f, deltaTime * 0.5f);
                if (game != null && game.Hud != null)
                {
                    game.Hud.SetHazard(null);
                    game.Hud.SetDrowningProgress(false, drowningProgress);
                }
                ApplyDrowningVisual();
                return;
            }

            waterSubmergedTime += deltaTime;
            float activeDrowningTime = Mathf.Max(
                0f,
                waterSubmergedTime - 1.5f);
            drowningProgress = Mathf.Clamp01(activeDrowningTime / 6f);
            if (drowningProgress > 0.35f)
            {
                Health = Mathf.Max(0f, Health - MaxHealth * deltaTime
                    * Mathf.Lerp(0.04f, 0.26f, drowningProgress));
            }
            if (game != null && game.Hud != null)
            {
                game.Hud.SetHazard("深水区：氧气正在耗尽，立即离开");
                game.Hud.SetDrowningProgress(true, drowningProgress);
            }

            ApplyDrowningVisual();
            if (drowningProgress >= 1f || Health <= 0f)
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
            handThrowRelease=null;handThrowItem=null;IsHandThrowing=false;
            Health = 0f;
            controller.enabled = false;
            if (game != null)
            {
                if (game.Lan.InMission) game.Lan.OnDeath(this);
                else game.FailMission();
            }
        }

        private static bool ShiftHeld()
        {
            return GameSettings.Held(GameAction.Sprint);
        }

        private static bool WasDiveKeyTapped()
        {
            if (GameSettings.Down(GameAction.Dive))
            {
                return true;
            }

            if (GameSettings.RemoteInput.HasValue || GameSettings.Binding(GameAction.Dive) != KeyCode.Z) return false;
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

            Vector2 sway = Weapon != null ? Weapon.AimCameraOffset : Vector2.zero;
            float desiredHeight = IsDiving ? .82f : IsProne ? .44f : IsCrouching ? .90f : 1.36f;
            cameraStanceHeight = Mathf.Lerp(cameraStanceHeight, desiredHeight, 1f - Mathf.Exp(-Time.deltaTime * 10f));
            cameraPivot.localPosition = Vector3.up * cameraStanceHeight;
            cameraPivot.localRotation = Quaternion.Euler(pitch + recoilPitch + sway.x, recoilYaw + sway.y, 0f);
            bool grenadeAim = Weapon != null && Weapon.GrenadeAimVisible;
            bool aimCamera = IsAiming || grenadeAim;
            Vector3 desiredLocal = aimCamera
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

            float positionSmoothTime = aimCamera ? 0.085f : 0.12f;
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
                    : aimCamera
                        ? grenadeAim ? 51f : 47f
                        : 62f,
                Time.deltaTime * 12f);
        }

        private void UpdateVisualAnimation()
        {
            if (avatar != null)
            {
                // Move the pump before solving the support hand, including replica poses.
                Weapon?.ApplyShotAction();
                Vector3 actualVelocity = controller != null && controller.enabled ? controller.velocity : horizontalVelocity;
                float speed = new Vector2(actualVelocity.x, actualVelocity.z).magnitude / 7.2f;
                bool twoHanded = Weapon != null
                    && !Weapon.GrenadeEquipped
                    && !StratagemEquipped;
                Vector3 aimPoint = GetAimTarget(120f);
                avatar.SetPose(
                    speed,
                    IsRunning,
                    LanReplica ? (replicaFlags & 16) != 0 : !controller.isGrounded,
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

            float walkAmount = LanReplica ? Mathf.Clamp01(horizontalVelocity.magnitude) : controller.velocity.magnitude > 0.2f && controller.isGrounded ? 1f : 0f;
            float legSwing = Mathf.Sin(movementTime) * 31f * walkAmount;
            float armSwing = Mathf.Sin(movementTime + Mathf.PI) * 10f * walkAmount;

            leftLeg.localRotation = Quaternion.Euler(leftLegBase + Vector3.right * legSwing);
            rightLeg.localRotation = Quaternion.Euler(rightLegBase - Vector3.right * legSwing);
            leftArm.localRotation = Quaternion.Euler(leftArmBase + Vector3.right * armSwing);
            rightArm.localRotation = Quaternion.Euler(rightArmBase - Vector3.right * armSwing * 0.35f);

            visualBob = Mathf.Lerp(visualBob, Mathf.Sin(movementTime * 2f) * 0.018f * walkAmount, Time.deltaTime * 10f);
            visualRoot.localPosition = new Vector3(0f, visualBob, 0f);
        }

        private void BuildThirdPersonCamera(bool squadmate)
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
            Camera.farClipPlane = 800f;
            Camera.clearFlags = CameraClearFlags.Skybox;
            Camera.backgroundColor = new Color(0.12f, 0.16f, 0.18f);
            Camera.depthTextureMode = DepthTextureMode.Depth;
            UniversalAdditionalCameraData cameraData =
                cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing =
                AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            if (squadmate) { Camera.enabled = false; Camera.cullingMask = 0; }
            else
            {
                cameraObject.AddComponent<AudioListener>();
                drowningEffect = cameraObject.AddComponent<DrowningEffect>();
                drowningEffect.Initialize();
            }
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
