using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Profiling;
using Debug=UnityEngine.Debug;
using Object=UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class CombatBalanceValidation
    {
        private const string Key="MiniHelldivers.CombatBalance";
        public static void Run()
        {EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);Resume();EditorApplication.isPlaying=true;}
        [InitializeOnLoadMethod] private static void Resume()
        {if(SessionState.GetBool(Key,false)) {EditorApplication.update-=Begin;EditorApplication.update+=Begin;}}
        private static void Begin()
        {
            if(!EditorApplication.isPlaying) return;
            var game=Object.FindObjectOfType<GameManager>();if(game==null) return;
            EditorApplication.update-=Begin;game.gameObject.AddComponent<CombatBalanceDriver>().Initialize(game);
        }
        internal static void Finish(bool ok,string result)
        {SessionState.SetBool(Key,false);if(ok) Debug.Log(result);else Debug.LogError(result);EditorApplication.Exit(ok ? 0 : 1);}
    }
    internal sealed class CombatBalanceDriver : MonoBehaviour
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private GameManager game;
        internal void Initialize(GameManager manager) {game=manager;StartCoroutine(Guard(Check()));}
        private IEnumerator Guard(IEnumerator check)
        {
            while(true)
            {
                object step;try {if(!check.MoveNext()) yield break;step=check.Current;}
                catch(Exception e) {CombatBalanceValidation.Finish(false,"COMBAT_BALANCE_FAIL "+e);yield break;}
                if(step is IEnumerator nested) yield return Guard(nested);else yield return step;
            }
        }
        private static void Require(bool ok,string error) {if(!ok) throw new InvalidOperationException(error);}
        private static object Get(object obj,string field) {return obj.GetType().GetField(field,Private).GetValue(obj);}
        private static void Set(object obj,string field,object value) {obj.GetType().GetField(field,Private).SetValue(obj,value);}
        private static object Invoke(object obj,string method,params object[] args) {return obj.GetType().GetMethod(method,Private).Invoke(obj,args);}
        private static void KillAll() {foreach(var enemy in EnemyController.Active.ToArray()) if(enemy!=null) Object.DestroyImmediate(enemy.gameObject);}
        private IEnumerator Check()
        {
            Time.captureDeltaTime=1f/60f;Application.targetFrameRate=-1;QualitySettings.vSyncCount=0;
            foreach(MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.SelectedSupports.Clear();
                game.SelectedSupports.AddRange(faction==MissionFaction.Terminids
                    ? new[]{StratagemType.EagleAirstrike,StratagemType.Eagle500Kg,StratagemType.EagleStrafingRun,StratagemType.EagleNapalm}
                    : new[]{StratagemType.EagleAirstrike,StratagemType.Eagle500Kg,StratagemType.OrbitalPrecision,StratagemType.OrbitalBarrage});
                game.StartMissionAsync(5,game.SelectedPrimary,game.SelectedSecondary,WeaponType.TacticalRecoillessRifle,faction);
                while(game.State==GameState.Deploying) yield return null;
                Require(game.State==GameState.Playing,"Deployment failed");
                EnemySpawner spawner=Object.FindObjectOfType<EnemySpawner>();spawner.StopAllCoroutines();spawner.enabled=false;
                Set(spawner,"initialPopulation",false);KillAll();
                ValidateAcquisition(spawner);
                yield return ValidatePopulationSlots(spawner);
                KillAll();
                if(faction==MissionFaction.Terminids) yield return ValidateHandThrows();
                yield return ValidateSupports(spawner);
                yield return ValidateRocketDemolition(spawner);
                yield return ValidateDestroyedSpawnSources(spawner);
                ValidateWeaponsAndHud();
                yield return ValidateCrowd(spawner);
                game.ReturnToMenu();yield return null;yield return null;
                Require(EnemySkeletalAnimation.LiveGraphCount==0,"Mission leaked enemy animation graphs");
            }
            game.SelectedSupports.Clear();game.SelectedSupports.AddRange(new[]{StratagemType.EagleAirstrike,StratagemType.Eagle500Kg,
                StratagemType.OrbitalPrecision,StratagemType.OrbitalBarrage});
            CombatBalanceValidation.Finish(true,"COMBAT_BALANCE_PASS populationSlots=SHARED_AND_BOUNDED handRelease=REAL_FRAMES supportTypes=6 tacticalSlot=3 crowd=LIVE cleanup=PASS");
        }
        private IEnumerator ValidatePopulationSlots(EnemySpawner spawner)
        {
            int previous=0;
            for(int level=1;level<=5;level++)
            {
                int cap=EnemySpawner.PopulationLimit(spawner.Faction,level);
                Require(cap>previous,"Difficulty does not increase population capacity");previous=cap;
            }
            var sources=Object.FindObjectsOfType<NestObjective>();
            EnemyKind kind=spawner.Faction==MissionFaction.Terminids ? EnemyKind.Scavenger : EnemyKind.Trooper;
            // Seed existing survivors, then exercise the real shared spawn entry point.
            for(int i=0;i<spawner.MaxAlive-3;i++)
            {
                var enemy=EnemyController.Spawn(game.Player.transform.parent,sources[i%sources.Length].Position,kind,1f,1f,spawner);
                enemy.enabled=false;
                foreach(var collider in enemy.GetComponentsInChildren<Collider>()) collider.enabled=false;
            }
            Require(spawner.TryBeginReinforcementWave(),"Vacant population slots rejected");
            Require(!spawner.TryBeginReinforcementWave(),"Concurrent producers were not serialized");
            int successes=0;
            for(int attempt=0;attempt<100 && successes<3;attempt++)
                if(spawner.SpawnFromObjective(sources[attempt%sources.Length],kind))
                {successes++;EnemyController.Active[EnemyController.Active.Count-1].enabled=false;}
            Require(successes==3 && spawner.SpawnSlotsAvailable==0,"Could not fill shared population capacity");
            Invoke(spawner,"FinishReinforcementWave");Set(spawner,"nextWaveAllowed",0f);
            Require(!spawner.TryBeginReinforcementWave() && !spawner.ReserveReinforcementCall(EnemyController.Active[0]),"Full map permits another producer");
            int full=spawner.AliveEnemies;
            Invoke(spawner,"ReplenishWorldPatrol");Require(spawner.AliveEnemies==full,"Patrol bypassed shared cap");
            Set(spawner,"initialPopulation",true);
            Require(!spawner.SpawnFromObjective(sources[0],kind),"Initial generation bypassed shared cap");
            Set(spawner,"initialPopulation",false);
            bool playerEnabled=game.Player.enabled;game.Player.enabled=false;
            float saved=Time.captureDeltaTime;Time.captureDeltaTime=1f;
            for(int i=0;i<301;i++) yield return null;
            Time.captureDeltaTime=saved;
            yield return null;
            game.Player.enabled=playerEnabled;
            Require(spawner.SpawnedInWindow==0 && spawner.AliveEnemies==full && !spawner.TryBeginReinforcementWave(),"Five-minute expiry added capacity on top of survivors");
            EnemyController.Active[0].TakeDamage(100000f,EnemyController.Active[0].Position,Vector3.forward,ArmorClass.Heavy);
            Require(spawner.SpawnSlotsAvailable==1 && spawner.TryBeginReinforcementWave(),"One death fails to free one slot while others survive");
            bool replaced=false;
            foreach(var source in sources) if(spawner.SpawnFromObjective(source,kind)) {replaced=true;break;}
            Require(replaced && spawner.AliveEnemies==full && !spawner.SpawnFromObjective(sources[0],kind),"One death allowed more/less than one replacement");
            Invoke(spawner,"FinishReinforcementWave");
            // A called breach/factory squad has many requested members, but only one vacant slot.
            EnemyController caller=EnemyController.Active.Find(e=>e!=null && !e.IsDead);
            EnemyController victim=EnemyController.Active.Find(e=>e!=caller && e!=null && !e.IsDead);
            victim.TakeDamage(100000f,victim.Position,Vector3.forward,ArmorClass.Heavy);
            Set(spawner,"nextWaveAllowed",0f);Set(spawner,"nextCallTime",0f);
            Require(spawner.ReserveReinforcementCall(caller) && spawner.CompleteReinforcementCall(caller),"Surviving population blocks a valid replacement call");
            float deadline=Time.time+20f;
            while((bool)Get(spawner,"waveInProgress") && Time.time<deadline) yield return null;
            Require(spawner.AliveEnemies==full && spawner.SpawnSlotsAvailable==0,"Called squad failed to fill exactly one vacant slot");
            Debug.Log("POPULATION_SLOTS_PASS faction="+spawner.Faction+" totalCap="+spawner.MaxAlive+" windowSeconds=300 difficulty=MONOTONIC oneDeathOneReplacement=PASS survivingPopulation=KEPT allProducers=SHARED rollover=NO_OVERFILL");
        }
        private void ValidateAcquisition(EnemySpawner spawner)
        {
            PlayerController player=game.Player;
            CharacterController capsule=player.GetComponent<CharacterController>();
            Vector3 saved=player.transform.position;
            GameObject cover=null;
            EnemyController enemy=null;
            try
            {
                capsule.enabled=false;player.transform.position=new Vector3(1200f,40f,1200f);capsule.enabled=true;
                EnemyKind[] kinds=spawner.Faction==MissionFaction.Terminids
                    ? new[]{EnemyKind.Scavenger,EnemyKind.Titan,EnemyKind.BileSpewer}
                    : new[]{EnemyKind.Berserker,EnemyKind.Hulk,EnemyKind.Trooper};
                foreach(EnemyKind kind in kinds)
                {
                    enemy=EnemyController.Spawn(player.transform.parent,player.transform.position+Vector3.forward*70f,kind,1f,1f,spawner);
                    enemy.enabled=false;Set(enemy,"nextCallAttempt",Time.time+1000f);
                    float acquire=(float)Get(enemy,"targetAcquireRange");
                    Require(acquire>=41f && acquire<=58f,"Acquisition radius outside intended balance: "+kind);
                    enemy.transform.position=player.transform.position+Vector3.forward*(acquire-1f);
                    enemy.transform.rotation=Quaternion.Euler(0f,180f,0f);
                    Physics.SyncTransforms();Set(enemy,"nextSightTime",0f);Invoke(enemy,"Update");
                    Require(enemy.IsInCombat,"Clear player inside new acquisition distance was ignored: "+kind);
                    cover=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cover.transform.position=Vector3.Lerp(enemy.Position,player.transform.position,.5f)+Vector3.up*2f;
                    cover.transform.localScale=new Vector3(8f,8f,.5f);
                    Set(enemy,"hasTarget",false);Set(enemy,"nextSightTime",0f);Physics.SyncTransforms();Invoke(enemy,"Update");
                    Require(!enemy.IsInCombat,"Enemy acquired through an opaque wall: "+kind);
                    Object.DestroyImmediate(cover);cover=null;
                    enemy.transform.position=player.transform.position+Vector3.forward*(acquire+16f);
                    Set(enemy,"hasTarget",true);Set(enemy,"nextSightTime",0f);Physics.SyncTransforms();Invoke(enemy,"Update");
                    Require(!enemy.IsInCombat,"Enemy retained player beyond disengagement radius: "+kind);
                    Object.DestroyImmediate(enemy.gameObject);enemy=null;
                }
                Debug.Log("ENEMY_ACQUISITION_PASS faction="+spawner.Faction+" types=3 clearSight=LONGER occlusion=KEPT disengagement=PASS");
            }
            finally
            {
                if(cover!=null) Object.DestroyImmediate(cover);
                if(enemy!=null) Object.DestroyImmediate(enemy.gameObject);
                capsule.enabled=false;player.transform.position=saved;capsule.enabled=true;
            }
        }
        private IEnumerator ValidateHandThrows()
        {
            PlayerController player=game.Player;player.Weapon.enabled=false;player.Stratagem.enabled=false;
            WeaponSystem weapon=player.Weapon;
            var seen=new HashSet<string>();
            for(int type=0;type<4;type++)
            {
                if(!weapon.GrenadeEquipped) Invoke(weapon,"ToggleGrenade");
                while((int)weapon.SelectedThrowable!=type) Invoke(weapon,"ToggleGrenade");
                string label=WeaponSystem.GetThrowableDisplayName(weapon.SelectedThrowable);seen.Add(label);
                Transform held=((GameObject)Get(weapon,"grenadeModel")).transform;
                int count=weapon.GrenadeCount;
                foreach(var grenade in Object.FindObjectsOfType<GrenadeProjectile>()) Object.DestroyImmediate(grenade.gameObject);
                Invoke(weapon,"ThrowGrenade");
                Require(player.IsHandThrowing && weapon.GrenadeCount==count && Object.FindObjectsOfType<GrenadeProjectile>().Length==0,"Grenade spawned before arm swing");
                for(int i=0;i<12;i++) yield return null;
                Require(weapon.GrenadeCount==count,"Grenade released before hand reaches forward");
                GrenadeProjectile thrown=null;
                for(int i=0;i<18 && thrown==null;i++) {yield return null;thrown=Object.FindObjectOfType<GrenadeProjectile>();}
                Require(thrown!=null && weapon.GrenadeCount==count-1,"Hand gesture failed to release a grenade");
                Require(Vector3.Distance(thrown.transform.position,held.position)<.5f,"Grenade appeared away from hand");
                Require((ThrowableType)Get(thrown,"throwableType")== (ThrowableType)type,"Grenade type changed during windup");
                Require(thrown.GetComponent<Rigidbody>().velocity.magnitude>10f,"Grenade has no physical launch");
                Object.DestroyImmediate(thrown.gameObject);
                while(player.IsHandThrowing) yield return null;
            }
            Require(seen.Count==4,"HUD hand grenades have duplicate/wrong names");
            weapon.SetWeapon(WeaponType.PrimaryLiberator,true);
            StratagemSystem support=player.Stratagem;
            foreach(var key in new[]{KeyCode.DownArrow,KeyCode.DownArrow,KeyCode.UpArrow,KeyCode.UpArrow}) support.EnterDirection(key);
            Transform beacon=((GameObject)Get(support,"heldBeacon")).transform;
            Invoke(support,"ThrowBeacon");Require(support.BeaconEquipped,"Beacon released before arm gesture");
            EagleAirstrikeBeacon thrownBeacon=null;
            for(int i=0;i<30 && thrownBeacon==null;i++) {yield return null;thrownBeacon=(EagleAirstrikeBeacon)Get(support,"activeBeacon");}
            Require(thrownBeacon!=null && thrownBeacon.PayloadType==StratagemType.SupplyPod && Vector3.Distance(thrownBeacon.transform.position,beacon.position)<.6f,"Beacon does not leave the hand");
            Object.DestroyImmediate(thrownBeacon.gameObject);Set(support,"activeBeacon",null);
            while(player.IsHandThrowing) yield return null;
            Debug.Log("HAND_THROW_PASS grenadeTypes=4 HUD=FOUR_DISTINCT delayedRelease=.27s physicalOrigin=HAND physicalVelocity=PASS beacon=HAND authoredThrow=PASS");
        }
        private IEnumerator ValidateSupports(EnemySpawner spawner)
        {
            PlayerController player=game.Player;player.Weapon.enabled=false;player.Stratagem.enabled=false;
            StratagemSystem support=player.Stratagem;
            foreach(StratagemType type in game.SelectedSupports)
            {
                ((List<KeyCode>)Get(support,"enteredDirections")).Clear();
                foreach(var key in SupportCatalog.Sequence(type)) support.EnterDirection(key);
                Require(support.BeaconEquipped && support.CurrentStratagem==type,"Shared-prefix support code misselected: "+type);
                typeof(StratagemSystem).GetProperty("BeaconEquipped").SetValue(support,false);
                player.SetStratagemEquipped(false);player.Weapon.SetStratagemMode(false);
                ((GameObject)Get(support,"heldBeacon")).SetActive(false);
                var nest=Array.Find(Object.FindObjectsOfType<NestObjective>(),n=>!n.IsDestroyed);
                Require(nest!=null,"No intact objective left for support fixture");
                Vector3 point=nest.Position;point.y=MissionBuilder.GetSurfaceHeight(spawner.Terrain,point.x,point.z)+.2f;
                bool antiArmor=type!=StratagemType.EagleStrafingRun && type!=StratagemType.EagleNapalm;
                var enemy=EnemyController.Spawn(player.transform.parent,point+Vector3.right*1.5f,
                    spawner.Faction==MissionFaction.Terminids ? (antiArmor ? EnemyKind.Charger : EnemyKind.Warrior)
                    : (antiArmor ? EnemyKind.Devastator : EnemyKind.Trooper),1f,1f,spawner);enemy.enabled=false;
                if(type==StratagemType.EagleAirstrike) {EagleBomb.Spawn(player.transform.parent,point);yield return new WaitForSeconds(1.4f);}
                else yield return SupportStrike.Execute(type,player.transform.parent,point,Vector3.forward,spawner.Terrain);
                Require((nest==null || nest.IsDestroyed) && (enemy==null || enemy.IsDead),"Support failed: "+type+" nestDestroyed="+(nest==null || nest.IsDestroyed)+" enemyDead="+(enemy==null || enemy.IsDead));
                if(type==StratagemType.EagleNapalm) Require(Object.FindObjectOfType<AreaHazard>()!=null,"Napalm leaves no fire");
                Debug.Log("SUPPORT_PAYLOAD_PASS type="+type+" code=PASS nest=DESTROYED target="+(antiArmor ? "ARMORED" : "INFANTRY")+" targetDestroyed=PASS");
                if(nest!=null) Object.DestroyImmediate(nest.gameObject);
            }
            KillAll();
        }
        private void ValidateWeaponsAndHud()
        {
            WeaponSystem weapon=game.Player.Weapon;weapon.UnlockTacticalWeapon();
            foreach(var type in GameContent.TacticalWeapons)
            {
                weapon.SetWeapon(type,true);Require(weapon.CurrentSlot==WeaponSlot.Tactical,"Support weapon assigned outside slot 3: "+type);
                Require(GameContent.GetWeaponSlot(type)==WeaponSlot.Tactical,"Weapon selection has wrong slot");
                var models=(GameObject[])Get(weapon,"weaponModels");Require(models[(int)type].name.StartsWith("Blender "),"New weapon lacks Blender geometry");
            }
            Require(GameContent.TacticalWeapons.Length==16,"Missing support weapons");
            ArtRosterValidation.Validate(game);
            Debug.Log("SUPPORT_WEAPONS_PASS tacticalCount="+GameContent.TacticalWeapons.Length+" allSlot3=PASS AMRAndRailgun=KEPT importedModels=PASS");
        }
        private IEnumerator ValidateRocketDemolition(EnemySpawner spawner)
        {
            ShootingEffects effects=ShootingEffects.Get(game.Player.transform.parent);
            foreach(var type in new[]{WeaponType.TacticalRecoillessRifle,WeaponType.TacticalCommando})
            {
                NestObjective nest=Array.Find(Object.FindObjectsOfType<NestObjective>(),n=>!n.IsDestroyed);
                Require(nest!=null,"No demolition target available");
                Vector3 target=nest.InteractionPosition;
                PlayerProjectile rocket=effects.Fire(game.Player,GameContent.GetWeapon(type),type,target+Vector3.up*18f,Vector3.down,30f);
                Require(!nest.IsDestroyed,"Rocket applies damage before travelling");
                for(int frame=0;frame<60 && rocket.Flying;frame++) yield return null;
                Require(!rocket.Flying && (nest==null || nest.IsDestroyed),"Rocket impact did not demolish target: "+type);
                Debug.Log("ROCKET_DEMOLITION_PASS faction="+spawner.Faction+" weapon="+type+" flight=REAL_FRAMES impact=DESTROYS_TARGET");
            }
        }
        private IEnumerator ValidateDestroyedSpawnSources(EnemySpawner spawner)
        {
            NestObjective source=Array.Find(Object.FindObjectsOfType<NestObjective>(),n=>!n.IsDestroyed);
            Require(source!=null,"No source left for pending-call fixture");
            EnemyKind kind=spawner.Faction==MissionFaction.Terminids ? EnemyKind.PheromoneCaller : EnemyKind.Trooper;
            Vector3 position=(Vector3)Invoke(spawner,"FindValidSpawnPosition",source.SpawnPosition+Vector3.right*30f,kind);
            Require(!float.IsNaN(position.x),"Cannot place pending-call fixture");
            var caller=EnemyController.Spawn(game.Player.transform.parent,position,kind,1f,1f,spawner);caller.enabled=false;
            Set(spawner,"nextWaveAllowed",0f);Set(spawner,"nextCallTime",0f);
            Require(spawner.ReserveReinforcementCall(caller) && spawner.CompleteReinforcementCall(caller),"Pending call was rejected");
            int before=spawner.AliveEnemies;
            foreach(var nest in Object.FindObjectsOfType<NestObjective>())
                if(!nest.IsDestroyed) nest.TryDestroyByExplosion(nest.InteractionPosition,30f,2000f);
            Require(spawner.ActiveSpawnSources==0,"Fixture did not destroy all sources");
            float deadline=Time.time+20f;
            while((bool)Get(spawner,"waveInProgress") && Time.time<deadline) yield return null;
            Require(spawner.AliveEnemies==before,"Pending call spawned after all sources were destroyed");
            KillAll();
            Debug.Log("SPAWN_SOURCE_CLEANUP_PASS faction="+spawner.Faction+" pendingCall=STOPPED_AFTER_SOURCE_DESTRUCTION");
        }
        private IEnumerator ValidateCrowd(EnemySpawner spawner)
        {
            KillAll();game.Player.enabled=false;
            var crowd=new List<EnemyController>();var start=new List<Vector3>();var evaluations=new List<int>();
            int count=spawner.MaxAlive;
            for(int i=0;i<count;i++)
            {
                float x=-300f+(i%15)*28f,z=190f+(i/15)*12f;
                var enemy=EnemyController.Spawn(game.Player.transform.parent,new Vector3(x,MissionBuilder.GetSurfaceHeight(spawner.Terrain,x,z)+.15f,z),
                    spawner.Faction==MissionFaction.Terminids ? EnemyKind.Scavenger : EnemyKind.Trooper,1f,1f,spawner);
                enemy.AssignPatrol(new[]{enemy.Position+Vector3.forward*10f,enemy.Position-Vector3.forward*10f},0);
                crowd.Add(enemy);start.Add(enemy.Position);evaluations.Add(enemy.AnimationRig.AnimationEvaluationCount);
                if(i%12==0) yield return null;
            }
            var nearby=new List<EnemyController>();var watch=new Stopwatch();long gridTicks=0,fullTicks=0;int scans=0,allScans=0;
            for(int frame=0;frame<120;frame++)
            {
                yield return null;
                watch.Restart();foreach(var enemy in crowd) {spawner.GetNeighbours(enemy.Position,nearby);scans+=nearby.Count;}watch.Stop();gridTicks+=watch.ElapsedTicks;
                watch.Restart();foreach(var enemy in crowd) foreach(var other in crowd) {if((enemy.Position-other.Position).sqrMagnitude<144f) allScans++;}watch.Stop();fullTicks+=watch.ElapsedTicks;
                if(Application.isBatchMode) game.Player.Camera.Render();
            }
            int moved=0,animationFrames=0;
            for(int i=0;i<count;i++) {if(Vector3.Distance(start[i],crowd[i].Position)>.1f) moved++;animationFrames+=crowd[i].AnimationRig.AnimationEvaluationCount-evaluations[i];}
            Require(moved>count*.7f,"Distant units stopped patrolling");
            Require(animationFrames<count*65,"Far skeletal graph still samples every frame");
            Require(scans<count*count*120/4,"Spatial queries still enumerate most of the map");
            Debug.Log("CROWD_LIVE_PASS faction="+spawner.Faction+" population="+count+" actualFrames=120 patrolsMoved="+moved
                +" animationSamples="+animationFrames+" gridCandidateTests="+scans+" oldFullScanTests="+(count*count*120)
                +" gridMs="+(gridTicks*1000d/Stopwatch.Frequency).ToString("F2")+" fullScanMs="+(fullTicks*1000d/Stopwatch.Frequency).ToString("F2")+" noDistanceDespawn=PASS");
            game.Player.enabled=true;
        }
    }
}
