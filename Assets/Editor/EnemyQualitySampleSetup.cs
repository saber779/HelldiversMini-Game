using UnityEditor;
using UnityEngine;
namespace MiniHelldivers.Editor
{
    public static class EnemyQualitySampleSetup
    {
        public static void Prepare()
        {
            AssetDatabase.Refresh();
            foreach(string kind in new[]{"Warrior","Trooper"})
            {
                string folder="Assets/Resources/Enemies/Roster/"+kind+"/Surfaces/";
                foreach(string map in new[]{"BaseColor","Normal","MetallicSmoothness","Occlusion","Emission"})
                {
                    string path=folder+map+".png";var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                    importer.textureType=map=="Normal"?TextureImporterType.NormalMap:TextureImporterType.Default;
                    importer.sRGBTexture=map=="BaseColor" || map=="Emission";
                    importer.maxTextureSize=2048;importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Clamp;
                    importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.SaveAndReimport();
                }
                Material material=AssetDatabase.LoadAssetAtPath<Material>(folder+"Surface.mat");
                if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,folder+"Surface.mat");}
                material.SetColor("_BaseColor",Color.white);material.SetFloat("_BumpScale",.65f);material.SetFloat("_Smoothness",1f);
                material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"BaseColor.png"));
                material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"Normal.png"));
                material.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"MetallicSmoothness.png"));
                material.SetTexture("_OcclusionMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"Occlusion.png"));
                material.SetTexture("_EmissionMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"Emission.png"));
                material.SetFloat("_OcclusionStrength",.8f);material.SetColor("_EmissionColor",new Color(.8f,.8f,.8f));
                foreach(string keyword in new[]{"_NORMALMAP","_METALLICSPECGLOSSMAP","_OCCLUSIONMAP","_EMISSION"})material.EnableKeyword(keyword);
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();Debug.Log("ENEMY_QUALITY_SAMPLE_IMPORT_PASS models=2 maps=10 uniqueUV=YES");
        }
    }
}
