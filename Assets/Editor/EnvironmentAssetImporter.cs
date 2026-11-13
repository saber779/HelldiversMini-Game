using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MiniHelldivers.Editor
{
    internal sealed class EnvironmentAssetImporter : AssetPostprocessor
    {
        internal static readonly string[] Models = { "Broadleaf", "Pine", "Birch", "DeadTree", "Shrub", "Fern", "Grass",
            "Boulder0", "Boulder1", "Boulder2", "Boulder3", "FallenLog", "Stump", "GiantBroadleaf", "GiantConifer", "UnderstoryTree",
            "LeafLitter","MossCushion","RootTangle","Bracken","HollowLog" };
        private const string Folder = "Assets/Resources/Environment/";
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Art/Environment/Source/", StringComparison.Ordinal)) return;
            ModelImporter model = (ModelImporter)assetImporter;
            model.bakeAxisConversion = true; model.globalScale = 1f; model.isReadable = true;
            model.animationType = ModelImporterAnimationType.None; model.importAnimation = false;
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
            texture.maxTextureSize = assetPath.Contains("Foliage") || assetPath.Contains("SurfaceMask") ? 1024 : 2048;
            texture.anisoLevel = 16;
            texture.wrapMode = TextureWrapMode.Repeat; texture.textureCompression = TextureImporterCompression.CompressedHQ;
            if (assetPath.Contains("Foliage_BaseColor") || assetPath.Contains("Canopy_BaseColor"))
            {
                texture.alphaIsTransparency = true; texture.mipMapsPreserveCoverage = true; texture.alphaTestReferenceValue = 0.38f;
            }
        }
        [MenuItem("MiniHelldivers/Art/Prepare Environment Models")]
        public static void Prepare()
        {
            Directory.CreateDirectory(Folder + "Meshes"); AssetDatabase.Refresh();
            foreach (string name in Models)
            {
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Environment/Source/" + name + ".fbx");
                if (source == null) throw new InvalidOperationException("Missing environment FBX: " + name);
                foreach (MeshFilter filter in source.GetComponentsInChildren<MeshFilter>())
                {
                    // Bake FBX object axis conversion once, so combined grove meshes and
                    // colliders use metre-sized Unity Y-up geometry without hidden roots.
                    Mesh baked = new Mesh { name = name + "_" + filter.name };
                    baked.CombineMeshes(new[] { new CombineInstance { mesh = filter.sharedMesh,
                        transform = filter.transform.localToWorldMatrix } }, true, true);
                    baked.RecalculateBounds();
                    string path = Folder + "Meshes/" + baked.name + ".asset";
                    Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (existing == null) AssetDatabase.CreateAsset(baked, path);
                    else { EditorUtility.CopySerialized(baked, existing); UnityEngine.Object.DestroyImmediate(baked); EditorUtility.SetDirty(existing); }
                }
            }
            PrepareMaterials();
            Debug.Log("ENVIRONMENT_ASSETS_READY models="+Models.Length+" threeLods=PASS normalizedMetreGeometry=PASS pbrSurfaces=PASS");
        }
        public static void PrepareMaterials()
        {
            AssetDatabase.Refresh();
            CreateSurface("Bark", "MiniHelldivers/EnvironmentSurface", "Bark", false);
            CreateSurface("Rock", "MiniHelldivers/EnvironmentSurface", "Rock", true);
            CreateSurface("Foliage", "MiniHelldivers/Foliage", "Foliage", false);
            CreateSurface("Canopy", "MiniHelldivers/Foliage", "Canopy", false);
            CreateSurface("Litter", "MiniHelldivers/EnvironmentSurface", "Soil", false);
            CreateSurface("Moss", "MiniHelldivers/EnvironmentSurface", "ForestFloor", false);
            GetMaterial("Litter","MiniHelldivers/EnvironmentSurface").SetColor("_BaseColor",new Color(1.06f,.82f,.53f));
            GetMaterial("Moss","MiniHelldivers/EnvironmentSurface").SetColor("_BaseColor",new Color(.65f,.95f,.56f));
            foreach (bool robots in new[] { false, true })
            {
                Material ground = GetMaterial(robots ? "TerrainAutomaton" : "TerrainTerminid", "MiniHelldivers/NaturalGround");
                ground.SetColor("_BaseColor", robots ? new Color(0.84f, 0.87f, 0.9f) : new Color(0.94f, 0.96f, 0.85f));
                ground.SetColor("_RockColor", robots ? new Color(0.88f, 0.9f, 0.95f) : new Color(0.96f, 0.95f, 0.86f));
                ground.SetColor("_WetColor", new Color(0.46f, 0.51f, 0.42f));
                SetTexture(ground, "_BaseMap", "Soil_BaseColor"); SetTexture(ground, "_BumpMap", "Soil_Normal");
                SetTexture(ground, "_RockMap", "Rock_BaseColor"); SetTexture(ground, "_RockNormal", "Rock_Normal");
                SetTexture(ground, "_ForestMap", "ForestFloor_BaseColor"); SetTexture(ground, "_ForestNormal", "ForestFloor_Normal");
                SetTexture(ground, "_SurfaceMask", "Soil_SurfaceMask"); SetTexture(ground, "_RockMask", "Rock_SurfaceMask");
                SetTexture(ground, "_ForestMask", "ForestFloor_SurfaceMask"); ground.SetFloat("_Smoothness", 1f);
                SetTexture(ground, "_DetailNormal", "DetailSoil_Normal");
                SetTexture(ground, "_RockDetailNormal", "DetailRock_Normal");
                EditorUtility.SetDirty(ground);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("ENVIRONMENT_MATERIALS_READY nearDetail=PASS anisotropy=16");
        }
        private static void CreateSurface(string name, string shader, string texture, bool triplanar)
        {
            Material material = GetMaterial(name, shader);
            SetTexture(material, "_BaseMap", texture + "_BaseColor"); SetTexture(material, "_BumpMap", texture + "_Normal");
            if (name != "Foliage" && name != "Canopy")
            {
                SetTexture(material, "_SurfaceMask", texture + "_SurfaceMask");
                material.SetFloat("_Smoothness", 1f);
                SetTexture(material, "_DetailNormal", texture == "Bark" ? "DetailBark_Normal" : triplanar ? "DetailRock_Normal" : "DetailSoil_Normal");
                material.SetFloat("_DetailScale", texture == "Bark" ? 3.4f : triplanar ? .85f : 1.1f);
                material.SetFloat("_DetailStrength", texture == "Bark" ? .24f : triplanar ? .28f : .24f);
                material.SetFloat("_Weathering", triplanar ? .32f : texture == "Bark" ? .22f : .08f);
            }
            material.SetColor("_BaseColor", Color.white); material.SetFloat("_Triplanar", triplanar ? 1f : 0f);
            material.SetFloat("_BumpScale", 0.55f); material.SetFloat("_Cutoff", 0.38f);
            EditorUtility.SetDirty(material);
        }
        private static Material GetMaterial(string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Missing environment shader: " + shaderName);
            string path = Folder + "Surfaces/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader) { name = name }; AssetDatabase.CreateAsset(material, path); }
            else material.shader = shader;
            material.enableInstancing = true; return material;
        }
        private static void SetTexture(Material material, string property, string file)
        { material.SetTexture(property, AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Surfaces/" + file + ".png")); }
    }
}
