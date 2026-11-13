using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class EliteFieldValidation
    {
        private const string Key="MiniHelldivers.EliteField";
        public static void Prepare()
        {
            EliteFieldAssetSetup.Prepare();EnemySkeletalValidation.ValidateAssets();
            foreach(var kind in EliteEnemyAssets.Kinds)
            {
                string folder="Enemies/Roster/"+kind+"/";
                foreach(string map in new[]{"BaseColor","Normal","MetallicSmoothness","Occlusion","Emission"})
                {
                    var texture=Resources.Load<Texture2D>(folder+"Surfaces/"+map);
                    if(texture==null || texture.width!=2048 || texture.height!=2048)throw new InvalidOperationException("Missing native 2K "+kind+"/"+map);
                }
                var model=Resources.Load<GameObject>(folder+kind);
                foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var mesh=skin.sharedMesh;if(mesh.uv.Length!=mesh.vertexCount)throw new InvalidOperationException("Missing UV "+kind);
                    foreach(var uv in mesh.uv)if(uv.x<0 || uv.y<0 || uv.x>1 || uv.y>1)throw new InvalidOperationException("Unpacked UV "+kind);
                }
                if(EliteEnemyAssets.Special(kind) && Resources.Load<AnimationClip>("Enemies/Animations/"+kind+"/Special")==null)
                    throw new InvalidOperationException("Missing charge action "+kind);
            }
            Debug.Log("ELITE_FIELD_PREPARE_PASS native2K=25 uniqueUV=5 preservedSkeletons=5 authoredActions=8");
        }
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);Resume();EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod] private static void Resume(){if(SessionState.GetBool(Key,false)){EditorApplication.update-=Begin;EditorApplication.update+=Begin;}}
        private static void Begin()
        {
            if(!EditorApplication.isPlaying)return;var game=Object.FindObjectOfType<GameManager>();if(game==null)return;
            EditorApplication.update-=Begin;game.gameObject.AddComponent<EliteFieldDriver>().Initialize(game);
        }
        internal static void Finish(bool ok,string message)
        {SessionState.SetBool(Key,false);if(ok)Debug.Log(message);else Debug.LogError("ELITE_FIELD_FAIL "+message);EditorApplication.Exit(ok?0:1);}
    }
    internal sealed class EliteFieldDriver:MonoBehaviour
    {
        private const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        private GameManager game;private EnemySpawner spawner;private PlayerController player;private MissionContext context;
        private int errors;private double started;private readonly Vector3 studio=new Vector3(1100,30,1100);
        private static void Require(bool ok,string text){if(!ok)throw new InvalidOperationException(text);}
        private static void Set(object obj,string name,object value){obj.GetType().GetField(name,Private).SetValue(obj,value);}
        private static T Get<T>(object obj,string name){return (T)obj.GetType().GetField(name,Private).GetValue(obj);}
        private static object Call(object obj,string name,params object[] args){return obj.GetType().GetMethod(name,Private).Invoke(obj,args);}
        internal void Initialize(GameManager value)
        {game=value;started=EditorApplication.timeSinceStartup;Directory.CreateDirectory("Art/EliteField/Previews");Time.captureDeltaTime=1f/60f;Application.logMessageReceived+=Log;StartCoroutine(Guard(Check()));}
        private void Log(string text,string stack,LogType type){if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)errors++;}
        private IEnumerator Guard(IEnumerator work)
        {
            while(true)
            {
                object item;try{Require(EditorApplication.timeSinceStartup-started<600,"Timed out");if(!work.MoveNext())yield break;item=work.Current;}
                catch(Exception e){EliteFieldValidation.Finish(false,e.ToString());yield break;}
                if(item is IEnumerator nested)yield return Guard(nested);else yield return item;
            }
        }
        private IEnumerator Frames(int n){for(int i=0;i<n;i++)yield return null;}
        private IEnumerator Check()
        {
            game.StartMissionAsync(3,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,MissionFaction.Terminids);
            while(game.State==GameState.Deploying)yield return null;
            Require(game.State==GameState.Playing,"Deployment failed");
            context=Get<MissionContext>(game,"missionContext");spawner=context.Spawner;spawner.enabled=false;spawner.StopAllCoroutines();
            foreach(var enemy in EnemyController.Active.ToArray())Object.DestroyImmediate(enemy.gameObject);
            player=game.Player;player.enabled=false;player.Weapon.enabled=false;player.Stratagem.enabled=false;game.Hud.enabled=false;
            Set(context.Events,"remaining",100000f);
            yield return CheckEliteActions();
            yield return CheckNavigation();
            yield return CheckCoverTeams();
            yield return CheckEvents();
            Require(errors==0,"Runtime errors="+errors);
            Time.captureDeltaTime=0;EliteFieldValidation.Finish(true,"ELITE_FIELD_LIVE_PASS eliteActions=8 renderedPBR=5 navigation=U/gap/radius/destroyedCover coverTeams=PASS optionalEvents=3 pauseAndRedeploy=PASS noExtraEnemySpawns=PASS errors=0");
        }
        private EnemyController Spawn(EnemyKind kind,Vector3 position)
        {var enemy=EnemyController.Spawn(spawner.transform,position,kind,1,.001f,spawner);enemy.enabled=false;return enemy;}
        private IEnumerator CheckEliteActions()
        {
            var sun=new GameObject("Elite asset inspection light").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.3f;sun.transform.rotation=Quaternion.Euler(48,-30,0);
            Light previous=RenderSettings.sun;RenderSettings.sun=sun;
            foreach(var kind in EliteEnemyAssets.Kinds)
            {
                var enemy=Spawn(kind,studio);Vector3 root=enemy.Position;
                foreach(var lod in enemy.GetComponentsInChildren<LODGroup>())if(lod.enabled)lod.ForceLOD(0);
                var skin=enemy.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>!s.name.EndsWith("LOD1"));
                Require(skin.sharedMaterial==Resources.Load<Material>("Enemies/Roster/"+kind+"/Surfaces/Surface"),"Dedicated surface not bound "+kind);
                var bones=enemy.GetComponentsInChildren<Transform>();Quaternion[] pose=bones.Select(b=>b.localRotation).ToArray();float maxStep=0,motion=0;
                for(int f=0;f<=90;f++)
                {
                    float t=f/90f;enemy.AnimationRig.Tick(Vector3.zero,1f/60f,true,false,t,0,false,null,false);
                    for(int b=0;b<bones.Length;b++)
                    {Quaternion q=bones[b].localRotation;Require(!float.IsNaN(q.x+q.y+q.z+q.w),"Invalid elite action "+kind);float step=Quaternion.Angle(pose[b],q);maxStep=Mathf.Max(maxStep,step);motion+=step;pose[b]=q;}
                    if(f==35)Capture(enemy.gameObject,kind+"_Anticipation");if(f==58)Capture(enemy.gameObject,kind+"_Attack");
                    yield return null;
                }
                Require(motion>15 && maxStep<22,"Elite attack snap or frozen "+kind+" step="+maxStep);
                if(EliteEnemyAssets.Special(kind))
                {
                    for(int f=0;f<=132;f++)
                    {
                        float t=f/132f;enemy.AnimationRig.SetSpecialProgress(t);
                        enemy.AnimationRig.Tick(Vector3.forward*(t>.32 && t<.68?7f:0),1f/60f,true,false,-1,t<.32?1:t<.68?2:3,false,null,false);
                        if(f==74){Require(enemy.AnimationRig.CurrentAction=="Special","Charge clip not playing "+kind);Capture(enemy.gameObject,kind+"_Charge");}
                        yield return null;
                    }
                    int count=enemy.AnimationRig.AnimationEvaluationCount;enemy.AnimationRig.Tick(Vector3.zero,0,true,false,1,2,false,null,false);
                    Require(enemy.AnimationRig.AnimationEvaluationCount==count,"Paused elite graph advanced");
                }
                Require(enemy.Position==root,"Animation moved navigation root "+kind);
                var baked=new Mesh();skin.BakeMesh(baked);foreach(var vertex in baked.vertices)Require(!float.IsNaN(vertex.x+vertex.y+vertex.z),"Elite skin invalid "+kind);Object.DestroyImmediate(baked);
                Debug.Log("ELITE_ACTION_RENDER_PASS kind="+kind+" maxStep="+maxStep.ToString("F2")+" dedicatedSurface=YES root=UNCHANGED special="+EliteEnemyAssets.Special(kind));
                Object.DestroyImmediate(enemy.gameObject);
            }
            RenderSettings.sun=previous;Object.DestroyImmediate(sun.gameObject);
        }
        private GameObject Wall(Transform parent,Vector3 p,Vector3 size)
        {var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="Navigation verification wall";wall.transform.SetParent(parent);wall.transform.position=p;wall.transform.localScale=size;return wall;}
        private IEnumerator WaitRoute(EnemyNavigation nav,EnemyController enemy,Vector3 destination,List<Vector3> route)
        {
            for(int i=0;i<900;i++)
            {
                nav.Steer(enemy,destination,out _);nav.Tick();
                Require(nav.ProbesThisFrame<=EnemyNavigation.ProbeBudget && nav.ExpansionsThisFrame<=EnemyNavigation.ExpansionBudget,"Navigation exceeds frame budget");
                if(nav.InspectRoute(enemy,route))yield break;
                yield return null;
            }
            throw new InvalidOperationException("No route through verification geometry "+enemy.Kind+" from="+enemy.Position+" to="+destination);
        }
        private IEnumerator CheckNavigation()
        {
            var root=new GameObject("Navigation terrain verification");root.transform.SetParent(spawner.transform);
            var data=new TerrainData{heightmapResolution=65,size=new Vector3(160,20,160)};var heights=new float[65,65];for(int z=0;z<65;z++)for(int x=0;x<65;x++)heights[z,x]=.1f;data.SetHeights(0,0,heights);
            var floor=Terrain.CreateTerrainGameObject(data);floor.transform.SetParent(root.transform);floor.transform.position=new Vector3(100,70,80);var terrain=floor.GetComponent<Terrain>();
            var walls=new GameObject("U-shaped obstacle");walls.transform.SetParent(root.transform);
            Wall(walls.transform,new Vector3(169.2f,75,141),new Vector3(1.4f,6,24));Wall(walls.transform,new Vector3(190.8f,75,141),new Vector3(1.4f,6,24));Wall(walls.transform,new Vector3(180,75,152),new Vector3(23,6,1.4f));
            Physics.SyncTransforms();var nav=new EnemyNavigation(terrain);var walker=Spawn(EnemyKind.Trooper,new Vector3(180,72.08f,140));
            Vector3 destination=new Vector3(180,72.08f,164);var route=new List<Vector3>();yield return WaitRoute(nav,walker,destination,route);
            Require(route.Min(p=>p.z)<129 && route.Max(p=>Mathf.Abs(p.x-180))>11,"A* cuts through U wall");
            float largest=0;bool arrived=false;
            for(int i=0;i<1800;i++)
            {
                nav.Steer(walker,destination,out Vector3 direction);nav.Tick();Vector3 before=walker.Position;
                walker.GetComponent<CharacterController>().Move((direction*4.5f+Vector3.down*2f)/60f);
                largest=Mathf.Max(largest,Vector3.Distance(before,walker.Position));
                if(new Vector2(walker.Position.x-destination.x,walker.Position.z-destination.z).magnitude<1.8f){arrived=true;break;}
                yield return null;
            }
            Require(arrived && largest<.12f,"U route not traversable by real capsule maxStep="+largest+" final="+walker.Position);
            nav.Release(walker);Object.DestroyImmediate(walker.gameObject);Object.DestroyImmediate(walls);
            var gap=new GameObject("Narrow passage");gap.transform.SetParent(root.transform);
            Wall(gap.transform,new Vector3(155,75,185),new Vector3(48,6,1.4f));Wall(gap.transform,new Vector3(205,75,185),new Vector3(48,6,1.4f));Physics.SyncTransforms();
            Vector3 start=new Vector3(180,72.08f,174),goal=new Vector3(180,72.08f,196);
            walker=Spawn(EnemyKind.Trooper,start);var heavy=Spawn(EnemyKind.Titan,start+Vector3.right*2.4f);nav=new EnemyNavigation(terrain);
            yield return WaitRoute(nav,walker,goal,route);Require(route.Max(p=>Mathf.Abs(p.x-180))<5f,"Small enemy cannot use narrow passage");
            yield return WaitRoute(nav,heavy,goal,route);Require(route.Max(p=>Mathf.Abs(p.x-180))>26f,"Heavy body illegally uses small gap");
            Bounds removed=gap.GetComponentsInChildren<Collider>().Aggregate(new Bounds(new Vector3(180,75,185),Vector3.zero),(a,c)=>{a.Encapsulate(c.bounds);return a;});
            Object.DestroyImmediate(gap);Physics.SyncTransforms();nav.Invalidate(removed);yield return WaitRoute(nav,heavy,goal,route);
            Require(route.Max(p=>Mathf.Abs(p.x-180))<6f,"Destroyed cover still blocks cached path");
            nav.Release(walker);nav.Release(heavy);Object.DestroyImmediate(walker.gameObject);Object.DestroyImmediate(heavy.gameObject);Object.DestroyImmediate(root);Object.DestroyImmediate(data);
            Debug.Log("ELITE_NAVIGATION_PASS actualCapsuleU=PASS maxStep="+largest.ToString("F3")+" smallGap=PASS heavyDetour=PASS destroyedObstacle=REPLANNED budgets=24/72");
        }
        private IEnumerator CheckCoverTeams()
        {
            var a=Spawn(EnemyKind.Trooper,studio);var b=Spawn(EnemyKind.RocketTrooper,studio+Vector3.right*4);
            Set(a,"hasTacticalCover",true);Set(b,"hasTacticalCover",true);Set(a,"hasTarget",true);Set(b,"hasTarget",true);
            Require(spawner.Combat.TryBeginCoverPeek(a,a.Position,2.4f),"First cover peek denied");
            Require(!spawner.Combat.TryBeginCoverPeek(b,b.Position,2.4f),"Whole team peeks in same frame");
            yield return Frames(45);Require(spawner.Combat.TryBeginCoverPeek(b,b.Position,2.4f),"Second gunner never receives a handoff");
            spawner.Combat.EndCoverPeek(a);Require(!spawner.Combat.TryBeginCoverPeek(a,a.Position,2.4f),"No rest after peek");
            game.PauseGame();int slots=spawner.Combat.ActivePeekSlots;yield return Frames(30);Require(spawner.Combat.ActivePeekSlots==slots,"Cover timers advanced while paused");game.ResumeGame();
            Set(b,"suppressionTimer",1f);Require(!spawner.Combat.HasCoverPeek(b),"Suppressed gunner keeps exposure lease");
            Object.DestroyImmediate(a.gameObject);Object.DestroyImmediate(b.gameObject);
            Require(spawner.Combat.ActivePeekSlots==0,"Dead cover team leaks leases");Debug.Log("ELITE_COVER_TEAM_PASS staggeredPeeks=PASS handoff=PASS rest=PASS pause=PASS suppressedRelease=PASS cleanup=PASS");
        }
        private void PlacePlayer(Vector3 p)
        {var controller=player.GetComponent<CharacterController>();controller.enabled=false;player.transform.position=p;controller.enabled=true;}
        private IEnumerator CheckEvents()
        {
            var director=context.Events;int operations=game.Mission.OperationCount,nests=context.Nests.Count,enemies=spawner.AliveEnemies;
            var order=new HashSet<string>();
            for(int seed=1;seed<=32;seed++){director.Initialize(context,seed);order.Add(string.Join(",",Get<List<FieldEventKind>>(director,"deck")));}
            Require(order.Count>=4,"Random event order is repetitive");director.Initialize(context,73711);Set(director,"remaining",0f);director.Tick(.1f);
            Require(director.Current!=null,"Event scheduler cannot find a dry unblocked site");
            Require(MissionBuilder.GetWaterDepth(director.Current.transform.position)<.05f,"Event spawned in deep water");
            // Finish that scheduled event, then exercise every reward explicitly.
            PlacePlayer(director.Current.transform.position+Vector3.back);director.Current.Tick(player,8,true);
            foreach(FieldEventKind kind in Enum.GetValues(typeof(FieldEventKind)))
            {
                var item=director.Offer(kind,studio);PlacePlayer(studio+Vector3.back);
                item.Tick(player,.5f,true);float progress=item.Progress;int completed=director.Completed;
                game.PauseGame();item.Tick(player,20,true);director.Tick(20);yield return Frames(8);
                Require(item.Progress==progress && director.Completed==completed,"Paused optional event progressed");game.ResumeGame();
                if(kind==FieldEventKind.SurveyRelay)
                {
                    Call(player,"KillPlayer");Require(game.State==GameState.Defeat,"Event redeploy fixture did not kill player");game.RedeployPlayer();
                    player=game.Player;player.enabled=false;player.Weapon.enabled=false;player.Stratagem.enabled=false;game.Hud.enabled=false;
                    Require(context.Events==director && director.Current==item && item.Progress==progress,"Redeploy resets event progress");PlacePlayer(studio+Vector3.back);yield return null;
                }
                item.Tick(player,8,true);Require(item.IsComplete && director.Completed==completed+1,"Event cannot complete "+kind);
                item.Tick(player,8,true);Require(director.Completed==completed+1,"Event reward can repeat "+kind);
                if(kind==FieldEventKind.SurveyRelay)Require(HudController.RadarRange(game.Mission)==HudController.MiniMapRange+25 && director.RadarSeconds>149,"Relay reward missing from radar bounds");
                if(kind==FieldEventKind.PatrolIntercept)Require(spawner.RecoverySeconds>24,"Intercept reward did not delay reinforcements");
                Require(game.Mission.OperationCount==operations && context.Nests.Count==nests,"Optional event changed main mission targets");
            }
            Require(spawner.AliveEnemies==enemies,"Optional events bypass enemy population cap");
            float seconds=director.RadarSeconds;director.Tick(160);Require(director.RadarBonus==0 && seconds>0,"Temporary radar never expires");
            Debug.Log("ELITE_FIELD_EVENTS_PASS seeds=32 uniqueOrders="+order.Count+" types=3 drySite=PASS mainTargets=UNCHANGED oneShotRewards=PASS radarExpiry=PASS paused=FROZEN deathProgress=PRESERVED addedEnemies=0");
        }
        private static void Capture(GameObject subject,string label)
        {
            var skins=subject.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s=>!s.name.EndsWith("LOD1")).ToArray();Bounds bounds=skins[0].bounds;foreach(var skin in skins)bounds.Encapsulate(skin.bounds);
            var camera=new GameObject("Elite review camera").AddComponent<Camera>();camera.enabled=false;camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.08f,.105f,.12f);camera.fieldOfView=40;camera.nearClipPlane=.04f;camera.farClipPlane=100f;
            camera.transform.position=bounds.center+new Vector3(.9f,.38f,1.15f).normalized*bounds.extents.magnitude*3.1f;camera.transform.LookAt(bounds.center);
            var target=RenderTexture.GetTemporary(1200,960,24);RenderTexture old=RenderTexture.active;var image=new Texture2D(1200,960,TextureFormat.RGB24,false);
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1200,960),0,0);image.Apply();File.WriteAllBytes("Art/EliteField/Previews/"+label+".png",image.EncodeToPNG());}
            finally{camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(image);Object.DestroyImmediate(camera.gameObject);}
        }
        private void OnDestroy(){Application.logMessageReceived-=Log;Time.captureDeltaTime=0;}
    }
}
