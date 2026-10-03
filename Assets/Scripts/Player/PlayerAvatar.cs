using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    public sealed class PlayerAvatar : MonoBehaviour
    {
        private const string ModelResourcePath = "Player/TokaiTeio/source/1003_Tokai Teio";
        private const float TargetHeight = 1.78f;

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
        private readonly Dictionary<Transform, Vector3> basePositions = new Dictionary<Transform, Vector3>();
        private float locomotionPhase;
        private float idlePhase;
        private float diveBlend;
        private float lastDivePitch;
        private float throwGestureTimer;
        private float meleeGestureTimer;
        private bool throwAimActive;
        private bool initialized;

        public Transform RightHandAnchor { get; private set; }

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
            GameObject source = Resources.Load<GameObject>(ModelResourcePath);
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
            avatar.ApplyTextures();
            avatar.BuildWeaponMount(parent, out weaponMount);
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
            if (!initialized)
            {
                return;
            }

            float desiredDive = diving ? 1f : 0f;
            diveBlend = Mathf.MoveTowards(diveBlend, desiredDive, deltaTime * (diving ? 7f : 4.5f));
            if (diving)
            {
                lastDivePitch = divePitch;
            }
            idlePhase += deltaTime * (running ? 10.5f : 7.4f);
            locomotionPhase += deltaTime
                * Mathf.Lerp(3.2f, running ? 12.4f : 9.2f, normalizedSpeed)
                * Mathf.Max(0.2f, normalizedSpeed);

            float locomotion = Mathf.Clamp01(normalizedSpeed);
            float stride = Mathf.Lerp(19f, running ? 43f : 33f, locomotion);
            float leftSwing = Mathf.Sin(locomotionPhase) * stride * locomotion;
            float rightSwing = -leftSwing;
            float kneeBendLeft = Mathf.Max(0f, -Mathf.Sin(locomotionPhase)) * stride * 1.08f * locomotion;
            float kneeBendRight = Mathf.Max(0f, -Mathf.Sin(locomotionPhase + Mathf.PI)) * stride * 1.08f * locomotion;

            float airBlend = airborne ? 1f : 0f;
            float idleBreath = Mathf.Sin(idlePhase * 0.34f) * 1.4f;
            float armHold = aiming ? 63f : 49f;

            ApplyRotation(hips, new Vector3(0f, leftSwing * 0.12f, 0f));
            ApplyRotation(spine, new Vector3(
                idleBreath + locomotion * (running ? 8f : 5f) + diveBlend * 16f,
                -leftSwing * 0.035f,
                -Mathf.Sin(locomotionPhase * 2f) * 1.2f));
            ApplyRotation(chest, new Vector3(
                locomotion * (running ? 5f : 3f) + diveBlend * 12f,
                leftSwing * 0.025f,
                0f));
            ApplyRotation(neck, new Vector3(-diveBlend * 18f, 0f, 0f));
            ApplyRotation(head, new Vector3(-diveBlend * 14f, Mathf.Sin(idlePhase * 0.25f) * 1.3f, 0f));

            ApplyRotation(thighLeft, new Vector3(leftSwing + airBlend * 9f + diveBlend * 14f, 0f, 0f));
            ApplyRotation(thighRight, new Vector3(rightSwing + airBlend * 9f + diveBlend * 14f, 0f, 0f));
            ApplyRotation(kneeLeft, new Vector3(-kneeBendLeft - airBlend * 20f - diveBlend * 10f, 0f, 0f));
            ApplyRotation(kneeRight, new Vector3(-kneeBendRight - airBlend * 20f - diveBlend * 10f, 0f, 0f));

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

            if (twoHanded
                && !diving
                && !meleeGesture
                && chest != null
                && wristLeft != null
                && wristRight != null)
            {
                Vector3 chestPosition = chest.position;
                Vector3 aimDirection = aimPoint - chestPosition;
                if (aimDirection.sqrMagnitude < 0.01f)
                {
                    aimDirection = visualRoot.forward;
                }
                aimDirection.Normalize();

                Vector3 bodyRight = visualRoot.right;
                Vector3 bodyUp = visualRoot.up;
                float gripBob = Mathf.Sin(locomotionPhase) * 0.018f * locomotion;
                Vector3 rightHandTarget = chestPosition
                    + aimDirection * (0.49f + gripBob)
                    + bodyRight * 0.21f
                    - bodyUp * 0.015f;
                Vector3 leftHandTarget = chestPosition
                    + aimDirection * (0.76f + gripBob)
                    + bodyRight * 0.18f
                    - bodyUp * 0.025f;
                SolveArmIk(armRight, elbowRight, wristRight, rightHandTarget);
                SolveArmIk(armLeft, elbowLeft, wristLeft, leftHandTarget);
            }

            if (tailRoot != null)
            {
                float speed = locomotion * (running ? 24f : 12f);
                ApplyRotation(tailRoot, new Vector3(
                    speed + Mathf.Sin(locomotionPhase * 0.7f) * 6f * locomotion,
                    Mathf.Sin(locomotionPhase * 0.45f) * 8f * locomotion,
                    0f));
            }

            float bodyLean = diveBlend * lastDivePitch + locomotion * (running ? 8f : 4f);
            Transform rotationRoot = poseRoot != null ? poseRoot : visualRoot;
            rotationRoot.localRotation = Quaternion.Euler(bodyLean, 0f, 0f);
            if (poseRoot != null)
            {
                poseRoot.localPosition = new Vector3(
                    0f,
                    0.95f
                        - diveBlend * 0.06f
                        + Mathf.Abs(Mathf.Sin(locomotionPhase)) * 0.02f * locomotion,
                    0f);
            }
        }

        private void CaptureBones()
        {
            hips = FindBone("Hips");
            spine = FindBone("Spine");
            chest = FindBone("Chest");
            neck = FindBone("Neck");
            head = FindBone("Head");
            thighLeft = FindBone("Thigh_L");
            thighRight = FindBone("Thigh_R");
            kneeLeft = FindBone("Knee_L");
            kneeRight = FindBone("Knee_R");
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
            Transform[] transforms = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (string.Equals(transforms[i].name, boneName, System.StringComparison.Ordinal))
                {
                    return transforms[i];
                }
            }

            return null;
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

            for (int iteration = 0; iteration < 9; iteration++)
            {
                RotateJointToward(upperArm, wrist, target, 24f);
                RotateJointToward(elbow, wrist, target, 31f);
            }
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
            Texture2D body = Resources.Load<Texture2D>("Player/TokaiTeio/textures/tex_bdy1003_00_diff");
            Texture2D eye = Resources.Load<Texture2D>("Player/TokaiTeio/textures/tex_chr1003_00_eye0");
            Texture2D face = Resources.Load<Texture2D>("Player/TokaiTeio/textures/tex_chr1003_00_face_diff");
            Texture2D hair = Resources.Load<Texture2D>("Player/TokaiTeio/textures/tex_chr1003_00_hair_diff");
            Texture2D tail = Resources.Load<Texture2D>("Player/TokaiTeio/textures/tex_tail0001_00_1003_diff");

            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
            {
                Material[] materials = renderers[rendererIndex].materials;
                for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    Material original = materials[materialIndex];
                    string name = original != null ? original.name.ToLowerInvariant() : string.Empty;
                    Texture2D texture = body;
                    if (name.Contains("face"))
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

                renderers[rendererIndex].materials = materials;
            }
        }

        private static Material CreateMaterial(string name, Texture2D texture)
        {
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
                material.SetFloat("_Metallic", 0.02f);
            }
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.18f);
            }
            else if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", 0.18f);
            }

            if (name.Contains("hair") || name.Contains("eye"))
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
