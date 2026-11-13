using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class EncounterRhythmValidation
    {
        private const string Key="MiniHelldivers.EncounterRhythmValidation";
        public static void Run(){EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);Resume();EditorApplication.isPlaying=true;}
        [InitializeOnLoadMethod]private static void Resume(){if(SessionState.GetBool(Key,false))EditorApplication.update+=Begin;}
        private static void Begin(){if(!EditorApplication.isPlaying)return;var game=Object.FindObjectOfType<GameManager>();if(game==null)return;EditorApplication.update-=Begin;game.gameObject.AddComponent<EncounterRhythmDriver>().Initialize(game);}
        internal static void Finish(bool ok,string text){SessionState.SetBool(Key,false);if(ok)Debug.Log(text);else Debug.LogError("ENCOUNTER_RHYTHM_FAIL "+text);EditorApplication.Exit(ok?0:1);}
    }
    internal sealed class EncounterRhythmDriver:MonoBehaviour
    {
        private GameManager game;
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static void Require(bool ok,string text){if(!ok)throw new InvalidOperationException(text);}
        private static void Set(object target,string name,object value){target.GetType().GetField(name,Private).SetValue(target,value);}
        private static void Call(object target,string name){target.GetType().GetMethod(name,Private).Invoke(target,null);}
        internal void Initialize(GameManager value){game=value;StartCoroutine(Guard(Check()));}
        private IEnumerator Guard(IEnumerator work)
        {while(true){object next;try{if(!work.MoveNext())yield break;next=work.Current;}catch(Exception e){EncounterRhythmValidation.Finish(false,e.ToString());yield break;}yield return next;}}
        private IEnumerator Check()
        {
            var rhythm=new EncounterRhythm();float relief=0f;
            for(int i=0;i<240;i++)Require(rhythm.Tick(.25f,0,false,1,3,false,false,false)==0f,"Empty exploration creates artificial recovery");
            for(int i=0;i<64;i++)relief+=rhythm.Tick(.25f,4,true,1,3,false,false,false);
            Require(relief==0f,"Routine contact triggers immediate mercy");
            for(int i=0;i<20;i++)relief+=rhythm.Tick(.25f,0,false,1,3,false,false,false);
            Require(relief>=14f && relief<=22f,"Won encounter has no bounded regroup window");
            relief=0f;for(int i=0;i<80;i++)relief+=rhythm.Tick(.25f,8,true,.2f,3,false,false,false);
            Require(relief==0f,"Low health repeatedly grants relief during cooldown");
            var critical=new EncounterRhythm();for(int i=0;i<60;i++)relief+=critical.Tick(.25f,5,true,.2f,3,false,false,false);
            Require(relief==18f,"Sustained critical-health encounter has no relief");
            Require(critical.Tick(0,5,true,.2f,3,false,false,false)==0f,"Paused clock advances pacing");
            Debug.Log("ENCOUNTER_RHYTHM_POLICY_PASS exploration=QUIET victoryRespite=BOUNDED lowHealthCooldown=PASS pause=PASS");
            foreach(MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMission(3,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,faction);
                var owner=Object.FindObjectOfType<EnemySpawner>();owner.enabled=false;owner.StopAllCoroutines();
                Set(owner,"initialPopulation",false);
                foreach(var enemy in EnemyController.Active.ToArray())Object.DestroyImmediate(enemy.gameObject);
                game.Player.enabled=false;game.Player.Weapon.enabled=false;game.Player.Stratagem.enabled=false;
                var context=(MissionContext)typeof(EnemySpawner).GetField("context",Private).GetValue(owner);
                var source=context.Nests[0];game.Player.transform.position=source.Position+Vector3.forward*32f;
                ((Dictionary<NestObjective,float>)typeof(EnemySpawner).GetField("sourceCooldowns",Private).GetValue(owner)).Clear();
                Set(owner,"nextSectorCheck",Time.time+10000f);Set(owner,"combatPressure",.6f);Set(owner,"lastGunfireTime",Time.time);
                Set(owner,"nextWaveTime",0f);Set(owner,"nextWaveAllowed",0f);Set(owner,"nextDirectorUpdate",0f);
                int before=owner.WaveCount;Call(owner,"Update");
                Require(owner.HasIncomingWave && owner.WaveCount==before && owner.AliveEnemies==0,"Wave spawns before directional warning "+faction);
                owner.GrantRecovery(12f);Set(owner,"nextDirectorUpdate",0f);Call(owner,"Update");
                Require(!owner.HasIncomingWave && owner.WaveCount==before,"Milestone fails to cancel pending wave");
                Require(context.Root.GetComponents<OperationMusic>().Length==1,"Ordinary mission has missing/duplicate score");
                Set(owner,"recoveryUntil",0f);Set(owner,"nextWaveTime",0f);Set(owner,"nextDirectorUpdate",0f);Call(owner,"Update");
                Require(owner.HasIncomingWave,"Wave cannot resume after respite");
                Set(owner,"warningReady",0f);Set(owner,"nextDirectorUpdate",0f);Call(owner,"Update");
                Require(owner.WaveCount==before+1 && !owner.HasIncomingWave,"Warned wave never dispatches");
                owner.StopAllCoroutines();game.ReturnToMenu();yield return null;yield return null;
                Debug.Log("ENCOUNTER_RHYTHM_LIVE_PASS faction="+faction+" warning=BEFORE_SPAWN recoveryCancels=PASS resume=PASS score=PASS");
            }
            EncounterRhythmValidation.Finish(true,"ENCOUNTER_RHYTHM_PASS factions=2 policy=PASS actualProducerWarning=PASS milestoneRecovery=PASS");
        }
    }
}
