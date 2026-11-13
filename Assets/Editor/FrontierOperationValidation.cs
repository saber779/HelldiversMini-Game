using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class FrontierOperationValidation
    {
        private const string Key="MiniHelldivers.FrontierOperationValidation";
        public static void Run()
        {
            if(!Application.isBatchMode)
            {
                Type type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                EditorWindow view=EditorWindow.GetWindow(type);view.Show();view.Focus();view.maximized=true;
            }
            CombatAudioImporter.Prepare();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);Resume();EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod]private static void Resume()
        {if(SessionState.GetBool(Key,false)){EditorApplication.update-=Begin;EditorApplication.update+=Begin;}}
        private static void Begin()
        {
            if(!EditorApplication.isPlaying)return;var game=Object.FindObjectOfType<GameManager>();if(game==null)return;
            EditorApplication.update-=Begin;new GameObject("Frontier validation").AddComponent<FrontierValidationDriver>().Initialize(game);
        }
        internal static void Finish(bool ok,string message)
        {SessionState.SetBool(Key,false);if(ok)Debug.Log(message);else Debug.LogError("FRONTIER_OPERATION_FAIL "+message);EditorApplication.Exit(ok?0:1);}
    }
    internal sealed class FrontierValidationDriver:MonoBehaviour
    {
        private const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        private GameManager game;
        private MissionContext context;
        private double started;
        private bool interacting;
        private int frames,errors;
        private string folder;
        internal void Initialize(GameManager manager)
        {
            game=manager;started=EditorApplication.timeSinceStartup;Time.captureDeltaTime=1f/15f;
            folder=Path.GetFullPath("Art/Frontier/Previews");Directory.CreateDirectory(folder);
            Application.logMessageReceived+=Log;StartCoroutine(Guard(Check()));
        }
        private void Log(string message,string stack,LogType type){if(type==LogType.Exception || type==LogType.Error)errors++;}
        private void OnDestroy(){Application.logMessageReceived-=Log;Time.captureDeltaTime=0;}
        private IEnumerator Guard(IEnumerator work)
        {
            while(true)
            {
                object value;
                try{Require(EditorApplication.timeSinceStartup-started<480,"Timeout");if(!work.MoveNext())yield break;value=work.Current;}
                catch(Exception e){FrontierOperationValidation.Finish(false,e.ToString());yield break;}
                if(value is IEnumerator nested)yield return Guard(nested);else yield return value;
            }
        }
        private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        private void LateUpdate()
        {
            if(game!=null && game.Player!=null && !game.Player.enabled && game.State==GameState.Playing)
                typeof(PlayerController).GetMethod("LateUpdate",Private).Invoke(game.Player,null);
        }
        private static void Set(object owner,string name,object value){owner.GetType().GetField(name,Private).SetValue(owner,value);}
        private void Update()
        {
            frames++;
            if(game.State==GameState.Playing && context!=null && context.Mission!=null)
            {
                // Supply one interaction state per actual frame; the production
                // manager's input polling must not apply a second, opposite tick.
                game.Hud.SetInteraction(null,0f);
                game.Hud.SetExtractionProgress(false,0f);
                context.Mission.TickInteractions(game.Player,Time.deltaTime,interacting);
                if(frames%3==0)
                {
                    typeof(MissionManager).GetMethod("TickPacing",Private).Invoke(context.Mission,null);
                    typeof(MissionManager).GetMethod("UpdateObjectiveText",Private).Invoke(context.Mission,null);
                }
            }
        }
        private void Place(Vector3 point)
        {
            var capsule=game.Player.GetComponent<CharacterController>();capsule.enabled=false;game.Player.transform.position=point;capsule.enabled=true;
            Physics.SyncTransforms();
        }
        private void DisablePlayerInput(){game.Player.enabled=false;game.Player.Weapon.enabled=false;game.Player.Stratagem.enabled=false;}
        private IEnumerator WaitUntil(Func<bool> condition,float gameSeconds)
        {
            float limit=Time.time+gameSeconds;
            while(!condition()){Require(Time.time<limit,"Gameplay wait exceeded "+gameSeconds+" seconds");yield return null;}
        }
        private IEnumerator Interact(MissionOperation station,float limit)
        {
            Place(station.InteractionPosition+Vector3.back*1.7f);interacting=true;
            yield return WaitUntil(()=>station.IsComplete,limit);interacting=false;
        }
        private IEnumerator Capture(string name)
        {
            for(int i=0;i<3;i++)yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,name+".png"));
            for(int i=0;i<3;i++)yield return null;
        }
        private IEnumerator Check()
        {
            foreach(string cue in OperationMusic.Cues)
            {
                AudioClip clip=Resources.Load<AudioClip>("Audio/Combat/"+cue);
                Require(clip!=null && clip.channels==2 && Mathf.Abs(clip.length-20f)<.01f,"Missing stereo aligned music "+cue);
                var pcm=new float[clip.samples*clip.channels];Require(clip.GetData(pcm,0),"Cannot decode music");
                double energy=0;foreach(float value in pcm){Require(!float.IsNaN(value) && Mathf.Abs(value)<=1f,"Invalid music PCM");energy+=value*value;}
                Require(energy/pcm.Length>.0001,"Silent music");
            }
            game.SelectFrontierPreset();
            Require(game.SelectedFaction==MissionFaction.Terminids && game.SelectedDifficulty==3 && game.HasSelectedLandingPoint
                && game.SelectedTactical==WeaponType.TacticalMachineGun && game.SelectedMissionType==MissionType.FrontierOperation,"Preset incomplete");
            yield return Capture("Preset");
            game.OpenDeploymentMap();yield return Capture("Deployment");game.OpenLoadoutMenu();game.ConfirmDeployment();
            while(game.State==GameState.Deploying)yield return null;
            Require(game.State==GameState.Playing,"Deployment failed");
            context=(MissionContext)typeof(MissionManager).GetField("context",Private).GetValue(game.Mission);
            var frontier=context.Frontier;var spawner=context.Spawner;
            context.Mission.enabled=false;
            spawner.enabled=false;spawner.StopAllCoroutines();Set(spawner,"initialPopulation",false);
            foreach(var enemy in EnemyController.Active.ToArray())Object.DestroyImmediate(enemy.gameObject);
            DisablePlayerInput();
            Require(frontier!=null && frontier.Targets.Count==2 && context.Operations.Count==3,"Missing route");
            Require(frontier.Radar.IsOptional && !frontier.Uplink.IsAvailable,"Optional/gating setup wrong");
            foreach(var station in context.Operations)
            {
                Require(MissionBuilder.GetWaterDepth(station.Position)<.03f,"Station in water");
                Vector3 entry=station.Position+Vector3.back*1.7f;
                Require(!Physics.CheckCapsule(entry+Vector3.up*.6f,entry+Vector3.up*1.5f,.3f,~0,QueryTriggerInteraction.Ignore),"Station entrance blocked "+station.DisplayName);
            }
            Place(frontier.Uplink.InteractionPosition+Vector3.back*1.7f);interacting=true;
            for(int i=0;i<75;i++)yield return null;interacting=false;
            Require(!frontier.Uplink.IsActivated && frontier.Stage==FrontierStage.Intelligence,"Locked uplink advanced early");
            yield return Interact(frontier.Intelligence,30f);
            yield return WaitUntil(()=>frontier.Stage==FrontierStage.ClearSources,2f);
            Require(spawner.IsRecoveryPeriod,"No preparation window after intelligence");
            Require(frontier.Targets[0].TryDestroyByExplosion(frontier.Targets[0].Position,10f,10000f),"First demolition failed");
            yield return null;Require(!frontier.Uplink.IsAvailable,"Uplink unlocked before both targets");
            frontier.Targets[1].TryDestroyByExplosion(frontier.Targets[1].Position,10f,10000f);
            yield return WaitUntil(()=>frontier.Uplink.IsAvailable,2f);
            Require(frontier.Stage==FrontierStage.Upload && !frontier.Radar.IsComplete,"Optional station wrongly required");
            yield return Capture("UploadUnlocked");
            // Exercise real source-spawned roles under the existing producer/population gates.
            Set(spawner,"recoveryUntil",0f);Set(spawner,"nextWaveAllowed",0f);Set(spawner,"nextWaveTime",Time.time+10000f);
            Set(spawner,"nextSectorCheck",Time.time+10000f);spawner.enabled=true;
            yield return WaitUntil(()=>spawner.RequestObjectiveAssault(frontier.Uplink.Position),75f);
            for(int i=0;i<180;i++){foreach(var enemy in EnemyController.Active)if(enemy!=null)enemy.enabled=false;yield return null;}
            bool spewer=false,hunter=false;foreach(var enemy in EnemyController.Active){spewer|=enemy.Kind==EnemyKind.BileSpewer;hunter|=enemy.Kind==EnemyKind.Hunter;}
            Require(spewer && hunter && spawner.AliveEnemies<=spawner.MaxAlive,"Assault roles/population wrong");
            spawner.enabled=false;spawner.StopAllCoroutines();foreach(var enemy in EnemyController.Active.ToArray())Object.DestroyImmediate(enemy.gameObject);
            yield return Interact(frontier.Radar,22f);yield return WaitUntil(()=>frontier.RadarOnline,2f);
            Require(frontier.ExtractionDuration==70f,"Radar did not shorten extraction");
            Place(frontier.Uplink.InteractionPosition+Vector3.back*2f);interacting=true;
            yield return WaitUntil(()=>frontier.Uplink.IsActivated,6f);interacting=false;
            for(int i=0;i<90;i++)yield return null;
            float partial=frontier.Uplink.Progress;Require(partial>0 && !frontier.Uplink.IsComplete,"No partial upload");
            var music=context.Root.GetComponent<OperationMusic>();
            game.PauseGame();for(int i=0;i<8;i++)yield return null;
            Require(Mathf.Approximately(frontier.Uplink.Progress,partial) && music.Paused,"Pause advanced upload/music");
            game.ResumeGame();yield return null;
            game.Player.TakeDamage(10000f);Require(game.State==GameState.Defeat,"Death failed");game.RedeployPlayer();DisablePlayerInput();
            Require(game.Mission.Frontier==frontier && frontier.RadarOnline && frontier.Uplink.Progress>=partial && frontier.DestroyedTargets==2,"Redeploy erased operation");
            Place(frontier.Uplink.InteractionPosition+Vector3.back*2f);
            yield return WaitUntil(()=>game.Mission.Phase==MissionPhase.ExtractionCode,110f);
            Require(frontier.MainComplete && game.Player.Stratagem.ExtractionBeaconAvailable,"No extraction code");
            Vector3 beaconPoint=MissionBuilder.GetSurfacePoint(context.Terrain,130f,100f,0f);
            Place(beaconPoint+Vector3.right*3f);
            EagleAirstrikeBeacon beacon=EagleAirstrikeBeacon.Throw(context.Root,beaconPoint+Vector3.up*1.2f,Vector3.down,
                game.Player.Stratagem,context.Terrain,StratagemType.ExtractionBeacon);
            yield return WaitUntil(()=>game.Mission.Phase==MissionPhase.ExtractionReady,12f);
            Place(beacon.transform.position+Vector3.right*3f);
            Set(spawner,"waveInProgress",false);Set(spawner,"initialPopulation",false);
            Set(spawner,"recoveryUntil",0f);Set(spawner,"nextWaveAllowed",0f);spawner.enabled=true;
            interacting=true;for(int i=0;i<60;i++)yield return null;interacting=false;
            Require(game.State==GameState.Playing && frontier.ExtractionProgress>0 && !frontier.ExtractionArrived,"Extraction completed before defense");
            yield return WaitUntil(()=>frontier.ExtractionWaves>0 && spawner.AliveEnemies>0,15f);
            Require(frontier.ExtractionWaves>0 && frontier.ExtractionWaves<=3,"No bounded extraction assault");
            spawner.enabled=false;spawner.StopAllCoroutines();foreach(var enemy in EnemyController.Active.ToArray())Object.DestroyImmediate(enemy.gameObject);
            yield return Capture("ExtractionDefense");
            Place(beacon.transform.position+Vector3.right*50f);float progress=frontier.ExtractionProgress;
            for(int i=0;i<45;i++)yield return null;Require(Mathf.Approximately(progress,frontier.ExtractionProgress),"Outside radius advanced extraction");
            game.Player.TakeDamage(10000f);game.RedeployPlayer();DisablePlayerInput();
            Require(game.Mission.Phase==MissionPhase.ExtractionReady && Mathf.Approximately(progress,frontier.ExtractionProgress),"Extraction redeploy reset progress");
            Place(beacon.transform.position+Vector3.right*3f);
            yield return WaitUntil(()=>frontier.ExtractionArrived,80f);
            Require(game.State==GameState.Playing,"Arrival skipped boarding interaction");
            interacting=true;yield return WaitUntil(()=>game.State==GameState.Victory,8f);interacting=false;
            yield return Capture("Victory");
            game.ReturnToMenu();yield return null;yield return null;
            Require(frontier==null && music==null && MissionOperation.Active.Count==0 && EnemyController.Active.Count==0,"Mission cleanup leaked");
            Require(errors==0,"Runtime errors occurred "+errors);
            Debug.Log("FRONTIER_REAL_FRAME_PASS frames="+frames+" stationEntry=PASS phaseGate=PASS roles=PASS radar=PASS pause=PASS redeployUploadAndExtraction=PASS extractionRadius=PASS boarding=PASS cleanup=PASS");
            FrontierOperationValidation.Finish(true,"FRONTIER_OPERATION_PASS fullChain=PASS originalStereoMusic=PASS realFrameMission=PASS");
        }
    }
}
