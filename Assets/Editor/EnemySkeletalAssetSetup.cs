using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MiniHelldivers.Editor
{
    internal sealed class EnemySkeletalAssetImporter : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Animations/Enemies/Source/", StringComparison.Ordinal)) return;
            ModelImporter model = (ModelImporter)assetImporter;
            model.bakeAxisConversion = true; model.globalScale = 1f;
            model.animationType = ModelImporterAnimationType.Generic;
            model.optimizeGameObjects = false; model.importAnimation = true;
            model.animationCompression = ModelImporterAnimationCompression.Off;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
        }
    }
    public static class EnemySkeletalAssetSetup
    {
        internal static readonly string[] Actions = { "Idle", "Walk", "Attack", "Call" };
        [MenuItem("MiniHelldivers/Art/Prepare Enemy Skeletal Animations")]
        public static void Prepare()
        {
            AssetDatabase.Refresh();
            int prepared = 0;
            foreach (EnemyKind kind in Enum.GetValues(typeof(EnemyKind)))
            {
                string path = kind == EnemyKind.Scavenger ? "Enemies/Scavenger/Scavenger" : "Enemies/Roster/" + kind + "/" + kind;
                GameObject model = Resources.Load<GameObject>(path);
                if (model == null) throw new InvalidOperationException("Missing skeleton: " + kind);
                var paths = new Dictionary<string, string>();
                foreach (Transform bone in model.GetComponentsInChildren<Transform>())
                    paths[bone.name] = AnimationUtility.CalculateTransformPath(bone, model.transform);
                string folder = "Assets/Resources/Enemies/Animations/" + kind;
                Directory.CreateDirectory(folder); AssetDatabase.Refresh();
                var actions=new List<string>(Actions);
                if(EliteEnemyAssets.Special(kind) && File.Exists("Assets/Animations/Enemies/Source/"+kind+"/Special.fbx"))actions.Add("Special");
                foreach (string action in actions)
                {
                    string sourcePath = "Assets/Animations/Enemies/Source/" + kind + "/" + action + ".fbx";
                    AnimationClip source = Array.Find(AssetDatabase.LoadAllAssetsAtPath(sourcePath), a => a is AnimationClip
                        && !a.name.StartsWith("__preview__", StringComparison.Ordinal)) as AnimationClip;
                    if (source == null) throw new InvalidOperationException("Missing authored action: " + sourcePath);
                    string clipPath = folder + "/" + action + ".anim";
                    AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, clipPath); }
                    clip.ClearCurves(); clip.name = action; clip.frameRate = 30f;
                    int curves = 0;
                    foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(source))
                    {
                        string name = Path.GetFileName(binding.path);
                        // Root movement/scale stay owned by the character controller;
                        // gait/contact IK owns the legs, and clips own the upper body.
                        if (name == "Root" || name.StartsWith("Leg.", StringComparison.Ordinal)
                            || !paths.TryGetValue(name, out string destination) || binding.type != typeof(Transform)
                            || !binding.propertyName.Contains("Rotation") && !binding.propertyName.Contains("Euler")) continue;
                        EditorCurveBinding rebased = binding; rebased.path = destination;
                        AnimationUtility.SetEditorCurve(clip, rebased, AnimationUtility.GetEditorCurve(source, binding)); curves++;
                    }
                    if (curves < 8) throw new InvalidOperationException("Empty skeletal action: " + kind + "/" + action);
                    clip.EnsureQuaternionContinuity();
                    AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
                    settings.loopTime = action == "Idle" || action == "Walk";
                    settings.loopBlend = settings.loopTime;
                    AnimationUtility.SetAnimationClipSettings(clip, settings); EditorUtility.SetDirty(clip); prepared++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("ENEMY_SKELETAL_ASSETS_READY types=20 actions=" + prepared + " originalRootsAndScale=KEPT");
        }
    }
}
