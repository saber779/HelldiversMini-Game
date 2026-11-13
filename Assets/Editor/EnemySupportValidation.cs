using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace MiniHelldivers.Editor
{
    public static class EnemySupportValidation
    {
        private const string Key="MiniHelldivers.EnemySupportValidation";
        public static void Run(){EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);Resume();EditorApplication.isPlaying=true;}
        [InitializeOnLoadMethod]private static void Resume(){if(SessionState.GetBool(Key,false))EditorApplication.update+=Begin;}
        private static void Begin(){if(!EditorApplication.isPlaying)return;var game=Object.FindObjectOfType<GameManager>();if(game==null)return;EditorApplication.update-=Begin;game.gameObject.AddComponent<EnemySupportDriver>().Initialize(game);}
        internal static void Finish(bool ok,string text){SessionState.SetBool(Key,false);if(ok)Debug.Log(text);else Debug.LogError("ENEMY_SUPPORT_FAIL "+text);EditorApplication.Exit(ok?0:1);}
    }
    internal sealed class EnemySupportDriver:MonoBehaviour
    {
        private GameManager game;
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static void Require(bool ok,string text){if(!ok)throw new InvalidOperationException(text);}
        private static void Set(object target,string name,object value){target.GetType().GetField(name,Private).SetValue(target,value);}
        private static EnemyController Spawn(EnemySpawner owner,Vector3 p,EnemyKind kind)
        {var enemy=EnemyController.Spawn(owner.transform,p,kind,1,.01f,owner);enemy.enabled=false;return enemy;}
        internal void Initialize(GameManager value){game=value;StartCoroutine(Guard(Check()));}
        private IEnumerator Guard(IEnumerator work){while(true){object next;try{if(!work.MoveNext())yield break;next=work.Current;}catch(Exception e){EnemySupportValidation.Finish(false,e.ToString());yield break;}yield return next;}}
        private IEnumerator Check()
        {
            Time.captureDeltaTime=1f/60f;
            foreach(MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMission(3,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,faction);
                var owner=Object.FindObjectOfType<EnemySpawner>();owner.StopAllCoroutines();owner.enabled=false;
                foreach(var old in EnemyController.Active.ToArray())Object.DestroyImmediate(old.gameObject);
                var player=game.Player;player.enabled=false;player.Weapon.enabled=false;player.Stratagem.enabled=false;
                Vector3 origin=new Vector3(-220,80,-162);
                var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.position=origin+Vector3.down*.5f;
                floor.transform.localScale=new Vector3(60f,1f,70f);floor.transform.SetParent(owner.transform,true);
                player.transform.position=origin+Vector3.forward*23f;
                EnemyKind shield=faction==MissionFaction.Terminids?EnemyKind.HiveGuard:EnemyKind.Devastator;
                EnemyKind caller=faction==MissionFaction.Terminids?EnemyKind.PheromoneCaller:EnemyKind.Trooper;
                var leader=Spawn(owner,origin,caller);Set(leader,"callWindup",1.5f);
                var first=Spawn(owner,origin+new Vector3(-5,0,4),shield);
                var second=Spawn(owner,origin+new Vector3(5,0,4),shield);
                var third=Spawn(owner,origin+new Vector3(0,0,-4),shield);
                owner.InvalidateSpatialCache();
                Require(owner.Combat.TrySupportPosition(first,player.transform.position,out Vector3 anchor),"Guard ignores calling ally "+faction);
                Require(owner.Combat.TrySupportPosition(second,player.transform.position,out Vector3 other) && (anchor-other).sqrMagnitude>9f,"Guards reserve overlapping positions");
                Require(!owner.Combat.TrySupportPosition(third,player.transform.position,out _),"More than two guards abandon frontline for one caller");
                Require(owner.Combat.TrySupportPosition(first,player.transform.position+Vector3.right*4,out Vector3 held) && held==anchor,"Guard anchor rotates into an orbit");
                Require(!owner.Combat.TrySupportPosition(first,first.Position+Vector3.forward*2,out _),"Guard ignores a nearby attack target");
                Set(first,"hasTarget",true);Set(first,"cachedSight",true);Set(first,"nextSightTime",Time.time+100f);Set(first,"nextContactReport",Time.time+100f);
                Set(first,"observedPlayerPosition",player.transform.position);Set(first,"attackCooldown",100f);
                Vector3 previous=first.Position;float initial=Vector2.SqrMagnitude(new Vector2(first.Position.x-anchor.x,first.Position.z-anchor.z));
                Physics.SyncTransforms();
                first.enabled=true;
                for(int frame=0;frame<60;frame++)
                {yield return null;Require((first.Position-previous).magnitude<.3f,"Support movement teleports");previous=first.Position;}
                first.enabled=false;
                Require(first.AnimationRig.GuardWeight>.85f,"Support maneuver has no visible guard pose "+faction);
                Require(Vector2.SqrMagnitude(new Vector2(first.Position.x-anchor.x,first.Position.z-anchor.z))<initial,"Guard never approaches reserved screen position: position="+first.Position+" anchor="+anchor+" initialSquared="+initial);
                leader.TakeDamage(100000f,leader.Position,Vector3.forward,ArmorClass.Heavy);
                Require(!owner.Combat.TrySupportPosition(first,player.transform.position,out _),"Guard remains attached to dead caller");
                first.enabled=true;
                for(int frame=0;frame<45;frame++)yield return null;
                first.enabled=false;
                Require(first.AnimationRig.GuardWeight<.08f,"Shield pose remains locked after leader death "+faction);
                game.ReturnToMenu();yield return null;yield return null;
                Debug.Log("ENEMY_SUPPORT_LIVE_PASS faction="+faction+" callerGuard=PASS twoPerLeader=PASS fixedAnchors=PASS nearAttackPriority=PASS actualMovement=CONTINUOUS deadLeader=RELEASED guardAnimation=BLENDED_AND_RELEASED");
            }
            Time.captureDeltaTime=0;EnemySupportValidation.Finish(true,"ENEMY_SUPPORT_PASS factions=2 boundedRoles=PASS physicalMovement=PASS noOrbitOrTeleport=PASS");
        }
    }
}
