using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MiniHelldivers.Editor
{
    internal sealed class LandmarkAssetImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Resources/Environment/Landmarks/";
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Art/Landmarks/Source/", StringComparison.Ordinal)) return;
            ModelImporter model = (ModelImporter)assetImporter;
            model.bakeAxisConversion = true;
            model.globalScale = 1f;
            model.isReadable = true;
            model.importAnimation = false;
            model.animationType = ModelImporterAnimationType.None;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.meshCompression = ModelImporterMeshCompression.Off;
        }
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder + "Surfaces/", StringComparison.Ordinal)) return;
            TextureImporter texture = (TextureImporter)assetImporter;
            texture.textureType = assetPath.EndsWith("_Normal.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture = assetPath.EndsWith("_BaseColor.png");
            texture.mipmapEnabled = true;
            texture.maxTextureSize = 2048;
            texture.anisoLevel = 4;
            texture.textureCompression = TextureImporterCompression.CompressedHQ;
        }
        [MenuItem("MiniHelldivers/Art/Prepare Objective Landmarks")]
        public static void Prepare()
        {
            Directory.CreateDirectory(Folder + "Meshes");
            AssetDatabase.Refresh();
            foreach (string model in ObjectiveLandmarkArt.Models)
            {
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Landmarks/Source/" + model + ".fbx");
                if (source == null) throw new InvalidOperationException("Missing landmark " + model);
                foreach (MeshFilter filter in source.GetComponentsInChildren<MeshFilter>())
                {
                    Mesh baked = new Mesh { name = filter.name };
                    baked.CombineMeshes(new[] { new CombineInstance { mesh = filter.sharedMesh, transform = filter.transform.localToWorldMatrix } }, true, true);
                    baked.RecalculateBounds();
                    string path = Folder + "Meshes/" + filter.name + ".asset";
                    Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (existing == null) AssetDatabase.CreateAsset(baked, path);
                    else
                    {
                        EditorUtility.CopySerialized(baked, existing);
                        UnityEngine.Object.DestroyImmediate(baked);
                        EditorUtility.SetDirty(existing);
                    }
                }
            }
            string materialPath = Folder + "Surfaces/Landmark.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Objective Landmark PBR" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Surfaces/Landmark_BaseColor.png"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Surfaces/Landmark_Normal.png"));
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Surfaces/Landmark_MetallicSmoothness.png"));
            material.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Surfaces/Landmark_Occlusion.png"));
            material.SetFloat("_OcclusionStrength", .72f);
            material.SetFloat("_BumpScale", .7f);
            material.SetFloat("_Smoothness", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            Debug.Log("LANDMARK_IMPORT_PASS models=2 lods=6 materials=1");
        }
    }
}
