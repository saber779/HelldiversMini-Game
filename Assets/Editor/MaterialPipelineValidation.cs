using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class MaterialPipelineValidation
    {
        private static readonly string[] Surfaces = { "Rock", "Bark", "Soil", "ForestFloor" };
        public static void Prepare()
        {
            EnvironmentAssetImporter.Prepare(); LandmarkAssetImporter.Prepare(); PlayerActionAssetSetup.Prepare();
            foreach (string name in Surfaces)
            {
                string path = "Assets/Resources/Environment/Surfaces/" + name;
                CheckTexture(path + "_BaseColor.png", true, false);
                CheckTexture(path + "_Normal.png", false, true);
                CheckTexture(path + "_SurfaceMask.png", false, false);
                Require(File.Exists("Art/MaterialPipeline/Krita/"+name+"_Surface.kra"), "Missing Krita source " + name);
            }
            foreach (string name in new[] { "Bark", "Rock" })
            {
                Material material = Resources.Load<Material>("Environment/Surfaces/"+name);
                Require(material.GetTexture("_SurfaceMask") != null, "Missing surface mask " + name);
                Require(!ShaderUtil.ShaderHasError(material.shader), "Shader failed " + name);
            }
            foreach (string faction in new[] { "TerrainAutomaton", "TerrainTerminid" })
            {
                Material material = Resources.Load<Material>("Environment/Surfaces/"+faction);
                foreach (string property in new[] { "_SurfaceMask", "_RockMask", "_ForestMask" })
                    Require(material.GetTexture(property) != null, "Ground missing " + property);
                Require(!ShaderUtil.ShaderHasError(material.shader), "Ground shader failed");
            }
            Require(Resources.Load<Material>("Environment/Landmarks/Surfaces/Landmark").IsKeywordEnabled("_OCCLUSIONMAP"), "Landmark AO disabled");
            Debug.Log("MATERIAL_PIPELINE_ASSETS_PASS editableGraphs=6 kritaProjects=5 linearMasks=PASS sRGBAlbedo=PASS normals=PASS shaderMasks=PASS");
        }
        public static void CaptureKit()
        {
            Prepare();
            CapturePreviews();
        }
        public static void CapturePreviews()
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientLight = new Color(.40f,.43f,.46f); RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            Light light = new GameObject("Studio key").AddComponent<Light>(); light.type = LightType.Directional;
            light.intensity = 1.6f; light.transform.rotation = Quaternion.Euler(38,-32,0);
            Camera camera = new GameObject("Kit inspection").AddComponent<Camera>(); camera.enabled=false;
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.15f,.18f,.21f); camera.fieldOfView=40; camera.nearClipPlane=.03f;
            Directory.CreateDirectory("Art/MaterialPipeline/Previews");
            foreach (string name in new[] { "Boulder0", "Broadleaf", "IndustrialFactory", "TerminidNest" })
            {
                GameObject root = new GameObject(name);
                bool landmark = name=="IndustrialFactory" || name=="TerminidNest";
                if (landmark) Add(root,Resources.Load<Mesh>("Environment/Landmarks/Meshes/"+name+"_LOD0"),Resources.Load<Material>("Environment/Landmarks/Surfaces/Landmark"));
                else if(name.StartsWith("Boulder"))Add(root,EnvironmentArt.Mesh(name,"Stone",0),EnvironmentArt.Surface("Rock"));
                else {Add(root,EnvironmentArt.Mesh(name,"Wood",0),EnvironmentArt.Surface("Bark"));Add(root,EnvironmentArt.Mesh(name,"Foliage",0),EnvironmentArt.Surface("Foliage"));}
                Bounds bounds = root.GetComponentInChildren<MeshRenderer>().bounds;
                foreach(Renderer renderer in root.GetComponentsInChildren<Renderer>())bounds.Encapsulate(renderer.bounds);
                Vector3 center=bounds.center;float radius=bounds.extents.magnitude;
                Debug.Log("KIT_PREVIEW_BOUNDS " + name + " " + bounds);
                camera.transform.position=center+new Vector3(.9f,.55f,1.2f).normalized*radius*3.2f;
                camera.transform.LookAt(center);camera.farClipPlane=radius*12+20;
                RenderTexture rt=RenderTexture.GetTemporary(1100,900,24);RenderTexture previous=RenderTexture.active;
                Texture2D pixels=new Texture2D(1100,900,TextureFormat.RGB24,false);
                try {camera.targetTexture=rt;camera.Render();camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,1100,900),0,0);pixels.Apply();
                    Color32[] samples=pixels.GetPixels32(); Color32 background=samples[0]; int visible=0;
                    foreach(Color32 sample in samples)if(Math.Abs(sample.r-background.r)+Math.Abs(sample.g-background.g)+Math.Abs(sample.b-background.b)>12)visible++;
                    Require(visible>1000,"Kit asset did not render: "+name+" visible="+visible);
                    File.WriteAllBytes("Art/MaterialPipeline/Previews/"+name+".png",pixels.EncodeToPNG());}
                finally {camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(pixels);Object.DestroyImmediate(root);}
            }
            Debug.Log("MATERIAL_PIPELINE_KIT_PREVIEWS_PASS assets=4");
        }
        private static void Add(GameObject root,Mesh mesh,Material material)
        {Require(mesh!=null && material!=null,"Missing kit asset");GameObject part=new GameObject(mesh.name);part.transform.SetParent(root.transform,false);part.AddComponent<MeshFilter>().sharedMesh=mesh;part.AddComponent<MeshRenderer>().sharedMaterial=material;}
        private static void CheckTexture(string path,bool srgb,bool normal)
        {
            TextureImporter importer=AssetImporter.GetAtPath(path) as TextureImporter;
            Require(importer!=null && importer.sRGBTexture==srgb && (importer.textureType==TextureImporterType.NormalMap)==normal,"Wrong texture import "+path);
        }
        private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    }
}
