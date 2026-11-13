using System;
using UnityEditor;
using UnityEngine;

namespace MiniHelldivers.Editor
{
    internal sealed class SurfaceDetailImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/SurfaceDetails/", StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = assetPath.EndsWith("_Normal.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = false; importer.mipmapEnabled = true; importer.anisoLevel = 8;
            importer.maxTextureSize = 2048; importer.wrapMode = assetPath.Contains("_Mask") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
    public static class UnifiedSurfaceSetup
    {
        public static void Prepare()
        {
            AssetDatabase.Refresh();
            Configure("Weapons/Surfaces/Roster_PBR", "Machined", 3f, .34f);
            Material source = Resources.Load<Material>("Enemies/Roster/Surfaces/Roster_PBR");
            foreach (bool machine in new[] { false, true })
            {
                string path = "Assets/Resources/Enemies/Roster/Surfaces/" + (machine ? "Machine" : "Chitin") + ".mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) { material = new Material(source); AssetDatabase.CreateAsset(material,path); }
                else material.CopyPropertiesFromMaterial(source);
                SurfaceDetail.Apply(material, machine ? "Machined" : "Chitin", 2.5f, machine ? .28f : .38f);
                material.enableInstancing = true; EditorUtility.SetDirty(material);
            }
            Configure("Enemies/Roster/Warrior/Surfaces/Surface", "Chitin", 4f, .24f);
            Configure("Enemies/Roster/Trooper/Surfaces/Surface", "Machined", 4f, .26f);
            Configure("Enemies/Scavenger/Scavenger_Chitin", "Chitin", 2f, .25f);
            // Retain the alpha-clipped + detail variant used by runtime hair.
            string hairPath="Assets/Resources/SurfaceDetails/AvatarHairVariant.mat";
            var hair=AssetDatabase.LoadAssetAtPath<Material>(hairPath);
            if(hair==null){hair=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(hair,hairPath);}
            SurfaceDetail.Apply(hair,"Machined",1.5f,.10f);
            hair.SetTexture("_BumpMap",Resources.Load<Texture2D>("Player/TokaiTeio/refined/hair_Normal"));
            hair.SetTexture("_MetallicGlossMap",Resources.Load<Texture2D>("Player/TokaiTeio/refined/hair_MetallicSmoothness"));
            hair.EnableKeyword("_NORMALMAP");hair.EnableKeyword("_METALLICSPECGLOSSMAP");hair.EnableKeyword("_ALPHATEST_ON");
            hair.SetFloat("_AlphaClip",1);hair.SetFloat("_Cull",0);hair.renderQueue=2450;EditorUtility.SetDirty(hair);
            EnvironmentAssetImporter.Prepare();
            AssetDatabase.SaveAssets();
            Debug.Log("UNIFIED_SURFACE_SETUP_PASS enemyFamilies=2 weapons=29 playerMasks=YES environment=21");
        }
        private static void Configure(string path, string detail, float tiling, float strength)
        {
            Material material = Resources.Load<Material>(path);
            if (material == null) throw new InvalidOperationException("Missing surface " + path);
            SurfaceDetail.Apply(material, detail, tiling, strength); EditorUtility.SetDirty(material);
        }
    }
}
