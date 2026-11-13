using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class EnvironmentArtValidation
    {
        public static void Run()
        {
            EnvironmentAssetImporter.Prepare(); ValidateAssets(); RoadEncounterValidation.Run();
        }
        private static void Require(bool ok,string message)
        { if(!ok) throw new InvalidOperationException("Environment art: "+message); }
        private static void ValidateAssets()
        {
            foreach(string model in EnvironmentAssetImporter.Models)
            {
                int previous=int.MaxValue;
                for(int lod=0;lod<3;lod++)
                {
                    int triangles=0;
                    foreach(string part in new[] {"Wood","Foliage","Stone"})
                    {
                        Mesh mesh=EnvironmentArt.Mesh(model,part,lod);
                        if(mesh==null) continue;
                        triangles+=mesh.triangles.Length/3;
                        Require(mesh.vertexCount>0 && mesh.uv.Length==mesh.vertexCount,"Missing geometry/UV: "+model);
                        if(part=="Foliage") Require(mesh.colors.Length==mesh.vertexCount,"Missing wind vertex weights: "+model);
                    }
                    Require(triangles>0 && triangles<previous,"LOD does not reduce geometry: "+model+" lod="+lod);
                    previous=triangles;
                }
            }
            foreach(string model in new[] {"Broadleaf","Pine","Birch","DeadTree"})
            {
                Bounds bounds=EnvironmentArt.Mesh(model,"Wood",0).bounds;
                Require(bounds.size.y>6f && bounds.size.y<13f && bounds.min.y>-.3f,"FBX axis/scale/root error: "+model+" "+bounds);
            }
            foreach(string surface in new[] {"Bark","Rock","Foliage","Canopy","TerrainTerminid","TerrainAutomaton"})
            {
                Material material=EnvironmentArt.Surface(surface);
                Require(material!=null && !ShaderUtil.ShaderHasError(material.shader),"Invalid surface shader: "+surface);
                Require(material.GetTexture("_BaseMap")!=null && material.GetTexture("_BumpMap")!=null,"Missing surface texture: "+surface);
            }
            Texture2D atlas=new Texture2D(2,2);
            try
            {
                atlas.LoadImage(File.ReadAllBytes("Assets/Resources/Environment/Surfaces/Foliage_BaseColor.png"));
                int empty=0,solid=0; Color32[] pixels=atlas.GetPixels32();
                foreach(Color32 pixel in pixels) {if(pixel.a<20)empty++;if(pixel.a>240)solid++;}
                Require(empty>pixels.Length*.3f && solid>pixels.Length*.08f,"Leaf atlas has no cutout silhouette");
            }
            finally { Object.DestroyImmediate(atlas); }
            Debug.Log("ENVIRONMENT_ASSET_TEST_PASS models=13 threeLods=PASS treesMetresYUp=PASS alphaSilhouettes=PASS windWeights=PASS surfaceShaders=PASS");
        }
        internal static void ValidateAndCapture(GameManager game,Terrain terrain,Transform mission)
        {
            int groves=0,colliders=0; long near=0,far=0;
            Physics.SyncTransforms();
            var checkedMeshes = new HashSet<Mesh>();
            foreach (MeshFilter filter in mission.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh=filter.sharedMesh;
                if(mesh==null || !mesh.isReadable || !checkedMeshes.Add(mesh)) continue;
                foreach (Vector3 vertex in mesh.vertices)
                    Require(IsFinite(vertex), "Invalid vertex in "+mesh.name+" object="+filter.name);
                Require(IsFinite(mesh.bounds.center) && IsFinite(mesh.bounds.size), "Invalid mesh bounds: "+mesh.name);
            }
            foreach (Vector2 point in new[] {new Vector2(-206.294357f,340.713318f),new Vector2(-208.674240f,341.334351f)})
                Require(!float.IsNaN(MissionBuilder.GetPreviewSurfaceHeight(point,game.SelectedFaction)), "Fractional ridge exponent produced invalid terrain height");
            foreach(Transform child in mission.GetComponentsInChildren<Transform>())
                if(child.name.StartsWith("Woodland Grove",StringComparison.Ordinal)) groves++;
            foreach(CapsuleCollider trunk in mission.GetComponentsInChildren<CapsuleCollider>())
            {
                if(trunk.name!="Tree Trunk Collider")continue;
                colliders++;
                Vector3 position=trunk.transform.position;
                float ground=terrain.SampleHeight(position)+terrain.transform.position.y;
                Require(Mathf.Abs(position.y-ground+.03f)<.02f,"Tree trunk floats above terrain");
                Require(MissionBuilder.GetWaterDepth(position)<.03f,"Tree trunk planted in deep water");
                foreach(Vector2 site in MissionBuilder.GetObjectiveCoordinates())
                    Require(Vector2.Distance(site,new Vector2(position.x,position.z))>=20f,"Tree blocks an objective entrance");
                Vector3 center=trunk.transform.TransformPoint(trunk.center);
                Require(trunk.Raycast(new Ray(center+Vector3.right*2f,Vector3.left),out RaycastHit hit,4f),"Visible trunk has no working physical collision");
            }
            foreach(LODGroup group in mission.GetComponentsInChildren<LODGroup>())
            {
                if(!group.name.StartsWith("Woodland Cell",StringComparison.Ordinal))continue;
                LOD[] levels=group.GetLODs();
                Require(levels.Length==3 && levels[2].screenRelativeTransitionHeight==0f,"Distant woods cull or have no LOD");
                foreach(Renderer renderer in levels[0].renderers) near+=renderer.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3;
                foreach(Renderer renderer in levels[2].renderers) far+=renderer.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3;
            }
            Require(groves==12 && colliders>=220 && far<near*.38f,"Woodland density/performance regression");
            Transform groundSurface=mission.Find(game.SelectedFaction==MissionFaction.Automatons ? "Automaton Ground Surface" : "Terminid Ground Surface");
            Material groundMaterial=groundSurface.GetComponent<MeshRenderer>().sharedMaterial;
            Require(groundMaterial.GetTexture("_RockMap")!=null && groundMaterial.GetTexture("_ForestMap")!=null,"Terrain still uses one texture");
            float maximumRise=0;
            foreach(Vector2 center in EnvironmentArt.WoodlandCenters)
                for(float x=-30;x<=30;x+=3f) for(float z=-30;z<=30;z+=3f)
                {
                    float h=MissionBuilder.LandscapeHillRise(center.x+x,center.y+z);
                    float hx=MissionBuilder.LandscapeHillRise(center.x+x+.5f,center.y+z);
                    maximumRise=Mathf.Max(maximumRise,Mathf.Abs(hx-h));
                }
            Require(maximumRise<.65f,"New hill relief introduces steep steps");
            Debug.Log("ENVIRONMENT_RUNTIME_TEST_PASS faction="+game.SelectedFaction+" groves="+groves+" collidingTrees="+colliders
                +" nearTriangles="+near+" farTriangles="+far+" rootGrounding=PASS objectiveAndWaterClearance=PASS smoothHillRelief=PASS");
            MethodInfo create=typeof(WorldPolishValidation).GetMethod("CreateCamera",BindingFlags.Static|BindingFlags.NonPublic);
            MethodInfo save=typeof(WorldPolishValidation).GetMethod("Save",BindingFlags.Static|BindingFlags.NonPublic);
            Camera camera=(Camera)create.Invoke(null,null);camera.fieldOfView=58f;
            try
            {
                Vector3 grove=new Vector3(225f,terrain.SampleHeight(new Vector3(225f,0,55f))+terrain.transform.position.y,55f);
                Vector3 eye=grove+new Vector3(21f,0,-24f);
                eye.y=terrain.SampleHeight(eye)+terrain.transform.position.y+2.1f;
                camera.transform.position=eye;camera.transform.LookAt(grove+Vector3.up*4.5f);
                save.Invoke(null,new object[]{camera,"Environment_Forest_"+game.SelectedFaction});
                camera.transform.position=new Vector3(355f,32f,20f);camera.transform.LookAt(new Vector3(255f,6f,95f));
                save.Invoke(null,new object[]{camera,"Environment_Hills_"+game.SelectedFaction});
            }
            finally { Object.DestroyImmediate(camera.gameObject); }
        }
        private static bool IsFinite(Vector3 value)
        { return !float.IsNaN(value.x) && !float.IsNaN(value.y) && !float.IsNaN(value.z)
            && !float.IsInfinity(value.x) && !float.IsInfinity(value.y) && !float.IsInfinity(value.z); }
    }
}
