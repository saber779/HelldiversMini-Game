using UnityEngine;

namespace MiniHelldivers
{
    // Three phase-aligned layers stay on one transport; only gains change in combat.
    internal sealed class OperationMusic : MonoBehaviour
    {
        internal static readonly string[] Cues={"operation_exploration","operation_combat","operation_extraction"};
        internal static float MusicVolume
        {
            get {return Mathf.Clamp01(PlayerPrefs.GetFloat("OperationMusicVolume",.6f));}
            set {if(!Mathf.Approximately(MusicVolume,value))PlayerPrefs.SetFloat("OperationMusicVolume",Mathf.Clamp01(value));}
        }
        private MissionContext context;
        private readonly AudioSource[] layers=new AudioSource[3];
        private float tension,extraction,duck=1f;
        private bool paused,started;
        internal bool Paused {get {return paused;}}
        internal float Tension {get {return tension;}}
        internal void Initialize(MissionContext mission)
        {
            context=mission;
            for(int i=0;i<layers.Length;i++)
            {
                var source=new GameObject(Cues[i]).AddComponent<AudioSource>();source.transform.SetParent(transform,false);
                source.playOnAwake=false;source.loop=true;source.spatialBlend=0f;source.priority=240;source.volume=0;
                source.clip=DeploymentAssets.Load<AudioClip>("Audio/Combat/"+Cues[i]);layers[i]=source;
            }
        }
        private void Update()
        {
            if(context==null || context.Game==null)return;
            bool playing=context.Game.State==GameState.Playing;
            if(!playing)
            {
                if(context.Game.State==GameState.Paused)
                {if(!paused){foreach(var source in layers)source.Pause();paused=true;}}
                else {foreach(var source in layers)source.Stop();started=false;}
                return;
            }
            if(paused){foreach(var source in layers)source.UnPause();paused=false;}
            if(!started)
            {
                double start=AudioSettings.dspTime+.12d;
                foreach(var source in layers)if(source.clip!=null)source.PlayScheduled(start);
                started=true;
            }
            float target=context.Mission!=null ? context.Mission.CombatIntensity : 0;
            if(context.Frontier!=null && context.Frontier.Stage==FrontierStage.Upload && context.Frontier.Uplink.IsActivated)target=Mathf.Max(target,.55f);
            tension=Mathf.MoveTowards(tension,target,Time.deltaTime*(target>tension ? .65f : .18f));
            float evac=context.Mission!=null && context.Mission.Phase==MissionPhase.ExtractionReady ? 1f : 0f;
            extraction=Mathf.MoveTowards(extraction,evac,Time.deltaTime*.3f);
            bool firing=context.Player!=null && context.Player.Weapon!=null && context.Player.Weapon.IsFiringRecently;
            duck=Mathf.MoveTowards(duck,firing ? .5f : 1f,Time.deltaTime*(firing ? 8f : .7f));
            float gain=CombatAudio.MasterVolume*MusicVolume*.3f*duck;
            layers[0].volume=gain*(1f-tension*.55f)*(1f-extraction*.65f);
            layers[1].volume=gain*tension*(1f-extraction*.7f);
            layers[2].volume=gain*extraction;
        }
        private void OnDisable(){foreach(var source in layers)if(source!=null)source.Stop();started=false;paused=false;}
    }
}
