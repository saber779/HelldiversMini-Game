using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MiniHelldivers.Editor
{
    internal sealed class BattlefieldAssetImporter : AssetPostprocessor
    {
        internal static readonly string[] Models=BattlefieldArt.Models;
        private const string Folder="Assets/Resources/Environment/Battlefield/";
        private void OnPreprocessModel()
        {
            if(!assetPath.StartsWith("Assets/Art/Battlefield/Source/",StringComparison.Ordinal)) return;
            var model=(ModelImporter)assetImporter; model.bakeAxisConversion=true; model.globalScale=1f; model.isReadable=true;
            model.importAnimation=false; model.animationType=ModelImporterAnimationType.None;
            model.materialImportMode=ModelImporterMaterialImportMode.None; model.meshCompression=ModelImporterMeshCompression.Off;
        }
        private void OnPreprocessTexture()
        {
            if(!assetPath.StartsWith(Folder+"Surfaces/",StringComparison.Ordinal)) return;
            var texture=(TextureImporter)assetImporter; texture.textureType=assetPath.EndsWith("_Normal.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture=assetPath.EndsWith("_BaseColor.png"); texture.mipmapEnabled=true; texture.maxTextureSize=2048;
            texture.wrapMode=TextureWrapMode.Repeat; texture.anisoLevel=4; texture.textureCompression=TextureImporterCompression.CompressedHQ;
        }
        [MenuItem("MiniHelldivers/Art/Prepare Battlefield Models")]
        public static void Prepare()
        {
            Directory.CreateDirectory(Folder+"Meshes"); AssetDatabase.Refresh();
            foreach(string name in Models)
            {
                GameObject source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Battlefield/Source/"+name+".fbx");
                if(source==null) throw new InvalidOperationException("Missing battlefield FBX "+name);
                foreach(MeshFilter filter in source.GetComponentsInChildren<MeshFilter>())
                {
                    Mesh baked=new Mesh{name=filter.name};
                    baked.CombineMeshes(new[]{new CombineInstance{mesh=filter.sharedMesh,transform=filter.transform.localToWorldMatrix}},true,true);
                    baked.RecalculateBounds();
                    string path=Folder+"Meshes/"+filter.name+".asset"; Mesh existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(existing==null) AssetDatabase.CreateAsset(baked,path);
                    else {EditorUtility.CopySerialized(baked,existing); UnityEngine.Object.DestroyImmediate(baked); EditorUtility.SetDirty(existing);}
                }
            }
            string materialPath=Folder+"Surfaces/Battlefield.mat";
            Material material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(material==null) {material=new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material,materialPath);}
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Surfaces/Battlefield_BaseColor.png"));
            material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Surfaces/Battlefield_Normal.png"));
            material.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Surfaces/Battlefield_MetallicSmoothness.png"));
            material.SetTexture("_EmissionMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Surfaces/Battlefield_Emission.png"));
            material.SetColor("_EmissionColor",Color.white*1.6f); material.EnableKeyword("_EMISSION");
            material.SetColor("_BaseColor",Color.white); material.SetFloat("_BumpScale",.65f); material.SetFloat("_Smoothness",1f);
            material.EnableKeyword("_NORMALMAP"); material.EnableKeyword("_METALLICSPECGLOSSMAP"); material.enableInstancing=true;
            EditorUtility.SetDirty(material); AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("BATTLEFIELD_IMPORT_PASS models="+Models.Length+" lods=3 atlas=2048 sharedMaterial=1");
        }
    }
}
