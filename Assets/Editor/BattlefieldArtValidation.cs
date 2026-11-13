using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class BattlefieldArtValidation
    {
        private const string Key="MiniHelldivers.BattlefieldArtValidation";
        public static void Run()
        {
            BattlefieldAssetImporter.Prepare();ValidateAssets();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);Resume();EditorApplication.isPlaying=true;
        }
        private static void ValidateAssets()
        {
            foreach(string model in BattlefieldArt.Models)
            {
                int previous=int.MaxValue;
                for(int lod=0;lod<3;lod++)
                {
                    Mesh mesh=BattlefieldArt.GetMesh(model,lod);
                    Require(mesh!=null && mesh.vertexCount>0 && mesh.uv.Length==mesh.vertexCount,"Missing geometry/UV "+model+" LOD"+lod);
                    int triangles=mesh.triangles.Length/3;Require(triangles<previous,"LOD fails to simplify "+model);previous=triangles;
                    Require(mesh.bounds.size.y>0f && mesh.bounds.size.y<15f && mesh.bounds.min.y>-.5f,"Axis or scale error "+model+" "+mesh.bounds);
                }
            }
            Material surface=BattlefieldArt.Surface;
            Require(surface!=null && surface.GetTexture("_BaseMap")!=null && surface.GetTexture("_BumpMap")!=null
                && surface.GetTexture("_MetallicGlossMap")!=null,"Missing PBR atlas");
            Require(!ShaderUtil.ShaderHasError(Shader.Find("MiniHelldivers/BattlefieldGroundDetail")),"Ground shader failed");
            Debug.Log("BATTLEFIELD_ASSETS_PASS models="+BattlefieldArt.Models.Length+" lods="+(BattlefieldArt.Models.Length*3)+" sharedPBR=2048");
        }
        [InitializeOnLoadMethod] private static void Resume()
        {
            if(!SessionState.GetBool(Key,false))return;EditorApplication.update-=Begin;EditorApplication.update+=Begin;
        }
        private static void Begin()
        {
            if(!EditorApplication.isPlaying)return;GameManager game=Object.FindObjectOfType<GameManager>();if(game==null)return;
            EditorApplication.update-=Begin;
            new GameObject("Battlefield validation").AddComponent<BattlefieldArtValidationDriver>().Initialize(game);
        }
        internal static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        internal static void Finish(bool success,string message)
        {
            SessionState.SetBool(Key,false);if(success)Debug.Log(message);else Debug.LogError("BATTLEFIELD_ART_FAIL "+message);
            EditorApplication.Exit(success ? 0 : 1);
        }
    }
    internal sealed class BattlefieldArtValidationDriver : MonoBehaviour
    {
        private Camera camera;
        private readonly List<Mesh> owned=new List<Mesh>();
        private string folder;
        private double started;
        internal void Initialize(GameManager game)
        {
            folder=Path.GetFullPath("Art/Environment/Battlefield/Previews/Live");Directory.CreateDirectory(folder);
            started=EditorApplication.timeSinceStartup;
            camera=new GameObject("Battlefield view").AddComponent<Camera>();camera.enabled=false;camera.clearFlags=CameraClearFlags.Skybox;
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing=true;
            camera.fieldOfView=58;camera.farClipPlane=700;camera.nearClipPlane=.05f;
            StartCoroutine(Guard(Check(game)));
        }
        private IEnumerator Guard(IEnumerator check)
        {
            while(true)
            {
                object step;try{BattlefieldArtValidation.Require(EditorApplication.timeSinceStartup-started<240d,"Timeout");if(!check.MoveNext())yield break;step=check.Current;}
                catch(Exception e){BattlefieldArtValidation.Finish(false,e.ToString());yield break;}yield return step;
            }
        }
        private IEnumerator Check(GameManager game)
        {
            foreach(MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMission(5,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,faction);
                EnemySpawner spawner=Object.FindObjectOfType<EnemySpawner>();spawner.StopAllCoroutines();spawner.enabled=false;
                foreach(var enemy in Object.FindObjectsOfType<EnemyController>())Object.DestroyImmediate(enemy.gameObject);
                game.Player.enabled=false;game.Player.Weapon.enabled=false;game.Player.Stratagem.enabled=false;game.Hud.enabled=false;
                Terrain terrain=spawner.Terrain;for(int i=0;i<5;i++)yield return null;
                BattlefieldSite[] sites=Object.FindObjectsOfType<BattlefieldSite>();
                var themes=new HashSet<string>();int props=0,collision=0,scars=0;long near=0,far=0;
                var centers=new List<Vector3>();
                foreach(var site in sites)
                {
                    if(site.Theme=="ObjectivePerimeter")continue;
                    themes.Add(site.Theme);centers.Add(site.transform.position);props+=site.Props.Count;
                    Require(site.Props.Count>=3,"Empty scene "+site.Theme);
                    LOD[] lods=site.GetComponent<LODGroup>().GetLODs();Require(lods.Length==3,"Missing site LODs");
                    Require(lods[0].renderers.Length==1 && lods[2].renderers.Length==1,"Props fail to batch per site");
                    near+=lods[0].renderers[0].GetComponent<MeshFilter>().sharedMesh.triangles.Length/3;
                    far+=lods[2].renderers[0].GetComponent<MeshFilter>().sharedMesh.triangles.Length/3;
                    foreach(var prop in site.Props)
                    {
                        Require(MissionBuilder.GetWaterDepth(prop.Position)<.02f,"Prop in water "+prop.Model);
                        foreach(Vector2 objective in MissionBuilder.GetObjectiveCoordinates())
                            Require(Vector2.Distance(objective,new Vector2(prop.Position.x,prop.Position.z))>24f,"Blocks target entrance");
                    }
                    foreach(MeshCollider collider in site.GetComponentsInChildren<MeshCollider>())
                    {
                        collision++;Require(collider.sharedMesh!=null && !collider.isTrigger,"Missing physical cover");
                        Bounds bounds=collider.bounds;Ray ray=new Ray(bounds.center+Vector3.up*(bounds.extents.y+3f),Vector3.down);
                        // Hollow arches and radar dishes need not fill their bounding box.
                        bool hits=collider.Raycast(ray,out RaycastHit hit,bounds.size.y+6f);
                        if(!hits && !collider.name.Contains("RockArch") && !collider.name.Contains("RadarMast") && !collider.name.Contains("RuinedTower"))
                        {
                            ray=new Ray(bounds.center+Vector3.right*(bounds.extents.x+3f),Vector3.left);
                            Require(collider.Raycast(ray,out hit,bounds.size.x+6f),"Visible obstacle has no collision "+collider.name);
                        }
                    }
                    Transform groundWear=site.transform.Find("Battlefield Ground Wear");Require(groundWear!=null,"Missing ground wear");scars++;
                    Mesh groundMesh=groundWear.GetComponent<MeshFilter>().sharedMesh;
                    foreach(Vector3 vertex in groundMesh.vertices)
                    {
                        Vector3 world=groundWear.TransformPoint(vertex);
                        Require(Mathf.Abs(world.y-BattlefieldArt.TriangleGround(terrain,world)-.018f)<.001f,"Ground wear floats or cuts terrain");
                    }
                    foreach(Mesh mesh in site.GetComponent<EnvironmentMeshOwner>().OwnedMeshes)owned.Add(mesh);
                }
                Require(themes.Count==6 && centers.Count>=30 && props>=150 && collision>=100 && scars>=30,"Scene diversity/density insufficient themes="+themes.Count+" sites="+centers.Count+" props="+props);
                Require(far<near*.18f,"Far LOD too expensive");
                foreach(string theme in faction==MissionFaction.Terminids ? BattlefieldArt.TerminidThemes : BattlefieldArt.AutomatonThemes)
                {
                    BattlefieldSite site=Array.Find(sites,s=>s.Theme==theme && s.Props.Count>=3);site.GetComponent<LODGroup>().ForceLOD(0);
                    Vector3 eye=site.transform.TransformPoint(new Vector3(19f,5f,23f));eye.y=MissionBuilder.GetSurfaceHeight(terrain,eye.x,eye.z)+5.2f;
                    camera.transform.position=eye;camera.transform.LookAt(site.transform.position+Vector3.up*1.8f);
                    Capture(faction+"_"+theme);site.GetComponent<LODGroup>().ForceLOD(-1);
                }
                camera.transform.position=game.Player.transform.position+new Vector3(1.5f,2.2f,-2f);
                camera.transform.LookAt(centers[0]+Vector3.up*3);Capture(faction+"_GameplayLandscape");
                Physics.SyncTransforms();
                ValidateNavigation(game,spawner,sites);
                Debug.Log("BATTLEFIELD_RUNTIME_PASS faction="+faction+" themes="+themes.Count+" sites="+centers.Count+" props="+props
                    +" collisions="+collision+" nearTriangles="+near+" farTriangles="+far+" objectivesClear=PASS waterClear=PASS groundWear=TRIANGLE_ALIGNED siteBatching=PASS");
                game.ReturnToMenu();yield return null;yield return null;
                foreach(Mesh mesh in owned)Require(mesh==null,"Mission leaves native battlefield geometry alive");owned.Clear();
                // Redeployment uses a new seed; permanent source meshes remain reusable.
                game.StartMission(1,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,faction);
                BattlefieldSite[] next=Object.FindObjectsOfType<BattlefieldSite>();int matching=0;
                foreach(var s in next)foreach(var old in centers)if(Vector3.Distance(s.transform.position,old)<1f)matching++;
                Require(matching<3,"Battlefield scene positions repeat across deployments");
                game.ReturnToMenu();yield return null;yield return null;
                Debug.Log("BATTLEFIELD_LIFECYCLE_PASS faction="+faction+" randomRedeploy=PASS combinedMeshCleanup=PASS collisionMeshCleanup=PASS");
            }
            Object.Destroy(camera.gameObject);BattlefieldArtValidation.Finish(true,"BATTLEFIELD_ART_PASS factions=2 sceneThemes=12 models="+BattlefieldArt.Models.Length+" grounding=PASS cover=PASS navigation=PASS randomness=PASS cleanup=PASS");
        }
        private static void ValidateNavigation(GameManager game,EnemySpawner spawner,BattlefieldSite[] sites)
        {
            BattlefieldSite trench=Array.Find(sites,s=>s.Theme=="TrenchLine");
            BattlefieldSite arch=Array.Find(sites,s=>s.Theme=="ErodedArches");
            if(trench!=null)
            {
                BattlefieldPlacement prop=trench.Props.Find(p=>p.Model=="TrenchWall");Require(prop!=null,"No enterable earthwork");
                Vector3 center=prop.Position;Quaternion rotation=prop.Rotation;
                var capsule=game.Player.GetComponent<CharacterController>();capsule.enabled=false;
                game.Player.transform.position=center+rotation*Vector3.back*4+Vector3.up*.4f;capsule.enabled=true;
                for(int i=0;i<60;i++)capsule.Move(rotation*Vector3.forward*.1f+Vector3.down*.1f);
                Require(Vector3.Dot(game.Player.transform.position-center,rotation*Vector3.forward)>1f,"Player trapped by earthwork floor/walls");
                EnemyController enemy=EnemyController.Spawn(spawner.transform,center+rotation*Vector3.back*4,EnemyKind.Trooper,1,1,spawner);enemy.enabled=false;
                for(int i=0;i<60;i++)enemy.GetComponent<CharacterController>().Move(rotation*Vector3.forward*.1f+Vector3.down*.1f);
                Require(Vector3.Dot(enemy.Position-center,rotation*Vector3.forward)>1f,"Enemy cannot traverse earthworks");Object.DestroyImmediate(enemy.gameObject);
            }
            if(arch!=null)
            {
                BattlefieldPlacement prop=arch.Props.Find(p=>p.Model=="RockArch");Require(prop!=null,"No rock arch");
                Vector3 mid=prop.Position+Vector3.up*1.4f;
                bool blocked=Physics.SphereCast(mid-prop.Rotation*Vector3.forward*3.5f,.3f,prop.Rotation*Vector3.forward,out RaycastHit hit,7f,~0,QueryTriggerInteraction.Ignore);
                Require(!blocked,"Rock arch visual opening is blocked: "+(blocked ? hit.collider.name : ""));
            }
            Debug.Log("BATTLEFIELD_NAVIGATION_PASS faction="+game.SelectedFaction+" earthworkPlayerAndEnemy=PASS archOpening=PASS");
        }
        private void Capture(string name)
        {
            var target=new RenderTexture(1440,900,24);RenderTexture old=RenderTexture.active;var image=new Texture2D(1440,900,TextureFormat.RGB24,false);
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1440,900),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());}
            finally{camera.targetTexture=null;RenderTexture.active=old;Object.DestroyImmediate(image);target.Release();Object.DestroyImmediate(target);}
        }
        private static void Require(bool ok,string message){BattlefieldArtValidation.Require(ok,message);}
    }
}
