using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class ArsenalExpansionValidation
    {
        private const string Key="MiniHelldivers.ArsenalExpansionValidation";
        public static void Run()
        {
            if(!Application.isBatchMode)
            {var view=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));view.Show();view.Focus();view.maximized=true;}
            RosterAssetImporter.Prepare();CombatAudioImporter.Prepare();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);Resume();EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod]private static void Resume()
        {if(SessionState.GetBool(Key,false)){EditorApplication.update-=Begin;EditorApplication.update+=Begin;}}
        private static void Begin()
        {if(!EditorApplication.isPlaying)return;var game=Object.FindObjectOfType<GameManager>();if(game==null)return;EditorApplication.update-=Begin;new GameObject("Arsenal verification").AddComponent<ArsenalValidationDriver>().Begin(game);}
        internal static void Finish(bool success,string text)
        {SessionState.SetBool(Key,false);if(success)Debug.Log(text);else Debug.LogError("ARSENAL_EXPANSION_FAIL "+text);EditorApplication.Exit(success?0:1);}
    }
    internal sealed class ArsenalValidationDriver:MonoBehaviour
    {
        private const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        private GameManager game;private PlayerController player;private Transform root;private Terrain terrain;
        private double started;private int errors;private string folder;
        private static readonly WeaponType[] Added={WeaponType.PrimaryBreaker,WeaponType.PrimarySlugger,WeaponType.PrimaryAdjudicator,WeaponType.PrimarySickle,WeaponType.PrimaryEruptor,WeaponType.TacticalStalwart,WeaponType.TacticalExpendableAT,WeaponType.TacticalSpear,WeaponType.TacticalQuasar,WeaponType.TacticalAirburstLauncher};
        private static readonly StratagemType[] Supports={StratagemType.EagleClusterBomb,StratagemType.EagleRocketPods,StratagemType.OrbitalAirburst,StratagemType.OrbitalGasStrike,StratagemType.OrbitalWalkingBarrage};
        internal void Begin(GameManager owner)
        {game=owner;started=EditorApplication.timeSinceStartup;Time.captureDeltaTime=1f/30f;folder=Path.GetFullPath("Art/ArsenalExpansion/Live");Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;StartCoroutine(Guard(Check()));}
        private void Log(string message,string stack,LogType type){if(type==LogType.Error || type==LogType.Exception)errors++;}
        private void OnDestroy(){Application.logMessageReceived-=Log;Time.captureDeltaTime=0;}
        private IEnumerator Guard(IEnumerator work)
        {
            while(true)
            {
                object value;try{Require(EditorApplication.timeSinceStartup-started<480,"Timed out");if(!work.MoveNext())yield break;value=work.Current;}
                catch(Exception e){ArsenalExpansionValidation.Finish(false,e.ToString());yield break;}
                if(value is IEnumerator nested)yield return Guard(nested);else yield return value;
            }
        }
        private static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        private static object Invoke(object owner,string method,params object[] args){return owner.GetType().GetMethod(method,Private).Invoke(owner,args);}
        private static void Set(object owner,string name,object value){owner.GetType().GetField(name,Private).SetValue(owner,value);}
        private static T Get<T>(object owner,string name){return (T)owner.GetType().GetField(name,Private).GetValue(owner);}
        private IEnumerator Capture(string name){for(int i=0;i<3;i++)yield return null;ScreenCapture.CaptureScreenshot(Path.Combine(folder,name+".png"));for(int i=0;i<3;i++)yield return null;}
        private void ClearEnemies(){foreach(var enemy in EnemyController.Active.ToArray())Object.DestroyImmediate(enemy.gameObject);}
        private IEnumerator Check()
        {
            Require(GameContent.PrimaryWeapons.Length==9 && GameContent.TacticalWeapons.Length==16 && SupportCatalog.Offensive.Length==11,"Roster count wrong");
            foreach(var type in Added)
            {
                var spec=GameContent.GetWeapon(type);Require(spec.Damage>0 && spec.FireInterval>0 && spec.MagazineSize>0,"Invalid spec "+type);
                Require(GameContent.GetWeaponSlot(type)==(type<=WeaponType.PrimaryEruptor ? WeaponSlot.Primary : WeaponSlot.Tactical),"Wrong slot "+type);
                var clip=Resources.Load<AudioClip>("Audio/Combat/weapon_"+type);Require(clip!=null && clip.channels==1,"Missing sound "+type);
            }
            foreach(var model in new[]{"SupportAircraft","SupportBomb"})Require(Resources.Load<GameObject>("Support/"+model)!=null,"Missing support mesh");
            var sequences=new List<KeyCode[]>();
            foreach(var type in SupportCatalog.Offensive)sequences.Add(SupportCatalog.Sequence(type));
            foreach(var type in GameContent.TacticalWeapons)
            {
                var list=new List<KeyCode[]>(sequences){GameContent.GetTacticalSequence(type)};
                for(int a=0;a<list.Count;a++)for(int b=a+1;b<list.Count;b++)
                {bool prefix=true;for(int k=0;k<Mathf.Min(list[a].Length,list[b].Length);k++)prefix&=list[a][k]==list[b][k];Require(!prefix,"Full command prefix collision "+type);}
            }
            game.OpenMissionSelection();game.OpenDeploymentMap();game.SelectRandomLandingPoint();game.OpenLoadoutMenu();
            var scroll=Get<Vector2[]>(game.Hud,"weaponScroll");
            for(int part=0;part<3;part++)
            {Set(game.Hud,"loadoutPage",0);scroll[0]=new Vector2(0,part*440);yield return Capture("PrimaryScroll"+(part+1));}
            Set(game.Hud,"loadoutPage",1);scroll[2]=new Vector2(0,440);yield return Capture("TacticalScroll");
            Set(game.Hud,"loadoutPage",2);Set(game.Hud,"supportScroll",new Vector2(0,440));yield return Capture("SupportScroll");
            game.StartMission(3,WeaponType.PrimaryAdjudicator,WeaponType.SecondaryPeacemaker,WeaponType.TacticalSpear,MissionFaction.Terminids);
            player=game.Player;root=player.transform.parent;terrain=Object.FindObjectOfType<Terrain>();
            var spawner=Object.FindObjectOfType<EnemySpawner>();spawner.enabled=false;spawner.StopAllCoroutines();ClearEnemies();
            player.enabled=false;player.Weapon.enabled=false;player.Stratagem.enabled=false;game.Mission.enabled=false;
            ArtRosterValidation.Validate(game);ClearEnemies();
            var models=Get<GameObject[]>(player.Weapon,"weaponModels");
            foreach(WeaponType type in Enum.GetValues(typeof(WeaponType)))
            {
                var lod=models[(int)type].GetComponent<LODGroup>();Require(lod!=null && lod.lodCount==2,"Missing weapon LOD "+type);
                var levels=lod.GetLODs();int high=0,low=0;
                foreach(var renderer in levels[0].renderers)high+=renderer.GetComponent<MeshFilter>().sharedMesh.triangles.Length;
                foreach(var renderer in levels[1].renderers)low+=renderer.GetComponent<MeshFilter>().sharedMesh.triangles.Length;
                Require(low<high*.7f,"Ineffective weapon LOD "+type);
                foreach(var filter in models[(int)type].GetComponentsInChildren<MeshFilter>(true))
                    foreach(var vertex in filter.sharedMesh.vertices)Require(!float.IsNaN(vertex.x) && !float.IsInfinity(vertex.y),"Invalid weapon mesh");
            }
            // Isolate actual shots above the map to avoid unrelated terrain/covers.
            var capsule=player.GetComponent<CharacterController>();capsule.enabled=false;player.transform.position=new Vector3(1100,80,1100);capsule.enabled=true;
            player.Camera.transform.SetPositionAndRotation(player.transform.position+Vector3.up*2-Vector3.forward*3,Quaternion.identity);
            var weapon=player.Weapon;weapon.UnlockTacticalWeapon();
            foreach(var type in Added)
            {
                weapon.SetWeapon(type,true);int ammo=weapon.MagazineAmmo;
                if(type==WeaponType.TacticalSpear)
                {
                    ClearEnemies();Invoke(weapon,"Fire");Require(weapon.MagazineAmmo==ammo,"Spear fired without lock");
                    Vector3 targetPoint=player.Camera.transform.position+player.Camera.transform.forward*45-Vector3.up*.8f;
                    var heavy=EnemyController.Spawn(root,targetPoint,EnemyKind.Charger,1,1,spawner);heavy.enabled=false;Physics.SyncTransforms();
                    Require(ArsenalExpansion.LockTarget(player.Camera.transform.position,player.Camera.transform.forward)==heavy,"Spear cannot lock visible armour");
                }
                if(type==WeaponType.TacticalQuasar)
                {
                    Set(weapon,"nextFireTime",0f);Require(!weapon.AdvanceCharge(true,.6f) && weapon.MagazineAmmo==ammo,"Quasar fired during partial charge");
                    Require(!weapon.AdvanceCharge(false,.1f) && weapon.ChargeProgress==0f,"Release did not cancel charge");
                    Require(weapon.AdvanceCharge(true,1.41f),"Quasar full charge never ready");
                }
                Invoke(weapon,"Fire");Require(weapon.MagazineAmmo==ammo-1,"Actual fire did not consume one round "+type);
                Require(weapon.LastProjectile!=null,"Added weapon skipped physical projectile "+type);
                Require(Vector3.Angle(weapon.LastShotTarget-weapon.LastShotOrigin,weapon.LastShotDirection)<.1f,"Shot missed reticle direction "+type);
                if(type==WeaponType.TacticalSpear)
                {
                    var bullet=weapon.LastProjectile;float before=bullet.Travelled;
                    EnemyController.Active[0].transform.position+=Vector3.right*8f;
                    bullet.Advance(.1f);
                    Require(bullet.Travelled>before && bullet.Flying && bullet.transform.forward.x>.05f,"Guided projectile did not follow moving target");
                }
                foreach(var bullet in root.GetComponentsInChildren<PlayerProjectile>(true))bullet.Stop();ClearEnemies();
                if(GameContent.GetWeapon(type).ReserveAmmo>0)
                {
                    Invoke(weapon,"TryReload");Require(weapon.IsReloading,"No reload "+type);
                    float limit=Time.time+GameContent.GetWeapon(type).ReloadTime+1;
                    while(weapon.IsReloading){Require(Time.time<limit,"Reload stuck "+type);yield return null;}
                    Require(weapon.MagazineAmmo==GameContent.GetWeapon(type).MagazineSize,"Reload wrong ammo "+type);
                }
                Debug.Log("ARSENAL_ACTUAL_SHOT_PASS "+type);
            }
            foreach(var type in Added)
            {
                if(GameContent.GetWeaponSlot(type)!=WeaponSlot.Tactical)continue;
                Get<WeaponType[]>(weapon,"equippedTypes")[2]=type;weapon.SetWeapon(type,true);
                Get<int[]>(weapon,"magazines")[(int)type]=0;
                TacticalWeaponPod.Spawn(root,MissionBuilder.GetSurfacePoint(terrain,130,100,.5f),player.Stratagem);
                var pod=TacticalWeaponPod.Active[TacticalWeaponPod.Active.Count-1];float limit=Time.time+10f;
                while(!pod.IsLanded){Require(Time.time<limit,"Tactical pod did not land");yield return null;}
                pod.TickInteraction(1.5f,true,player);
                Require(weapon.MagazineAmmo==GameContent.GetWeapon(type).MagazineSize && weapon.CurrentSlot==WeaponSlot.Tactical,"Recalled pod gave empty or wrong-slot weapon "+type);
                Object.DestroyImmediate(pod.gameObject);
            }
            // Actual fuse detonation must damage an enemy without a collision.
            var victim=EnemyController.Spawn(root,new Vector3(1150,82,1104),EnemyKind.Warrior,1,1,spawner);victim.enabled=false;
            float health=victim.HealthNormalized;
            var air=ShootingEffects.Get(root).Fire(player,GameContent.GetWeapon(WeaponType.TacticalAirburstLauncher),WeaponType.TacticalAirburstLauncher,new Vector3(1118,82,1100),Vector3.right,150);
            air.Advance(.5f);Require(!air.Flying && (victim.IsDead || victim.HealthNormalized<health),"Airburst fuse did not damage enemy");ClearEnemies();
            // Use real falling payloads and real objective destruction for each new support.
            Vector3 center=MissionBuilder.GetSurfacePoint(terrain,130,100,0);
            foreach(var type in Supports)
            {
                var target=NestObjective.Create(root,center,98,MissionFaction.Terminids);
                yield return SupportStrike.Execute(type,root,center,Vector3.forward,terrain);
                for(int i=0;i<45;i++)yield return null;
                Require(target==null || target.IsDestroyed,"Support cannot demolish nest "+type);
                if(type==StratagemType.OrbitalGasStrike)
                {
                    var hazard=root.GetComponentInChildren<AreaHazard>();Require(hazard!=null && hazard.GetComponent<ParticleSystem>()!=null,"Gas omitted bounded cloud");
                    var gasVictim=EnemyController.Spawn(root,center,EnemyKind.Warrior,1,1,spawner);gasVictim.enabled=false;
                    health=gasVictim.HealthNormalized;for(int i=0;i<40;i++)yield return null;
                    Require(gasVictim.IsDead || gasVictim.HealthNormalized<health,"Gas has no ongoing damage");ClearEnemies();
                }
                if(target!=null)Object.DestroyImmediate(target.gameObject);Debug.Log("ARSENAL_SUPPORT_PAYLOAD_PASS "+type);
            }
            weapon.SetWeapon(WeaponType.TacticalQuasar,true);Invoke(player,"LateUpdate");yield return Capture("QuasarInGame");
            game.ReturnToMenu();yield return null;yield return null;
            Require(EnemyController.Active.Count==0 && TacticalWeaponPod.Active.Count==0,"Cleanup leaked actors");
            Require(errors==0,"Runtime errors "+errors);
            ArsenalExpansionValidation.Finish(true,"ARSENAL_EXPANSION_PASS primary=9 tactical=16 supports=11 importedWeapons=29 lod=PASS commands=PASS actualFireReload=PASS quasarCharge=PASS spearLockAndGuidance=PASS airburst=PASS actualTacticalPodsAndRefill=PASS supportDemolition=PASS gas=PASS cleanup=PASS");
        }
    }
}
