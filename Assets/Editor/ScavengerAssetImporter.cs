using System;
using UnityEditor;
using UnityEngine;

namespace MiniHelldivers.Editor
{
    internal sealed class ScavengerAssetImporter : AssetPostprocessor
    {
        internal const string Directory = "Assets/Resources/Enemies/Scavenger/";

        private void OnPreprocessModel()
        {
            if (assetPath != Directory + "Scavenger.fbx") return;
            ModelImporter model = (ModelImporter)assetImporter;
            model.globalScale = 1f;
            model.useFileScale = true;
            model.bakeAxisConversion = true;
            model.animationType = ModelImporterAnimationType.Generic;
            model.optimizeGameObjects = false;
            model.importAnimation = true;
            model.isReadable = true;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            ModelImporterClipAnimation[] clips = model.defaultClipAnimations;
            if (clips.Length == 0)
                clips = new[]
                {
                    new ModelImporterClipAnimation { name = "Idle", takeName = "Scavenger_Rig|Idle", firstFrame = 1f, lastFrame = 121f },
                    new ModelImporterClipAnimation { name = "Crawl", takeName = "Scavenger_Rig|Crawl", firstFrame = 1f, lastFrame = 49f },
                    new ModelImporterClipAnimation { name = "Bite", takeName = "Scavenger_Rig|Bite", firstFrame = 1f, lastFrame = 43f }
                };
            foreach (ModelImporterClipAnimation clip in clips)
            {
                foreach (string name in new[] { "Idle", "Crawl", "Bite" })
                    if (clip.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) clip.name = name;
                clip.loopTime = clip.name != "Bite";
                clip.loopPose = clip.loopTime;
                clip.lockRootPositionXZ = true;
                clip.lockRootHeightY = true;
                clip.lockRootRotation = true;
            }
            if (clips.Length > 0) model.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Directory, StringComparison.Ordinal) || !assetPath.EndsWith(".png")) return;
            TextureImporter texture = (TextureImporter)assetImporter;
            bool normal = assetPath.EndsWith("_Normal.png", StringComparison.Ordinal);
            texture.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture = assetPath.EndsWith("_BaseColor.png", StringComparison.Ordinal);
            texture.maxTextureSize = 1024;
            texture.mipmapEnabled = true;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        [MenuItem("MiniHelldivers/Art/Prepare Scavenger Asset")]
        internal static void Prepare()
        {
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(Directory + "Scavenger.fbx", ImportAssetOptions.ForceUpdate);
            string path = Directory + "Scavenger_Chitin.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Scavenger_Chitin" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Directory + "Scavenger_BaseColor.png"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Directory + "Scavenger_Normal.png"));
            material.SetFloat("_BumpScale", 0.35f);
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Directory + "Scavenger_MetallicSmoothness.png"));
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
        }
    }
}
