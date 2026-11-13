using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace MiniHelldivers.Editor
{
    public static class WeaponHandlingValidation
    {
        private const string Key="MiniHelldivers.WeaponHandlingValidation";
        public static void Run(){EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);Resume();EditorApplication.isPlaying=true;}
        [InitializeOnLoadMethod]private static void Resume(){if(SessionState.GetBool(Key,false))EditorApplication.update+=Begin;}
        private static void Begin(){if(!EditorApplication.isPlaying)return;var game=Object.FindObjectOfType<GameManager>();if(game==null)return;EditorApplication.update-=Begin;game.gameObject.AddComponent<WeaponHandlingDriver>().Initialize(game);}
        internal static void Finish(bool ok,string text){SessionState.SetBool(Key,false);if(ok)Debug.Log(text);else Debug.LogError("WEAPON_HANDLING_FAIL "+text);EditorApplication.Exit(ok?0:1);}
    }
    internal sealed class WeaponHandlingDriver:MonoBehaviour
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private GameManager game;
        private static void Require(bool ok,string text){if(!ok)throw new InvalidOperationException(text);}
        private static void Set(object target,string name,object value){target.GetType().GetField(name,Private).SetValue(target,value);}
        internal void Initialize(GameManager value){game=value;StartCoroutine(Guard(Check()));}
        private IEnumerator Guard(IEnumerator work){while(true){object next;try{if(!work.MoveNext())yield break;next=work.Current;}catch(Exception e){WeaponHandlingValidation.Finish(false,e.ToString());yield break;}yield return next;}}
        private IEnumerator Check()
        {
            Require(WeaponHandling.Get(WeaponType.TacticalMachineGun).ReturnSpeed<WeaponHandling.Get(WeaponType.PrimaryLiberator).ReturnSpeed,"Belt and rifle recovery are identical");
            Require(WeaponHandling.Get(WeaponType.SecondaryPeacemaker).ReturnSpeed>WeaponHandling.Get(WeaponType.PrimaryLiberator).ReturnSpeed,"Sidearm lacks quick recovery");
            foreach(WeaponType type in Enum.GetValues(typeof(WeaponType)))
            {var profile=WeaponHandling.Get(type);Require(profile.ReturnSpeed>0 && !string.IsNullOrEmpty(profile.Name),"Missing handling profile "+type);Require(WeaponHandling.BurstImpulse(type,1)<=1f && WeaponHandling.BurstImpulse(type,20)<=1f,"Raised baseline recoil "+type);}
            foreach(string cue in new[]{"weapon_dry","weapon_cycle_pump","weapon_cycle_bolt"})Require(Resources.Load<AudioClip>("Audio/Combat/"+cue)!=null,"Missing mechanical audio "+cue);
            Require(WeaponHandling.Get(WeaponType.PrimaryDiligence).CycleCue==null
                && WeaponHandling.Get(WeaponType.TacticalAntiMaterielRifle).CycleCue==null,
                "Semi-automatic precision rifles should not play a manual bolt cycle");
            game.StartMission(3,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,MissionFaction.Automatons);
            var owner=Object.FindObjectOfType<EnemySpawner>();owner.enabled=false;owner.StopAllCoroutines();
            foreach(var existing in EnemyController.Active.ToArray())Object.DestroyImmediate(existing.gameObject);
            var player=game.Player;player.enabled=false;player.Weapon.enabled=false;player.Stratagem.enabled=false;
            player.transform.position=new Vector3(4f,70f,0f);
            var enemy=EnemyController.Spawn(owner.transform,new Vector3(0,70,8),EnemyKind.Trooper,1,1,owner);enemy.enabled=false;
            Vector3 before=enemy.Position;float health=enemy.HealthNormalized;
            Physics.SyncTransforms();var effects=player.transform.parent.GetComponent<ShootingEffects>();
            var bullet=effects.Fire(player,GameContent.GetWeapon(WeaponType.TacticalMachineGun),WeaponType.TacticalMachineGun,new Vector3(1.3f,70.8f,0),Vector3.forward,80);
            bullet.Advance(.02f);bullet.Stop();
            Require(enemy.SuppressionSeconds>.4f && enemy.HealthNormalized==health && enemy.Position==before,"Actual passing MG bullet must suppress without damage/teleport");
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.position=new Vector3(.65f,70.8f,8);wall.transform.localScale=new Vector3(.12f,3f,6f);
            Set(enemy,"suppressionTimer",0f);Set(owner,"nextSuppressionReport",0f);Physics.SyncTransforms();
            bullet=effects.Fire(player,GameContent.GetWeapon(WeaponType.TacticalMachineGun),WeaponType.TacticalMachineGun,new Vector3(1.3f,70.8f,0),Vector3.forward,80);
            bullet.Advance(.02f);bullet.Stop();Require(enemy.SuppressionSeconds==0f,"Near-miss suppression passes through separating wall");Object.DestroyImmediate(wall);
            var weapon=player.Weapon;weapon.SetWeapon(WeaponType.PrimaryLiberator,true);
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player,true);
            for(int i=0;i<120;i++)weapon.UpdateAimSway(1f/60f);
            Require(weapon.AimCameraOffset==Vector2.zero && weapon.AimViewportPosition==new Vector2(.5f,.5f),"Stationary ADS sways or reticle moves");
            game.ReturnToMenu();yield return null;
            WeaponHandlingValidation.Finish(true,"WEAPON_HANDLING_PASS profiles=29 lowerRecoil=KEPT actualProjectileSuppression=PASS wallOcclusion=PASS noDamageOrTeleport=PASS stationaryAim=STABLE mechanicalAudio=PASS");
        }
    }
}
