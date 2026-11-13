using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class ForestMotionPolishValidation
    {
        private const string Key="MiniHelldivers.ForestMotionPolish";
        private static double started;
        public static void Prepare()
        {
            EnvironmentAssetImporter.Prepare();
            PlayerActionAssetSetup.Prepare();
            EnemySkeletalAssetSetup.Prepare();
            EnemySkeletalValidation.ValidateAssets();
            ValidateMotionInertia();
            foreach(string name in new[]{"GiantBroadleaf","GiantConifer","UnderstoryTree"})
            {
                float previous=float.MaxValue;
                for(int lod=0;lod<3;lod++)
                {
                    Mesh wood=EnvironmentArt.Mesh(name,"Wood",lod),leaves=EnvironmentArt.Mesh(name,"Foliage",lod);
                    Require(wood!=null && leaves!=null,"Missing forest LOD "+name);
                    Require(wood.bounds.min.y<0f && wood.bounds.min.y>-.3f,"Tree roots lost metre scale");
                    Require(leaves.colors.Length==leaves.vertexCount,"Canopy wind weights missing");
                    int triangles=(wood.triangles.Length+leaves.triangles.Length)/3;
                    Require(triangles<previous,"Forest LOD fails to reduce geometry");previous=triangles;
                    if(name.StartsWith("Giant")) Require(wood.bounds.size.y>27f && wood.bounds.size.y<40f,"Giant tree scale wrong");
                }
            }
            Require(!ShaderUtil.ShaderHasError(EnvironmentArt.Surface("Canopy").shader),"Canopy shader error");
            Debug.Log("FOREST_MOTION_ASSET_PASS giantTreesMetres=PASS reducedLods=PASS originalPlayerRig=KEPT enemyClips=80");
        }
        private static void ValidateMotionInertia()
        {
            GameObject pivot=new GameObject("Inertia validation");
            try
            {
                var motion=new PlayerMotionTransitions();float maximum=0;
                for(int frame=0;frame<300;frame++)
                {
                    bool moving=frame>=30 && frame<90;
                    pivot.transform.rotation=Quaternion.Euler(0,frame<120 ? frame*1.5f : 180f,0);
                    motion.Tick(pivot.transform,moving ? pivot.transform.forward*7f : Vector3.zero,true,false,1f/60f);
                    maximum=Mathf.Max(maximum,Mathf.Abs(motion.TorsoTwist));
                    Require(motion.CarryOffset.magnitude<.027f && Mathf.Abs(motion.TorsoTwist)<6.1f,"Unbounded movement inertia");
                }
                Require(maximum>1f,"Shoulders have no turning response");
                Require(motion.CarryOffset.magnitude<.0001f && Mathf.Abs(motion.TorsoTwist)<.01f,"Inertia keeps moving at rest");
                Debug.Log("PLAYER_INERTIA_PASS turnResponse=PASS boundedCarryLag=PASS stationarySettling=PASS");
            }
            finally{Object.DestroyImmediate(pivot);}
        }
        public static void Run()
        {
            Prepare();EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);
            Resume();EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if(!SessionState.GetBool(Key,false))return;
            started=EditorApplication.timeSinceStartup;EditorApplication.update-=Begin;EditorApplication.update+=Begin;
        }
        private static void Begin()
        {
            if(EditorApplication.timeSinceStartup-started>240d){Finish(false,"Timed out");return;}
            if(!EditorApplication.isPlaying)return;
            GameManager game=Object.FindObjectOfType<GameManager>();if(game==null)return;
            EditorApplication.update-=Begin;
            try
            {
                foreach(MissionFaction faction in new[]{MissionFaction.Terminids,MissionFaction.Automatons})
                {
                    game.StartMission(3,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,faction);
                    EnemySpawner spawner=Object.FindObjectOfType<EnemySpawner>();spawner.StopAllCoroutines();spawner.enabled=false;
                    Terrain terrain=Object.FindObjectOfType<Terrain>();
                    EnvironmentArtValidation.ValidateAndCapture(game,terrain,spawner.transform);
                    ValidateAndCapture(game,terrain,spawner.transform);
                }
                Finish(true,"FOREST_MOTION_LIVE_PASS factions=2 rootedForest=PASS oldGrowth=PASS valleyRelief=PASS trails=PASS canopyRenders=PASS");
            }
            catch(Exception error){Finish(false,error.ToString());}
        }
        private static void ValidateAndCapture(GameManager game,Terrain terrain,Transform mission)
        {
            WoodlandTreeInfo[] trees=mission.GetComponentsInChildren<WoodlandTreeInfo>();
            int giants=0;float maximumHeight=0f;long near=0,far=0;
            foreach(WoodlandTreeInfo tree in trees)
            {
                if(tree.OldGrowth)giants++;maximumHeight=Mathf.Max(maximumHeight,tree.Height);
                int grove=int.Parse(tree.transform.parent.name.Substring("Woodland Grove ".Length));
                Vector2 point=new Vector2(tree.transform.position.x,tree.transform.position.z);
                Require(!ForestLandscape.IsTrail(point,grove,.8f),"Trunk obstructs woodland trail");
            }
            Require(trees.Length>=480 && giants>=95 && maximumHeight>35f,"Insufficient layered/giant forest trees");
            foreach(LODGroup group in mission.GetComponentsInChildren<LODGroup>())
            {
                if(!group.name.StartsWith("Woodland Cell"))continue;
                LOD[] lods=group.GetLODs();
                foreach(Renderer renderer in lods[0].renderers)near+=renderer.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3;
                foreach(Renderer renderer in lods[2].renderers)far+=renderer.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3;
            }
            Require(far<near*.38f,"Forest far LOD budget regression");
            foreach(int grove in new[]{2,6,7})
            {
                Vector2 center=EnvironmentArt.WoodlandCenters[grove];
                float maximumRise=0;
                for(float x=-80;x<=80;x+=4f)for(float z=-80;z<=80;z+=4f)
                {
                    float height=ForestLandscape.ValleyRidgeRise(center.x+x,center.y+z);
                    float next=ForestLandscape.ValleyRidgeRise(center.x+x+.5f,center.y+z);
                    maximumRise=Mathf.Max(maximumRise,Mathf.Abs(next-height));
                }
                Require(maximumRise<.5f,"Valley shoulder has abrupt steps");
            }
            Debug.Log("OLD_GROWTH_FOREST_PASS faction="+game.SelectedFaction+" trees="+trees.Length+" giants="+giants+" maxHeight="+maximumHeight
                +" nearTriangles="+near+" farTriangles="+far+" windingTrails=PASS smoothValleyRidges=PASS");
            Camera camera=new GameObject("Forest review camera").AddComponent<Camera>();
            camera.fieldOfView=66;camera.nearClipPlane=.08f;camera.farClipPlane=1000;camera.allowHDR=true;
            camera.clearFlags=CameraClearFlags.Skybox;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;
                foreach(int grove in new[]{6,7})
                {
                    Vector2 center=EnvironmentArt.WoodlandCenters[grove];
                    Vector3 floor=new Vector3(center.x,0,center.y);floor.y=terrain.SampleHeight(floor)+terrain.transform.position.y;
                    Vector3 eye=floor+new Vector3(-5f,0,-10f);eye.y=terrain.SampleHeight(eye)+terrain.transform.position.y+1.8f;
                    camera.transform.position=eye;camera.transform.LookAt(floor+new Vector3(9f,9f,20f));
                    Save(camera,game.SelectedFaction+"_ForestInterior_"+grove);
                    camera.transform.LookAt(eye+new Vector3(3f,24f,8f));
                    Save(camera,game.SelectedFaction+"_Canopy_"+grove);
                    camera.transform.position=floor+new Vector3(-60f,44f,-72f);camera.transform.LookAt(floor+new Vector3(0,7,0));
                    Save(camera,game.SelectedFaction+"_Valley_"+grove);
                    float angle=grove*1.17f;
                    Vector3 approach=floor+new Vector3(Mathf.Sin(angle)*48f,0f,-Mathf.Cos(angle)*48f);
                    approach.y=terrain.SampleHeight(approach)+terrain.transform.position.y+2.3f;
                    camera.transform.position=approach;camera.transform.LookAt(floor+Vector3.up*Mathf.Max(6f,approach.y-floor.y+4f));
                    Save(camera,game.SelectedFaction+"_ValleyPass_"+grove);
                }
            }
            finally{Object.DestroyImmediate(camera.gameObject);}
        }
        private static void Save(Camera camera,string name)
        {
            Directory.CreateDirectory("Art/ForestMotionPolish/Previews");
            RenderTexture target=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32);
            RenderTexture previous=RenderTexture.active;camera.targetTexture=target;
            Texture2D image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                camera.Render();camera.Render();RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
                File.WriteAllBytes("Art/ForestMotionPolish/Previews/"+name+".png",image.EncodeToPNG());
            }
            finally{camera.targetTexture=null;RenderTexture.active=previous;Object.DestroyImmediate(image);RenderTexture.ReleaseTemporary(target);}
        }
        private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        private static void Finish(bool success,string message)
        {
            SessionState.SetBool(Key,false);EditorApplication.update-=Begin;
            if(success)Debug.Log(message);else Debug.LogError("FOREST_MOTION_FAIL "+message);
            EditorApplication.Exit(success ? 0 : 1);
        }
    }
}
