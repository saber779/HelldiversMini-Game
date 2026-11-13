using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Animations.Rigging;
using UnityEngine.Playables;

namespace MiniHelldivers
{
    // One manually evaluated graph gives gameplay, keyframed clips and hand constraints
    // a deterministic order. Root movement remains owned by CharacterController.
    internal sealed class PlayerActionAnimation
    {
        private const string Folder = "Player/TokaiTeio/Animations/";
        private PlayableGraph graph;
        private AnimatorControllerPlayable locomotion;
        private AnimationMixerPlayable body;
        private AnimationMixerPlayable transitions;
        private AnimationMixerPlayable stanceMixer;
        internal static readonly string[] StanceNames = { "CrouchIdle", "CrouchWalkCarry", "CrouchWalkLeft", "CrouchWalkRight", "CrouchWalkBackward",
            "ProneIdle", "ProneCrawlCarry", "ProneCrawlLeft", "ProneCrawlRight", "ProneCrawlBackward", "ProneAim" };
        private readonly AnimationClip[] stanceClips = new AnimationClip[11];
        private readonly AnimationClipPlayable[] stanceActions = new AnimationClipPlayable[11];
        private readonly float[] stanceWeights = new float[11];
        private float stanceBlend;
        private float crouchWeight, proneWeight, crouchVelocity, proneVelocity;
        internal string CurrentStanceAction { get; private set; }
        private AnimationMixerPlayable upper;
        private AnimationLayerMixerPlayable layers;
        private readonly AnimationClipPlayable[] actions = new AnimationClipPlayable[11];
        private readonly AnimationClip[] clips = new AnimationClip[11];
        private readonly float[] actionWeights = new float[11];
        private readonly float[] actionVelocities = new float[11];
        private RigBuilder builder;
        private TwoBoneIKConstraint rightArm, leftArm;
        private Transform rightTarget, leftTarget, rightHint, leftHint;
        private Transform targetsRoot;
        private float overlayBlend;
        private float overlayVelocity;
        private Vector3 gaitDirection = Vector3.forward;
        private AvatarMask standingUpperMask, proneUpperMask;
        private bool usingProneMask;
        internal static readonly string[] MotionNames = { "MoveStart", "MoveStop", "TurnLeft", "TurnRight",
            "JumpRise", "JumpFall", "JumpLand", "DiveFlight", "DiveRecover" };
        private readonly AnimationClipPlayable[] motions = new AnimationClipPlayable[9];
        private readonly AnimationClip[] motionClips = new AnimationClip[9];
        private readonly float[] motionWeights = new float[9];
        private readonly float[] motionSamples = new float[9];
        private int selectedMotion = -1;
        private float motionTime, motionBlend, landingTime, turnAngle, turnCooldown;
        private bool wasMoving, wasAirborne, wasDiving;
        internal string CurrentMotion { get; private set; }
        internal float MotionWeight { get { return motionBlend; } }
        internal bool Active { get; private set; }
        internal bool IsValid { get { return graph.IsValid(); } }
        internal string CurrentAction { get; private set; }
        internal int EvaluationCount { get; private set; }
        // Format diagnostics only when a validation fails, never in the per-frame path.
        internal string HandDiagnostics { get { return " rightError=" + Vector3.Distance(rightArm.data.tip.position, rightTarget.position)
            + " leftError=" + Vector3.Distance(leftArm.data.tip.position, leftTarget.position); } }
        internal TwoBoneIKConstraint RightConstraint { get { return rightArm; } }
        internal TwoBoneIKConstraint LeftConstraint { get { return leftArm; } }

        internal bool Initialize(PlayerAvatar avatar, Transform armR, Transform elbowR, Transform wristR,
            Transform armL, Transform elbowL, Transform wristL)
        {
            RuntimeAnimatorController controller = DeploymentAssets.Load<RuntimeAnimatorController>(Folder + "PlayerLocomotion");
            AvatarMask mask = DeploymentAssets.Load<AvatarMask>(Folder + "UpperBody");
            standingUpperMask = mask;
            proneUpperMask = DeploymentAssets.Load<AvatarMask>(Folder + "ProneUpperBody");
            string[] names = { "AimPose", "Reload", "ThrowableHold", "ThrowReady", "Throw",
                "AimPistol","ReloadPistol","AimHeavy","ReloadHeavy","CarryPistol","CarryHeavy" };
            for (int i = 0; i < names.Length; i++)
            {
                clips[i] = DeploymentAssets.Load<AnimationClip>(Folder + names[i]);
                if (clips[i] == null) return false;
            }
            for (int i = 0; i < MotionNames.Length; i++)
            {
                motionClips[i] = DeploymentAssets.Load<AnimationClip>(Folder + MotionNames[i]);
                if (motionClips[i] == null) return false;
            }
            for (int i = 0; i < StanceNames.Length; i++)
            {
                stanceClips[i] = DeploymentAssets.Load<AnimationClip>(Folder + StanceNames[i]);
                if (stanceClips[i] == null) return false;
            }
            if (controller == null || mask == null || proneUpperMask == null) return false;
            Animator animator = avatar.GetComponent<Animator>();
            if (animator == null) animator = avatar.gameObject.AddComponent<Animator>();
            animator.enabled = true; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            builder = avatar.gameObject.AddComponent<RigBuilder>(); builder.enabled = false;
            Transform rigRoot = Child(avatar.transform, "Player Grip Rig");
            Rig rig = rigRoot.gameObject.AddComponent<Rig>();
            targetsRoot = Child(avatar.transform.parent, "Player Grip Targets");
            rightArm = MakeArm(rigRoot, targetsRoot, "Right hand", armR, elbowR, wristR, out rightTarget, out rightHint);
            leftArm = MakeArm(rigRoot, targetsRoot, "Left hand", armL, elbowL, wristL, out leftTarget, out leftHint);
            builder.layers.Add(new RigLayer(rig));
            // The controller playable below owns locomotion. Assigning the same
            // controller to Animator also runs an automatic idle graph each frame,
            // overwriting the manually sampled legs, wrists and attached weapon.
            animator.runtimeAnimatorController = null;
            animator.Rebind();
            graph = PlayableGraph.Create("Tokai Teio Authored Actions"); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            locomotion = AnimatorControllerPlayable.Create(graph, controller); locomotion.SetSpeed(0d);
            transitions = AnimationMixerPlayable.Create(graph, motions.Length);
            for (int i = 0; i < motions.Length; i++)
            {
                motions[i] = AnimationClipPlayable.Create(graph, motionClips[i]); motions[i].SetSpeed(0d);
                graph.Connect(motions[i], 0, transitions, i);
            }
            stanceMixer = AnimationMixerPlayable.Create(graph, StanceNames.Length);
            for (int i = 0; i < stanceActions.Length; i++)
            {
                stanceActions[i] = AnimationClipPlayable.Create(graph, stanceClips[i]); stanceActions[i].SetSpeed(0d);
                graph.Connect(stanceActions[i], 0, stanceMixer, i);
            }
            body = AnimationMixerPlayable.Create(graph, 3);
            graph.Connect(locomotion, 0, body, 0); body.SetInputWeight(0, 1f);
            graph.Connect(transitions, 0, body, 1);
            graph.Connect(stanceMixer, 0, body, 2);
            upper = AnimationMixerPlayable.Create(graph, names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                actions[i] = AnimationClipPlayable.Create(graph, clips[i]); actions[i].SetSpeed(0d);
                graph.Connect(actions[i], 0, upper, i);
            }
            actionWeights[0] = 1f; upper.SetInputWeight(0, 1f);
            layers = AnimationLayerMixerPlayable.Create(graph, 2);
            graph.Connect(body, 0, layers, 0); layers.SetInputWeight(0, 1f);
            graph.Connect(upper, 0, layers, 1); layers.SetLayerMaskFromAvatarMask(1, mask);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Keyframed player body", animator);
            output.SetSourcePlayable(layers);
            if (!builder.Build(graph)) { Dispose(); return false; }
            // Connect the package's sync and IK jobs directly after the body mixer.
            // Multiple PreviousInputs outputs depend on Unity's animation update pass;
            // a serial chain also works when gameplay samples twice in one frame.
            Playable previous = layers;
            var outputs = new System.Collections.Generic.List<PlayableOutput>();
            for (int i = 1; i < graph.GetOutputCount(); i++) outputs.Add(graph.GetOutput(i));
            foreach (PlayableOutput rigOutput in outputs)
            {
                Playable tail = rigOutput.GetSourcePlayable(), first = tail;
                while (first.GetInputCount() > 0 && first.GetInput(0).IsValid()) first = first.GetInput(0);
                first.AddInput(previous, 0, 1f); previous = tail;
                graph.DestroyOutput(rigOutput);
            }
            output.SetSourcePlayable(previous);
            graph.Play();
            return true;
        }

        private static Transform Child(Transform parent, string name)
        { Transform child = new GameObject(name).transform; child.SetParent(parent, false); return child; }
        private static TwoBoneIKConstraint MakeArm(Transform parent, Transform targets, string name, Transform root, Transform mid, Transform tip,
            out Transform target, out Transform hint)
        {
            Transform holder = Child(parent, name);
            target = Child(targets, name + " Grip Target"); hint = Child(targets, name + " Elbow Hint");
            target.SetPositionAndRotation(tip.position, tip.rotation); hint.position = mid.position;
            TwoBoneIKConstraint constraint = holder.gameObject.AddComponent<TwoBoneIKConstraint>();
            TwoBoneIKConstraintData data = constraint.data;
            data.root = root; data.mid = mid; data.tip = tip; data.target = target; data.hint = hint;
            data.targetPositionWeight = 1f; data.targetRotationWeight = 1f; data.hintWeight = 0.7f;
            constraint.data = data; constraint.weight = 1f;
            return constraint;
        }

        internal void Sample(float speed, float phase, bool airborne, bool diving, bool aiming, bool gun,
            bool reloading, float reloadProgress, bool throwAim, float throwProgress, float dt,
            Vector3 direction, float yawDelta, float verticalSpeed, bool diveLanding, float recoveryProgress,
            PlayerStance stance = PlayerStance.Standing, WeaponType weaponType = WeaponType.PrimaryLiberator)
        {
            if (!IsValid || dt <= 0f) return;
            Active = true;
            direction.y = 0f;
            direction = direction.sqrMagnitude > .01f ? direction.normalized : Vector3.forward;
            locomotion.SetFloat("Speed", speed);
            gaitDirection = Vector3.Lerp(gaitDirection, direction, 1f - Mathf.Exp(-dt * 16f));
            locomotion.SetFloat("MoveX", gaitDirection.x); locomotion.SetFloat("MoveZ", gaitDirection.z);
            locomotion.Play("Locomotion", 0, phase);
            SampleMotion(speed, airborne, diving, yawDelta, verticalSpeed, diveLanding, recoveryProgress, dt);
            SampleStance(stance, speed, phase, direction, aiming, diving, dt);
            int action = throwProgress >= 0f ? 4 : reloading ? 1 : !gun ? throwAim ? 3 : 2 : 0;
            WeaponPoseFamily family=WeaponPose.Family(weaponType);
            if(gun && throwProgress<0f && stance==PlayerStance.Standing && !diving)
                action=family==WeaponPoseFamily.Pistol ? reloading?6:aiming?5:9
                    :family==WeaponPoseFamily.Heavy ? reloading?8:aiming?7:10 :action;
            bool proneMask = (stance == PlayerStance.Prone || proneWeight > .1f) && !diving;
            if (proneMask != usingProneMask)
            { usingProneMask = proneMask; layers.SetLayerMaskFromAvatarMask(1, proneMask ? proneUpperMask : standingUpperMask); }
            float desired = action == 0 && !aiming ? 0f : 1f;
            // Flight/recovery is a full-body action. A recent shot must not hold
            // the torso in AimPose over the authored headward dive pose.
            if (diving) desired *= .2f;
            // ProneAim is authored with raised neck and grounded shoulders. The
            // upright AimPose would overwrite that full-body brace while crawling.
            if (action == 0) desired *= 1f - proneWeight;
            overlayBlend = Mathf.SmoothDamp(overlayBlend, desired, ref overlayVelocity,
                desired > overlayBlend ? .085f : .13f, Mathf.Infinity, Mathf.Min(dt, .1f));
            layers.SetInputWeight(1, overlayBlend);
            float actionTotal = 0f;
            for (int i = 0; i < actions.Length; i++)
            {
                // Keep both pose and blending velocity continuous when an aim,
                // reload or weapon change interrupts a previous transition.
                actionWeights[i] = Mathf.SmoothDamp(actionWeights[i], i == action ? 1f : 0f,
                    ref actionVelocities[i], action == 4 ? .055f : .105f, Mathf.Infinity, Mathf.Min(dt, .1f));
                actionTotal += actionWeights[i];
                // Continue the outgoing follow-through at its authored rate. Both
                // the pose and its velocity settle instead of freezing at cancellation.
                bool reloadClip=i==1 || i==6 || i==8;
                if (reloadClip && !reloading || i == 4 && throwProgress < 0f)
                {
                    if (actionWeights[i] > .001f) actions[i].SetTime(System.Math.Min(actions[i].GetTime() + dt, clips[i].length));
                    continue;
                }
                float time = reloadClip ? reloadProgress : i == 4 ? throwProgress : phase;
                actions[i].SetTime(Mathf.Clamp01(time) * clips[i].length);
            }
            for (int i = 0; i < actions.Length; i++) upper.SetInputWeight(i, actionWeights[i] / Mathf.Max(.001f, actionTotal));
            string gait = speed > .8f ? "Run" : "Walk";
            string travel = Mathf.Abs(direction.x) > Mathf.Abs(direction.z) ? direction.x < 0f ? "Left" : "Right"
                : direction.z < 0f ? "Backward" : "Carry";
            CurrentAction = action == 0 && !aiming ? speed > .08f ? gait + travel : "IdleCarry" : clips[action].name;
            if (stance != PlayerStance.Standing && !diving && action == 0) CurrentAction = CurrentStanceAction;
            builder.SyncLayers(); graph.Evaluate(0f); EvaluationCount++;
        }

        private void SampleStance(PlayerStance stance, float speed, float phase, Vector3 direction, bool aiming, bool diving, float dt)
        {
            crouchWeight = PlayerMotionTransitions.StanceWeight(crouchWeight, stance == PlayerStance.Crouching && !diving, ref crouchVelocity, dt);
            proneWeight = PlayerMotionTransitions.StanceWeight(proneWeight, stance == PlayerStance.Prone, ref proneVelocity, dt);
            stanceBlend = Mathf.Clamp01(crouchWeight + proneWeight);
            int idle = stance == PlayerStance.Prone ? 5 : 0;
            int travel = Mathf.Abs(direction.x) > Mathf.Abs(direction.z) ? direction.x < 0f ? 2 : 3 : direction.z < 0f ? 4 : 1;
            if (stance == PlayerStance.Prone) travel += 5;
            float moving = Mathf.Clamp01(speed / .08f);
            float total = 0f, blend = 1f - Mathf.Exp(-dt * 15f);
            for (int i = 0; i < stanceActions.Length; i++)
            {
                // Both stance groups keep their own outgoing pose during a rise.
                // Blend compass directions continuously instead of selecting a
                // different complete clip at the diagonal boundary.
                int gait = i < 5 ? i : i - 5;
                float directional = gait == 1 ? Mathf.Max(0f, direction.z) : gait == 2 ? Mathf.Max(0f, -direction.x)
                    : gait == 3 ? Mathf.Max(0f, direction.x) : gait == 4 ? Mathf.Max(0f, -direction.z) : 0f;
                directional /= Mathf.Max(.001f, Mathf.Abs(direction.x) + Mathf.Abs(direction.z));
                float weight = gait == 0 ? 1f - moving : directional * moving;
                if (i >= 5 && aiming) weight = i == 10 ? 1f - moving * .8f : directional * moving * .8f;
                stanceWeights[i] = Mathf.Lerp(stanceWeights[i], weight, blend);
                total += stanceWeights[i] * (i < 5 ? crouchWeight : proneWeight);
                stanceActions[i].SetTime(phase * stanceClips[i].length);
            }
            for (int i = 0; i < stanceActions.Length; i++) stanceMixer.SetInputWeight(i,
                stanceWeights[i] * (i < 5 ? crouchWeight : proneWeight) / Mathf.Max(.001f, total));
            body.SetInputWeight(0, (1f - motionBlend) * (1f - stanceBlend));
            body.SetInputWeight(1, motionBlend * (1f - stanceBlend));
            body.SetInputWeight(2, stanceBlend);
            CurrentStanceAction = StanceNames[stance == PlayerStance.Prone && aiming && moving < .25f ? 10 : moving > .1f ? travel : idle];
        }

        private void SampleMotion(float speed, bool airborne, bool diving, float yawDelta,
            float verticalSpeed, bool diveLanding, float recoveryProgress, float dt)
        {
            bool moving = wasMoving ? speed > .07f : speed > .14f;
            turnCooldown = Mathf.Max(0f, turnCooldown - dt);
            turnAngle = Mathf.Clamp(turnAngle * Mathf.Exp(-dt * 3f) + yawDelta, -90f, 90f);
            int next = selectedMotion;
            bool restart = false;
            float desired = 0f, sampledProgress = -1f;
            if (diving)
            {
                next = diveLanding ? 8 : 7; desired = 1f;
                sampledProgress = diveLanding ? recoveryProgress : Mathf.InverseLerp(8.5f, -11f, verticalSpeed);
            }
            else if (airborne)
            {
                next = verticalSpeed > .25f ? 4 : 5; desired = 1f;
                sampledProgress = next == 4 ? Mathf.InverseLerp(5.5f, 0f, verticalSpeed) : Mathf.InverseLerp(0f, -9f, verticalSpeed);
            }
            else
            {
                if (wasAirborne && !wasDiving) { next = 6; landingTime = motionClips[6].length; restart = true; }
                else if (wasDiving) { next = 8; sampledProgress = 1f; }
                else if (moving && !wasMoving) { next = 0; restart = true; }
                else if (!moving && wasMoving) { next = 1; restart = true; }
                else if (!moving && turnCooldown <= 0f && Mathf.Abs(turnAngle) > 8f)
                { next = turnAngle < 0f ? 2 : 3; turnCooldown = .42f; turnAngle = 0f; restart = true; }
                if (next == 6 && landingTime > 0f)
                { desired = Mathf.Clamp01(landingTime / .12f) * .75f; landingTime = Mathf.Max(0f, landingTime - dt); }
                else if (next >= 0 && next <= 3)
                {
                    float duration = motionClips[next].length;
                    float time = next != selectedMotion || restart ? 0f : motionTime;
                    desired = Mathf.Clamp01((duration - time) / .16f) * (next < 2 ? .45f : .65f);
                }
            }
            if (next != selectedMotion || restart) { selectedMotion = next; motionTime = 0f; }
            motionTime += dt;
            if (selectedMotion >= 0)
            {
                motionSamples[selectedMotion] = sampledProgress >= 0f
                    ? sampledProgress * motionClips[selectedMotion].length : Mathf.Min(motionTime, motionClips[selectedMotion].length);
                // A departing jump, turn or landing keeps moving through its
                // follow-through during the crossfade, without restarting its clip.
                float total = 0f, blend = 1f - Mathf.Exp(-dt * 16f);
                for (int i = 0; i < motions.Length; i++)
                {
                    if (i != selectedMotion && motionWeights[i] > .001f)
                        motionSamples[i] = Mathf.Min(motionSamples[i] + dt, motionClips[i].length);
                    motions[i].SetTime(motionSamples[i]);
                    motionWeights[i] = Mathf.Lerp(motionWeights[i], i == selectedMotion ? 1f : 0f, blend); total += motionWeights[i];
                }
                for (int i = 0; i < motions.Length; i++) transitions.SetInputWeight(i, motionWeights[i] / Mathf.Max(.001f, total));
            }
            motionBlend = Mathf.Lerp(motionBlend, desired, 1f - Mathf.Exp(-dt * 18f));
            body.SetInputWeight(0, 1f - motionBlend); body.SetInputWeight(1, motionBlend);
            CurrentMotion = selectedMotion >= 0 && motionBlend > .025f ? MotionNames[selectedMotion] : "Locomotion";
            wasMoving = moving; wasAirborne = airborne; wasDiving = diving;
        }

        internal void ApplyHands(Vector3 rightPosition, Quaternion rightRotation, Vector3 leftPosition, Quaternion leftRotation,
            Vector3 rightPole, Vector3 leftPole)
        {
            if (!Active || !IsValid) return;
            rightTarget.SetPositionAndRotation(rightPosition, rightRotation);
            leftTarget.SetPositionAndRotation(leftPosition, leftRotation);
            rightHint.position = rightPole; leftHint.position = leftPole;
            rightArm.weight = 1f; leftArm.weight = 1f;
            builder.SyncLayers(); graph.Evaluate(0f); EvaluationCount++;
        }

        internal void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
            if (builder != null) builder.Clear();
            if (targetsRoot != null) Object.Destroy(targetsRoot.gameObject);
            Active = false;
        }
    }
}
