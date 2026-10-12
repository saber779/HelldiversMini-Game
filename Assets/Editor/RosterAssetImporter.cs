using System;
using UnityEditor;
using UnityEngine;

namespace MiniHelldivers.Editor
{
    internal sealed class RosterAssetImporter : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            bool weapon = assetPath.StartsWith("Assets/Resources/Weapons/", StringComparison.Ordinal);
            bool enemy = assetPath.StartsWith("Assets/Resources/Enemies/Roster/", StringComparison.Ordinal);
            if (!weapon && !enemy) return;
            ModelImporter model = (ModelImporter)assetImporter;
            model.bakeAxisConversion = true;
            model.globalScale = 1f;
            model.animationType = enemy ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            model.optimizeGameObjects = false;
            model.importAnimation = false;
            model.isReadable = true;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
        }
        private void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Surfaces/Roster_") || !assetPath.StartsWith("Assets/Resources/")) return;
            TextureImporter texture = (TextureImporter)assetImporter;
            texture.textureType = assetPath.EndsWith("_Normal.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture = assetPath.EndsWith("_BaseColor.png");
            texture.maxTextureSize = assetPath.StartsWith("Assets/Resources/Enemies/Roster/", StringComparison.Ordinal) ? 2048 : 1024;
            texture.mipmapEnabled = true;
            texture.textureCompression = TextureImporterCompression.CompressedHQ;
        }
        [MenuItem("MiniHelldivers/Art/Prepare Player Weapons And Enemies")]
        public static void Prepare()
        {
            AssetDatabase.Refresh();
            foreach (string folder in new[] { "Assets/Resources/Weapons/Surfaces/", "Assets/Resources/Enemies/Roster/Surfaces/" })
            {
                string path = folder + "Roster_PBR.mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Roster_PBR" };
                    AssetDatabase.CreateAsset(material, path);
                }
                material.SetColor("_BaseColor", Color.white);
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "Roster_BaseColor.png"));
                material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "Roster_Normal.png"));
                material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "Roster_MetallicSmoothness.png"));
                material.SetFloat("_BumpScale", folder.Contains("Enemies") ? .65f : .3f); material.SetFloat("_Smoothness", 1f);
                material.EnableKeyword("_NORMALMAP"); material.EnableKeyword("_METALLICSPECGLOSSMAP");
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
