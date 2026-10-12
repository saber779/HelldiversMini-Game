using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class OperationsCoverValidation
    {
        private const string Session="MiniHelldivers.OperationsCoverValidation";
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Session,true);Resume();EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        {if(SessionState.GetBool(Session,false)){EditorApplication.update-=Begin;EditorApplication.update+=Begin;}}
        private static void Begin()
        {
            if(!EditorApplication.isPlaying)return;GameManager game=Object.FindObjectOfType<GameManager>();if(game==null)return;
            EditorApplication.update-=Begin;new GameObject("Operations and cover checks").AddComponent<OperationsCoverDriver>().Initialize(game);
        }
        internal static void Finish(bool ok,string result)
        {SessionState.SetBool(Session,false);if(ok)Debug.Log(result);else Debug.LogError("OPERATIONS_COVER_FAIL "+result);EditorApplication.Exit(ok ? 0 : 1);}
    }
    internal sealed class OperationsCoverDriver : MonoBehaviour
    {
        private readonly List<Mesh> missionMeshes=new List<Mesh>();
        internal void Initialize(GameManager game){StartCoroutine(Guard(Check(game)));}
        private IEnumerator Guard(IEnumerator work)
        {
            while(true)
            {
                object step;try{if(!work.MoveNext())yield break;step=work.Current;}
                catch(Exception e){OperationsCoverValidation.Finish(false,e.ToString());yield break;}yield return step;
            }
        }
        private IEnumerator Check(GameManager game)
        {
            foreach(MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.SelectedMissionType=MissionType.Demolition;Start(game,faction);
                yield return null;yield return null;
                Require(game.Mission.Phase==MissionPhase.DestroyNests,"Default demolition was replaced");
                DestructibleCover cover=DestructibleCover.Active.Find(c=>c!=null && c.name.Contains("ConcreteBarrier"));
                if(cover==null)cover=DestructibleCover.Active.Find(c=>c!=null && c.name.Contains("SupplyCrate"));
                Require(cover!=null,"No destructible cover generated "+faction);
                BattlefieldSite site=cover.GetComponentInParent<BattlefieldSite>();
                MeshCollider collider=cover.GetComponent<MeshCollider>();Mesh source=BattlefieldArt.GetMesh(collider.name.Replace("Battlefield Collision ",""),1);
                int sourceTriangles=source.triangles.Length;
                int[] before=new int[3];for(int i=0;i<3;i++)before[i]=site.LodMeshes[i].triangles.Length;
                Bounds b=collider.bounds;Ray ray=new Ray(b.center+Vector3.right*(b.extents.x+3f),Vector3.left);
                EnemySpawner coverSpawner=game.Mission.GetComponent<EnemySpawner>();
                EnemyController sheltered=EnemyController.Spawn(game.Mission.transform,b.center+Vector3.right*4f,EnemyKind.Trooper,1f,.001f,coverSpawner);
                sheltered.enabled=false;
                Set(sheltered,"hasTacticalCover",true);Set(sheltered,"tacticalCoverObstacle",collider);
                Set(sheltered,"nextCombatNavigation",Time.time+10f);Set(sheltered,"detourTimer",10f);
                coverSpawner.InvalidateSpatialCache();
                bool hits=collider.Raycast(ray,out RaycastHit hit,b.size.x+6f);
                if(!hits){ray=new Ray(b.center+Vector3.up*(b.extents.y+3),Vector3.down);hits=collider.Raycast(ray,out hit,b.size.y+6);}
                Require(hits,"Cover has no actual projectile collision");
                var projectile=new GameObject("Cover bullet fixture").AddComponent<PlayerProjectile>();projectile.transform.SetParent(game.Mission.transform,false);
                Material mat=RuntimeAssets.GetMaterial("cover_test",Color.white);
                projectile.Build(mat,mat);WeaponSpec spec=game.Player.Weapon.CurrentSpec;spec.Damage=cover.Health+1;
                Vector3 origin=hit.point-ray.direction*.15f;
                projectile.Launch(game.Player,spec,WeaponType.PrimaryLiberator,origin,ray.direction,2f);projectile.Advance(.1f);
                Require(cover.IsDestroyed && !collider.enabled,"Physical bullet did not destroy cover collision");
                Require(!sheltered.HasTacticalCover && (float)Field(sheltered,"nextCombatNavigation")==0f
                    && (float)Field(sheltered,"detourTimer")==0f,"Destroyed shelter did not invalidate AI cover/navigation");
                Object.DestroyImmediate(sheltered.gameObject);
                int rebuilds=site.DamageMeshRebuildCount;
                yield return null;yield return null;
                Require(site.DamageMeshRebuildCount==rebuilds+1,"One destruction rebuilt its site repeatedly");
                for(int i=0;i<3;i++)Require(site.LodMeshes[i].triangles.Length<before[i],"LOD "+i+" kept invisible blocker visuals");
                Require(source.triangles.Length==sourceTriangles,"Destruction changed shared source asset");
                DestructibleCover other=DestructibleCover.Active.Find(c=>c!=null && c.GetComponentInParent<BattlefieldSite>()==site);
                if(other!=null)
                {
                    Require(!other.IsDestroyed && other.GetComponent<Collider>().enabled,"Neighbour cover disappeared");
                    DestructibleCover remote=DestructibleCover.Active.Find(c=>c!=null
                        && Vector3.Distance(c.GetComponent<Collider>().bounds.center,other.GetComponent<Collider>().bounds.center)>100f);
                    Require(remote!=null,"No distant cover fixture");float remoteHealth=remote.Health;
                    DestructibleCover.DamageBlast(game.Mission.GetComponent<EnemySpawner>().ProjectileRoot,other.GetComponent<Collider>().bounds.center,8f,3000f);
                    Require(other.IsDestroyed,"Blast did not destroy cover");
                    Require(!remote.IsDestroyed && Mathf.Approximately(remote.Health,remoteHealth),"Local blast damaged remote cover");
                    DestructibleCover[] simultaneous=DestructibleCover.Active.FindAll(c=>c!=null && c.GetComponentInParent<BattlefieldSite>()==site).ToArray();
                    int rebuilt=site.DamageMeshRebuildCount;
                    foreach(DestructibleCover c in simultaneous)c.TakeDamage(100000f,c.transform.position);
                    Require(site.DamageMeshRebuildCount==rebuilt,"Cover rebuild ran synchronously during blast");
                    yield return null;yield return null;
                    Require(site.DamageMeshRebuildCount==rebuilt+1,"Simultaneous damage did not coalesce to one site rebuild");
                }
                Require(game.Mission.GetComponentsInChildren<CoverDebris>().Length==1,"Debris is not mission bounded");
                foreach(EnvironmentMeshOwner owner in game.Mission.GetComponentsInChildren<EnvironmentMeshOwner>())missionMeshes.AddRange(owner.OwnedMeshes);
                Debug.Log("COVER_RUNTIME_PASS faction="+faction+" physicalBullet=PASS blast=PASS lods=3 sharedAssets=UNCHANGED neighbours=PASS");
                game.ReturnToMenu();yield return null;yield return null;
                Require(DestructibleCover.Active.Count==0,"Old mission cover remains damageable");
                foreach(Mesh mesh in missionMeshes)Require(mesh==null,"Destroyed mission leaked owned mesh");missionMeshes.Clear();

                foreach(MissionType type in new[]{MissionType.DataRecovery,MissionType.UplinkDefense,MissionType.SampleRecovery,MissionType.DroneEscort})
                {
                    game.SelectedMissionType=type;Start(game,faction);yield return null;yield return null;
                    MissionManager mission=game.Mission;MissionOperation[] objectives=mission.GetComponentsInChildren<MissionOperation>();
                    Require(mission.Type==type && mission.Phase==MissionPhase.FieldOperations && objectives.Length>0,"No actual field mission "+type);
                    NestObjective nest=mission.GetComponentInChildren<NestObjective>();
                    nest.TryDestroyByExplosion(nest.Position,60f,10000f);yield return null;
                    Require(mission.Phase==MissionPhase.FieldOperations,"Optional source demolition prematurely completed "+type);
                    for(int index=0;index<objectives.Length;index++)
                    {
                        MissionOperation op=objectives[index];Move(game.Player,op.Position+Vector3.back*2.2f);
                        if(type==MissionType.DataRecovery && index==0)
                        {
                            SupplyPod.Spawn(mission.transform,op.Position+Vector3.back*3f,game.Player.Stratagem);
                            SupplyPod pod=SupplyPod.Active[SupplyPod.Active.Count-1];
                            typeof(SupplyPod).GetMethod("Land",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(pod,null);
                            mission.TickInteractions(game.Player,.5f,true);
                            Require(pod.InteractionProgress>0f && op.Progress==0f,"E activated terminal while supplying");
                            float supplied=pod.InteractionProgress;
                            Move(game.Player,op.Position+Vector3.back*.9f);mission.TickInteractions(game.Player,.5f,true);
                            Require(op.Progress>0f && pod.InteractionProgress<supplied,"Terminal E also advanced supply");
                            Object.DestroyImmediate(pod.gameObject);
                            Debug.Log("MISSION_SINGLE_INTERACTION_PASS faction="+faction+" nearestTarget=PASS supplyAndTerminal=EXCLUSIVE");
                        }
                        mission.TickInteractions(game.Player,3.1f,true);Require(op.IsActivated,"E did not activate terminal");
                        if(type==MissionType.SampleRecovery)
                        {
                            op.Tick(game.Player,5f,true);
                            Require(op.CollectedSamples==0,"Sample collection advanced at terminal instead of sample node");
                            Move(game.Player,op.InteractionPosition+Vector3.back*1.5f);
                            mission.TickInteractions(game.Player,2.1f,true);
                            Require(op.CollectedSamples==1,"Actual E target arbitration did not collect first sample");
                        }
                        Move(game.Player,op.InteractionPosition+Vector3.back*1.5f);
                        Vector3 mapStart=op.MapPosition;
                        op.Tick(game.Player,1f,type!=MissionType.DroneEscort);float progress=op.Progress;
                        if(type==MissionType.DroneEscort)Require(Vector3.Distance(mapStart,op.MapPosition)>1f && !op.RequiresInteraction,"Escort did not move without E / update map marker");
                        if(index==0 && (type==MissionType.SampleRecovery || type==MissionType.DroneEscort))Capture(op,faction);
                        Move(game.Player,op.InteractionPosition+Vector3.forward*26f);op.Tick(game.Player,4f,true);
                        Require(Mathf.Approximately(progress,op.Progress),"Remote terminal upload advanced");
                        if(index==0)
                        {
                            game.Player.TakeDamage(100000f);Require(game.State==GameState.Defeat,"Player death fixture failed");
                            game.RedeployPlayer();Quiet(game);Require(game.Mission==mission && op.IsActivated && Mathf.Approximately(progress,op.Progress),"Redeployment reset field progress");
                        }
                        float maxDroneStep=0f;
                        for(int step=0;step<1600 && !op.IsComplete;step++)
                        {
                            Move(game.Player,op.InteractionPosition+Vector3.back*1.5f);
                            Vector3 beforeMove=op.MapPosition;mission.TickInteractions(game.Player,.1f,true);
                            if(type==MissionType.DroneEscort)
                            {
                                maxDroneStep=Mathf.Max(maxDroneStep,Vector3.Distance(beforeMove,op.MapPosition));
                                Require(MissionBuilder.GetWaterDepth(op.MapPosition)<=.25f,"Escort route crossed deep water");
                            }
                        }
                        if(type==MissionType.SampleRecovery)Require(op.CollectedSamples==3,"Survey skipped sample stages");
                        if(type==MissionType.DroneEscort)Require(op.EscortArrived && maxDroneStep<.4f,"Escort teleported or completed before arrival");
                        Require(op.IsComplete,"Mission task never finishes "+type);yield return null;
                    }
                    Require(mission.Phase==MissionPhase.ExtractionCode,"Finished mission did not unlock extraction "+type);
                    Require(mission.CompletedOperations==mission.OperationCount,"Objective count disagrees after redeploy");
                    Require(NestObjective.Active.Exists(n=>n!=null && !n.IsDestroyed),"Field mission removed all spawn sources");
                    Debug.Log("MISSION_VARIETY_PASS faction="+faction+" type="+type+" objectives="+objectives.Length+" interactions=PASS remotePause=PASS deathPersistence=PASS extraction=PASS sources=PASS");
                    game.ReturnToMenu();yield return null;yield return null;
                    Require(MissionOperation.Active.Count==0,"Old mission terminal remains on map");
                }
            }
            game.SelectedMissionType=MissionType.Demolition;
            OperationsCoverValidation.Finish(true,"OPERATIONS_COVER_PASS factions=2 types=5 cover=PASS coverAIInvalidation=PASS batchedDamage=PASS sampleStages=3 escortContinuous=PASS missionProgress=PASS cleanup=PASS");
        }
        private static void Start(GameManager game,MissionFaction faction)
        {game.StartMission(2,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,faction);Quiet(game);}
        private static void Quiet(GameManager game)
        {
            EnemySpawner spawner=game.Mission.GetComponent<EnemySpawner>();spawner.StopAllCoroutines();spawner.enabled=false;
            foreach(EnemyController enemy in Object.FindObjectsOfType<EnemyController>())Object.DestroyImmediate(enemy.gameObject);
            game.Player.enabled=false;game.Player.Weapon.enabled=false;game.Player.Stratagem.enabled=false;game.Hud.enabled=false;
        }
        private static void Move(PlayerController player,Vector3 point)
        {CharacterController cc=player.GetComponent<CharacterController>();cc.enabled=false;player.transform.position=point+Vector3.up*.15f;cc.enabled=true;Physics.SyncTransforms();}
        private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        private static object Field(object obj,string name){return obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(obj);}
        private static void Set(object obj,string name,object value){obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(obj,value);}
        private static void Capture(MissionOperation op,MissionFaction faction)
        {
            Camera camera=new GameObject("Mission review camera").AddComponent<Camera>();camera.enabled=false;
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();camera.fieldOfView=48f;camera.farClipPlane=100f;
            Vector3 focus=op.Type==MissionType.DroneEscort?op.transform.Find("Cargo Escort Drone").position:op.MapPosition+Vector3.up*.4f;
            camera.transform.position=focus+new Vector3(7f,5f,-9f);camera.transform.LookAt(focus);
            RenderTexture target=new RenderTexture(960,720,24);RenderTexture old=RenderTexture.active;
            Texture2D picture=new Texture2D(960,720,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                picture.ReadPixels(new Rect(0,0,960,720),0,0);picture.Apply();
                string directory=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Art","Missions","Previews"));
                Directory.CreateDirectory(directory);File.WriteAllBytes(Path.Combine(directory,faction+"_"+op.Type+".png"),picture.EncodeToPNG());
            }
            finally
            {RenderTexture.active=old;camera.targetTexture=null;Object.DestroyImmediate(picture);Object.DestroyImmediate(target);Object.DestroyImmediate(camera.gameObject);}
        }
    }
}
