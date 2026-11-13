using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    // Mission-owned voices; clip data is shared, voice count is bounded in a crowded fight.
    internal sealed class CombatAudio : MonoBehaviour
    {
        internal const int VoiceLimit = 24;
        private sealed class Voice
        {
            internal AudioSource Source;
            internal float End, Gain, Occlusion = 1f;
            internal int Importance;
            internal bool Occupied;
        }
        private readonly Voice[] voices = new Voice[VoiceLimit];
        private readonly RaycastHit[] occlusionHits = new RaycastHit[12];
        private AudioSource ambience;
        private float nextOcclusion;
        private int occlusionCursor;
        private bool suspended;
        internal int PlayedCount { get; private set; }
        internal int DroppedCount { get; private set; }
        internal int ActiveVoices { get { int n=0;foreach(var voice in voices) if(voice!=null && voice.Occupied) n++;return n; } }
        internal bool IsSuspended { get { return suspended; } }
        private static float master = -1f;
        internal static float MasterVolume
        {
            get { if(master<0f) master=Mathf.Clamp01(PlayerPrefs.GetFloat("CombatVolume",.72f));return master; }
            set { float gain=Mathf.Clamp01(value);if(Mathf.Approximately(MasterVolume,gain)) return;master=gain;PlayerPrefs.SetFloat("CombatVolume",master); }
        }
        internal static float EffectsVolume
        {
            get {return Mathf.Clamp01(PlayerPrefs.GetFloat("CombatEffectsVolume",1f));}
            set {if(!Mathf.Approximately(EffectsVolume,value))PlayerPrefs.SetFloat("CombatEffectsVolume",Mathf.Clamp01(value));}
        }
        internal static float AmbienceVolume
        {
            get {return Mathf.Clamp01(PlayerPrefs.GetFloat("CombatAmbienceVolume",1f));}
            set {if(!Mathf.Approximately(AmbienceVolume,value))PlayerPrefs.SetFloat("CombatAmbienceVolume",Mathf.Clamp01(value));}
        }
        internal static readonly string[] CommonCues = {
            "weapon_dry","weapon_cycle_pump","weapon_cycle_bolt",
            "armor_resist_metal","armor_resist_chitin","armor_break_metal","armor_break_chitin",
            "reload_out","reload_in","reload_bolt","weapon_switch","throw_release",
            "step_dirt_0","step_dirt_1","step_rock_0","step_rock_1","step_metal_0","step_metal_1","step_water_0","step_water_1",
            "impact_soil","impact_stone","impact_wood","impact_metal","impact_chitin","enemy_metal_hit","enemy_chitin_hit",
            "robot_shot","robot_heavy","robot_rocket","bug_spit","explosion","bug_call","enemy_death_bug","robot_call",
            "enemy_death_metal","objective_complete","extraction_ready","player_hurt","melee","landing","ambience_bugs","ambience_robots"
        };
        internal static IEnumerable<string> AssetPaths()
        {
            foreach(string cue in CommonCues) yield return "Audio/Combat/"+cue;
            foreach(WeaponType type in Enum.GetValues(typeof(WeaponType))) yield return "Audio/Combat/weapon_"+type;
        }
        internal static CombatAudio Get(Transform root)
        {
            if(root==null || !root.gameObject.activeInHierarchy) return null;
            var audio=root.GetComponentInParent<CombatAudio>();return audio!=null ? audio : root.gameObject.AddComponent<CombatAudio>();
        }
        internal static bool Play(Transform root,string cue,Vector3 point,float volume=1f,int priority=1,float pitch=1f)
        {
            if(GameManager.Instance==null || GameManager.Instance.State!=GameState.Playing) return false;
            CombatAudio audio=Get(root);return audio!=null && audio.Emit(cue,point,volume,priority,pitch);
        }
        private void Awake()
        {
            for(int i=0;i<voices.Length;i++)
            {
                AudioSource source=new GameObject("Combat voice "+i).AddComponent<AudioSource>();
                source.transform.SetParent(transform,false);source.playOnAwake=false;source.spatialBlend=1f;
                source.rolloffMode=AudioRolloffMode.Logarithmic;source.minDistance=4f;source.maxDistance=160f;
                source.dopplerLevel=0f;source.reverbZoneMix=.25f;
                voices[i]=new Voice{Source=source};
            }
            ambience=new GameObject("Battlefield ambience").AddComponent<AudioSource>();ambience.transform.SetParent(transform,false);
            ambience.playOnAwake=false;ambience.loop=true;ambience.spatialBlend=0f;ambience.priority=230;
        }
        internal bool Emit(string cue,Vector3 point,float volume,int importance,float pitch)
        {
            PlayerController listener=GameManager.Instance!=null ? GameManager.Instance.Player : null;
            float distance=listener!=null ? Vector3.Distance(point,listener.transform.position) : 0f;
            float range=importance>=3 ? 155f : importance>=2 ? 100f : 75f;
            if(distance>range || volume<=0f || MasterVolume<=0f) {DroppedCount++;return false;}
            AudioClip clip=DeploymentAssets.Load<AudioClip>("Audio/Combat/"+cue);
            if(clip==null) {DroppedCount++;return false;}
            Voice chosen=null;float weakest=float.MaxValue;
            float incoming=importance*10f + volume*4f - distance*.06f;
            foreach(Voice voice in voices)
            {
                if(!voice.Occupied || Time.time>=voice.End) {chosen=voice;break;}
                float d=listener!=null ? Vector3.Distance(voice.Source.transform.position,listener.transform.position) : 0f;
                float strength=voice.Importance*10f+voice.Gain*4f-d*.06f;
                if(strength<weakest) {weakest=strength;chosen=voice;}
            }
            if(chosen==null || chosen.Occupied && Time.time<chosen.End && weakest>incoming) {DroppedCount++;return false;}
            chosen.Source.Stop();chosen.Source.clip=clip;chosen.Source.transform.position=point;
            chosen.Source.pitch=Mathf.Clamp(pitch,.7f,1.3f);chosen.Gain=Mathf.Clamp01(volume);chosen.Occlusion=1f;
            chosen.Importance=importance;chosen.Occupied=true;chosen.End=Time.time+clip.length/chosen.Source.pitch;
            chosen.Source.priority=Mathf.Clamp(160-importance*32,0,256);chosen.Source.volume=chosen.Gain*MasterVolume*EffectsVolume;
            chosen.Source.Play();PlayedCount++;return true;
        }
        private void Update()
        {
            GameManager game=GameManager.Instance;bool playing=game!=null && game.State==GameState.Playing;
            if(!playing)
            {
                if(game!=null && game.State==GameState.Paused)
                {
                    if(!suspended) {foreach(Voice voice in voices) voice.Source.Pause();ambience.Pause();suspended=true;}
                }
                else StopAll();
                return;
            }
            if(suspended) {foreach(Voice voice in voices) if(voice.Occupied) voice.Source.UnPause();ambience.UnPause();suspended=false;}
            if(ambience.clip==null) ambience.clip=DeploymentAssets.Load<AudioClip>("Audio/Combat/ambience_"+(game.SelectedFaction==MissionFaction.Automatons ? "robots" : "bugs"));
            float effectsGain=MasterVolume*EffectsVolume;
            ambience.volume=MasterVolume*AmbienceVolume*.18f;if(ambience.clip!=null && !ambience.isPlaying) ambience.Play();
            foreach(Voice voice in voices)
            {
                if(!voice.Occupied) continue;
                if(Time.time>=voice.End) {voice.Occupied=false;voice.Source.Stop();continue;}
                voice.Source.volume=voice.Gain*effectsGain*voice.Occlusion;
            }
            if(Time.time<nextOcclusion || game.Player==null || game.Player.Camera==null) return;
            nextOcclusion=Time.time+.12f;
            // One environmental occlusion query per tick, shared by all voices.
            for(int n=0;n<voices.Length;n++)
            {
                Voice voice=voices[occlusionCursor++%voices.Length];if(!voice.Occupied) continue;
                Vector3 from=game.Player.Camera.transform.position, delta=voice.Source.transform.position-from;
                bool blocked=false;
                if(delta.magnitude>6f)
                {
                    int count=Physics.RaycastNonAlloc(from,delta.normalized,occlusionHits,Mathf.Max(0f,delta.magnitude-1f),~0,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<count;i++)
                    {
                        Collider collider=occlusionHits[i].collider;
                        if(collider.transform.IsChildOf(game.Player.transform) || collider.GetComponentInParent<EnemyController>()!=null) continue;
                        blocked=true;break;
                    }
                }
                voice.Occlusion=blocked ? .48f : 1f;break;
            }
        }
        internal void StopAll()
        {foreach(Voice voice in voices) if(voice!=null) {voice.Source.Stop();voice.Occupied=false;}if(ambience!=null) ambience.Stop();suspended=false;}
        private void OnDisable() {StopAll();}
    }
}
