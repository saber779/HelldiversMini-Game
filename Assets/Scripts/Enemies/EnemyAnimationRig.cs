using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    internal enum EnemyJointRole { Head, Jaw, Arm, Forearm, Wing, Turret, Antenna, AntennaTip, Abdomen, Thorax, Pelvis, Spine, Chest, Barrel, Wheel }

    internal sealed class EnemyAnimationRig
    {
        private sealed class Leg
        {
            internal Transform Hip, Knee, Foot;
            internal Quaternion HipRest, KneeRest;
            internal Vector3 FootRest;
            internal Quaternion FootRotation;
            internal float Phase;
            internal bool Mechanical;
            internal bool Planted;
            internal Vector3 Anchor;
            internal bool Disabled;
        }
        private sealed class Joint
        {
            internal Transform Bone;
            internal Quaternion Rest;
            internal EnemyJointRole Role;
            internal int Side;
            internal bool ModelAxes;
            internal Vector3 Position;
        }
        private readonly List<Leg> legs = new List<Leg>();
        private readonly List<Joint> joints = new List<Joint>();
        private Transform root;
        private EnemyKind kind;
        private float gaitPhase, idlePhase, motionBlend, attackBlend, shotKick;
        private float bodyPitch, bodyRoll;
        private Vector3 previousVelocity, filteredAcceleration;
        private float previousYaw, turnBank;
        private bool velocityInitialized;
        private EnemySkeletalAnimation skeletal;
        private Vector3 hitImpulse;
        private float callProgress = -1f;
        private float alertProgress,smoothedAlert;
        private bool guarding;
        private float guardWeight, guardVelocity;
        private float rangedWindup = -1f, suppressionWeight;
        private float specialProgress=-1f;
        internal void SetSpecialProgress(float value){specialProgress=value;}
        private bool suppressed;
        internal float SuppressionWeight { get { return suppressionWeight; } }
        internal void SetCombatFeedback(float windup, bool underSuppression)
        { rangedWindup = windup; suppressed = underSuppression; }
        internal float GuardWeight { get { return guardWeight; } }
        internal void SetGuarding(bool active) { guarding = active; }
        internal void SetAlertProgress(float progress){alertProgress=Mathf.Clamp01(progress);}
        private float wheelTravel;
        private Quaternion[] deathJoints, deathHips, deathKnees;
        private static readonly RaycastHit[] groundHits = new RaycastHit[16];
        internal bool UsesAuthoredAnimations { get { return skeletal != null && skeletal.IsValid; } }
        internal string CurrentAction { get { return UsesAuthoredAnimations ? skeletal.CurrentAction : "Procedural"; } }
        internal int AnimationEvaluationCount { get { return UsesAuthoredAnimations ? skeletal.EvaluationCount : 0; } }
        internal Vector3 BodyOffset { get; private set; }
        internal int LegCount { get { return legs.Count; } }
        internal int JointCount { get { return joints.Count; } }
        internal bool UsesImportedSkin { get; set; }
        internal Transform FirstKnee { get { return legs.Count > 0 ? legs[0].Knee : null; } }
        internal Transform HeadTransform
        {
            get
            {
                foreach (Joint joint in joints)
                    if (joint.Role == EnemyJointRole.Head || joint.Role == EnemyJointRole.Turret) return joint.Bone;
                return null;
            }
        }

        internal void Initialize(Transform body, EnemyKind enemyKind)
        {
            root = body;
            kind = enemyKind;
            gaitPhase = Random.value * Mathf.PI * 2f;
            idlePhase = Random.value * 10f;
        }

        internal void AddLeg(Transform hip, Transform knee, Transform foot, float phase, bool mechanical)
        {
            legs.Add(new Leg { Hip = hip, Knee = knee, Foot = foot, HipRest = hip.localRotation,
                KneeRest = knee.localRotation, FootRest = root.InverseTransformPoint(foot.position),
                FootRotation = Quaternion.Inverse(root.rotation) * foot.rotation,
                Phase = phase, Mechanical = mechanical });
        }

        internal void AddJoint(Transform bone, EnemyJointRole role, int side, bool modelAxes = false)
        {
            joints.Add(new Joint { Bone = bone, Rest = bone.localRotation, Role = role, Side = side, ModelAxes = modelAxes, Position = bone.localPosition });
        }

        internal void BindAuthoredAnimations(GameObject model)
        {
            skeletal = new EnemySkeletalAnimation();
            if (!skeletal.Initialize(model, kind)) { skeletal.Dispose(); skeletal = null; }
        }

        internal void SetCallProgress(float progress) { callProgress = progress; }
        internal void NotifyHit(Vector3 direction, float damage)
        {
            Vector3 local = root.InverseTransformDirection(direction.normalized);
            hitImpulse = Vector3.ClampMagnitude(hitImpulse + new Vector3(-local.z, local.x, -local.x)
                * Mathf.Clamp(damage * 0.035f, 0.6f, 4f), 6f);
        }

        internal void NotifyShot() { shotKick = 1f; }

        internal void DisableLimb(string key)
        {
            foreach(Leg leg in legs)
                if(leg.Hip.name.StartsWith(key+".",System.StringComparison.Ordinal))
                { leg.Disabled=true; leg.Planted=false; }
        }

        internal void PoseCalling(float progress)
        {
            float raise = Mathf.SmoothStep(0f, 1f, progress * 3f);
            foreach (Joint joint in joints)
            {
                if (joint.Bone == null) continue;
                Vector3 angles;
                if (kind == EnemyKind.PheromoneCaller && joint.Role == EnemyJointRole.Head)
                    angles = new Vector3(-22f * raise, 0f, 0f);
                else if (kind != EnemyKind.PheromoneCaller && joint.Side > 0 && joint.Role == EnemyJointRole.Arm)
                    angles = new Vector3(-110f * raise, 0f, 15f * raise);
                else if (kind != EnemyKind.PheromoneCaller && joint.Side > 0 && joint.Role == EnemyJointRole.Forearm)
                    angles = new Vector3(-25f * raise, 0f, 0f);
                else continue;
                Quaternion rest = joint.Bone.parent.rotation * joint.Rest;
                joint.Bone.rotation = root.rotation * Quaternion.Euler(angles) * Quaternion.Inverse(root.rotation) * rest;
            }
        }

        internal void Tick(Vector3 localVelocity, float deltaTime, bool inCombat, bool firing,
            float attackProgress, int special, bool stunned, Terrain terrain, bool groundFeet)
        {
            if (root == null || deltaTime <= 0f) return;
            float dt = Mathf.Min(deltaTime, 0.4f);
            bool organic = GameContent.GetEnemyFaction(kind) == MissionFaction.Terminids;
            bool giant = kind == EnemyKind.Titan || kind == EnemyKind.Charger || kind == EnemyKind.Hulk;
            bool flying = kind == EnemyKind.Shrieker || kind == EnemyKind.Gunship;
            float speed = new Vector2(localVelocity.x, localVelocity.z).magnitude;
            float headingYaw=root.parent!=null ? root.parent.eulerAngles.y : root.eulerAngles.y;
            if(!velocityInitialized)
            { previousVelocity=localVelocity;previousYaw=headingYaw;velocityInitialized=true; }
            Vector3 acceleration=Vector3.ClampMagnitude((localVelocity-previousVelocity)/Mathf.Max(.001f,dt),24f);
            previousVelocity=localVelocity;
            filteredAcceleration=Vector3.Lerp(filteredAcceleration,acceleration,1f-Mathf.Exp(-dt*8f));
            float yawRate=Mathf.Clamp(Mathf.DeltaAngle(previousYaw,headingYaw)/Mathf.Max(.001f,dt),-220f,220f);
            previousYaw=headingYaw;
            turnBank=Mathf.Lerp(turnBank,Mathf.Clamp(-yawRate*.012f,giant ? -1.2f : -2.6f,giant ? 1.2f : 2.6f),1f-Mathf.Exp(-dt*7f));
            motionBlend = Mathf.Lerp(motionBlend, stunned ? 0f : Mathf.Clamp01(speed / (giant ? 3f : 2.8f)), 1f - Mathf.Exp(-dt * 10f));
            // Distance-based cadence stops foot cycling when a unit is stationary or obstructed.
            bool groundBiter = kind == EnemyKind.Scavenger || kind == EnemyKind.Warrior;
            float strideLength = giant ? 2.2f : kind==EnemyKind.BroodCommander || kind==EnemyKind.HiveGuard ? 1.15f
                : kind==EnemyKind.Scavenger ? .76f : kind==EnemyKind.Warrior ? 1.08f
                : kind==EnemyKind.Hunter || kind==EnemyKind.Stalker ? .88f : organic ? .95f : 1.35f;
            gaitPhase += speed * dt / strideLength * Mathf.PI * 2f;
            wheelTravel += speed * dt / 0.215f * Mathf.Rad2Deg;
            idlePhase += dt;
            smoothedAlert=Mathf.Lerp(smoothedAlert,alertProgress,1f-Mathf.Exp(-dt*7f));
            shotKick = Mathf.MoveTowards(shotKick, 0f, dt * 6f);
            float windup = attackProgress >= 0f ? PoseMath.Envelope(attackProgress, 0.48f, 0.56f) : 0f;
            float strike = attackProgress >= 0f ? PoseMath.Envelope(Mathf.InverseLerp(0.48f, 1f, attackProgress), 0.22f, 0.38f) : 0f;
            float brace = groundBiter && attackProgress >= 0f
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .27f, attackProgress))
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.34f, .5f, attackProgress))) : 0f;
            float catchWeight = groundBiter && attackProgress >= 0f
                ? PoseMath.Envelope(Mathf.InverseLerp(.53f, .96f, attackProgress), .29f, .65f) : 0f;
            attackBlend = Mathf.Lerp(attackBlend, windup, 1f - Mathf.Exp(-dt * 18f));
            float suppressionTarget = suppressed && !stunned && attackProgress < 0f && callProgress < 0f ? 1f : 0f;
            suppressionWeight = Mathf.Lerp(suppressionWeight, suppressionTarget, 1f - Mathf.Exp(-dt * 11f));
            float charge = rangedWindup >= 0f && !stunned ? Mathf.SmoothStep(0f, 1f, rangedWindup) : 0f;
            float guardTarget = guarding && !stunned && attackProgress < 0f && !firing && callProgress < 0f
                && (kind == EnemyKind.HiveGuard || kind == EnemyKind.Devastator) ? 1f : 0f;
            guardWeight = Mathf.SmoothDamp(guardWeight, guardTarget, ref guardVelocity, .14f, Mathf.Infinity, dt);
            float crouch = special == 1 ? 1f : special == 3 ? 0.45f : 0f;
            float pitch = organic ? -attackBlend * 9f + strike * 14f : attackBlend * -7f + strike * 11f;
            pitch += brace * 11f + catchWeight * 6f;
            pitch += special == 2 ? (organic ? 12f : 7f) : -crouch * 7f;
            float inertiaPitch=stunned ? 0f : Mathf.Clamp(filteredAcceleration.z*.09f,-1.8f,1.8f);
            bodyPitch = Mathf.Lerp(bodyPitch, pitch + motionBlend * (organic ? 2f : 4f)+inertiaPitch, 1f - Mathf.Exp(-dt * 12f));
            bodyRoll = Mathf.Lerp(bodyRoll, (Mathf.Sin(gaitPhase) * (organic ? 1.3f : 2.2f)+turnBank) * motionBlend, 1f - Mathf.Exp(-dt * 12f));
            root.localRotation = Quaternion.Euler(bodyPitch, 0f, bodyRoll);
            BodyOffset = new Vector3(0f, Mathf.Sin(gaitPhase * 2f) * (organic ? 0.014f : 0.025f) * motionBlend
                - crouch * (giant ? 0.12f : 0.065f) + (flying ? Mathf.Sin(idlePhase * 3f) * 0.05f : 0f)
                - brace * (kind == EnemyKind.Warrior ? .145f : .083f) - catchWeight * .045f,
                strike * (organic ? 0.075f : 0.025f) - brace*.04f + catchWeight*.038f);

            if (UsesAuthoredAnimations)
            {
                float authoredAttack = attackProgress >= 0f ? attackProgress : rangedWindup >= 0f ? .08f + .30f * charge : firing ? 0.38f
                    : shotKick > 0.001f ? 0.64f+(1f-shotKick)*0.35f : -1f;
                skeletal.Sample(motionBlend, gaitPhase / (Mathf.PI * 2f), idlePhase,
                    authoredAttack, callProgress, dt,special>0 ? specialProgress>=0?specialProgress:special==1?.20f:special==2?.5f:.85f : -1f);
            }
            hitImpulse = Vector3.Lerp(hitImpulse, Vector3.zero, 1f-Mathf.Exp(-dt*13f));

            foreach (Joint joint in joints)
            {
                if (joint.Bone == null) continue;
                Vector3 angles = Vector3.zero;
                switch (joint.Role)
                {
                    case EnemyJointRole.Head:
                        angles = new Vector3(-attackBlend * 17f + strike * 14f - shotKick * 3f,
                            inCombat ? 0f : Mathf.Sin(idlePhase * 0.8f) * 14f, organic ? 0f : bodyRoll * -0.7f);
                        break;
                    case EnemyJointRole.Jaw:
                        angles = new Vector3(-windup * 7f, joint.Side * (windup * 25f - strike * 11f
                            + shotKick * 18f + Mathf.Sin(idlePhase * 2f) * 2f), 0f);
                        break;
                    case EnemyJointRole.Arm:
                        angles = new Vector3(-attackBlend * (organic ? 37f : 48f) + strike * (organic ? 42f : 58f)
                            - (firing ? 12f : 0f) - shotKick * 9f,
                            joint.Side * (attackBlend * 14f - strike * 22f),
                            joint.Side * (-attackBlend * 13f + strike * 8f));
                        if (!inCombat) angles.x += Mathf.Sin(gaitPhase + (joint.Side < 0 ? 0f : Mathf.PI)) * motionBlend * 10f;
                        break;
                    case EnemyJointRole.Forearm:
                        angles.x = attackBlend * -25f + strike * 18f - shotKick * 12f;
                        break;
                    case EnemyJointRole.Wing:
                        angles = new Vector3(0f, 0f, joint.Side * Mathf.Sin(idlePhase * (flying ? 13f : 3f)) * (flying ? 32f : 3f));
                        break;
                    case EnemyJointRole.Turret:
                        angles = new Vector3(-shotKick * 5f, inCombat ? 0f : Mathf.Sin(idlePhase * 0.55f) * 24f, 0f);
                        break;
                    case EnemyJointRole.Antenna:
                        angles = new Vector3(Mathf.Sin(idlePhase * 2.1f + joint.Side) * 4f - windup * 8f,
                            joint.Side * Mathf.Sin(idlePhase * 1.7f) * 5f, 0f);
                        break;
                    case EnemyJointRole.AntennaTip:
                        angles.x = Mathf.Sin(idlePhase * 2.1f + joint.Side * 0.5f) * 6f;
                        break;
                    case EnemyJointRole.Abdomen:
                        angles.x = Mathf.Sin(idlePhase * 2f) * 1.3f - windup * 3f;
                        break;
                    case EnemyJointRole.Thorax:
                    case EnemyJointRole.Chest:
                    case EnemyJointRole.Spine:
                        angles = hitImpulse - Vector3.right * shotKick * (organic ? 2f : 4f);
                        break;
                    case EnemyJointRole.Pelvis:
                        angles = hitImpulse * 0.25f;
                        break;
                    case EnemyJointRole.Barrel:
                        joint.Bone.localPosition = joint.Position + joint.Bone.parent.InverseTransformDirection(-root.forward * shotKick * 0.11f);
                        break;
                    case EnemyJointRole.Wheel:
                        angles.x = wheelTravel;
                        break;
                }
                if (UsesAuthoredAnimations)
                {
                    // Authored clips supply the main pose; these small additive
                    // reactions keep fire and damage coupled to actual gameplay.
                    if (joint.Role == EnemyJointRole.Arm) angles = new Vector3(-(firing ? 12f : 0f)-shotKick*9f, 0f, 0f);
                    else if (joint.Role == EnemyJointRole.Forearm) angles = new Vector3(-shotKick*12f, 0f, 0f);
                    else if (joint.Role == EnemyJointRole.Wing || joint.Role == EnemyJointRole.Antenna || joint.Role == EnemyJointRole.AntennaTip
                        || joint.Role == EnemyJointRole.Abdomen) angles = Vector3.zero;
                    else if (joint.Role == EnemyJointRole.Jaw) angles = new Vector3(0f, joint.Side*shotKick*18f, 0f);
                    else if (joint.Role == EnemyJointRole.Head) angles = new Vector3(-shotKick*3f-smoothedAlert*(inCombat?0f:6f),
                        !inCombat?Mathf.Sin(idlePhase*1.3f)*smoothedAlert*8f:0f, organic ? 0f : -bodyRoll*0.7f);
                    else if (joint.Role == EnemyJointRole.Turret) angles = new Vector3(-shotKick*5f,0f,0f);
                }
                // Shielding is visible on the actual skeleton, layered after the
                // authored walk. Attacks/calls take priority and smoothly release it.
                if (kind == EnemyKind.HiveGuard)
                {
                    if (joint.Role == EnemyJointRole.Head) angles += new Vector3(12f, 0f, 0f) * guardWeight;
                    else if (joint.Role == EnemyJointRole.Arm) angles += new Vector3(-13f, -joint.Side * 9f, 0f) * guardWeight;
                    else if (joint.Role == EnemyJointRole.Forearm) angles += new Vector3(-18f, 0f, 0f) * guardWeight;
                }
                else if (kind == EnemyKind.Devastator && joint.Side < 0)
                {
                    if (joint.Role == EnemyJointRole.Arm) angles += new Vector3(-10f, 12f, -5f) * guardWeight;
                    else if (joint.Role == EnemyJointRole.Forearm) angles += new Vector3(-22f, 0f, 0f) * guardWeight;
                }
                // Physical preparation and defensive flinches layer over the sampled
                // bones without changing the navigation root or the firing cadence.
                if (joint.Role == EnemyJointRole.Head)
                    angles += new Vector3((organic ? -9f : -4f) * charge + suppressionWeight * 11f, 0f, 0f);
                else if (joint.Role == EnemyJointRole.Chest || joint.Role == EnemyJointRole.Spine || joint.Role == EnemyJointRole.Thorax)
                    angles += new Vector3(-charge * (organic ? 6f : 3f) + suppressionWeight * 7f, 0f, 0f);
                else if (joint.Role == EnemyJointRole.Jaw)
                    angles += new Vector3(0f, joint.Side * charge * 14f, 0f);
                else if (joint.Role == EnemyJointRole.Arm && !organic)
                    angles += new Vector3(-charge * 5f + suppressionWeight * 8f, -joint.Side * suppressionWeight * 5f, 0f);
                else if (joint.Role == EnemyJointRole.Antenna)
                    angles += new Vector3(-charge * 7f - suppressionWeight * 8f, 0f, 0f);
                Quaternion basis = UsesAuthoredAnimations ? joint.Bone.localRotation : joint.Rest;
                if (joint.ModelAxes)
                {
                    Quaternion restWorld = joint.Bone.parent.rotation * basis;
                    joint.Bone.rotation = root.rotation * Quaternion.Euler(angles)
                        * Quaternion.Inverse(root.rotation) * restWorld;
                }
                else joint.Bone.localRotation = basis * Quaternion.Euler(angles);
            }
            foreach (Leg leg in legs)
            {
                if (leg.Hip == null || leg.Disabled) continue;
                leg.Hip.localRotation = leg.HipRest;
                leg.Knee.localRotation = leg.KneeRest;
                float phase = Mathf.Repeat((gaitPhase + leg.Phase) / (Mathf.PI * 2f), 1f);
                float stance = giant ? .69f : leg.Mechanical ? .64f
                    : kind==EnemyKind.Hunter || kind==EnemyKind.Stalker ? .57f : .62f;
                float travel = phase < stance ? Mathf.Lerp(1f, -1f, phase / stance)
                    : Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, (phase - stance) / (1f - stance)));
                float lift = phase < stance ? 0f : Mathf.Sin((phase - stance) / (1f - stance) * Mathf.PI);
                float stride = strideLength * stance * .5f * motionBlend;
                Vector3 heading = speed > 0.1f ? new Vector3(localVelocity.x, 0f, localVelocity.z).normalized : Vector3.forward;
                Vector3 footPoint = leg.FootRest + heading * travel * stride;
                footPoint.y += lift * (giant ? 0.18f : leg.Mechanical ? 0.1f : 0.075f) * motionBlend;
                // Transfer weight onto the rear feet before the bite and bring
                // the front pair back under the head during recovery.
                bool front = leg.FootRest.z > .27f;
                if (groundBiter && front)
                {
                    footPoint.z += catchWeight * (kind == EnemyKind.Warrior ? .15f : .095f);
                    footPoint.y += strike * .055f;
                }
                Vector3 target = root.TransformPoint(footPoint);
                bool stanceFoot = (phase < stance || motionBlend < 0.03f || brace > .22f)
                    && !(groundBiter && front && strike > .32f);
                if (groundFeet && !flying && stanceFoot)
                {
                    if (!leg.Planted) { leg.Anchor = target; leg.Planted = true; }
                    Vector3 drift = leg.Anchor-target; drift.y = 0f;
                    float reach = strideLength * (groundBiter ? .67f : 1f);
                    if (drift.sqrMagnitude > reach * reach) leg.Anchor = target;
                    else { target.x = leg.Anchor.x; target.z = leg.Anchor.z; }
                }
                else leg.Planted = false;
                if (groundFeet && !flying && terrain != null && stanceFoot)
                {
                    float height = MissionBuilder.GetSurfaceHeight(terrain, target.x, target.z);
                    int count = Physics.RaycastNonAlloc(target+Vector3.up*(giant ? 0.8f : 0.45f), Vector3.down,
                        groundHits, giant ? 1.8f : 0.95f, ~0, QueryTriggerInteraction.Ignore);
                    float nearest = float.MaxValue;
                    for (int h=0;h<count;h++)
                    {
                        RaycastHit hit=groundHits[h];
                        if (hit.collider is CharacterController || hit.collider.transform.IsChildOf(root.parent)
                            || hit.normal.y<0.55f || hit.distance>=nearest) continue;
                        nearest=hit.distance; height=hit.point.y;
                    }
                    target.y += Mathf.Clamp(height + leg.FootRest.y - target.y, -0.18f, 0.22f);
                }
                Vector3 pole = leg.Mechanical ? kind == EnemyKind.ScoutStrider ? -root.forward : root.forward
                    : root.right * Mathf.Sign(leg.Hip.localPosition.x);
                PoseMath.SolveTwoBone(leg.Hip, leg.Knee, leg.Foot, target, pole);
                // Solving the shin must not curl the entire boot/claw backwards.
                leg.Foot.rotation = root.rotation * leg.FootRotation;
            }
        }

        internal void PoseDeath(float progress)
        {
            if (deathJoints == null)
            {
                deathJoints = joints.ConvertAll(j => j.Bone.localRotation).ToArray();
                deathHips = legs.ConvertAll(l => l.Hip.localRotation).ToArray();
                deathKnees = legs.ConvertAll(l => l.Knee.localRotation).ToArray();
            }
            float t = Mathf.SmoothStep(0f, 1f, progress);
            for (int i = 0; i < joints.Count; i++)
            {
                Joint joint = joints[i];
                Vector3 collapse = joint.Role == EnemyJointRole.Head ? new Vector3(24f,0f,7f)
                    : joint.Role == EnemyJointRole.Turret ? new Vector3(6f,0f,0f)
                    : joint.Role == EnemyJointRole.Arm ? new Vector3(22f,0f,joint.Side*18f)
                    : joint.Role == EnemyJointRole.Forearm ? new Vector3(-35f,0f,0f)
                    : joint.Role == EnemyJointRole.Thorax || joint.Role == EnemyJointRole.Chest ? new Vector3(13f,0f,8f)
                    : joint.Role == EnemyJointRole.Wing ? new Vector3(0f,0f,joint.Side*-18f) : Vector3.zero;
                Quaternion desired = joint.Rest * Quaternion.Euler(collapse);
                joint.Bone.localRotation = Quaternion.Slerp(deathJoints[i], desired, t);
            }
            for (int i = 0; i < legs.Count; i++)
            {
                Leg leg = legs[i];
                leg.Hip.localRotation = Quaternion.Slerp(deathHips[i], leg.HipRest*Quaternion.Euler(18f,0f,0f), t);
                leg.Knee.localRotation = Quaternion.Slerp(deathKnees[i], leg.KneeRest*Quaternion.Euler(-32f,0f,0f), t);
            }
        }

        internal void Dispose() { if (skeletal != null) skeletal.Dispose(); skeletal = null; }
    }
}
