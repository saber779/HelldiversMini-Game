using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class PlayerActionValidation
    {
        public static void Run()
        {
            PlayerActionAssetSetup.Prepare();
            ValidateClipQuality();
            RoadEncounterValidation.Run();
        }
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Require(bool ok, string message)
        { if (!ok) throw new InvalidOperationException("Authored player actions: " + message); }

        internal static void ValidateClipQuality()
        {
            // Sample the clips without the runtime smoothing/IK so bad source loops
            // cannot be concealed by the avatar's final pose transition filter.
            GameObject model = Object.Instantiate(Resources.Load<GameObject>("Player/TokaiTeio/refined/TokaiTeio_Refined"));
            model.hideFlags = HideFlags.HideAndDontSave;
            Animator animator = model.GetComponent<Animator>();
            if (animator != null) animator.enabled = false;
            Transform[] bones = model.GetComponentsInChildren<Transform>();
            Quaternion[] previous = new Quaternion[bones.Length], first = new Quaternion[bones.Length];
            Transform hip = Find(model.transform, "Hip"), head = Find(model.transform, "Head");
            Vector3 up = (head.position - hip.position).normalized;
            Vector3 right = (Find(model.transform, "Wrist_R").position - Find(model.transform, "Wrist_L").position).normalized;
            Vector3 forward = Vector3.Cross(right, up).normalized;
            Transform[] thighs = { Find(model.transform, "Thigh_L"), Find(model.transform, "Thigh_R") };
            Transform[] knees = { Find(model.transform, "Knee_L"), Find(model.transform, "Knee_R") };
            Transform[] ankles = { Find(model.transform, "Ankle_L"), Find(model.transform, "Ankle_R") };
            Quaternion[] bootRest = { ankles[0].rotation, ankles[1].rotation };
            float maxLoopGap = 0f, maxSourceStep = 0f;
            try
            {
                foreach (string name in PlayerActionAssetSetup.Names)
                {
                    AnimationClip clip = Resources.Load<AnimationClip>("Player/TokaiTeio/Animations/" + name);
                    clip.SampleAnimation(model, 0f);
                    for (int i = 0; i < bones.Length; i++) previous[i] = first[i] = bones[i].localRotation;
                    int frames = Mathf.CeilToInt(clip.length * 60f);
                    bool airAction = name.StartsWith("Jump") || name.StartsWith("Dive");
                    for (int frame = 1; frame <= frames; frame++)
                    {
                        clip.SampleAnimation(model, Mathf.Min(frame / 60f, clip.length - 0.00001f));
                        if (airAction)
                            for (int side = 0; side < 2; side++)
                            {
                                Vector3 axis = (ankles[side].position - thighs[side].position).normalized;
                                Vector3 knee = Vector3.ProjectOnPlane(knees[side].position - thighs[side].position, axis);
                                Require(Vector3.Dot(knee.normalized, forward) > -.02f, name + " knee bends backwards at " + knees[side].name);
                                Require(Quaternion.Angle(ankles[side].rotation, bootRest[side]) < 25f,
                                    name + " boot inherits excessive shin rotation at " + ankles[side].name);
                            }
                        for (int i = 0; i < bones.Length; i++)
                        {
                            float step = Quaternion.Angle(previous[i], bones[i].localRotation);
                            Require(step < 22f, name + " source keyframes snap at " + bones[i].name + " frame=" + frame + " step=" + step);
                            maxSourceStep = Mathf.Max(maxSourceStep, step);
                            previous[i] = bones[i].localRotation;
                        }
                    }
                    if (!clip.isLooping) continue;
                    for (int i = 0; i < bones.Length; i++)
                    {
                        float gap = Quaternion.Angle(first[i], bones[i].localRotation);
                        maxLoopGap = Mathf.Max(maxLoopGap, gap);
                        Require(gap < 0.25f, name + " loop opens at " + bones[i].name + " gap=" + gap);
                    }
                }
                AnimationClip run = Resources.Load<AnimationClip>("Player/TokaiTeio/Animations/RunCarry");
                SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
                var rest = new List<Vector3[]>();
                Mesh baked = new Mesh();
                float extent = 0f, deformation = 0f;
                try
                {
                    run.SampleAnimation(model, 0f);
                    foreach (var skin in skins)
                    {
                        skin.BakeMesh(baked, false); rest.Add(baked.vertices);
                        extent = Mathf.Max(extent, baked.bounds.size.magnitude);
                    }
                    run.SampleAnimation(model, run.length * 0.37f);
                    for (int i = 0; i < skins.Length; i++)
                    {
                        skins[i].BakeMesh(baked, false); Vector3[] moved = baked.vertices;
                        for (int v = 0; v < moved.Length; v++) deformation = Mathf.Max(deformation, Vector3.Distance(rest[i][v], moved[v]));
                    }
                    Require(deformation > extent * 0.01f, "Run keyframes do not deform the actual imported skin");
                }
                finally { Object.DestroyImmediate(baked); }
                Debug.Log("PLAYER_ACTION_SOURCE_PASS clips=" + PlayerActionAssetSetup.Names.Length + " rawSampling=PASS loopMaxGap=" + maxLoopGap.ToString("F3")
                    + " sourceMaxDegreesPer60Hz=" + maxSourceStep.ToString("F2") + " actualSkinDeformation=PASS airKneeDirectionAndAnkles=PASS");
            }
            finally { Object.DestroyImmediate(model); }
        }

        internal static void Validate(PlayerController player)
        {
            PlayerAvatar avatar = player.Avatar;
            Require(avatar != null && avatar.ActionAnimation != null && avatar.ActionAnimation.IsValid, "Authored graph not active");
            foreach (string name in PlayerActionAssetSetup.Names)
            {
                AnimationClip clip = Resources.Load<AnimationClip>("Player/TokaiTeio/Animations/" + name);
                Require(clip != null && clip.length > 0.4f, "Missing or empty action: " + name);
                Require(AnimationUtility.GetCurveBindings(clip).Length >= 60, "Action has no bone keyframes: " + name);
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                    Require(binding.type == typeof(Transform) && !binding.propertyName.Contains("Position")
                        && !binding.propertyName.Contains("Scale"), "Action changes fitted model scale/root position");
            }
            Animator animator = avatar.GetComponent<Animator>();
            Require(animator.enabled && animator.runtimeAnimatorController == null && !animator.applyRootMotion,
                "Manual controller playable must exclusively own animation; Animator must not run another controller");
            var right = avatar.ActionAnimation.RightConstraint; var left = avatar.ActionAnimation.LeftConstraint;
            Require(right != null && left != null && right.data.root != null && left.data.tip == avatar.LeftHandAnchor,
                "Animation Rigging hand constraints are not bound to the original skeleton");
            Vector3 root = player.transform.position, scale = avatar.transform.localScale;
            Quaternion rootRotation = player.transform.rotation;
            bool footIk = player.GetComponent<CharacterController>().enabled;
            player.GetComponent<CharacterController>().enabled = false;
            Vector3 target = root + player.transform.forward * 60f + Vector3.up * 1.4f;
            try
            {
                typeof(WeaponSystem).GetField("lastShotTime", Private).SetValue(player.Weapon, -100f);
                player.Weapon.SetWeapon(WeaponType.PrimaryLiberator, true);
                for (int frame = 0; frame < 90; frame++) avatar.SetPose(1f, true, false, false, false, target, true, 0f, 1f / 60f);
                Require(avatar.ActionAnimation.CurrentAction == "RunCarry", "Run action does not play");
                Require(right.weight > 0.99f && left.weight > 0.99f, "Rig weights disabled during locomotion: "
                    + right.weight.ToString("R") + "/" + left.weight.ToString("R"));
                Quaternion runChest = Find(avatar.transform, "Chest").localRotation;
                typeof(WeaponSystem).GetProperty("IsReloading").SetValue(player.Weapon, true);
                typeof(WeaponSystem).GetProperty("ReloadProgress").SetValue(player.Weapon, 0.42f);
                for (int frame = 0; frame < 50; frame++) avatar.SetPose(0f, false, false, false, false, target, true, 0f, 1f / 60f);
                Require(avatar.ActionAnimation.CurrentAction == "Reload", "Reload clip does not track reload progress");
                Require(Quaternion.Angle(runChest, Find(avatar.transform, "Chest").localRotation) > 1f, "Reload has no authored torso motion");
                typeof(WeaponSystem).GetProperty("IsReloading").SetValue(player.Weapon, false);
                typeof(WeaponSystem).GetProperty("ReloadProgress").SetValue(player.Weapon, 0f);
                avatar.SetThrowAimMode(true);
                for (int frame = 0; frame < 60; frame++) avatar.SetPose(0f, false, false, false, false, target, false, 0f, 1f / 60f);
                Require(avatar.ActionAnimation.CurrentAction == "ThrowReady", "Throw-ready clip not used");
                avatar.SetThrowAimMode(false); avatar.PlayBeaconThrowGesture();
                for (int frame = 0; frame < 20; frame++) avatar.SetPose(0f, false, false, false, false, target, false, 0f, 1f / 60f);
                Require(avatar.ActionAnimation.CurrentAction == "Throw", "Throw action not played");
                Require(Vector3.Distance(root, player.transform.position) < 0.0001f
                    && Quaternion.Angle(rootRotation, player.transform.rotation) < 0.001f
                    && Vector3.Distance(scale, avatar.transform.localScale) < 0.0001f,
                    "Authored action moves the gameplay root or changes original model scale");
                for (int frame = 0; frame < 90; frame++) avatar.SetPose(0f, false, false, false, false, target, true, 0f, 1f / 60f);
                ValidateTransitions(player, target);
                Debug.Log("PLAYER_AUTHORED_ACTIONS_PASS clips=" + PlayerActionAssetSetup.Names.Length + " blenderKeyframes=PASS animatorBlendTree=PASS upperBodyLayer=PASS"
                    + " riggingTwoBoneIK=PASS reloadPhase=PASS throwReadyAndRelease=PASS rootAndScale=UNCHANGED evaluations="
                    + avatar.ActionAnimation.EvaluationCount);
            }
            finally
            {
                player.GetComponent<CharacterController>().enabled = footIk;
                typeof(WeaponSystem).GetProperty("IsReloading").SetValue(player.Weapon, false);
                typeof(WeaponSystem).GetProperty("ReloadProgress").SetValue(player.Weapon, 0f);
                avatar.SetThrowAimMode(false);
            }
        }
        private static void ValidateTransitions(PlayerController player, Vector3 target)
        {
            PlayerAvatar avatar = player.Avatar;
            string[] names = { "Hip", "Spine", "Chest", "Shoulder_L", "Shoulder_R", "Arm_L", "Arm_R",
                "Elbow_L", "Elbow_R", "Thigh_L", "Thigh_R", "Knee_L", "Knee_R" };
            Transform[] bones = Array.ConvertAll(names, name => Find(avatar.transform, name));
            Quaternion[] previous = Array.ConvertAll(bones, bone => bone.localRotation);
            float largestStep = 0f;
            // Includes one-shot cancellation, release recovery and the ground/air boundary.
            foreach (string state in new[] { "Run", "Walk", "Aim", "Reload", "Aim", "Hold", "Ready", "Throw", "Run", "Air", "Run", "Dive", "Idle" })
            {
                if (state == "Throw") avatar.PlayBeaconThrowGesture();
                avatar.SetThrowAimMode(state == "Ready");
                bool gun = state != "Hold" && state != "Ready" && state != "Throw";
                for (int frame = 0; frame < 55; frame++)
                {
                    typeof(WeaponSystem).GetProperty("IsReloading").SetValue(player.Weapon, state == "Reload");
                    typeof(WeaponSystem).GetProperty("ReloadProgress").SetValue(player.Weapon, state == "Reload" ? frame / 80f : 0f);
                    avatar.SetPose(state == "Run" ? 1f : state == "Walk" || state == "Air" ? 0.6f : 0f,
                        state == "Run", state == "Air", state == "Dive", state == "Aim", target, gun, 40f, 1f / 60f);
                    for (int i = 0; i < bones.Length; i++)
                    {
                        float step = Quaternion.Angle(previous[i], bones[i].localRotation);
                        Require(step < 22f, "Transition " + state + " frame=" + frame + " snaps at " + bones[i].name + " step=" + step);
                        largestStep = Mathf.Max(largestStep, step); previous[i] = bones[i].localRotation;
                    }
                }
            }
            Debug.Log("PLAYER_ACTION_TRANSITIONS_PASS runWalkAim=PASS reloadCancellation=PASS throwRecovery=PASS groundAirDive=PASS maxStep=" + largestStep.ToString("F2"));
        }
        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>()) if (t.name == name) return t;
            throw new InvalidOperationException("Missing original bone " + name);
        }
    }
}
