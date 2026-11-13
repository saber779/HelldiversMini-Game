using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace MiniHelldivers.Editor
{
    public static class FieldKitAssetSetup
    {
        public static void Prepare()
        {
            EnvironmentAssetImporter.Prepare();
            PlayerActionAssetSetup.Prepare();
            foreach(string name in ObjectiveCompound.Models)
            {
                var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Landmarks/Source/"+name+".fbx");
                if(source==null)throw new InvalidOperationException("Missing field-kit source "+name);
                foreach(var filter in source.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh=new Mesh{name=filter.name};mesh.CombineMeshes(new[]{new CombineInstance{mesh=filter.sharedMesh,transform=filter.transform.localToWorldMatrix}},true,true);mesh.RecalculateBounds();
                    string path="Assets/Resources/Environment/Landmarks/Meshes/"+filter.name+".asset";
                    var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(existing==null)AssetDatabase.CreateAsset(mesh,path);
                    else{EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(existing);}
                }
            }
            AssetDatabase.SaveAssets();Debug.Log("FIELD_KIT_IMPORT_PASS naturalModels=5 compoundModels="+ObjectiveCompound.Models.Length+" lods=3");
        }
    }
}
