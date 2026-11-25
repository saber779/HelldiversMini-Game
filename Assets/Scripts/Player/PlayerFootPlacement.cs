using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    // Ground contacts use shoe geometry, rather than treating an ankle joint as
    // the bottom of a boot. Solve after pose smoothing so contacts survive rendering.
    internal sealed class PlayerFootPlacement
    {
        internal sealed class Foot
        {
            internal Transform Thigh, Knee, Ankle;
            internal Vector3 Heel, Toe, Up, RestPosition, RestSolePosition, Anchor, Normal = Vector3.up;
            internal Vector3 GroundPoint, Target;
            internal Quaternion Rotation;
            internal Quaternion ThighBasis, KneeBasis;
            internal Quaternion RestRotation;
            internal Vector3 SwingStart, SwingNormal;
            internal float SwingStep;
            internal bool HasSwingSurface;
            internal float Weight, PreviousPhase;
            internal float ToeOffPhase = -1f;
            internal float MissingGroundTime;
            internal bool IdleStep;
            internal float IdleStepTime, AnchorYaw;
            internal Vector3 IdleStepStart, TransitionTarget, LastAnklePosition, LastSolePosition;
            internal Quaternion PreviousThigh, PreviousKnee, PreviousAnkle;
            internal bool HasFinalPose;
            internal bool Planted, Grounded;
            internal Vector3 Sole { get { return Ankle.TransformPoint((Heel + Toe) * .5f); } }
            internal Vector3 LowestPad(Quaternion rotation)
            {
                Vector3 heel = rotation * Vector3.Scale(Heel, Ankle.lossyScale);
                Vector3 toe = rotation * Vector3.Scale(Toe, Ankle.lossyScale);
                return Vector3.Dot(heel, Normal) < Vector3.Dot(toe, Normal) ? Heel : Toe;
            }
        }

        private readonly PlayerController player;
        private float previousRootHeight;
        private bool wasStanding = true;
        private float standingTime = .3f;
        private Vector3 previousDirection = Vector3.forward;
        private float transitionTime;
        private float lateralPhaseOffset;
        private readonly RaycastHit[] hits = new RaycastHit[16];
        internal readonly Foot Left, Right;
        internal float PelvisOffset { get; private set; }
        private float stepOffset;
        internal float VisualOffset { get { return PelvisOffset + stepOffset; } }
        internal float StrideMultiplier { get; private set; } = 1f;
        internal float IkWeight { get; private set; }
        private float crouchFraction;
        internal Vector3 SupportNormal { get { return Left.Grounded && Right.Grounded ? (Left.Normal + Right.Normal).normalized
            : Left.Grounded ? Left.Normal : Right.Grounded ? Right.Normal : Vector3.up; } }
        internal static float CycleDistance(float run) { return Mathf.Lerp(2.3f, 3.3f, run); }

        internal PlayerFootPlacement(PlayerController owner, Transform visual,
            Transform thighL, Transform kneeL, Transform ankleL, Transform thighR, Transform kneeR, Transform ankleR)
        {
            player = owner;
            previousRootHeight = owner.transform.position.y;
            Left = MakeFoot(thighL, kneeL, ankleL);
            Right = MakeFoot(thighR, kneeR, ankleR);
            // Skin bind vertices once in world space. Imported FBX renderer scales
            // differ from bone scales, so a baked mesh cannot be scaled twice.
            var leftVertices = new List<Vector3>();
            var rightVertices = new List<Vector3>();
            foreach (SkinnedMeshRenderer skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (skin.sharedMesh == null || !skin.sharedMesh.isReadable) continue;
                BoneWeight[] weights = skin.sharedMesh.boneWeights;
                Transform[] bones = skin.bones;
                // Classify each skin bone once. Calling IsChildOf for all four
                // influences of every vertex made shoe calibration a loading spike.
                bool[] leftBones = new bool[bones.Length], rightBones = new bool[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    leftBones[i] = bones[i] != null && (bones[i] == ankleL || bones[i].IsChildOf(ankleL));
                    rightBones[i] = bones[i] != null && (bones[i] == ankleR || bones[i].IsChildOf(ankleR));
                }
                Matrix4x4[] bind = skin.sharedMesh.bindposes;
                Matrix4x4[] matrices = new Matrix4x4[bones.Length];
                for (int i = 0; i < matrices.Length; i++) matrices[i] = bones[i].localToWorldMatrix * bind[i];
                Vector3[] vertices = skin.sharedMesh.vertices;
                for (int i = 0; i < vertices.Length && i < weights.Length; i++)
                {
                    bool left = FootWeight(weights[i], leftBones) > .45f;
                    bool right = FootWeight(weights[i], rightBones) > .45f;
                    if (!left && !right) continue;
                    Vector3 world = SkinVertex(vertices[i], weights[i], matrices);
                    if (left) leftVertices.Add(world);
                    if (right) rightVertices.Add(world);
                }
            }
            Calibrate(Left, leftVertices);
            Calibrate(Right, rightVertices);
        }

        private static Vector3 SkinVertex(Vector3 vertex, BoneWeight weight, Matrix4x4[] matrices)
        {
            return matrices[weight.boneIndex0].MultiplyPoint3x4(vertex) * weight.weight0
                + matrices[weight.boneIndex1].MultiplyPoint3x4(vertex) * weight.weight1
                + matrices[weight.boneIndex2].MultiplyPoint3x4(vertex) * weight.weight2
                + matrices[weight.boneIndex3].MultiplyPoint3x4(vertex) * weight.weight3;
        }

        private Foot MakeFoot(Transform thigh, Transform knee, Transform ankle)
        {
            Vector3 normal = Vector3.Cross(ankle.position - thigh.position, player.transform.forward).normalized;
            return new Foot { Thigh = thigh, Knee = knee, Ankle = ankle,
                Rotation = ankle.rotation,
                Up = ankle.InverseTransformDirection(Vector3.up),
                RestRotation = Quaternion.Inverse(player.transform.rotation) * ankle.rotation,
                ThighBasis = Quaternion.Inverse(Quaternion.LookRotation(knee.position - thigh.position, normal)) * thigh.rotation,
                KneeBasis = Quaternion.Inverse(Quaternion.LookRotation(ankle.position - knee.position, normal)) * knee.rotation,
                RestPosition = player.transform.InverseTransformPoint(ankle.position) };
        }
        private static float FootWeight(BoneWeight weight, bool[] bones)
        {
            return Influence(weight.boneIndex0, weight.weight0, bones)
                + Influence(weight.boneIndex1, weight.weight1, bones)
                + Influence(weight.boneIndex2, weight.weight2, bones)
                + Influence(weight.boneIndex3, weight.weight3, bones);
        }
        private static float Influence(int index, float weight, bool[] bones)
        {
            return weight > 0f && index >= 0 && index < bones.Length && bones[index] ? weight : 0f;
        }
        private void Calibrate(Foot foot, List<Vector3> vertices)
        {
            float bottom = float.MaxValue;
            foreach (Vector3 vertex in vertices) bottom = Mathf.Min(bottom, vertex.y);
            if (bottom == float.MaxValue) bottom = foot.Ankle.position.y - .07f;
            float minZ = float.MaxValue, maxZ = float.MinValue, minX = float.MaxValue, maxX = float.MinValue;
            foreach (Vector3 vertex in vertices)
            {
                if (vertex.y > bottom + .018f) continue;
                Vector3 local = player.transform.InverseTransformPoint(vertex);
                minZ = Mathf.Min(minZ, local.z); maxZ = Mathf.Max(maxZ, local.z);
                minX = Mathf.Min(minX, local.x); maxX = Mathf.Max(maxX, local.x);
            }
            float x = minX == float.MaxValue ? foot.RestPosition.x : (minX + maxX) * .5f;
            if (minZ == float.MaxValue) { minZ = foot.RestPosition.z - .07f; maxZ = foot.RestPosition.z + .10f; }
            Vector3 heel = player.transform.TransformPoint(new Vector3(x, 0f, Mathf.Lerp(minZ, maxZ, .12f)));
            Vector3 toe = player.transform.TransformPoint(new Vector3(x, 0f, Mathf.Lerp(minZ, maxZ, .88f)));
            heel.y = toe.y = bottom;
            foot.Heel = foot.Ankle.InverseTransformPoint(heel);
            foot.Toe = foot.Ankle.InverseTransformPoint(toe);
            foot.RestSolePosition = player.transform.InverseTransformPoint((heel + toe) * .5f);
        }

        internal void Reset(float dt, bool preservePose = false)
        {
            Left.Planted = Right.Planted = Left.Grounded = Right.Grounded = false;
            Left.HasSwingSurface = Right.HasSwingSurface = false;
            Left.IdleStep = Right.IdleStep = false;
            Left.HasFinalPose = Right.HasFinalPose = preservePose;
            if (preservePose) { RememberPose(Left); RememberPose(Right); }
            IkWeight = 0f;
            wasStanding = true; transitionTime = 0f;
            standingTime = .3f;
            previousRootHeight = player.transform.position.y;
            Left.Weight = Right.Weight = 0f;
            Left.ToeOffPhase = Right.ToeOffPhase = -1f;
            Left.MissingGroundTime = Right.MissingGroundTime = 0f;
            PelvisOffset = Mathf.Lerp(PelvisOffset, 0f, 1f - Mathf.Exp(-dt * 12f));
            stepOffset = Mathf.Lerp(stepOffset, 0f, 1f - Mathf.Exp(-dt * 12f));
        }

        internal float Tick(Transform pivot, float phase, float movement, float run, Vector3 direction, float dt, float influence = 1f, float crouch = 0f)
        {
            IkWeight = Mathf.Clamp01(influence);
            crouchFraction = Mathf.Clamp01(crouch);
            bool standing = movement < .06f;
            Vector3 worldDirection = player.transform.TransformDirection(direction).normalized;
            bool changedDirection = !standing && Vector3.Dot(previousDirection, worldDirection) < .65f;
            // Choose the leading leg while stopped or starting. During a stride
            // keep that choice until braking, so opposite input cannot exchange
            // a support phase with a swing phase in the middle of a step.
            // Passing through zero speed during a reversal is still the same
            // stride. Exchange the leading leg only after a settled idle.
            if (standing) standingTime += dt;
            else
            {
                if (wasStanding && standingTime >= .3f)
                    lateralPhaseOffset = direction.x > .35f ? .5f : 0f;
                standingTime = 0f;
            }
            if (standing != wasStanding || changedDirection)
            {
                transitionTime = .28f;
                Left.TransitionTarget = Left.HasFinalPose ? Left.LastAnklePosition : Left.Ankle.position;
                Right.TransitionTarget = Right.HasFinalPose ? Right.LastAnklePosition : Right.Ankle.position;
            }
            transitionTime = Mathf.Max(0f, transitionTime - dt);
            wasStanding = standing;
            if (!standing) previousDirection = worldDirection;
            Vector3 normal = (Left.Normal + Right.Normal).normalized;
            float step = Left.Grounded && Right.Grounded ? Mathf.Abs(Vector3.Dot(Left.GroundPoint - Right.GroundPoint, normal)) : 0f;
            float rise = Mathf.Max(0f, player.transform.position.y - previousRootHeight);
            previousRootHeight = player.transform.position.y;
            float previousStep = stepOffset;
            // Capsule step-up is instantaneous. Keep the rendered torso moving
            // continuously while the legs place onto the next tread.
            if (rise > .04f && rise < .4f) stepOffset = Mathf.Max(-.22f, stepOffset - rise);
            stepOffset = Mathf.Lerp(stepOffset, 0f, 1f - Mathf.Exp(-dt * 10f));
            float stepDelta = stepOffset - previousStep;
            pivot.position += Vector3.up * stepDelta;
            float stride = Mathf.Clamp(1f - (1f - normal.y) * 20f - step * 1.5f, .65f, 1f)
                * Mathf.Lerp(1f, .8f, Mathf.Clamp01(-direction.z))
                * Mathf.Lerp(1f, .68f, Mathf.Abs(direction.x));
            StrideMultiplier = Mathf.Lerp(StrideMultiplier, stride, 1f - Mathf.Exp(-dt * 10f));
            // Preserve each foot's phase through direction changes. Swapping the
            // two phases at a strafe threshold teleports a planted foot to swing.
            float leftPhase = Mathf.Repeat(phase + lateralPhaseOffset, 1f);
            float rightPhase = Mathf.Repeat(leftPhase + .5f, 1f);
            Prepare(Left, leftPhase, movement, run, direction, dt);
            Prepare(Right, rightPhase, movement, run, direction, dt);
            if (!standing && (Mathf.Abs(direction.x) > .35f || transitionTime > 0f))
            {
                // Keep the swing foot on its own side of the support foot. World
                // anchors stay fixed; only the airborne target is corrected.
                float gap = Vector3.Dot(Right.Target - Left.Target, player.transform.right);
                if (gap < .25f)
                {
                    if (!Left.Planted) Left.Target -= player.transform.right * (.25f - gap);
                    else if (!Right.Planted) Right.Target += player.transform.right * (.25f - gap);
                }
            }
            if (transitionTime > 0f)
            {
                float blend = Mathf.SmoothStep(0f, 1f, 1f - transitionTime / .28f);
                if (!Left.Planted) Left.Target = Vector3.Lerp(Left.TransitionTarget, Left.Target, blend);
                if (!Right.Planted) Right.Target = Vector3.Lerp(Right.TransitionTarget, Right.Target, blend);
            }
            float desired = Mathf.Min(PelvisAdjustment(Left), PelvisAdjustment(Right));
            // Include the existing offset so a contact correction does not oscillate.
            float lowerLimit = -.28f - Mathf.Clamp01(Mathf.Max(step, rise) / .12f) * .08f;
            desired = Mathf.Clamp(desired, lowerLimit, .035f) * IkWeight;
            float downRate = rise > .04f ? 120f : 70f;
            float next = Mathf.Lerp(PelvisOffset, desired, 1f - Mathf.Exp(-dt * (desired < PelvisOffset ? downRate : 5f)));
            float delta = next - PelvisOffset;
            PelvisOffset = next;
            pivot.position += Vector3.up * delta;
            Solve(Left, dt);
            Solve(Right, dt);
            Left.Weight *= IkWeight; Right.Weight *= IkWeight;
            return delta + stepDelta;
        }

        private void Prepare(Foot foot, float phase, float movement, float run, Vector3 direction, float dt)
        {
            // Same contact fractions as the authored Blender walk/run clips.
            float stance = Mathf.Lerp(.46f, .32f, run);
            float lateral = Mathf.Abs(direction.x);
            stance = Mathf.Lerp(stance, Mathf.Lerp(.42f, .24f, run), lateral);
            bool standing = movement < .06f;
            Vector3 strideDirection = direction.sqrMagnitude > .1f ? direction.normalized : Vector3.forward;
            Vector3 restSole = foot.RestSolePosition + Vector3.right * (foot == Left ? -1f : 1f) * lateral * .18f;
            float pace = Mathf.Clamp01(movement / Mathf.Lerp(Mathf.Lerp(.6f, 1f, run), .32f, crouchFraction));
            float cycleDistance = Mathf.Lerp(CycleDistance(run), 1.35f, crouchFraction) * StrideMultiplier * Mathf.Lerp(.3f, 1f, pace);
            if (standing || phase < foot.PreviousPhase) foot.ToeOffPhase = -1f;
            if (!standing && foot.Planted && foot.ToeOffPhase < 0f)
            {
                Vector3 supportOffset=foot.Anchor-player.transform.TransformPoint(restSole);supportOffset.y=0f;
                float trailing = Vector3.Dot(supportOffset, player.transform.TransformDirection(strideDirection));
                // Braking/reversing can leave the old support behind the hip.
                // Lift it before full extension instead of dragging its locked sole.
                // Turning also carries the hip sideways away from a fixed foot.
                // Release that support before the leg reaches full extension.
                float sideways = (supportOffset - player.transform.TransformDirection(strideDirection) * trailing).magnitude;
                if (trailing < -(cycleDistance * stance * .5f + .10f)
                    || supportOffset.magnitude > Mathf.Lerp(.50f, .56f, run)
                    || sideways > Mathf.Lerp(.29f, .37f, run)) foot.ToeOffPhase = Mathf.Max(.01f, phase);
            }
            if (foot.ToeOffPhase >= 0f) stance = Mathf.Min(stance, foot.ToeOffPhase);
            bool contact = standing || phase < stance;
            bool landingOnStep = Mathf.Abs(foot.SwingStep) > .03f;
            bool settlingContact = foot.Planted && foot.Weight > 0f && foot.Weight < .98f;
            foot.Weight = standing ? Mathf.MoveTowards(foot.Weight, 1f, dt * 10f)
                : contact ? (landingOnStep || settlingContact ? Mathf.MoveTowards(foot.Weight, 1f, dt * 16f) : 1f) : 0f;
            float halfStance = cycleDistance * stance * .5f;
            float swing = Mathf.Clamp01((phase - stance) / (1f - stance));
            // Ease the swing toward root-cancelling endpoint tangents without
            // overshooting the character's leg reach before touchdown.
            float travel = contact ? halfStance - cycleDistance * phase
                : Mathf.Lerp(-halfStance, halfStance, Mathf.SmoothStep(0f, 1f, swing))
                    - .45f * cycleDistance * (1f - stance) * swing * (1f - swing) * (1f - 2f * swing);
            Vector3 sole = standing ? foot.Sole
                : player.transform.TransformPoint(restSole + strideDirection * travel);
            float idleLift = 0f;
            bool settlingStep = false;
            if (standing || foot.IdleStep)
            {
                Foot other = foot == Left ? Right : Left;
                Vector3 standingTarget = player.transform.TransformPoint(standing ? foot.RestSolePosition : restSole + strideDirection * halfStance);
                Vector3 separation = standingTarget - sole; separation.y = 0f;
                float turn = Mathf.Abs(Mathf.DeltaAngle(foot.AnchorYaw, player.transform.eulerAngles.y));
                // Alternate small settling steps after braking or turning. Keeping
                // both old world anchors forever crosses the legs during a turn.
                if (standing && !foot.IdleStep && !other.IdleStep && (separation.magnitude > .11f || foot.Planted && turn > 22f))
                { foot.IdleStep = true; foot.IdleStepTime = 0f; foot.IdleStepStart = sole; }
                if (foot.IdleStep)
                {
                    settlingStep = true;
                    foot.IdleStepTime += dt;
                    // Finish a braking/turning step when movement resumes. An
                    // interrupted airborne boot must not become a planted foot.
                    float progress = Mathf.Clamp01(foot.IdleStepTime / (standing ? .32f : .18f));
                    sole = Vector3.Lerp(foot.IdleStepStart, standingTarget, Mathf.SmoothStep(0f, 1f, progress));
                    idleLift = Mathf.Sin(progress * Mathf.PI) * .065f;
                    contact = progress >= 1f;
                    if (contact) foot.IdleStep = false;
                    foot.Planted = false; foot.HasSwingSurface = false; foot.Weight = 1f;
                }
            }
            if (contact) foot.HasSwingSurface = false;
            else if (!standing && !settlingStep)
            {
                if (!foot.HasSwingSurface)
                {
                    foot.SwingStart = foot.Grounded ? foot.GroundPoint : new Vector3(sole.x, player.transform.position.y - .035f, sole.z);
                    foot.SwingNormal = foot.Normal; foot.SwingStep = 0f; foot.HasSwingSurface = true;
                }
                Vector3 landing = player.transform.TransformPoint(restSole
                    + strideDirection * (halfStance + cycleDistance * (1f - phase)));
                if (Ground(landing, out RaycastHit future))
                {
                    float step = future.point.y - PlaneHeight(foot.SwingStart, foot.SwingNormal, landing);
                    foot.SwingStep = Mathf.Lerp(foot.SwingStep, step, 1f - Mathf.Exp(-dt * 20f));
                }
                // Start from the actual locked contact, rather than reconstructing
                // it from a changing step length after the capsule climbs a tread.
                Vector3 curve = Vector3.Lerp(foot.SwingStart, landing, Mathf.SmoothStep(0f, 1f, swing))
                    + player.transform.TransformDirection(strideDirection) * (.55f * cycleDistance * (1f - stance)
                        * swing * (1f - swing) * (1f - 2f * swing));
                // The sideways shuffle uses a compact local arc. A full forward
                // swing projected sideways overshoots the hip and crosses feet.
                if (lateral < .55f || foot.ToeOffPhase >= 0f) { sole.x = curve.x; sole.z = curve.z; }
            }
            if (!contact || phase < foot.PreviousPhase) foot.Planted = false;
            foot.PreviousPhase = phase;
            if (contact)
            {
                if (!foot.Planted || (foot.Anchor - sole).sqrMagnitude > 1.6f * 1.6f)
                {
                    // Place the landing ahead of the hips by half the distance
                    // travelled during stance. A smoothed swing pose lags behind
                    // touchdown and would leave the support leg out of reach.
                    Vector3 landing = restSole + strideDirection * cycleDistance * (stance * .5f - phase);
                    Vector3 predicted = player.transform.TransformPoint(landing);
                    Vector3 landingError = predicted - foot.LastSolePosition; landingError.y = 0f;
                    // Recovery/reversal can keep the swing short of its predicted
                    // endpoint. Lock the real touchdown instead of dragging a boot
                    // across the floor to finish the outgoing animation correction.
                    foot.Anchor = standing ? sole : foot.HasFinalPose && (transitionTime > 0f || landingError.sqrMagnitude > .06f * .06f)
                        ? foot.LastSolePosition : predicted;
                    foot.AnchorYaw = player.transform.eulerAngles.y;
                    foot.Planted = true;
                }
                if (standing && (foot.Anchor - sole).sqrMagnitude > .25f)
                    foot.Anchor = Vector3.Lerp(foot.Anchor, sole, 1f - Mathf.Exp(-dt * 9f));
                sole.x = foot.Anchor.x; sole.z = foot.Anchor.z;
            }
            foot.Grounded = Ground(sole, out RaycastHit hit);
            if (!foot.Grounded)
            {
                foot.Planted = false; foot.Weight = 0f; foot.MissingGroundTime += dt;
                foot.Target = foot.HasFinalPose ? foot.LastAnklePosition
                    + player.transform.TransformDirection(player.LocalMovementVelocity) * (dt * .35f) : foot.Ankle.position;
                return;
            }
            foot.MissingGroundTime = 0f;
            foot.Normal = Vector3.Slerp(foot.Normal, hit.normal, 1f - Mathf.Exp(-dt * 18f));
            foot.GroundPoint = hit.point;
            // A supporting shoe keeps its touchdown heading while the hips turn.
            // Rotating both planted boots with the capsule twists their soles
            // against the ground and makes a stationary turn look like skating.
            float rootYaw = player.transform.eulerAngles.y;
            float contactYaw = contact && foot.Planted
                ? rootYaw + Mathf.Clamp(Mathf.DeltaAngle(rootYaw, foot.AnchorYaw), -32f, 32f) : rootYaw;
            Quaternion footFrame = Quaternion.Euler(0f, contactYaw, 0f);
            Quaternion rest = footFrame * foot.RestRotation;
            Quaternion aligned = Quaternion.FromToRotation(rest * foot.Up, foot.Normal) * rest;
            // Flat mid-stance gives a stable sole, followed by a short toe-off.
            float supportRoll = phase / stance < .22f ? Mathf.Lerp(-5f, 0f, Mathf.SmoothStep(0f, 1f, phase / stance / .22f))
                : Mathf.Lerp(0f, 10f, Mathf.SmoothStep(0f, 1f, (phase / stance - .72f) / .28f));
            float roll = (standing ? 0f : contact ? supportRoll : Mathf.Lerp(10f, -5f, Mathf.SmoothStep(0f, 1f, swing)))
                * Mathf.Lerp(1f, .25f, lateral);
            foot.Rotation = Quaternion.AngleAxis(roll, footFrame * Vector3.right) * aligned;
            Vector3 center = foot.Rotation * Vector3.Scale((foot.Heel + foot.Toe) * .5f, foot.Ankle.lossyScale);
            Vector3 lowest = foot.Rotation * Vector3.Scale(foot.LowestPad(foot.Rotation), foot.Ankle.lossyScale);
            float liftCurve = Mathf.Sin(swing * Mathf.PI);
            float lift = standing || settlingStep ? idleLift : contact ? 0f : liftCurve * liftCurve
                * (Mathf.Lerp(.09f, .23f, run) * StrideMultiplier + Mathf.Max(0f, foot.SwingStep) * .35f);
            Vector3 surface = hit.point;
            if (!contact && !standing) surface.y = PlaneHeight(foot.SwingStart, foot.SwingNormal, sole)
                + foot.SwingStep * Mathf.SmoothStep(0f, 1f, swing);
            // One stable shoe centre prevents a horizontal jump at heel/toe crossover.
            foot.Target = surface + foot.Normal * (.012f - Vector3.Dot(lowest, foot.Normal))
                - Vector3.ProjectOnPlane(center, foot.Normal) + Vector3.up * lift;
            if (contact && foot.Weight > .5f)
                SupportSole(foot);
        }

        private void SupportSole(Foot foot)
        {
            // Probe both shoe pads as well as its centre. On a tread edge the
            // centre alone can be on the lower surface while the toe clips the
            // next tread. Raise only enough to clear the actual supporting pad.
            float correction = 0f;
            Vector3 heel = foot.Target + foot.Rotation * Vector3.Scale(foot.Heel, foot.Ankle.lossyScale);
            Vector3 toe = foot.Target + foot.Rotation * Vector3.Scale(foot.Toe, foot.Ankle.lossyScale);
            if (Ground(heel, out RaycastHit heelHit)) correction = Mathf.Max(correction, heelHit.point.y + .008f - heel.y);
            if (Ground(toe, out RaycastHit toeHit)) correction = Mathf.Max(correction, toeHit.point.y + .008f - toe.y);
            foot.Target.y += Mathf.Clamp(correction, 0f, .04f);
        }

        private static float PlaneHeight(Vector3 point, Vector3 normal, Vector3 sample)
        { return point.y - (normal.x * (sample.x - point.x) + normal.z * (sample.z - point.z)) / Mathf.Max(.5f, normal.y); }

        internal bool Ground(Vector3 point, out RaycastHit best)
        {
            Vector3 origin = point; origin.y = Mathf.Max(point.y + .65f, player.transform.position.y + 1.1f);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 2.1f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue; best = default;
            for (int i = 0; i < count; i++)
                if (hits[i].collider != null && !hits[i].collider.transform.IsChildOf(player.transform)
                    && hits[i].collider.GetComponentInParent<EnemyController>() == null
                    && hits[i].normal.y > .5f && hits[i].distance < nearest
                    && Mathf.Abs(hits[i].point.y - player.transform.position.y) < .5f)
                { best = hits[i]; nearest = best.distance; }
            return nearest < float.MaxValue;
        }

        private float PelvisAdjustment(Foot foot)
        {
            // Anticipate the descending swing foot as well as the support foot;
            // otherwise the leg hits full extension just before touchdown.
            if (!foot.Grounded) return 0f;
            float reach = (Vector3.Distance(foot.Thigh.position, foot.Knee.position)
                + Vector3.Distance(foot.Knee.position, foot.Ankle.position)) * .95f;
            Vector3 offset = foot.Thigh.position - foot.Target;
            float height = Mathf.Sqrt(Mathf.Max(.01f, reach * reach - offset.x * offset.x - offset.z * offset.z));
            return PelvisOffset + foot.Target.y + height - foot.Thigh.position.y;
        }
        private void Solve(Foot foot, float dt)
        {
            if (!foot.Grounded && (!foot.HasFinalPose || foot.MissingGroundTime > .12f))
            {
                // Terrain edges can lose one probe while the capsule stays
                // grounded. Resume from the rendered leg, not an older IK pose.
                RememberPose(foot); foot.HasFinalPose = true;
                return;
            }
            // Bridge a brief missing edge probe while the capsule is grounded.
            // The foot stays airborne and follows its last rendered trajectory;
            // returning to the source clip here folds the knee before recontact.
            float weight = (foot.Planted ? foot.Weight : 1f) * IkWeight;
            Vector3 target = Vector3.Lerp(foot.Ankle.position, foot.Target, weight);
            Quaternion rotation = Quaternion.Slerp(foot.Ankle.rotation, foot.Rotation, weight);
            // Human knees keep bending forwards even when strafing or stepping back.
            Vector3 bend = player.transform.forward;
            SolveLeg(foot, target, bend);
            if (foot.HasFinalPose)
            {
                // The correction can still be catching up when target blending
                // ends. Keep the final IK bounded until it converges, rather
                // than releasing a residual correction in one frame.
                float degrees = dt * (transitionTime > 0f ? 1000f : 1300f);
                foot.Thigh.localRotation = Quaternion.RotateTowards(foot.PreviousThigh, foot.Thigh.localRotation, degrees);
                foot.Knee.localRotation = Quaternion.RotateTowards(foot.PreviousKnee, foot.Knee.localRotation, degrees);
            }
            foot.Ankle.rotation = rotation;
            // A planted ankle must preserve the world-space sole orientation.
            // Limiting its local counter-rotation after the shin moves slides the
            // shoe pads away from their anchor during a quick input reversal.
            if (foot.HasFinalPose && !foot.Planted)
                foot.Ankle.localRotation = Quaternion.RotateTowards(foot.PreviousAnkle, foot.Ankle.localRotation, dt * 1250f);
            RememberPose(foot);
            foot.HasFinalPose = true;
        }

        internal void FitProneBoots(float weight)
        {
            FitProneBoot(Left, -1f, weight);
            FitProneBoot(Right, 1f, weight);
        }

        private void FitProneBoot(Foot foot, float side, float weight)
        {
            Vector3 start = foot.Thigh.position, knee = foot.Knee.position, ankle = foot.Ankle.position;
            if (!Ground(ankle, out RaycastHit support)) return;
            Quaternion orientation = foot.Ankle.rotation;
            float sole = Mathf.Min(foot.Ankle.TransformPoint(foot.Heel).y, foot.Ankle.TransformPoint(foot.Toe).y);
            float raise = Mathf.Max(0f, support.point.y + .026f - sole);
            float kneeFloor = Ground(knee, out RaycastHit kneeSupport) ? kneeSupport.point.y : support.point.y;
            if (raise < .002f && knee.y > kneeFloor + .058f) return;
            Vector3 direction = (ankle - start).normalized;
            Vector3 bend = Vector3.ProjectOnPlane(knee - start, direction).normalized;
            if (bend.sqrMagnitude < .01f) bend = player.transform.right * side;
            float clearance = Mathf.Clamp01((kneeFloor + .09f - knee.y) * 9f);
            Vector3 raisedPole = Vector3.up * .68f + player.transform.right * side * .74f;
            bend = Vector3.Slerp(bend, raisedPole, clearance * weight);
            SolveLeg(foot, ankle + Vector3.up * Mathf.Min(.40f, raise) * weight, bend);
            foot.Ankle.rotation = orientation;
        }

        private static void RememberPose(Foot foot)
        {
            foot.PreviousThigh = foot.Thigh.localRotation; foot.PreviousKnee = foot.Knee.localRotation;
            foot.PreviousAnkle = foot.Ankle.localRotation; foot.LastAnklePosition = foot.Ankle.position;
            foot.LastSolePosition = foot.Sole;
        }

        private static void SolveLeg(Foot foot, Vector3 target, Vector3 bend)
        {
            Vector3 start = foot.Thigh.position;
            float first = Vector3.Distance(start, foot.Knee.position), second = Vector3.Distance(foot.Knee.position, foot.Ankle.position);
            Vector3 offset = target - start;
            if (offset.sqrMagnitude < .000001f) return;
            Vector3 axis = offset.normalized;
            float distance = Mathf.Clamp(offset.magnitude, Mathf.Abs(first - second) + .001f, first + second - .001f);
            bend = Vector3.ProjectOnPlane(bend, axis).normalized;
            Vector3 normal = Vector3.Cross(axis, bend).normalized;
            if (normal.sqrMagnitude < .01f) return;
            float along = (first * first + distance * distance - second * second) / (2f * distance);
            Vector3 knee = start + axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, first * first - along * along));
            Vector3 end = start + axis * distance;
            // Fixed anatomical bases prevent shortest-arc rotations inheriting
            // arbitrary source twist and flipping a knee during the gait cycle.
            foot.Thigh.rotation = Quaternion.LookRotation(knee - start, normal) * foot.ThighBasis;
            foot.Knee.rotation = Quaternion.LookRotation(end - foot.Knee.position, normal) * foot.KneeBasis;
        }
    }
}
