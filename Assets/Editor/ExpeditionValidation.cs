using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class ExpeditionValidation
    {
        private const string Key="MiniHelldivers.ExpeditionValidation";
        public static void Run()
        {
            var view=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));view.Show();view.Focus();view.maximized=true;
            SessionState.SetBool(Key+"HadArchive",PlayerPrefs.HasKey(ExpeditionArchive.PreferenceKey));
            SessionState.SetString(Key+"Archive",PlayerPrefs.GetString(ExpeditionArchive.PreferenceKey,""));
            PlayerPrefs.DeleteKey(ExpeditionArchive.PreferenceKey);
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);Resume();EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        {if(SessionState.GetBool(Key,false)){EditorApplication.update-=Begin;EditorApplication.update+=Begin;}}
        private static void Begin()
        {
            if(!EditorApplication.isPlaying)return;var game=Object.FindObjectOfType<GameManager>();if(game==null)return;
            EditorApplication.update-=Begin;game.gameObject.AddComponent<ExpeditionValidationDriver>().Initialize(game);
        }
        internal static void Finish(bool ok,string message)
        {
            if(SessionState.GetBool(Key+"HadArchive",false))PlayerPrefs.SetString(ExpeditionArchive.PreferenceKey,SessionState.GetString(Key+"Archive",""));
            else PlayerPrefs.DeleteKey(ExpeditionArchive.PreferenceKey);
            PlayerPrefs.Save();SessionState.SetBool(Key,false);
            if(ok)Debug.Log(message);else Debug.LogError("EXPEDITION_FAIL "+message);EditorApplication.Exit(ok?0:1);
        }
    }
    internal sealed class ExpeditionValidationDriver:MonoBehaviour
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private GameManager game;private MissionContext context;private FieldExpedition expedition;private PlayerController player;
        private DeploymentGuiHarness harness;private int errors;private double started;private bool tickMission,interact;
        private EditorWindow view;private object sizesGroup;private PropertyInfo selectedSize;private int originalSize,customIndex=-1;
        private static void Require(bool condition,string text){if(!condition)throw new InvalidOperationException(text);}
        private static void Set(object target,string name,object value){target.GetType().GetField(name,Private).SetValue(target,value);}
        private static T Get<T>(object target,string name){return (T)target.GetType().GetField(name,Private).GetValue(target);}
        private static void Property(object target,string name,object value){target.GetType().GetProperty(name).SetValue(target,value);}
        private static object Call(object target,string name,params object[] values){return target.GetType().GetMethod(name,Private).Invoke(target,values);}
        internal void Initialize(GameManager value)
        {
            game=value;started=EditorApplication.timeSinceStartup;Time.captureDeltaTime=1f/30f;
            SetGameViewSize(1280,720);
            Directory.CreateDirectory("Art/Expedition/Previews");Application.logMessageReceived+=Log;
            game.Hud.enabled=false;harness=ScriptableObject.CreateInstance<DeploymentGuiHarness>();harness.Hud=game.Hud;
            harness.ShowUtility();harness.position=new Rect(0,0,Mathf.Max(1280,Screen.width),Mathf.Max(720,Screen.height));
            StartCoroutine(Guard(Check()));
        }
        private void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)errors++;}
        private void OnDestroy(){Application.logMessageReceived-=Log;Time.captureDeltaTime=0;if(harness!=null)harness.Close();RestoreView();}
        private void SetGameViewSize(int width,int height)
        {
            const BindingFlags all=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
            Assembly assembly=typeof(EditorWindow).Assembly;
            view=EditorWindow.GetWindow(assembly.GetType("UnityEditor.GameView"));selectedSize=view.GetType().GetProperty("selectedSizeIndex",all);
            originalSize=(int)selectedSize.GetValue(view);
            Type sizes=assembly.GetType("UnityEditor.GameViewSizes");
            object singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizes).GetProperty("instance",BindingFlags.Public|BindingFlags.Static|BindingFlags.FlattenHierarchy).GetValue(null);
            sizesGroup=sizes.GetMethod("GetGroup").Invoke(singleton,new[]{Enum.Parse(assembly.GetType("UnityEditor.GameViewSizeGroupType"),"Standalone")});
            Type kind=assembly.GetType("UnityEditor.GameViewSizeType"),sizeType=assembly.GetType("UnityEditor.GameViewSize");
            object size=Activator.CreateInstance(sizeType,all,null,new[]{Enum.Parse(kind,"FixedResolution"),(object)width,height,"Expedition validation"},null);
            int builtin=(int)sizesGroup.GetType().GetMethod("GetBuiltinCount").Invoke(sizesGroup,null);
            customIndex=(int)sizesGroup.GetType().GetMethod("GetCustomCount").Invoke(sizesGroup,null);
            sizesGroup.GetType().GetMethod("AddCustomSize").Invoke(sizesGroup,new[]{size});selectedSize.SetValue(view,builtin+customIndex);view.Repaint();
        }
        private void RestoreView()
        {
            if(customIndex<0)return;
            selectedSize.SetValue(view,originalSize);sizesGroup.GetType().GetMethod("RemoveCustomSize").Invoke(sizesGroup,new object[]{customIndex});customIndex=-1;
        }
        private void Update(){if(tickMission&&context!=null)context.Mission.TickInteractions(game.Player,Time.deltaTime,interact);}
        private IEnumerator Guard(IEnumerator routine)
        {
            while(true)
            {
                object value;
                try{Require(EditorApplication.timeSinceStartup-started<900,"Timed out");if(!routine.MoveNext())yield break;value=routine.Current;}
                catch(Exception e){RestoreView();ExpeditionValidation.Finish(false,e.ToString());yield break;}
                if(value is IEnumerator nested)yield return Guard(nested);else yield return value;
            }
        }
        private IEnumerator Frames(int count){for(int i=0;i<count;i++){harness.Repaint();yield return null;}}
        private IEnumerator Until(Func<bool> condition,int maximum=1800)
        {for(int i=0;i<maximum;i++){if(condition())yield break;yield return null;}throw new InvalidOperationException("Condition timed out");}
        private Vector2 Canvas {get{return harness.ScreenSize/HudController.ScaleFor(harness.ScreenSize,HudController.InterfaceScale);}}
        private IEnumerator Click(Vector2 point)
        {
            float scale=HudController.ScaleFor(harness.ScreenSize,HudController.InterfaceScale);
            foreach(var type in new[]{EventType.MouseDown,EventType.MouseUp})
            {harness.SendEvent(new Event{type=type,button=0,mousePosition=point*scale/EditorGUIUtility.pixelsPerPoint});harness.Repaint();yield return Frames(2);}
        }
        private IEnumerator Capture(string label)
        {
            game.Hud.enabled=true;yield return Frames(3);
            string path="Art/Expedition/Previews/"+label+".png";
            ScreenCapture.CaptureScreenshot(path);yield return Frames(4);game.Hud.enabled=false;
            Require(File.Exists(path)&&new FileInfo(path).Length>1000,"Rendered screenshot missing "+label);
        }
        private void Place(Vector3 point)
        {
            var controller=player.GetComponent<CharacterController>();controller.enabled=false;player.transform.position=point;controller.enabled=true;
            Physics.SyncTransforms();
        }
        private void DisableControls()
        {player=game.Player;player.enabled=false;player.Weapon.enabled=false;player.Stratagem.enabled=false;}
        private IEnumerator Deploy(MissionFaction faction,int difficulty=3)
        {
            tickMission=false;interact=false;game.Hud.CloseTacticalMap();
            game.SelectedMissionType=MissionType.Demolition;
            game.StartMissionAsync(difficulty,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,faction);
            while(game.State==GameState.Deploying)yield return null;
            Require(game.State==GameState.Playing,"Deployment failed "+faction);
            context=Get<MissionContext>(game,"missionContext");expedition=context.Expedition;
            context.Mission.enabled=false;context.Spawner.enabled=false;context.Spawner.StopAllCoroutines();Set(context.Spawner,"initialPopulation",false);
            Set(context.Events,"remaining",100000f);
            foreach(var enemy in EnemyController.Active.ToArray())Object.DestroyImmediate(enemy.gameObject);
            DisableControls();yield return Frames(4);
        }
        private IEnumerator Check()
        {
            foreach(MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                yield return Deploy(faction);
                Debug.Log("EXPEDITION_STAGE faction="+faction+" stage=deployed");
                Require(expedition!=null&&expedition.Sites.Count==context.Nests.Count&&expedition.Benches.Count>=2,"Missing generated reconnaissance or benches "+faction);
                foreach(var bench in expedition.Benches)Require(MissionBuilder.GetWaterDepth(bench.Position)<.03f,"Bench in water");
                foreach(var site in expedition.Sites)Require(MissionBuilder.GetWaterDepth(site.Position)<.03f,"Sabotage node in water");
                yield return ScanOcclusion();
                yield return RouteGeometry();
                yield return ModulesAndLoot();
                yield return SabotageAndDeath();
                yield return EarlyExtraction(faction);
            }
            yield return FullSettlement();
            var archive=ExpeditionArchive.Load();Require(archive.CompletedRuns==1&&archive.EvacuatedRuns==2,"Incorrect persistent run counters");
            Require(errors==0,"Runtime/GUI errors="+errors);
            Time.captureDeltaTime=0;RestoreView();
            ExpeditionValidation.Finish(true,"EXPEDITION_LIVE_PASS factions=2 aimScanOcclusion=PASS routeSweeps=PASS coverAndSabotageChoices=PASS modules4=PASS deathRecovery=PASS resourceCaps=PASS earlyExtraction=REAL_BEACON_WAIT_BOARD fullSettlement=PASS archiveIdempotency=PASS guiClicks=PASS errors=0");
        }
        private IEnumerator ScanOcclusion()
        {
            Vector3 original=player.transform.position,camPosition=player.Camera.transform.position;Quaternion camRotation=player.Camera.transform.rotation;
            var sourceRoot=new GameObject("Isolated scan target");sourceRoot.transform.SetParent(context.Root);sourceRoot.transform.position=new Vector3(110,80,100);
            var source=sourceRoot.AddComponent<NestObjective>();
            var site=FieldReconSite.Create(context.Root,expedition,source,new Vector3(90,80,100));expedition.Sites.Add(site);
            Place(new Vector3(70,80,100));player.Camera.transform.position=new Vector3(70,82,100);
            player.Camera.transform.LookAt(source.Position+Vector3.up*1.6f);Property(player,"IsAiming",true);
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.position=new Vector3(90,82,100);wall.transform.localScale=new Vector3(2,10,16);Physics.SyncTransforms();
            for(int i=0;i<30;i++){expedition.Tick(1f/30f);yield return null;}
            Require(!site.Revealed&&site.ScanProgress==0,"Recon scanner sees through solid cover");
            Object.DestroyImmediate(wall);Physics.SyncTransforms();
            for(int i=0;i<27;i++){expedition.Tick(1f/30f);yield return null;}
            Require(site.ScanProgress>0&&!site.Revealed,"Unobstructed aiming does not scan");
            float progress=site.ScanProgress;game.PauseGame();for(int i=0;i<8;i++){expedition.Tick(.5f);yield return null;}
            Require(site.ScanProgress==progress,"Recon scanner advances while paused");game.ResumeGame();
            for(int i=0;i<90;i++){expedition.Tick(1f/30f);yield return null;}
            Require(site.Revealed,"Aimed reconnaissance never completes");
            expedition.Sites.Remove(site);Object.DestroyImmediate(site.gameObject);Object.DestroyImmediate(sourceRoot);
            Property(player,"IsAiming",false);Place(original);player.Camera.transform.SetPositionAndRotation(camPosition,camRotation);
            Debug.Log("EXPEDITION_SCAN_PASS faction="+context.Faction+" occluded=BLOCKED aimDuration=PASS paused=FROZEN");
        }
        private IEnumerator RouteGeometry()
        {
            var root=new GameObject("Expedition route geometry");root.transform.SetParent(context.Root);
            var data=new TerrainData{heightmapResolution=65,size=new Vector3(780,20,780)};var h=new float[65,65];for(int z=0;z<65;z++)for(int x=0;x<65;x++)h[z,x]=.1f;data.SetHeights(0,0,h);
            var floor=Terrain.CreateTerrainGameObject(data);floor.transform.SetParent(root.transform);floor.transform.position=new Vector3(-390,75,-390);
            var fakeContext=new MissionContext{Root=root.transform,Terrain=floor.GetComponent<Terrain>(),Player=player,Game=game};
            var sourceRoot=new GameObject("Route target");sourceRoot.transform.SetParent(root.transform);sourceRoot.transform.position=new Vector3(120,77,-120);
            var source=sourceRoot.AddComponent<NestObjective>();var site=FieldReconSite.Create(root.transform,expedition,source,new Vector3(90,77,-96));
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.SetParent(root.transform);wall.transform.position=new Vector3(0,80,-120);wall.transform.localScale=new Vector3(4,6,70);
            var enemy=EnemyController.Spawn(context.Spawner.transform,new Vector3(55,77,-120),EnemyKind.Trooper,1,.001f,context.Spawner);enemy.enabled=false;Physics.SyncTransforms();
            var planner=new ExpeditionRoutePlanner(fakeContext);float directLength=0;int routes=0;
            foreach(ReconRouteKind kind in Enum.GetValues(typeof(ReconRouteKind)))
            {
                planner.Request(new Vector3(-120,77,-120),site,kind);
                for(int i=0;i<5000&&planner.Searching;i++){planner.Tick();Require(planner.ExpansionsLastFrame<=28,"Unbounded route work");yield return null;}
                Require(!planner.Searching&&planner.Path.Count>3,"Route search failed "+kind+" "+planner.Status);
                Require(planner.Path.Max(p=>Mathf.Abs(p.z+120))>35,"Planned route crosses a solid wall");
                for(int i=1;i<planner.Path.Count;i++)Require(planner.Edge(planner.Path[i-1],planner.Path[i]),"Route contains blocked or steep edge");
                if(kind==ReconRouteKind.Direct)directLength=planner.Length;routes++;
            }
            Require(directLength>240,"Obstacle route has implausible length");
            Object.DestroyImmediate(enemy.gameObject);Object.DestroyImmediate(root);Object.DestroyImmediate(data);
            Debug.Log("EXPEDITION_ROUTE_PASS faction="+context.Faction+" choices="+routes+" realTerrainEdges=SWEPT wall=DETOURED perFrameBudget=28");
        }
        private IEnumerator ModulesAndLoot()
        {
            var bench=expedition.Benches[0];Place(bench.Position+Vector3.back);Property(expedition,"Carried",new FieldResources(20,20,12,5));
            Require(expedition.OpenWorkbench(bench),"Cannot open real workbench");yield return Frames(3);
            float width=Mathf.Min(720,Canvas.x-40),height=Mathf.Min(590,Canvas.y-40);
            Vector2 panel=new Vector2((Canvas.x-width)*.5f,(Canvas.y-height)*.5f);
            yield return Click(panel+new Vector2(width-102,192));Require(expedition.Has(FieldModule.Stabilizer),"Actual stabilizer button does not install");
            yield return Click(panel+new Vector2(width-102,314));Require(expedition.Has(FieldModule.CarapaceLining),"Actual lining button does not install");
            var paid=expedition.Carried;Require(!expedition.TryInstall(FieldModule.ScannerPack,out _)&&expedition.Carried.Count==paid.Count,"Third module spends materials");
            float baseRecoil=GameContent.GetWeapon(player.Weapon.CurrentType).Recoil;
            Require(Mathf.Abs(player.Weapon.CurrentSpec.Recoil-baseRecoil*.78f)<.00001f,"Installed stabilizer not used by gun");
            Property(player,"Armor",0f);float health=player.Health;player.TakeDamage(10f);
            Require(Mathf.Abs(health-player.Health-8.5f)<.001f,"Carapace does not change actual damage");
            float stamina=player.Stamina;player.UpdateSprintStamina(true,1f);
            Require(Mathf.Abs(stamina-player.Stamina-PlayerController.SprintStaminaPerSecond*1.12f)<.01f,"Carapace stamina tradeoff missing");
            Require(player.WeaponMount.Find("Temporary field modules")!=null,"Installed modules have no runtime visual");
            expedition.CloseWorkbench();
            int[] magazines=Get<int[]>(player.Weapon,"magazines");magazines[(int)player.Weapon.CurrentType]=0;
            float duration=player.Weapon.CurrentSpec.ReloadTime,start=Time.time;Call(player.Weapon,"TryReload");
            yield return Until(()=>!player.Weapon.IsReloading,400);
            Require(Mathf.Abs(Time.time-start-duration)<.15f&&player.Weapon.MagazineAmmo>0,"Reload component does not change actual reload duration");
            Require(expedition.OpenWorkbench(bench),"Workbench lost after reload");
            Require(expedition.RemoveModule(FieldModule.CarapaceLining)&&expedition.Carried.Count==paid.Count,"Removal refunds materials");
            Require(expedition.TryInstall(FieldModule.ScannerPack,out _),"Scanner installation failed");
            Require(HudController.RadarRange(game.Mission)==HudController.MiniMapRange+20&&expedition.MovementMultiplier==.95f,"Scanner tradeoff missing");
            Require(expedition.RemoveModule(FieldModule.ScannerPack),"Cannot remove scanner");
            harness.SendEvent(new Event{type=EventType.ScrollWheel,mousePosition=(panel+new Vector2(width*.5f,350))*HudController.ScaleFor(harness.ScreenSize,HudController.InterfaceScale)/EditorGUIUtility.pixelsPerPoint,delta=new Vector2(0,20)});
            yield return Frames(3);float scroll=Get<Vector2>(game.Hud,"workbenchScroll").y;Require(scroll>0,"Workbench ignores wheel");
            yield return Click(panel+new Vector2(width-102,192+3*122-scroll));Require(expedition.Has(FieldModule.QuickLoader),"Last module cannot be installed by actual scroll/click");
            Require(Mathf.Abs(player.Weapon.CurrentSpec.ReloadTime-GameContent.GetWeapon(player.Weapon.CurrentType).ReloadTime*1.12f*.8f)<.001f,"Quick loader multiplier missing");
            Require(expedition.RemoveModule(FieldModule.QuickLoader)&&expedition.TryInstall(FieldModule.CarapaceLining,out _),"Cannot prepare two modules for redeploy");
            Set(game.Hud,"workbenchScroll",Vector2.zero);
            yield return Capture("Workbench_"+context.Faction);expedition.CloseWorkbench();
            Property(expedition,"Carried",new FieldResources(79,0,0));
            var pickup=expedition.AddPickup(bench.Position+Vector3.forward*12,new FieldResources(2,0,0,2),false);
            Place(pickup.Position+Vector3.back);int offered=pickup.Contents.Count;
            context.Mission.TickInteractions(player,1.3f,true);
            Require(expedition.Carried.Count==80&&pickup.Contents.Count==offered-1,"Partial pickup loses overflow");
            var remaining=pickup.Contents;context.Mission.TickInteractions(player,2f,true);
            Require(pickup.Contents.Count==remaining.Count,"Full pack consumes pickup");
            game.PauseGame();pickup.Tick(expedition,player,10,true);Require(pickup.Contents.Count==remaining.Count,"Paused pickup grants materials");game.ResumeGame();
            Property(expedition,"Carried",new FieldResources());context.Mission.TickInteractions(player,2f,true);
            Require(pickup.Collected,"Partly collected pickup did not finish");
            // Another nearby crate may legitimately become the nearest target
            // after this one empties. Retry this same entity to detect duplication.
            int once=expedition.Carried.Count;pickup.Tick(expedition,player,2f,true);Require(expedition.Carried.Count==once,"Pickup reward repeats");
            Debug.Log("EXPEDITION_MODULE_LOOT_PASS faction="+context.Faction+" nativeInstall=PASS modules4=PASS cap2=PASS realDamageAndReload=PASS partialPickup=CONSERVED paused=FROZEN");
        }
        private IEnumerator SabotageAndDeath()
        {
            var site=expedition.Sites[0];Place(site.Position+Vector3.back);
            context.Mission.TickInteractions(player,2.2f,true);Require(site.Revealed&&!site.Sabotaged,"Node intelligence bypasses sabotage stage");
            Place(expedition.Benches[0].Position+Vector3.back);
            foreach(ReconRouteKind route in Enum.GetValues(typeof(ReconRouteKind)))
            {
                Require(expedition.SelectRecon(site,route),"Actual recon route selection rejected");
                for(int i=0;i<16000&&expedition.Routes.Searching;i++){expedition.Tick(1f/30f);yield return null;}
                Require(!expedition.Routes.Searching&&expedition.Routes.Path.Count>1,"No real map route "+context.Faction+" "+route+" "+expedition.Routes.Status);
                foreach(var point in expedition.Routes.Path)Require(MissionBuilder.GetWaterDepth(point)<=1.21f&&MissionBuilder.GetWaterDepth(point)<PlayerController.SafeWadingDepth,"Actual route enters deep water");
            }
            Debug.Log("EXPEDITION_REAL_MAP_ROUTES_PASS faction="+context.Faction+" choices=3 actualTerrain=PASS waterBelowDrowning=PASS finalLength="+expedition.Routes.Length.ToString("F1"));
            Set(game.Hud,"tacticalMapOpen",true);yield return Capture("Routes_"+context.Faction);game.Hud.CloseTacticalMap();
            Place(site.Position+Vector3.back);
            context.Mission.TickInteractions(player,2f,true);float progress=site.InteractionProgress;
            game.PauseGame();context.Mission.TickInteractions(player,20f,true);Require(site.InteractionProgress==progress&&!site.Sabotaged,"Paused sabotage progresses");game.ResumeGame();
            int sources=context.Spawner.ActiveSpawnSources;context.Mission.TickInteractions(player,6.2f,true);
            Require(site.Sabotaged&&!site.Source.IsDestroyed&&!site.Source.CanSpawnEnemies&&context.Spawner.ActiveSpawnSources==sources-1,"Sabotage incorrectly destroys main source or leaves it active");
            Require(!context.Spawner.SpawnFromObjective(site.Source,context.Faction==MissionFaction.Automatons?EnemyKind.Trooper:EnemyKind.Scavenger),"Disabled source still spawns");
            var caller=EnemyController.Spawn(context.Spawner.transform,site.SourcePosition+Vector3.right*15,
                context.Faction==MissionFaction.Automatons?EnemyKind.Trooper:EnemyKind.PheromoneCaller,1,.001f,context.Spawner);caller.enabled=false;
            Require(caller.DefenceAwarenessMultiplier==.65f&&!context.Spawner.ReserveReinforcementCall(caller),"Disrupted defenders retain normal scouting/calling");Object.DestroyImmediate(caller.gameObject);
            var cargo=new FieldResources(11,7,3,5);Property(expedition,"Carried",cargo);Place(expedition.Benches[0].Position+Vector3.right*9);
            Call(player,"KillPlayer");Require(game.State==GameState.Defeat,"Death did not stop gameplay");
            var bag=expedition.Pickups.Last(p=>p.DeathBag&&!p.Collected);var expected=cargo.Fraction(.5f,true);
            Require(bag.Contents.Count==expected.Count&&expedition.Carried.Count+bag.Contents.Count==cargo.Count,"Death loses material conservation");
            game.RedeployPlayer();DisableControls();Require(game.Mission.Expedition==expedition&&site.Sabotaged&&expedition.Modules.Count==2,"Redeployment resets expedition");
            Place(bag.Position+Vector3.back);context.Mission.TickInteractions(player,2f,true);
            Require(bag.Collected&&expedition.Carried.Count==cargo.Count,"Death bag cannot be recovered via mission interaction");
            // Unsafe deaths must leave recoverable dry loot instead of a pack below terrain.
            Place(new Vector3(0,-80,0));Call(player,"KillPlayer");var unsafeBag=expedition.Pickups.Last(p=>p.DeathBag&&!p.Collected);
            Require(unsafeBag.Position.y>=MissionBuilder.GetSurfaceHeight(context.Terrain,unsafeBag.Position.x,unsafeBag.Position.z)-.1f&&MissionBuilder.GetWaterDepth(unsafeBag.Position)<.03f,"Fall death creates inaccessible loot");
            game.RedeployPlayer();DisableControls();
            int before=expedition.Pickups.Where(p=>p!=null&&!p.Collected&&!p.DeathBag).Sum(p=>p.Contents.Count);
            for(int i=0;i<36;i++)expedition.AddPickup(expedition.Benches[0].Position+new Vector3((i%6)*10,0,(i/6)*10),new FieldResources(1,0,0),false);
            Require(expedition.Pickups.Count(p=>p!=null&&!p.Collected&&!p.DeathBag)<=FieldExpedition.PickupLimit,"Unbounded salvage objects");
            int after=expedition.Pickups.Where(p=>p!=null&&!p.Collected&&!p.DeathBag).Sum(p=>p.Contents.Count);Require(after==before+36,"Pickup cap deletes materials");
            yield return Frames(3);
            Set(game.Hud,"tacticalMapOpen",true);Require(game.FieldInterfaceOpen,"Map does not take mouse focus");
            yield return Capture("Recon_Map_"+context.Faction);game.Hud.CloseTacticalMap();
            Debug.Log("EXPEDITION_SABOTAGE_DEATH_PASS faction="+context.Faction+" sourceDisabled=PASS objectivePreserved=PASS defenderAwareness=REDUCED deathHalf=CONSERVED redeploy=KEPT unsafeDrop=DRY boundedPickups=PASS");
        }
        private IEnumerator EarlyExtraction(MissionFaction faction)
        {
            Property(expedition,"Carried",new FieldResources(10,8,4,6));Place(expedition.Benches[0].Position+Vector3.back*5);
            game.PauseGame();yield return Frames(3);Rect panel=HudController.GetPausePanelRect(Canvas);
            yield return Click(panel.position+new Vector2(panel.width*.5f,398));
            Require(Get<bool>(game.Hud,"earlyExtractionConfirmation"),"Early extraction opens without a review screen / click fails");
            yield return Capture("Early_Confirmation_"+faction);
            yield return Click(panel.position+new Vector2(panel.width*.5f,413));Require(game.State==GameState.Paused&&!context.Mission.EarlyExtraction,"Cancel requests extraction");
            yield return Click(panel.position+new Vector2(panel.width*.5f,398));
            yield return Click(panel.position+new Vector2(panel.width*.5f,356));
            Require(game.State==GameState.Playing&&context.Mission.EarlyExtraction&&context.Mission.Phase==MissionPhase.ExtractionCode&&!context.Mission.MainObjectiveComplete,"Early extraction skips code or reports victory");
            Require(player.Stratagem.ExtractionBeaconAvailable&&!expedition.Settled,"Early request immediately banks loot");
            Vector3 origin=player.transform.position;
            var beacon=EagleAirstrikeBeacon.Throw(context.Root,origin+Vector3.up*1.2f,Vector3.down,player.Stratagem,context.Terrain,StratagemType.ExtractionBeacon);
            Set(player.Stratagem,"activeBeacon",beacon);tickMission=true;interact=false;
            yield return Until(()=>context.Mission.Phase==MissionPhase.ExtractionReady,360);
            Place(beacon.transform.position+Vector3.right*50);float wait=context.Mission.EarlyExtractionWait;yield return Frames(15);
            Require(context.Mission.EarlyExtractionWait==wait,"Extraction wait runs outside zone");
            game.PauseGame();yield return Frames(8);Require(context.Mission.EarlyExtractionWait==wait,"Paused early extraction advances");game.ResumeGame();
            Place(beacon.transform.position+Vector3.right*2);interact=true;yield return Frames(30);
            Require(context.Mission.EarlyExtractionWait<wait&&game.State==GameState.Playing&&!expedition.Settled,"Boarding bypasses arrival wait");
            float partial=context.Mission.EarlyExtractionWait;Call(player,"KillPlayer");game.RedeployPlayer();DisableControls();
            Require(context.Mission.EarlyExtractionWait==partial&&context.Mission.EarlyExtraction,"Death resets extraction wait");
            Place(beacon.transform.position+Vector3.right*2);Property(expedition,"Carried",new FieldResources(10,8,4,6));
            var preview=expedition.SettlementPreview(false);var old=ExpeditionArchive.Load().Materials;
            yield return Until(()=>game.State==GameState.Evacuated,1200);tickMission=false;interact=false;
            Require(!expedition.CompletedMain&&expedition.Settled&&expedition.Banked.Count==preview.Count&&expedition.LeftBehind.Count+preview.Count==expedition.Carried.Count,"Incorrect early material settlement");
            int bank=ExpeditionArchive.Load().Materials.Count;Require(bank==old.Count+preview.Count,"Persistent archive not credited");
            game.CompleteMission();expedition.Settle(true);Require(ExpeditionArchive.Load().Materials.Count==bank,"Repeated settlement duplicates rewards");
            Require(!ExpeditionArchive.Deposit(Get<string>(expedition,"missionId"),new FieldResources(99,99,99),true),"Persistent settlement token does not deduplicate");
            game.Hud.RefreshArchive();yield return Capture("Early_Settlement_"+faction);
            Debug.Log("EXPEDITION_EARLY_EXTRACTION_PASS faction="+faction+" confirmationCancel=PASS realBeacon=LANDED outsideZone=PAUSED deathWait=KEPT arrivalAndBoarding=REQUIRED banked60Percent=PASS repeatSettlement=BLOCKED");
        }
        private IEnumerator FullSettlement()
        {
            yield return Deploy(MissionFaction.Terminids,1);
            Property(expedition,"Carried",new FieldResources(9,7,3,5));var cargo=expedition.Carried;
            expedition.Sites[0].Reveal();
            foreach(var source in context.Nests.ToArray())Require(source.TryDestroyByExplosion(source.Position,12f,10000f),"Main source demolition failed");
            Require(context.Mission.MainObjectiveComplete&&!context.Mission.EarlyExtraction&&context.Mission.Phase==MissionPhase.ExtractionCode,"Main completion not recognized");
            expedition.Tick(1f/30f);Require(expedition.SelectedSite==null&&expedition.Routes.Path.Count==0,"Destroyed objective leaves a stale route");
            Vector3 point=expedition.Benches[0].Position+Vector3.back*5;
            var beacon=EagleAirstrikeBeacon.Throw(context.Root,point+Vector3.up*1.2f,Vector3.down,player.Stratagem,context.Terrain,StratagemType.ExtractionBeacon);
            tickMission=true;interact=false;yield return Until(()=>context.Mission.Phase==MissionPhase.ExtractionReady,360);
            Place(beacon.transform.position+Vector3.right*2);interact=true;yield return Until(()=>game.State==GameState.Victory,180);tickMission=false;
            Require(expedition.CompletedMain&&expedition.Banked.Count==cargo.Count&&expedition.LeftBehind.IsEmpty,"Completed mission does not retain 100% cargo");
            yield return Capture("Full_Settlement");Debug.Log("EXPEDITION_FULL_SETTLEMENT_PASS actualObjectives=DESTROYED actualBeacon=LANDED boarding=PASS retained100Percent=PASS");
        }
    }
}
