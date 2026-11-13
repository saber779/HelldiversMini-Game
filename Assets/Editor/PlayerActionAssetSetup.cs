using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MiniHelldivers.Editor
{
    public static class PlayerActionAssetSetup
    {
        internal const string Folder = "Assets/Resources/Player/TokaiTeio/Animations/";
        internal static readonly string[] Names = { "IdleCarry", "WalkCarry", "RunCarry", "AimPose", "Reload", "ThrowableHold", "ThrowReady", "Throw",
            "WalkLeft", "WalkRight", "WalkBackward", "RunLeft", "RunRight", "RunBackward",
            "MoveStart", "MoveStop", "TurnLeft", "TurnRight", "JumpRise", "JumpFall", "JumpLand", "DiveFlight", "DiveRecover",
            "CrouchIdle", "CrouchWalkCarry", "CrouchWalkLeft", "CrouchWalkRight", "CrouchWalkBackward",
            "ProneIdle", "ProneCrawlCarry", "ProneCrawlLeft", "ProneCrawlRight", "ProneCrawlBackward", "ProneAim",
            "AimPistol","ReloadPistol","AimHeavy","ReloadHeavy","CarryPistol","CarryHeavy" };
        [MenuItem("MiniHelldivers/Art/Prepare Player Action Animations")]
        public static void Prepare()
        {
            AssetDatabase.Refresh();
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Player/TokaiTeio/refined/TokaiTeio_Refined.fbx");
            if (model == null) throw new InvalidOperationException("Refined player asset missing");
            Dictionary<string, string> paths = new Dictionary<string, string>();
            foreach (Transform bone in model.GetComponentsInChildren<Transform>())
                paths[bone.name] = AnimationUtility.CalculateTransformPath(bone, model.transform);
            var clips = new Dictionary<string, AnimationClip>();
            foreach (string name in Names)
            {
                AnimationClip source = Array.Find(AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/Player/TokaiTeio/Source/" + name + ".fbx"), a => a is AnimationClip
                    && !a.name.StartsWith("__preview__", StringComparison.Ordinal)) as AnimationClip;
                if (source == null) throw new InvalidOperationException("Missing Blender action: " + name);
                string path = Folder + name + ".anim";
                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
                clip.ClearCurves(); clip.name = name; clip.frameRate = 30f;
                int copied = 0;
                foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(source))
                {
                    // Skeleton-only FBXs have a different top-level object. Rebind by the
                    // original bone name, preserving the fitted model's positions and scale.
                    string boneName = Path.GetFileName(binding.path);
                    if (!paths.TryGetValue(boneName, out string target) || binding.type != typeof(Transform)
                        || !binding.propertyName.Contains("Rotation") && !binding.propertyName.Contains("Euler")) continue;
                    // Unkeyed helper bones remain in their original rest pose.
                    if (!IsActionBone(boneName)) continue;
                    EditorCurveBinding rebased = binding; rebased.path = target;
                    AnimationUtility.SetEditorCurve(clip, rebased, AnimationUtility.GetEditorCurve(source, binding));
                    copied++;
                }
                if (copied < 60) throw new InvalidOperationException("Blender action did not import rotations: " + name + " curves=" + copied);
                clip.EnsureQuaternionContinuity();
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = name == "IdleCarry" || name.StartsWith("Walk") || name.StartsWith("Run")
                    || name == "AimPose" || name == "ThrowableHold" || name == "ThrowReady"
                    || name.StartsWith("Crouch") || name.StartsWith("Prone") || name.StartsWith("Aim") || name.StartsWith("Carry");
                settings.loopBlend = settings.loopTime;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                EditorUtility.SetDirty(clip); clips[name] = clip;
                Debug.Log("PLAYER_ACTION_IMPORT name=" + name + " duration=" + clip.length.ToString("F2") + " rotationCurves=" + copied);
            }
            string maskPath = Folder + "UpperBody.mask";
            AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
            if (mask == null) { mask = new AvatarMask(); AssetDatabase.CreateAsset(mask, maskPath); }
            mask.transformCount = paths.Count;
            int index = 0;
            foreach (var entry in paths)
            {
                mask.SetTransformPath(index, entry.Value);
                mask.SetTransformActive(index++, IsUpperBone(entry.Key));
            }
            EditorUtility.SetDirty(mask);
            string proneMaskPath = Folder + "ProneUpperBody.mask";
            AvatarMask proneMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(proneMaskPath);
            if (proneMask == null) { proneMask = new AvatarMask(); AssetDatabase.CreateAsset(proneMask, proneMaskPath); }
            proneMask.transformCount = paths.Count; index = 0;
            foreach (var entry in paths)
            {
                proneMask.SetTransformPath(index, entry.Value);
                string boneName = entry.Key;
                proneMask.SetTransformActive(index++, IsUpperBone(boneName) && boneName != "Waist" && boneName != "Spine"
                    && boneName != "Chest" && boneName != "Neck" && boneName != "Head");
            }
            EditorUtility.SetDirty(proneMask);
            string controllerPath = Folder + "PlayerLocomotion.controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            foreach (var parameter in controller.parameters) controller.RemoveParameter(parameter);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState state in machine.states)
            {
                AnimatorState old = state.state;
                machine.RemoveState(old);
                UnityEngine.Object.DestroyImmediate(old, true);
            }
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(controllerPath))
                if (asset is BlendTree) UnityEngine.Object.DestroyImmediate(asset, true);
            AnimatorState locomotion = machine.AddState("Locomotion"); locomotion.writeDefaultValues = false;
            BlendTree tree = new BlendTree { name = "Chest carry locomotion", blendParameter = "Speed", blendType = BlendTreeType.Simple1D,
                useAutomaticThresholds = false };
            tree.AddChild(clips["IdleCarry"], 0f);
            tree.AddChild(DirectionTree(controller, clips, "Walk"), 0.6f);
            tree.AddChild(DirectionTree(controller, clips, "Run"), 1f);
            AssetDatabase.AddObjectToAsset(tree, controller); locomotion.motion = tree; machine.defaultState = locomotion;
            EditorUtility.SetDirty(controller); AssetDatabase.SaveAssets();
            Debug.Log("PLAYER_ACTION_ASSETS_READY actions=" + Names.Length + " directionalBlendTrees=PASS upperBodyMask=PASS originalSkeleton=KEPT");
        }
        private static BlendTree DirectionTree(AnimatorController controller, Dictionary<string, AnimationClip> clips, string gait)
        {
            var tree = new BlendTree { name = gait + " directional carry", blendParameter = "MoveX", blendParameterY = "MoveZ",
                blendType = BlendTreeType.SimpleDirectional2D, useAutomaticThresholds = false };
            tree.AddChild(clips[gait + "Carry"], Vector2.up);
            tree.AddChild(clips[gait + "Backward"], Vector2.down);
            tree.AddChild(clips[gait + "Left"], Vector2.left);
            tree.AddChild(clips[gait + "Right"], Vector2.right);
            AssetDatabase.AddObjectToAsset(tree, controller); return tree;
        }
        private static bool IsActionBone(string name)
        {
            return name == "Hip" || name == "Waist" || name == "Spine" || name == "Chest" || name == "Neck" || name == "Head"
                || (name.EndsWith("_L") || name.EndsWith("_R")) && (name.StartsWith("Shoulder_") || name.StartsWith("Arm_")
                    || name.StartsWith("Elbow_") || name.StartsWith("Wrist_") || name.StartsWith("Thigh_")
                    || name.StartsWith("Knee_") || name.StartsWith("Ankle_"))
                || IsFinger(name);
        }
        private static bool IsFinger(string name)
        {
            return (name.StartsWith("Index_0") || name.StartsWith("Middle_0") || name.StartsWith("Ring_0")
                || name.StartsWith("Pinky_0") || name.StartsWith("Thumb_0")) && (name.EndsWith("_L") || name.EndsWith("_R"));
        }
        private static bool IsUpperBone(string name)
        {
            return IsActionBone(name) && name != "Hip" && !name.StartsWith("Thigh_") && !name.StartsWith("Knee_") && !name.StartsWith("Ankle_");
        }
    }
}
