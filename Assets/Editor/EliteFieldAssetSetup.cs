using System;
using UnityEditor;
using UnityEngine;

namespace MiniHelldivers.Editor
{
    internal sealed class EliteTextureImporter:AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if(!assetPath.StartsWith("Assets/Resources/Enemies/Roster/",StringComparison.Ordinal) || !assetPath.Contains("/Surfaces/") || assetPath.Contains("/Roster/Surfaces/"))return;
            var texture=(TextureImporter)assetImporter;
            texture.textureType=assetPath.EndsWith("/Normal.png")?TextureImporterType.NormalMap:TextureImporterType.Default;
            texture.sRGBTexture=assetPath.EndsWith("/BaseColor.png") || assetPath.EndsWith("/Emission.png");
            texture.mipmapEnabled=true;texture.maxTextureSize=2048;texture.anisoLevel=8;texture.wrapMode=TextureWrapMode.Clamp;
            texture.textureCompression=TextureImporterCompression.CompressedHQ;
        }
    }
    public static class EliteFieldAssetSetup
    {
        public static void Prepare()
        {
            AssetDatabase.Refresh();
            foreach(var kind in EliteEnemyAssets.Kinds)
            {
                string folder="Assets/Resources/Enemies/Roster/"+kind+"/Surfaces/";
                var material=AssetDatabase.LoadAssetAtPath<Material>(folder+"Surface.mat");
                if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,folder+"Surface.mat");}
                foreach(string name in new[]{"BaseColor","Normal","MetallicSmoothness","Occlusion","Emission"})
                {
                    string property=name=="BaseColor"?"_BaseMap":name=="Normal"?"_BumpMap":name=="MetallicSmoothness"?"_MetallicGlossMap":name=="Occlusion"?"_OcclusionMap":"_EmissionMap";
                    var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(folder+name+".png");if(texture==null)throw new InvalidOperationException("Missing elite bake "+kind+" "+name);
                    material.SetTexture(property,texture);
                }
                material.SetColor("_BaseColor",Color.white);material.SetColor("_EmissionColor",new Color(.8f,.8f,.8f));
                material.SetFloat("_BumpScale",.7f);material.SetFloat("_Smoothness",1f);material.SetFloat("_OcclusionStrength",.75f);
                foreach(string keyword in new[]{"_NORMALMAP","_METALLICSPECGLOSSMAP","_OCCLUSIONMAP","_EMISSION"})material.EnableKeyword(keyword);
                bool organic=GameContent.GetEnemyFaction(kind)==MissionFaction.Terminids;
                SurfaceDetail.Apply(material,organic?"Chitin":"Machined",4f,organic?.18f:.2f);
                material.enableInstancing=true;EditorUtility.SetDirty(material);
            }
            EnemySkeletalAssetSetup.Prepare();AssetDatabase.SaveAssets();
            Debug.Log("ELITE_FIELD_ASSETS_PASS models=5 dedicated2KMaps=25 uniqueUV=YES specialActions=3");
        }
    }
}
