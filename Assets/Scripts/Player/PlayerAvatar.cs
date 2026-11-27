using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    public sealed class PlayerAvatar : MonoBehaviour
    {
        private const string ModelResourcePath = "Player/TokaiTeio/source/1003_Tokai Teio";
        private const float TargetHeight = 1.78f;
        private static readonly Dictionary<string, Material> avatarMaterials = new Dictionary<string, Material>();

        private sealed class SecondaryBone
        {
            internal Transform Bone;
            internal Quaternion RestRotation;
            internal Vector3 Offset;
            internal Vector3 Velocity;
            internal int Kind;
        }

        private PlayerController player;
        private Transform poseRoot;
        private Transform visualRoot;
        private Transform hips;
        private Transform spine;
        private Transform chest;
        private Transform neck;
        private Transform head;
        private Transform thighLeft;
        private Transform thighRight;
        private Transform kneeLeft;
        private Transform kneeRight;
        private Transform footLeft;
        private Transform footRight;
        private Transform shoulderLeft;
        private Transform shoulderRight;
        private Transform armLeft;
        private Transform armRight;
        private Transform elbowLeft;
        private Transform elbowRight;
        private Transform wristLeft;
        private Transform wristRight;
        private Transform tailRoot;
        private Transform weaponMount;
        private readonly Dictionary<Transform, Quaternion> baseRotations = new Dictionary<Transform, Quaternion>();
        private readonly Dictionary<string, Transform> boneLookup = new Dictionary<string, Transform>();
        private readonly Dictionary<Transform, Vector3> basePositions = new Dictionary<Transform, Vector3>();
        private readonly Dictionary<Transform, Quaternion> previousPose = new Dictionary<Transform, Quaternion>();
        private readonly List<SecondaryBone> secondaryBones = new List<SecondaryBone>();
        private readonly List<FingerJoint> fingers = new List<FingerJoint>();
        private sealed class FingerJoint
        {
            internal Transform Bone;
            internal Quaternion Rest;
            internal Vector3 Axis;
            internal int Segment;
            internal bool Left, Index, Thumb;
        }
        private float locomotionPhase;
        private float idlePhase;
        private float diveBlend;
        private float crouchBlend;
        private float proneBlend;
        private float crouchBlendVelocity, proneBlendVelocity;
        private float lastDivePitch;
        private float proneSurfaceOffset;
        private float throwGestureTimer;
        private float meleeGestureTimer;
        private bool throwAimActive;
        private bool initialized;
        private float locomotionBlend;
        private float runBlend;
        private float airBlend;
        private Vector3 smoothedMovementDirection = Vector3.forward;
        private Vector3 smoothedMovementVelocity;
        private readonly PlayerMotionTransitions motionTransitions = new PlayerMotionTransitions();
        internal PlayerMotionTransitions MotionTransitions { get { return motionTransitions; } }
        private float jumpGestureTimer;
        private float landingCompression;
        private float previousVerticalSpeed;
        private bool wasAirborne;
        private bool facingInitialized;
        private float previousFacingYaw, turnLean;
        private float diveHeading;
        private float diveRecovery;
        private PlayerFootPlacement footPlacement;
        internal PlayerFootPlacement FootPlacement { get { return footPlacement; } }
        private Quaternion wristToAttachment;
        private Vector3 wristAttachmentOffset;
        private float raisedWeaponBlend;
        private float raisedWeaponVelocity;
        internal float RaisedWeaponBlend { get { return raisedWeaponBlend; } }
        private Vector3 heldPosition;
        private Quaternion heldRotation;
        private WeaponShotMotion shotMotion;
        private Quaternion ShotGripRotation => player.transform.rotation * heldRotation * Quaternion.Euler(shotMotion.Pitch, 0f, 0f);
        private Vector3 ShotGripPosition => player.transform.TransformPoint(heldPosition)
            - (player.transform.rotation * heldRotation) * Vector3.forward * shotMotion.Travel;
        private bool holdingPoseInitialized;
        private Vector3 heldLeftTarget;
        private Vector3 heldLeftPosition;
        private Quaternion heldLeftRotation;
        private bool hasFinalHandTargets;
        private bool holdingLeftInitialized;
        private bool stanceChestInitialized;
        private Vector3 previousStanceChest;
        private float previousHandCrouchBlend, previousHandProneBlend, previousHandDiveBlend;
        private float travelYaw;
        private bool returningSupportHand;
        private float supportHandReturnTime;
        private bool finalArmsInitialized;
        private Quaternion finalArmRight, finalElbowRight, finalArmLeft, finalElbowLeft;
        private PlayerActionAnimation actionAnimation;
        internal PlayerActionAnimation ActionAnimation { get { return actionAnimation; } }

        public Transform RightHandAnchor { get; private set; }
        public Transform LeftHandAnchor { get { return wristLeft; } }
        public void PlayJumpGesture() { jumpGestureTimer = 0.18f; }
        public void PlayDamageGesture(float damage) { motionTransitions.Hit(damage); }

        public void PlayBeaconThrowGesture()
        {
            throwGestureTimer = 0.75f;
        }

        public void PlayMeleeGesture()
        {
            meleeGestureTimer = 0.58f;
        }

        public void SetThrowAimMode(bool active)
        {
            throwAimActive = active;
        }

        public static bool TryCreate(
            Transform parent,
            PlayerController owner,
            out PlayerAvatar avatar,
            out Transform weaponMount)
        {
            GameObject source = DeploymentAssets.Load<GameObject>("Player/TokaiTeio/refined/TokaiTeio_Refined")
                ?? DeploymentAssets.Load<GameObject>(ModelResourcePath);
            if (source == null)
            {
                avatar = null;
                weaponMount = null;
                return false;
            }

            GameObject instance = Instantiate(source, parent, false);
            instance.name = "Tokai Teio Avatar";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            avatar = instance.AddComponent<PlayerAvatar>();
            avatar.player = owner;
            avatar.visualRoot = instance.transform;
            Animator importedAnimator = instance.GetComponent<Animator>();
            if (importedAnimator != null)
            {
                importedAnimator.enabled = false;
            }
            avatar.FitToCharacterHeight();
            avatar.CreatePosePivot(parent);
            avatar.CaptureBones();
            avatar.footPlacement = new PlayerFootPlacement(owner, avatar.transform,
                avatar.thighLeft, avatar.kneeLeft, avatar.footLeft, avatar.thighRight, avatar.kneeRight, avatar.footRight);
            if (avatar.wristRight != null && avatar.RightHandAnchor != null)
            {
                avatar.wristToAttachment = Quaternion.Inverse(avatar.wristRight.rotation) * avatar.RightHandAnchor.rotation;
                avatar.wristAttachmentOffset = avatar.wristRight.InverseTransformPoint(avatar.RightHandAnchor.position);
            }
            avatar.ApplyTextures();
            avatar.CaptureSecondaryBones();
            avatar.CaptureFingers();
            avatar.BuildWeaponMount(parent, out weaponMount);
            avatar.actionAnimation = new PlayerActionAnimation();
            if (!avatar.actionAnimation.Initialize(avatar, avatar.armRight, avatar.elbowRight, avatar.wristRight,
                avatar.armLeft, avatar.elbowLeft, avatar.wristLeft)) avatar.actionAnimation = null;
            avatar.initialized = true;
            return true;
        }

        public void SetPose(
            float normalizedSpeed,
            bool running,
            bool airborne,
            bool diving,
            bool aiming,
            Vector3 aimPoint,
            bool twoHanded,
            float divePitch,
            float deltaTime)
        {
            if (!initialized || deltaTime <= 0f)
            {
                return;
            }

            float desiredDive = diving ? 1f : 0f;
            PlayerStance stance = player != null ? player.Stance : PlayerStance.Standing;
            crouchBlend = PlayerMotionTransitions.StanceWeight(crouchBlend, stance == PlayerStance.Crouching, ref crouchBlendVelocity, deltaTime);
            proneBlend = PlayerMotionTransitions.StanceWeight(proneBlend, stance == PlayerStance.Prone, ref proneBlendVelocity, deltaTime);
            diveBlend = Mathf.MoveTowards(diveBlend, desiredDive, deltaTime * (diving ? 7f : 4.5f));
            if (diving)
            {
                lastDivePitch = Mathf.Lerp(42f, 84f, Mathf.InverseLerp(-40f, 78f, divePitch));
            }
            float poseSmoothing = 1f - Mathf.Exp(-deltaTime * 10f);
            Vector3 localMotion = player != null ? player.LocalMovementVelocity : Vector3.forward * normalizedSpeed * 7.2f;
            localMotion.y = 0f;
            Vector3 actualVelocity = player != null ? player.transform.TransformDirection(localMotion) : localMotion;
            // Keep the filter in world space. A local-space history rotates with
            // the camera and invents a sideways step when turning while moving.
            if (Vector3.Dot(smoothedMovementVelocity, actualVelocity) < 0f)
                smoothedMovementVelocity = Vector3.Lerp(smoothedMovementVelocity,actualVelocity,1f-Mathf.Exp(-deltaTime*28f));
            else smoothedMovementVelocity = Vector3.Lerp(smoothedMovementVelocity, actualVelocity, poseSmoothing);
            Vector3 filteredLocal = player != null ? player.transform.InverseTransformDirection(smoothedMovementVelocity) : smoothedMovementVelocity;
            if (filteredLocal.sqrMagnitude > .01f) smoothedMovementDirection = filteredLocal.normalized;
            motionTransitions.Tick(player != null ? player.transform : transform, actualVelocity, !airborne, diving, deltaTime);
            Vector3 inertiaLean = motionTransitions.Lean;
            float facingYaw = player != null ? player.transform.eulerAngles.y : transform.eulerAngles.y;
            float yawDelta = facingInitialized ? Mathf.DeltaAngle(previousFacingYaw, facingYaw) : 0f;
            previousFacingYaw = facingYaw; facingInitialized = true;
            turnLean = Mathf.Lerp(turnLean, Mathf.Clamp(-yawDelta / Mathf.Max(.001f, deltaTime) * .008f, -4f, 4f), poseSmoothing);
            float wading = player != null ? Mathf.InverseLerp(.25f, PlayerController.SafeWadingDepth, player.WaterImmersionDepth) : 0f;
            runBlend = Mathf.Lerp(runBlend, running ? 1f - wading * .85f : 0f, poseSmoothing);
            airBlend = Mathf.Lerp(airBlend, airborne ? 1f : 0f, poseSmoothing);
            float verticalSpeed = player != null ? player.VerticalSpeed : 0f;
            if (wasAirborne && !airborne && !diving)
                landingCompression = Mathf.Clamp01(-previousVerticalSpeed / 8f);
            previousVerticalSpeed = verticalSpeed;
            wasAirborne = airborne;
            landingCompression = Mathf.MoveTowards(landingCompression, 0f, deltaTime * 3.8f);
            jumpGestureTimer = Mathf.Max(0f, jumpGestureTimer - deltaTime);
            float jumpPush = Mathf.Sin(Mathf.Clamp01(jumpGestureTimer / 0.18f) * Mathf.PI) * (1f - diveBlend);
            idlePhase += deltaTime * Mathf.Lerp(7.4f, 10.5f, runBlend);
            // Continuous phase and stride smooth fatigue, slopes and start/stop transitions.
            float horizontalSpeed = Mathf.Clamp01(normalizedSpeed) * 7.2f;
            float cycleDistance = Mathf.Lerp(Mathf.Lerp(PlayerFootPlacement.CycleDistance(runBlend), 1.35f, crouchBlend), 1.05f, proneBlend);
            locomotionPhase += horizontalSpeed * deltaTime / (cycleDistance
                * (footPlacement != null ? footPlacement.StrideMultiplier : 1f)) * Mathf.PI * 2f
                * (1f - airBlend * 0.85f) * (1f - diveBlend);

            locomotionBlend = Mathf.Lerp(locomotionBlend, Mathf.Clamp01(normalizedSpeed),
                1f - Mathf.Exp(-deltaTime * 12f));
            float locomotion = locomotionBlend * (1f - diveBlend) * (1f - airBlend * 0.88f);
            Transform rotationRoot = poseRoot != null ? poseRoot : visualRoot;
            if (diving) diveRecovery = player != null && player.IsDiveLanding
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 1f, player.DiveLandingProgress)) : 0f;
            else if (diveBlend <= 0f) diveRecovery = 0f;
            float recovery = diveRecovery;
            float desiredTravelYaw = Mathf.Clamp(Mathf.Atan2(smoothedMovementDirection.x,
                Mathf.Max(.15f, Mathf.Abs(smoothedMovementDirection.z))) * Mathf.Rad2Deg * .18f, -16f, 16f)
                * locomotion * (1f - diveBlend) * (1f - proneBlend) * (aiming ? .55f : 1f);
            travelYaw = Mathf.LerpAngle(travelYaw, desiredTravelYaw, poseSmoothing);
            Vector3 diveDirection = player != null ? player.LocalDiveDirection : Vector3.forward;
            if (diving && diveDirection.sqrMagnitude > 0.01f)
                diveHeading = Mathf.LerpAngle(diveHeading, Mathf.Atan2(diveDirection.x, diveDirection.z) * Mathf.Rad2Deg, poseSmoothing);
            float groundProne = proneBlend * 88f;
            float impact = player != null && player.IsDiveLanding
                ? PoseMath.Envelope(player.DiveLandingProgress, .17f, .72f) : 0f;
            float bodyPitch = Mathf.Lerp(diveBlend * lastDivePitch + impact * 7f, groundProne, proneBlend)
                + locomotion * Mathf.Lerp(3.5f, 9f, runBlend) * (1f - proneBlend) + landingCompression * 8f + inertiaLean.x * (1f - proneBlend);
            Vector3 surfaceNormal = footPlacement != null ? footPlacement.SupportNormal : Vector3.up;
            Vector3 localNormal = player != null ? player.transform.InverseTransformDirection(surfaceNormal) : surfaceNormal;
            float slopeLean = Mathf.Clamp(Mathf.Atan2(-localNormal.z, localNormal.y) * Mathf.Rad2Deg, -25f, 25f) * .22f * locomotion * (1f - proneBlend) * (1f - airBlend);
            bodyPitch += slopeLean;
            rotationRoot.localRotation = Quaternion.Euler(bodyPitch,
                diveHeading * diveBlend * (1f - recovery) + travelYaw, ((-smoothedMovementDirection.x * 3f + turnLean) * locomotion + inertiaLean.z) * (1f - proneBlend));
            if (poseRoot != null)
                poseRoot.localPosition = new Vector3(0f, 0.95f - crouchBlend * .32f - proneBlend * .59f
                    - diveBlend * (airborne ? .12f : .50f) * (1f - proneBlend)
                    + (1f - Mathf.Cos(locomotionPhase * 2f)) * 0.013f * locomotion
                    - locomotion * Mathf.Lerp(.018f, .065f, runBlend)
                    + (footPlacement != null ? footPlacement.VisualOffset : 0f)
                    - landingCompression * 0.105f - impact * .052f - jumpPush * 0.045f - motionTransitions.Compression, 0f);
            float stride = Mathf.Lerp(28f, 43f, runBlend);
            float leftPhase = Mathf.Repeat(locomotionPhase / (Mathf.PI * 2f), 1f);
            float rightPhase = Mathf.Repeat(leftPhase + 0.5f, 1f);
            float leftSwing = GaitSwing(leftPhase) * stride * locomotion;
            float rightSwing = GaitSwing(rightPhase) * stride * locomotion;
            float kneeBendLeft = GaitLift(leftPhase) * Mathf.Lerp(38f, 72f, runBlend) * locomotion;
            float kneeBendRight = GaitLift(rightPhase) * Mathf.Lerp(38f, 72f, runBlend) * locomotion;
            float jumpTuck = airBlend * Mathf.Lerp(5f, 22f, Mathf.InverseLerp(-3f, 5.5f, verticalSpeed)) * (1f - diveBlend);

            float idleBreath = Mathf.Sin(idlePhase * 0.34f) * 1.4f;
            float armHold = aiming ? 63f : 49f;

            ApplyRotation(hips, new Vector3(landingCompression * 6f, leftSwing * 0.11f, leftSwing * 0.045f));
            ApplyRotation(spine, new Vector3(
                idleBreath + locomotion * Mathf.Lerp(5f, 7f, runBlend) + diveBlend * 6f,
                -leftSwing * 0.035f,
                -Mathf.Sin(locomotionPhase * 2f) * 1.2f));
            ApplyRotation(chest, new Vector3(
                locomotion * Mathf.Lerp(3f, 4f, runBlend) + diveBlend * 4f,
                leftSwing * 0.025f,
                0f));
            ApplyRotation(neck, new Vector3(-diveBlend * 35f, 0f, 0f));
            ApplyRotation(head, new Vector3(-diveBlend * 40f, Mathf.Sin(idlePhase * 0.25f) * 1.3f, 0f));

            float forwardStride = Mathf.Clamp(smoothedMovementDirection.z, -1f, 1f);
            float strafe = smoothedMovementDirection.x;
            ApplyRotation(thighLeft, new Vector3(leftSwing * forwardStride + jumpTuck - diveBlend * 11f - landingCompression * 15f - jumpPush * 9f,
                0f, -strafe * leftSwing * 0.55f));
            ApplyRotation(thighRight, new Vector3(rightSwing * forwardStride + jumpTuck * 0.75f - diveBlend * 8f - landingCompression * 15f - jumpPush * 9f,
                0f, -strafe * rightSwing * 0.55f));
            ApplyRotation(kneeLeft, new Vector3(-kneeBendLeft - jumpTuck * 1.7f - diveBlend * (10f + recovery * 46f) - landingCompression * 28f - jumpPush * 16f, 0f, 0f));
            ApplyRotation(kneeRight, new Vector3(-kneeBendRight - jumpTuck * 1.35f - diveBlend * (10f + recovery * 32f) - landingCompression * 28f - jumpPush * 16f, 0f, 0f));
            ApplyRotation(footLeft, new Vector3(kneeBendLeft * 0.35f - leftSwing * 0.16f, 0f, 0f));
            ApplyRotation(footRight, new Vector3(kneeBendRight * 0.35f - rightSwing * 0.16f, 0f, 0f));

            Vector3 forwardAxis = visualRoot.forward;
            ApplyWorldRotation(
                shoulderLeft,
                forwardAxis,
                23f + diveBlend * 8f,
                new Vector3(0f, 0f, -3f));
            ApplyWorldRotation(
                shoulderRight,
                forwardAxis,
                -23f - diveBlend * 8f,
                new Vector3(0f, 0f, 3f));
            ApplyWorldRotation(
                armLeft,
                forwardAxis,
                58f + rightSwing * 0.26f + idleBreath * 0.25f + diveBlend * 8f,
                new Vector3(armHold * 0.28f + rightSwing * 0.34f, 0f, -4f));
            ApplyWorldRotation(
                armRight,
                forwardAxis,
                -58f - leftSwing * 0.26f - idleBreath * 0.25f - diveBlend * 8f,
                new Vector3(armHold * 0.28f + leftSwing * 0.34f, 0f, 4f));
            ApplyRotation(elbowLeft, new Vector3(-32f + diveBlend * 12f, 0f, 0f));
            ApplyRotation(elbowRight, new Vector3(-35f + diveBlend * 12f, 0f, 0f));

            if (throwGestureTimer > 0f)
            {
                throwGestureTimer = Mathf.Max(0f, throwGestureTimer - deltaTime);
                float progress = 1f - throwGestureTimer / 0.75f;
                float windup = progress < 0.38f
                    ? Mathf.SmoothStep(0f, 1f, progress / 0.38f)
                    : 1f - Mathf.SmoothStep(0f, 1f, (progress - 0.38f) / 0.62f);
                float throwAngle = -58f + windup * 70f;
                ApplyWorldRotation(
                    armRight,
                    forwardAxis,
                    throwAngle,
                    new Vector3(18f * windup, 0f, 4f));
                ApplyWorldRotation(
                    shoulderRight,
                    forwardAxis,
                    -18f + windup * 15f,
                    Vector3.zero);
            }

            if (throwAimActive)
            {
                ApplyWorldRotation(
                    armRight,
                    forwardAxis,
                    -18f + Mathf.Sin(idlePhase * 0.35f) * 1.5f,
                    new Vector3(32f, 0f, -10f));
                ApplyWorldRotation(
                    shoulderRight,
                    forwardAxis,
                    -7f,
                    new Vector3(0f, 0f, 5f));
                ApplyWorldRotation(
                    armLeft,
                    forwardAxis,
                    42f + Mathf.Sin(idlePhase * 0.35f + 1.4f) * 1.5f,
                    new Vector3(-8f, 0f, -4f));
            }

            bool meleeGesture = meleeGestureTimer > 0f;
            if (meleeGesture)
            {
                meleeGestureTimer = Mathf.Max(0f, meleeGestureTimer - deltaTime);
                float progress = 1f - meleeGestureTimer / 0.58f;
                float strike = Mathf.Sin(progress * Mathf.PI);
                ApplyWorldRotation(
                    armRight,
                    forwardAxis,
                    -58f + strike * 86f,
                    new Vector3(24f * strike, 0f, -18f * strike));
                ApplyWorldRotation(
                    shoulderRight,
                    forwardAxis,
                    -18f + strike * 24f,
                    Vector3.zero);
                ApplyWorldRotation(
                    armLeft,
                    forwardAxis,
                    58f - strike * 26f,
                    new Vector3(-12f * strike, 0f, 0f));
            }

            if (tailRoot != null)
            {
                float speed = locomotion * Mathf.Lerp(12f, 21f, runBlend);
                ApplyRotation(tailRoot, new Vector3(
                    speed + Mathf.Sin(locomotionPhase * 0.7f) * 6f * locomotion,
                    Mathf.Sin(locomotionPhase * 0.45f) * 8f * locomotion,
                    0f));
            }
            bool reloadAction = player != null && player.Weapon != null && player.Weapon.IsReloading;
            bool fireAction = player != null && player.Weapon != null && player.Weapon.IsFiringRecently;
            if (actionAnimation != null && !meleeGesture)
                actionAnimation.Sample(Mathf.Lerp(Mathf.Min(locomotionBlend, .6f), 1f, runBlend)
                    * Mathf.Clamp01(locomotionBlend / .12f), leftPhase, airborne, diving,
                    aiming || fireAction, twoHanded, reloadAction, reloadAction ? player.Weapon.ReloadProgress : 0f,
                    throwAimActive, throwGestureTimer > 0f ? 1f - throwGestureTimer / 0.75f : -1f, deltaTime,
                    smoothedMovementDirection, yawDelta, verticalSpeed, player != null && player.IsDiveLanding,
                    player != null ? player.DiveLandingProgress : 0f, stance,
                    player != null && player.Weapon != null ? player.Weapon.CurrentType : WeaponType.PrimaryLiberator);
            FitProneToSurface(airborne, deltaTime);
            shotMotion = twoHanded && !meleeGesture && throwGestureTimer <= 0f && player != null && player.Weapon != null
                ? player.Weapon.SampleShotMotion() : default;
            if (!meleeGesture) ConstrainHeldItem(twoHanded, aiming, aimPoint, locomotion, deltaTime, impact);
            // Apply after the graph's hand pass and before smoothing, then solve
            // contacts again. This brace never changes the aim camera.
            if (chest != null && shotMotion.Shoulder > 0f)
                chest.localRotation *= Quaternion.Euler(-shotMotion.Shoulder, shotMotion.Shoulder * .38f, 0f);
            if (chest != null && !airborne && !diving)
                chest.localRotation *= Quaternion.Euler(0f,motionTransitions.TorsoTwist*(1f-proneBlend)
                    * (aiming || reloadAction ? .3f : 1f),0f);
            if (chest != null && motionTransitions.DamageResponse > 0f)
                chest.localRotation *= Quaternion.Euler(-3.5f * motionTransitions.DamageResponse,
                    0f, 1.8f * motionTransitions.DamageResponse);
            // Smooth authored transitions, then restore final ground and hand
            // contacts so interpolation cannot pull boots or palms off their targets.
            SmoothJointTransitions(deltaTime);
            if (footPlacement != null)
            {
                if (!airborne && !diving && player != null && !player.IsProne && proneBlend < .35f && player.UseGroundFootIk)
                {
                    float pelvisDelta = footPlacement.Tick(rotationRoot, leftPhase, Mathf.Min(locomotion, Mathf.Clamp01(normalizedSpeed)), runBlend,
                        smoothedMovementDirection, deltaTime, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, .03f, proneBlend)), crouchBlend);
                    heldPosition += player.transform.InverseTransformVector(Vector3.up * pelvisDelta);
                    heldLeftTarget += Vector3.up * pelvisDelta;
                }
                else footPlacement.Reset(deltaTime, true);
            }
            if (!airborne && proneBlend > .45f && footPlacement != null)
                footPlacement.FitProneBoots(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, .82f, proneBlend)));
            if (!meleeGesture) FinalizeHandContacts(twoHanded, throwGestureTimer > 0f, deltaTime);
            if (!meleeGesture && player != null) AttachHeldItem(twoHanded, throwGestureTimer > 0f, ShotGripRotation);
            UpdateFingerGrip(twoHanded, aiming, deltaTime);
            UpdateSecondaryMotion(locomotion, running, deltaTime);
            // Blend the next frame from the pose that was actually rendered,
            // including ground IK. Retaining the pre-IK pose snaps the knees when
            // a stair briefly loses capsule contact or a player steps off an edge.
            foreach (var entry in baseRotations)
                if (entry.Key != null) previousPose[entry.Key] = entry.Key.localRotation;
            if (meleeGesture)
            {
                finalArmRight = armRight.localRotation; finalElbowRight = elbowRight.localRotation;
                finalArmLeft = armLeft.localRotation; finalElbowLeft = elbowLeft.localRotation;
            }
        }

        private void FitProneToSurface(bool airborne, float dt)
        {
            if (poseRoot == null || footPlacement == null || chest == null || hips == null) return;
            float target = 0f;
            if (!airborne && proneBlend > .18f && footPlacement.Ground(chest.position, out RaycastHit fore))
            {
                // Fit to the supporting surface, because the short capsule can
                // be grounded before the imported chest has finished lowering.
                target = fore.point.y + .23f - chest.position.y;
                if (footPlacement.Ground(hips.position, out RaycastHit aft))
                    target = Mathf.Max(target, aft.point.y + .125f - hips.position.y);
                target = Mathf.Clamp(target, -.25f, .12f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.18f, .78f, proneBlend));
            }
            proneSurfaceOffset = Mathf.Lerp(proneSurfaceOffset, target, 1f - Mathf.Exp(-dt * 15f));
            poseRoot.position += Vector3.up * proneSurfaceOffset;
        }

        private void ConstrainHeldItem(bool gun, bool aiming, Vector3 aimPoint, float locomotion, float dt, float impact)
        {
            hasFinalHandTargets = false;
            if (chest == null || wristRight == null || weaponMount == null || player == null) return;
            Vector3 chestLocal = player.transform.InverseTransformPoint(chest.position);
            bool stanceChanging = Mathf.Abs(previousHandCrouchBlend - crouchBlend) > .0001f
                || Mathf.Abs(previousHandProneBlend - proneBlend) > .0001f
                || Mathf.Abs(previousHandDiveBlend - diveBlend) > .0001f;
            if (stanceChestInitialized && stanceChanging)
            {
                // A prone-to-standing chest travels faster than the fine hand
                // target smoothing. Transport both grips with the body first,
                // then blend their offsets; otherwise the rifle stays behind on
                // the floor and the support arm cannot reach it during recovery.
                Vector3 transport = chestLocal - previousStanceChest;
                if (holdingPoseInitialized) heldPosition += transport;
                if (holdingLeftInitialized) heldLeftPosition += transport;
            }
            previousStanceChest = chestLocal; stanceChestInitialized = true;
            previousHandCrouchBlend = crouchBlend; previousHandProneBlend = proneBlend; previousHandDiveBlend = diveBlend;
            bool throwing = throwGestureTimer > 0f;
            Vector3 forward = Vector3.Slerp(player.transform.forward, visualRoot.forward, diveBlend);
            Vector3 right = Vector3.Slerp(player.transform.right, visualRoot.right, diveBlend);
            Vector3 up = Vector3.Slerp(Vector3.up, visualRoot.up, diveBlend);
            // Carry follows the torso's modest travel turn. Keeping the gun in the
            // capsule's old basis stretches the left arm during lateral running.
            Quaternion carryTurn = Quaternion.AngleAxis(travelYaw * (1f - raisedWeaponBlend) * (1f - diveBlend), Vector3.up);
            forward = carryTurn * forward;
            right = carryTurn * right;
            float belly = proneBlend * (player.IsDiving ? diveRecovery : 1f);
            forward = Vector3.Slerp(forward, player.transform.forward, belly);
            right = Vector3.Slerp(right, player.transform.right, belly);
            up = Vector3.Slerp(up, Vector3.up, belly);
            Vector3 aim = (aimPoint - chest.position).normalized;
            if (aim.sqrMagnitude < 0.1f) aim = forward;
            bool reload = gun && !throwing && player.Weapon != null && player.Weapon.IsReloading;
            bool raising = gun && !reload && (aiming || player.Weapon != null && player.Weapon.IsFiringRecently);
            raisedWeaponBlend = Mathf.Clamp01(Mathf.SmoothDamp(raisedWeaponBlend, raising ? 1f : 0f,
                ref raisedWeaponVelocity, raising ? .085f : .15f, Mathf.Infinity, Mathf.Min(dt, .1f)));
            Vector3 hand;
            Quaternion rotation;
            if (gun && !throwing)
            {
                // Low ready: the stock sits under the right armpit, with the
                // receiver below the upper arm and the muzzle slightly lowered.
                WeaponPoseFamily family=WeaponPose.Family(player.Weapon.CurrentType);
                Vector3 carry = family==WeaponPoseFamily.Pistol ? (forward*.96f-right*.10f-up*.16f).normalized
                    : family==WeaponPoseFamily.Heavy ? (forward*.88f-right*.35f-up*.16f).normalized
                    : (forward * .78f - right * .56f - up * .18f).normalized;
                rotation = Quaternion.LookRotation(Vector3.Slerp(carry, aim, raisedWeaponBlend), up);
                // Keep the receiver on the right shoulder line and ahead of the
                // torso. The old central, rearward aim target put the stock through
                // the chest/cape even when both hand constraints were satisfied.
                hand = chest.position + right * Mathf.Lerp(.15f, .18f, raisedWeaponBlend)
                    + forward * Mathf.Lerp(.10f, .14f, raisedWeaponBlend)
                    - up * Mathf.Lerp(.12f, .015f, raisedWeaponBlend);
                float carryMotion = locomotion * (1f - raisedWeaponBlend)
                    * (player.Weapon != null && player.Weapon.IsReloading ? .2f : 1f);
                if(family==WeaponPoseFamily.Heavy)carryMotion*=.62f;
                float shoulderSwing = Mathf.Cos(locomotionPhase + .34f);
                float stepCompression = 1f - Mathf.Cos(locomotionPhase * 2f);
                hand += right * shoulderSwing * Mathf.Lerp(.007f, .017f, runBlend) * carryMotion
                    - up * stepCompression * Mathf.Lerp(.006f, .013f, runBlend) * carryMotion
                    + forward * shoulderSwing * Mathf.Lerp(.015f, .036f, runBlend) * carryMotion;
                Vector3 inertia = motionTransitions.CarryOffset * (1f-raisedWeaponBlend) * (reload ? .25f : 1f);
                hand += right*inertia.x + up*inertia.y + forward*inertia.z;
                rotation *= Quaternion.Euler(Mathf.Sin(locomotionPhase) * 4f * carryMotion,
                    Mathf.Sin(locomotionPhase) * 3f * carryMotion, Mathf.Cos(locomotionPhase) * 2f * carryMotion);
                if (reload)
                {
                    float service = PoseMath.Envelope(player.Weapon.ReloadProgress, .12f, .92f);
                    // Tilt the receiver toward the supporting hand while keeping
                    // the right grip and stock at their existing shoulder line.
                    hand -= up * (.025f * service);
                    rotation *= Quaternion.Euler(0f, (family==WeaponPoseFamily.Pistol?10f:family==WeaponPoseFamily.Heavy?3f:5f) * service,
                        (family==WeaponPoseFamily.Pistol?-14f:family==WeaponPoseFamily.Heavy?-4f:-7f) * service);
                }
                if (belly > 0f)
                {
                    Vector3 proneHand = chest.position + right * .18f + forward * .17f + Vector3.up * .025f;
                    hand = Vector3.Lerp(hand, proneHand, belly);
                    Vector3 proneAim = aiming || player.Weapon != null && player.Weapon.IsFiringRecently ? aim
                        : (forward - Vector3.up * .06f).normalized;
                    rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(proneAim, Vector3.up), belly);
                }
                // Follow the body's headward axis through flight. Both hands lift
                // the rifle across and ahead of the head, then lower it as the
                // character braces and stands. Raising the source clip alone is
                // insufficient because the final hand constraints own the pose.
                float overhead = diveBlend * (1f - Mathf.SmoothStep(0f, 1f, diveRecovery)) * (1f - impact * .32f);
                Vector3 overheadHand = chest.position + visualRoot.up * .35f
                    + visualRoot.right * .21f - visualRoot.forward * .04f;
                Quaternion overheadRotation = Quaternion.LookRotation(
                    -visualRoot.right * .96f + visualRoot.up * .24f - visualRoot.forward * .10f, -visualRoot.forward);
                hand = Vector3.Lerp(hand, overheadHand, overhead);
                rotation = Quaternion.Slerp(rotation, overheadRotation, overhead);
            }
            else
            {
                float windup = throwAimActive ? 1f : 0f;
                float follow = 0f;
                if (throwing)
                {
                    float t = 1f - throwGestureTimer / 0.75f;
                    windup = 1f - Mathf.SmoothStep(0f, 1f, t / 0.3f);
                    follow = t < 0.36f ? Mathf.SmoothStep(0f, 1f, t / 0.36f)
                        : t < 0.62f ? Mathf.Lerp(1f, 0.5f, Mathf.SmoothStep(0f, 1f, (t - 0.36f) / 0.26f))
                        : Mathf.Lerp(0.5f, 0f, Mathf.SmoothStep(0f, 1f, (t - 0.62f) / 0.38f));
                }
                hand = chest.position + right * (0.26f + 0.06f * windup - 0.08f * follow)
                    + forward * (0.13f - 0.19f * windup + 0.32f * follow)
                    + up * (-0.18f + 0.32f * windup + 0.11f * follow);
                rotation = Quaternion.LookRotation(Vector3.Slerp(forward, aim, windup), up)
                    * Quaternion.Euler(-35f * windup + 25f * follow, 0f, -12f * windup);
            }
            Quaternion wristRotation = rotation * Quaternion.Inverse(wristToAttachment);
            Vector3 attachmentOffset = wristRotation * Vector3.Scale(wristAttachmentOffset, wristRight.lossyScale);
            Vector3 wristTarget = hand - attachmentOffset;
            Vector3 localTarget = player.transform.InverseTransformPoint(wristTarget);
            Quaternion localRotation = Quaternion.Inverse(player.transform.rotation) * rotation;
            if (!holdingPoseInitialized) { heldPosition = localTarget; heldRotation = localRotation; holdingPoseInitialized = true; }
            float blend = 1f - Mathf.Exp(-dt * 18f);
            float handSpeed = Mathf.Lerp(1.6f, 3.4f, diveBlend);
            heldPosition = Vector3.MoveTowards(heldPosition, Vector3.Lerp(heldPosition, localTarget, blend), dt * handSpeed);
            heldRotation = Quaternion.Slerp(heldRotation, localRotation, blend);
            Quaternion worldRotation = ShotGripRotation;
            SolveArmIk(armRight, elbowRight, wristRight, ShotGripPosition);
            wristRight.rotation = worldRotation * Quaternion.Inverse(wristToAttachment);
            AttachHeldItem(gun, throwing, worldRotation);
            Vector3 leftTarget = gun && !throwing && player.Weapon != null && player.Weapon.SupportGrip != null
                ? player.Weapon.SupportGrip.position
                : chest.position - right * 0.25f + forward * 0.17f - up * 0.18f;
            if (!gun && !throwing && !throwAimActive)
                leftTarget += forward * Mathf.Sin(locomotionPhase + Mathf.PI) * .12f * locomotion
                    + up * Mathf.Cos(locomotionPhase + Mathf.PI) * .035f * locomotion;
            if (reload)
            {
                float t = player.Weapon.ReloadProgress;
                Vector3 belt = hips.position - right * 0.17f + forward * 0.17f;
                Transform magazine = player.Weapon.MagazineInteraction;
                Transform bolt = player.Weapon.BoltInteraction;
                Vector3 support = player.Weapon.SupportGrip != null ? player.Weapon.SupportGrip.position : leftTarget;
                if (magazine != null)
                    leftTarget = WeaponPose.ReloadHand(player.Weapon.CurrentType,t, support, magazine.position - up * .015f,
                        belt, bolt != null ? bolt.position : support, up, -right);
            }
            if (reload || !gun || throwing) { returningSupportHand = true; supportHandReturnTime = .34f; }
            else supportHandReturnTime = Mathf.Max(0f, supportHandReturnTime - dt);
            // Smooth the target itself before the final contact solve. Smoothing
            // only bone rotations gets undone by IK when a reload starts/cancels.
            Vector3 desiredLeft = player.transform.InverseTransformPoint(leftTarget);
            if (!holdingLeftInitialized) { heldLeftPosition = desiredLeft; holdingLeftInitialized = true; }
            Vector3 smoothLeft = Vector3.Lerp(heldLeftPosition, desiredLeft, 1f - Mathf.Exp(-dt * 14f));
            heldLeftPosition = Vector3.MoveTowards(heldLeftPosition, smoothLeft, dt * handSpeed);
            leftTarget = player.transform.TransformPoint(heldLeftPosition);
            if (returningSupportHand && gun && !reload && !throwing && player.Weapon.SupportGrip != null
                && (Vector3.Distance(leftTarget, player.Weapon.SupportGrip.position) < .012f || supportHandReturnTime <= 0f))
                returningSupportHand = false;
            SolveArmIk(armLeft, elbowLeft, wristLeft, leftTarget);
            if (gun && !reload && !throwing && wristLeft != null)
            {
                // Align the palm to the support grip, preserving the imported wrist basis.
                Quaternion wristBasis = Quaternion.Inverse(wristToAttachment);
                wristLeft.rotation = worldRotation * wristBasis * Quaternion.Euler(0f, 0f, 12f);
            }
            if (actionAnimation != null && actionAnimation.Active)
            {
                Vector3 rightPole = armRight.position + ArmPole(1f);
                Vector3 leftPole = armLeft.position + ArmPole(-1f);
                actionAnimation.ApplyHands(ShotGripPosition, wristRight.rotation,
                    leftTarget, wristLeft.rotation, rightPole, leftPole);
                // The rig evaluates in the same graph as the clip. Reattach after its final
                // solve so the gun follows the actual wrist, including reach constraints.
                AttachHeldItem(gun, throwing, worldRotation);
            }
            heldLeftTarget = leftTarget;
            heldLeftRotation = wristLeft.rotation;
            hasFinalHandTargets = true;
        }

        private void FinalizeHandContacts(bool gun, bool throwing, float dt)
        {
            if (!hasFinalHandTargets) return;
            Quaternion rotation = ShotGripRotation;
            SolveArmIk(armRight, elbowRight, wristRight, ShotGripPosition);
            LimitFinalArm(armRight, elbowRight, ref finalArmRight, ref finalElbowRight, dt);
            wristRight.rotation = rotation * Quaternion.Inverse(wristToAttachment);
            AttachHeldItem(gun, throwing, rotation);
            bool reload = player.Weapon != null && player.Weapon.IsReloading;
            Vector3 target = gun && !throwing && !reload && !returningSupportHand && player.Weapon.SupportGrip != null
                ? player.Weapon.SupportGrip.position : heldLeftTarget;
            SolveArmIk(armLeft, elbowLeft, wristLeft, target);
            LimitFinalArm(armLeft, elbowLeft, ref finalArmLeft, ref finalElbowLeft, dt);
            wristLeft.rotation = heldLeftRotation;
            finalArmsInitialized = true;
        }

        private void LimitFinalArm(Transform upper, Transform elbow, ref Quaternion previousUpper,
            ref Quaternion previousElbow, float dt)
        {
            // Contact IK is the last writer. Bound its final rotations as well as
            // the authored pose so action cancellation cannot snap a joint.
            if (finalArmsInitialized)
            {
                upper.localRotation = Quaternion.RotateTowards(previousUpper, upper.localRotation, dt * 1200f);
                elbow.localRotation = Quaternion.RotateTowards(previousElbow, elbow.localRotation, dt * 1200f);
            }
            previousUpper = upper.localRotation; previousElbow = elbow.localRotation;
        }

        private void AttachHeldItem(bool gun, bool throwing, Quaternion rotation)
        {
            if (weaponMount == null || wristRight == null || player == null) return;
            Vector3 mountPoint = RightHandAnchor != null ? RightHandAnchor.position : wristRight.position;
            weaponMount.SetPositionAndRotation(mountPoint, rotation);
            if (gun && !throwing && player.Weapon != null && player.Weapon.RearGrip != null)
                weaponMount.position += mountPoint - player.Weapon.RearGrip.position;
        }

        private void OnDestroy()
        {
            if (actionAnimation != null) actionAnimation.Dispose();
        }

        private void CaptureFingers()
        {
            for (int side = 0; side < 2; side++)
            {
                string suffix = side == 0 ? "L" : "R";
                Transform index = FindBone("Index_01_" + suffix), pinky = FindBone("Pinky_01_" + suffix);
                if (index == null || pinky == null) continue;
                Vector3 across = (pinky.position - index.position).normalized;
                foreach (string digit in new[] { "Index", "Middle", "Ring", "Pinky", "Thumb" })
                    for (int segment = 1; segment <= 3; segment++)
                    {
                        Transform bone = FindBone(digit + "_0" + segment + "_" + suffix);
                        if (bone == null) continue;
                        fingers.Add(new FingerJoint { Bone = bone, Rest = bone.localRotation,
                            Axis = bone.InverseTransformDirection(across) * (side == 0 ? 1f : -1f), Segment = segment,
                            Left = side == 0, Index = digit == "Index", Thumb = digit == "Thumb" });
                    }
            }
        }

        private void UpdateFingerGrip(bool twoHanded, bool aiming, float dt)
        {
            bool reloading = player != null && player.Weapon != null && player.Weapon.IsReloading;
            float progress = reloading ? player.Weapon.ReloadProgress : 0f;
            foreach (FingerJoint finger in fingers)
            {
                float angle = finger.Thumb ? 18f : finger.Segment == 1 ? 32f : finger.Segment == 2 ? 52f : 24f;
                if (finger.Index && !finger.Left)
                    angle = angle * (aiming ? .65f : .4f) + shotMotion.Trigger * 13f;
                if (finger.Left && !twoHanded) angle *= 0.35f;
                if (finger.Left && reloading) angle *= Mathf.Lerp(.3f, .8f, PlayerMotionTransitions.MagazineGrip(progress));
                Quaternion desired = finger.Rest * Quaternion.AngleAxis(angle, finger.Axis);
                finger.Bone.localRotation = Quaternion.Slerp(finger.Bone.localRotation, desired, 1f - Mathf.Exp(-dt * 18f));
            }
        }

        private void SmoothJointTransitions(float deltaTime)
        {
            float blend = 1f - Mathf.Exp(-Mathf.Min(deltaTime, 0.1f) * 22f);
            foreach (var entry in baseRotations)
            {
                Transform bone = entry.Key;
                if (bone == null || bone == tailRoot) continue;
                Quaternion previous;
                if (!previousPose.TryGetValue(bone, out previous)) previous = entry.Value;
                Quaternion smoothed = Quaternion.Slerp(previous, bone.localRotation, blend);
                bone.localRotation = Quaternion.RotateTowards(previous, smoothed, deltaTime * 720f);
                previousPose[bone] = bone.localRotation;
            }
        }

        private static float GaitSwing(float phase)
        {
            const float stance = 0.62f;
            return phase < stance ? Mathf.Lerp(1f, -1f, phase / stance)
                : Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, (phase - stance) / (1f - stance)));
        }

        private static float GaitLift(float phase)
        {
            return phase < 0.62f ? 0f : Mathf.Sin((phase - 0.62f) / 0.38f * Mathf.PI);
        }

        private void CaptureSecondaryBones()
        {
            foreach (Transform bone in GetComponentsInChildren<Transform>())
            {
                string name = bone.name;
                if (!name.EndsWith("_00", System.StringComparison.Ordinal)) continue;
                int kind = name.StartsWith("Sp_He_Hair", System.StringComparison.Ordinal) ? 0
                    : name.StartsWith("Sp_He_Ear", System.StringComparison.Ordinal) ? 1
                    : name.StartsWith("Sp_Hi_MSkirt", System.StringComparison.Ordinal)
                        || name.StartsWith("Sp_Ch_Mantle", System.StringComparison.Ordinal)
                        || name.StartsWith("Sp_Ch_Ribbon", System.StringComparison.Ordinal) ? 2 : -1;
                if (kind >= 0) secondaryBones.Add(new SecondaryBone
                    { Bone = bone, RestRotation = bone.localRotation, Kind = kind });
            }
        }

        private void UpdateSecondaryMotion(float movement, bool running, float deltaTime)
        {
            float step = Mathf.Min(deltaTime, 0.1f);
            Vector3 localVelocity = player != null ? player.LocalMovementVelocity / 7.2f : Vector3.forward * movement;
            for (int i = 0; i < secondaryBones.Count; i++)
            {
                SecondaryBone state = secondaryBones[i];
                float phase = locomotionPhase * 0.6f + i * 0.73f;
                float strength = state.Kind == 0 ? 5f : state.Kind == 1 ? 1.6f : 3.2f;
                Vector3 desired = new Vector3(
                    movement * strength * Mathf.Lerp(1f, 1.35f, runBlend) + Mathf.Sin(phase) * movement * 1.2f + diveBlend * strength,
                    Mathf.Sin(phase * 0.7f) * (0.25f + movement) * (state.Kind == 1 ? 1.5f : 2f),
                    -Mathf.Clamp(localVelocity.x, -1f, 1f) * strength * 0.6f);
                // Analytic critically damped spring stays stable across varying frame times.
                Vector3 displacement = state.Offset - desired;
                Vector3 impulse = (state.Velocity + displacement * 10f) * step;
                float decay = Mathf.Exp(-10f * step);
                state.Offset = desired + (displacement + impulse) * decay;
                state.Velocity = (state.Velocity - impulse * 10f) * decay;
                state.Bone.localRotation = state.RestRotation * Quaternion.Euler(state.Offset);
            }
        }

        private void CaptureBones()
        {
            boneLookup.Clear();
            foreach (Transform bone in GetComponentsInChildren<Transform>(true))
                if (!boneLookup.ContainsKey(bone.name)) boneLookup.Add(bone.name, bone);
            hips = FindBone("Hips") ?? FindBone("Hip") ?? FindBone("Pelvis");
            spine = FindBone("Spine");
            chest = FindBone("Chest");
            neck = FindBone("Neck");
            head = FindBone("Head");
            thighLeft = FindBone("Thigh_L");
            thighRight = FindBone("Thigh_R");
            kneeLeft = FindBone("Knee_L");
            kneeRight = FindBone("Knee_R");
            footLeft = FindBone("Foot_L") ?? FindBone("Ankle_L");
            footRight = FindBone("Foot_R") ?? FindBone("Ankle_R");
            shoulderLeft = FindBone("Shoulder_L");
            shoulderRight = FindBone("Shoulder_R");
            armLeft = FindBone("Arm_L");
            armRight = FindBone("Arm_R");
            elbowLeft = FindBone("Elbow_L");
            elbowRight = FindBone("Elbow_R");
            wristLeft = FindBone("Wrist_L");
            wristRight = FindBone("Wrist_R");
            tailRoot = FindBone("Sp_Hi_Tail0_B_00");
            RightHandAnchor = FindBone("Hand_Attach_R");

            Transform[] bones =
            {
                hips,
                spine,
                chest,
                neck,
                head,
                thighLeft,
                thighRight,
                kneeLeft,
                kneeRight,
                footLeft,
                footRight,
                shoulderLeft,
                shoulderRight,
                armLeft,
                armRight,
                elbowLeft,
                elbowRight,
                wristLeft,
                wristRight,
                tailRoot
            };

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null)
                {
                    continue;
                }

                baseRotations[bones[i]] = bones[i].localRotation;
                basePositions[bones[i]] = bones[i].localPosition;
            }
        }

        private Transform FindBone(string boneName)
        {
            return boneLookup.TryGetValue(boneName, out Transform bone) ? bone : null;
        }

        private void ApplyRotation(Transform bone, Vector3 eulerOffset)
        {
            if (bone == null)
            {
                return;
            }

            Quaternion baseline;
            if (!baseRotations.TryGetValue(bone, out baseline))
            {
                baseline = bone.localRotation;
                baseRotations[bone] = baseline;
            }

            bone.localRotation = baseline * Quaternion.Euler(eulerOffset);
        }

        private void ApplyWorldRotation(
            Transform bone,
            Vector3 worldAxis,
            float angle,
            Vector3 localTwist)
        {
            if (bone == null)
            {
                return;
            }

            Quaternion baseline;
            if (!baseRotations.TryGetValue(bone, out baseline))
            {
                baseline = bone.localRotation;
                baseRotations[bone] = baseline;
            }

            Quaternion worldRotation = Quaternion.AngleAxis(angle, worldAxis);
            Quaternion localDelta = Quaternion.Inverse(bone.parent.rotation)
                * worldRotation
                * bone.parent.rotation;
            bone.localRotation = localDelta * baseline * Quaternion.Euler(localTwist);
        }

        private void SolveArmIk(
            Transform upperArm,
            Transform elbow,
            Transform wrist,
            Vector3 target)
        {
            if (upperArm == null || elbow == null || wrist == null)
            {
                return;
            }

            float side = upperArm == armLeft ? -1f : 1f;
            float swing = Mathf.Sin(locomotionPhase + (side < 0f ? 0f : Mathf.PI))
                * locomotionBlend * runBlend * (1f - raisedWeaponBlend) * .10f;
            Vector3 pole = ArmPole(side) - visualRoot.forward * swing;
            PoseMath.SolveTwoBone(upperArm, elbow, wrist, target, pole);
        }

        private Vector3 ArmPole(float side)
        {
            float overhead = diveBlend * (1f - Mathf.SmoothStep(0f, 1f, diveRecovery));
            Vector3 tucked = visualRoot.right * side * .32f - visualRoot.forward * .30f - visualRoot.up * .55f;
            Vector3 lifted = visualRoot.right * side * .48f - visualRoot.forward * .30f + visualRoot.up * .04f;
            Vector3 result = Vector3.Lerp(tucked, lifted, overhead);
            Vector3 prone = player.transform.right * side * .38f - player.transform.forward * .16f - Vector3.up * .28f;
            return Vector3.Lerp(result, prone, proneBlend * (1f - overhead));
        }

        private static void RotateJointToward(
            Transform joint,
            Transform endEffector,
            Vector3 target,
            float maxDegrees)
        {
            Vector3 toEnd = endEffector.position - joint.position;
            Vector3 toTarget = target - joint.position;
            if (toEnd.sqrMagnitude < 0.000001f || toTarget.sqrMagnitude < 0.000001f)
            {
                return;
            }

            Quaternion delta = Quaternion.FromToRotation(toEnd, toTarget);
            joint.rotation = Quaternion.RotateTowards(
                joint.rotation,
                delta * joint.rotation,
                maxDegrees);
        }

        private void FitToCharacterHeight()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            if (bounds.size.y <= 0.01f)
            {
                return;
            }

            float scale = TargetHeight / bounds.size.y;
            visualRoot.localScale = Vector3.one * scale;

            Renderer[] scaledRenderers = GetComponentsInChildren<Renderer>(true);
            Bounds scaledBounds = scaledRenderers[0].bounds;
            for (int i = 1; i < scaledRenderers.Length; i++)
            {
                scaledBounds.Encapsulate(scaledRenderers[i].bounds);
            }
            visualRoot.position += Vector3.up
                * (visualRoot.parent.position.y - scaledBounds.min.y + 0.015f);
        }

        private void CreatePosePivot(Transform parent)
        {
            GameObject pivot = new GameObject("Avatar Pose Pivot");
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            poseRoot = pivot.transform;
            visualRoot.SetParent(poseRoot, true);
        }

        private void ApplyTextures()
        {
            Texture2D body = DeploymentAssets.Load<Texture2D>("Player/TokaiTeio/textures/tex_bdy1003_00_diff");
            Texture2D eye = DeploymentAssets.Load<Texture2D>("Player/TokaiTeio/textures/tex_chr1003_00_eye0");
            Texture2D face = DeploymentAssets.Load<Texture2D>("Player/TokaiTeio/textures/tex_chr1003_00_face_diff");
            Texture2D hair = DeploymentAssets.Load<Texture2D>("Player/TokaiTeio/textures/tex_chr1003_00_hair_diff");
            Texture2D tail = DeploymentAssets.Load<Texture2D>("Player/TokaiTeio/textures/tex_tail0001_00_1003_diff");

            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
            {
                Material[] materials = renderers[rendererIndex].sharedMaterials;
                for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    Material original = materials[materialIndex];
                    string name = original != null ? original.name.ToLowerInvariant() : string.Empty;
                    Texture2D texture = body;
                    if (name.Contains("face") || name.Contains("mayu"))
                    {
                        texture = face;
                    }
                    else if (name.Contains("eye"))
                    {
                        texture = eye;
                    }
                    else if (name.Contains("hair"))
                    {
                        texture = hair;
                    }
                    else if (name.Contains("tail"))
                    {
                        texture = tail;
                    }

                    materials[materialIndex] = CreateMaterial(name, texture);
                }

                renderers[rendererIndex].sharedMaterials = materials;
                SkinnedMeshRenderer skin = renderers[rendererIndex] as SkinnedMeshRenderer;
                if (skin != null)
                {
                    skin.enabled = true;
                    // Procedural poses can extend beyond the FBX bind-pose bounds.
                    Bounds bounds = skin.localBounds;
                    bounds.Expand(bounds.size * 0.8f);
                    skin.localBounds = bounds;
                    skin.quality = SkinQuality.Bone4;
                }
            }
        }

        private static Material CreateMaterial(string name, Texture2D texture)
        {
            Material cached;
            if (avatarMaterials.TryGetValue(name, out cached) && cached != null) return cached;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            }
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            Material material = new Material(shader);
            material.name = "TokaiTeio_" + name;
            material.mainTexture = texture;
            material.color = Color.white;
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", Color.white);
            }
            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", texture);
            }
            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", 0f);
            }
            string surface = name.Contains("eye") ? "eye" : name.Contains("face") || name.Contains("mayu") ? "face"
                : name.Contains("hair") ? "hair" : name.Contains("tail") ? "tail" : "body";
            Texture2D normal = DeploymentAssets.Load<Texture2D>("Player/TokaiTeio/refined/" + surface + "_Normal");
            Texture2D mask = DeploymentAssets.Load<Texture2D>("Player/TokaiTeio/refined/" + surface + "_MetallicSmoothness");
            if (normal != null && material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", surface == "body" ? 0.48f : 0.24f);
                material.EnableKeyword("_NORMALMAP");
            }
            if (mask != null && material.HasProperty("_MetallicGlossMap"))
            {
                material.SetTexture("_MetallicGlossMap", mask);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (surface == "body")
                SurfaceDetail.Apply(material, "Fabric", 3f, .32f,
                    DeploymentAssets.Load<Texture2D>("SurfaceDetails/PlayerFabric_Mask"));
            else if (surface == "hair" || surface == "tail")
                SurfaceDetail.Apply(material, "Machined", 1.5f, .10f);
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", mask != null ? 1f : name.Contains("eye") ? 0.65f : name.Contains("hair") ? 0.3f : 0.18f);
            }
            else if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", 0.18f);
            }

            if (name.Contains("hair") || name.Contains("mayu"))
            {
                // Write depth for hair cards, preserving alpha edges without transparent sorting artifacts.
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.35f);
                material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            else if (name.Contains("eye"))
            {
                if (material.HasProperty("_Surface"))
                {
                    material.SetFloat("_Surface", 1f);
                }
                if (material.HasProperty("_Blend"))
                {
                    material.SetFloat("_Blend", 0f);
                }
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.DisableKeyword("_ALPHATEST_ON");
                material.EnableKeyword("_ALPHABLEND_ON");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = 3000;
            }
            avatarMaterials[name] = material;
            return material;
        }

        private void BuildWeaponMount(Transform parent, out Transform weaponMount)
        {
            GameObject mount = new GameObject("Weapon Mount");
            if (RightHandAnchor != null)
            {
                mount.transform.SetParent(RightHandAnchor, false);
                mount.transform.localPosition = Vector3.zero;
                mount.transform.localRotation = Quaternion.identity;
                Vector3 parentScale = RightHandAnchor.lossyScale;
                mount.transform.localScale = new Vector3(
                    1f / Mathf.Max(0.001f, parentScale.x),
                    1f / Mathf.Max(0.001f, parentScale.y),
                    1f / Mathf.Max(0.001f, parentScale.z));
            }
            else
            {
                mount.transform.SetParent(parent, false);
                mount.transform.localPosition = new Vector3(0.27f, 1.22f, 0.38f);
                mount.transform.localRotation = Quaternion.identity;
            }

            weaponMount = mount.transform;
            this.weaponMount = mount.transform;
        }
    }
}
