using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class CombatFeedbackValidation
    {
        private const string Session = "MiniHelldivers.CombatFeedbackValidation";
        private static double started;
        public static void Run()
        {
            try { ValidateClips(); }
            catch (Exception e) { Finish(false, e.ToString()); return; }
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Session, true); Resume(); EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        {
            if (!SessionState.GetBool(Session, false)) return;
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Begin; EditorApplication.update += Begin;
        }
        private static void Begin()
        {
            if (EditorApplication.timeSinceStartup - started > 180d) { Finish(false, "Play Mode startup timed out"); return; }
            if (!EditorApplication.isPlaying) return;
            GameManager game = Object.FindObjectOfType<GameManager>(); if (game == null) return;
            EditorApplication.update -= Begin;
            game.gameObject.AddComponent<CombatFeedbackDriver>().Initialize(game);
        }
        private static void ValidateClips()
        {
            var names = new HashSet<string>();
            foreach (string path in CombatAudio.AssetPaths())
            {
                if (!names.Add(path)) throw new InvalidOperationException("Duplicate combat cue " + path);
                AudioClip clip = Resources.Load<AudioClip>(path);
                if (clip == null || clip.channels != 1 || clip.samples < 100 || clip.length < .01f)
                    throw new InvalidOperationException("Missing, empty or non-mono combat cue " + path);
                clip.LoadAudioData(); float[] samples = new float[clip.samples];
                if (!clip.GetData(samples, 0)) throw new InvalidOperationException("Cannot decode combat cue " + path);
                float peak = 0f;
                for (int i = 0; i < samples.Length; i++)
                {
                    if (float.IsNaN(samples[i]) || float.IsInfinity(samples[i])) throw new InvalidOperationException("Non-finite combat PCM " + path);
                    peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
                }
                if (peak < .0001f || peak > 1.001f) throw new InvalidOperationException("Silent or out-of-range combat PCM " + path + " peak=" + peak);
            }
            if (names.Count < 55) throw new InvalidOperationException("Combat cue roster is incomplete: " + names.Count);
            Debug.Log("COMBAT_AUDIO_ASSETS_PASS clips=" + names.Count + " channels=MONO decodedPcm=NON_SILENT_FINITE");
        }
        internal static void Finish(bool success, string message)
        {
            SessionState.SetBool(Session, false);
            if (success) Debug.Log(message); else Debug.LogError("COMBAT_FEEDBACK_FAIL " + message);
            EditorApplication.Exit(success ? 0 : 1);
        }
    }

    internal sealed class CombatFeedbackDriver : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameManager game;
        private double started;
        private float originalVolume;
        private readonly List<Object> owned = new List<Object>();
        internal void Initialize(GameManager manager)
        {
            game = manager; started = EditorApplication.timeSinceStartup;
            originalVolume = CombatAudio.MasterVolume; CombatAudio.MasterVolume = .72f;
            Time.captureDeltaTime = 1f / 60f;
            StartCoroutine(Guard(Check()));
        }
        private IEnumerator Guard(IEnumerator check)
        {
            while (true)
            {
                object step;
                try
                {
                    Require(EditorApplication.timeSinceStartup - started < 360d, "Combat feedback validation timed out");
                    if (!check.MoveNext()) yield break; step = check.Current;
                }
                catch (Exception e) { Cleanup(); CombatFeedbackValidation.Finish(false, e.ToString()); yield break; }
                yield return step;
            }
        }
        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
        private static void Invoke(object owner, string method, params object[] args)
        { owner.GetType().GetMethod(method, Private).Invoke(owner, args); }
        private static T Field<T>(object owner, string name)
        { return (T)owner.GetType().GetField(name, Private).GetValue(owner); }
        private static void SetField(object owner, string name, object value)
        { owner.GetType().GetField(name, Private).SetValue(owner, value); }
        private static AudioSource[] Voices(CombatAudio audio)
        { return Array.FindAll(audio.GetComponentsInChildren<AudioSource>(true), source => source.name.StartsWith("Combat voice ", StringComparison.Ordinal)); }
        private static bool HasCue(CombatAudio audio, string cue)
        {
            foreach (object voice in Field<Array>(audio, "voices"))
            {
                if (!Field<bool>(voice, "Occupied")) continue;
                AudioSource source = Field<AudioSource>(voice, "Source");
                if (source.clip != null && source.clip.name == cue) return true;
            }
            return false;
        }

        private IEnumerator Check()
        {
            foreach (MissionFaction faction in new[] { MissionFaction.Terminids, MissionFaction.Automatons })
            {
                game.StartMission(2, WeaponType.PrimaryLiberator, game.SelectedSecondary, game.SelectedTactical, faction);
                EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>(); spawner.StopAllCoroutines(); spawner.enabled = false;
                foreach (EnemyController enemy in Object.FindObjectsOfType<EnemyController>()) Object.DestroyImmediate(enemy.gameObject);
                PlayerController player = game.Player;
                player.enabled = false; player.Weapon.enabled = false; player.Stratagem.enabled = false; game.Hud.enabled = false;
                Transform root = player.transform.parent;
                CombatAudio audio = root.GetComponent<CombatAudio>();
                CombatPresentation presentation = root.GetComponent<CombatPresentation>();
                CombatExplosionEffects explosions = root.GetComponent<CombatExplosionEffects>();
                Require(audio != null && presentation != null && explosions != null, "Mission omitted combat feedback components: " + faction);
                Require(Voices(audio).Length == CombatAudio.VoiceLimit, "Audio created an unbounded voice pool");
                for (int frame = 0; frame < 3; frame++) yield return null;
                MissionAtmosphere oldAtmosphere=MissionAtmosphere.Current;
                VolumeProfile oldAtmosphereProfile=oldAtmosphere.Profile;
                CheckAtmosphere(player,faction);
                AudioSource ambience = Field<AudioSource>(audio, "ambience");
                Require(ambience.clip != null && ambience.clip.name == "ambience_" + (faction == MissionFaction.Automatons ? "robots" : "bugs"),
                    "Wrong faction ambience");

                audio.StopAll(); player.Weapon.SetWeapon(WeaponType.PrimaryLiberator, true); player.Weapon.ResupplyAll();
                int before = audio.PlayedCount, ammunition = player.Weapon.MagazineAmmo;
                Invoke(player.Weapon, "Fire");
                Require(player.Weapon.MagazineAmmo == ammunition - 1 && audio.PlayedCount > before
                    && HasCue(audio, "weapon_PrimaryLiberator"), "Actual weapon Fire did not schedule its own firing cue");
                if (player.Weapon.LastProjectile != null) player.Weapon.LastProjectile.Stop();
                Invoke(player.Weapon, "TryReload");
                Require(player.Weapon.IsReloading, "Actual reload coroutine did not start");
                bool sawOut = false, sawIn = false, sawBolt = false;
                for (int frame = 0; frame < 600 && player.Weapon.IsReloading; frame++)
                {
                    yield return null;
                    sawOut |= HasCue(audio, "reload_out"); sawIn |= HasCue(audio, "reload_in"); sawBolt |= HasCue(audio, "reload_bolt");
                }
                Require(!player.Weapon.IsReloading && sawOut && sawIn && sawBolt && player.Weapon.MagazineAmmo == player.Weapon.CurrentSpec.MagazineSize,
                    "Real reload did not produce extraction, insertion and bolt audio");

                foreach (CombatSurface surface in new[] { CombatSurface.Soil, CombatSurface.Metal, CombatSurface.Wood, CombatSurface.Stone })
                {
                    RaycastHit hit = SurfaceFixture(root, surface, new Vector3(1100f, 30f, 1100f));
                    Teleport(player, hit.point + Vector3.up * .05f);
                    Require(CombatPresentation.SurfaceAt(hit) == surface, "Wrong classification for actual collider: " + surface);
                    audio.StopAll(); int marks = presentation.ActiveMarks; before = audio.PlayedCount;
                    presentation.SurfaceImpact(hit);
                    Require(audio.PlayedCount == before + 1 && HasCue(audio, "impact_" + surface.ToString().ToLowerInvariant())
                        && presentation.ActiveMarks == marks + 1, "Surface impact cue/mark missing: " + surface);
                }
                RaycastHit stone = SurfaceFixture(root, CombatSurface.Stone, new Vector3(1108f, 30f, 1100f));
                Teleport(player, stone.point + Vector3.up * .05f);
                Mesh sharedMarkMesh = Field<Mesh>(presentation, "markMesh");
                Material sharedMarkMaterial = Field<Material>(presentation, "markMaterial");
                for (int i = 0; i < 150; i++) presentation.SurfaceImpact(stone);
                Require(presentation.ActiveMarks == CombatPresentation.MarkLimit, "Impact mark pool does not reuse its fixed limit");
                int markObjects = 0;
                foreach (Transform child in root) if (child.name.StartsWith("Reusable surface impact ", StringComparison.Ordinal))
                {
                    markObjects++;
                    Require(child.GetComponent<MeshFilter>().sharedMesh == sharedMarkMesh
                        && child.GetComponent<MeshRenderer>().sharedMaterial == sharedMarkMaterial, "Marks duplicate meshes or materials");
                }
                Require(markObjects == CombatPresentation.MarkLimit, "Repeated impacts grow mark GameObjects");

                Vector3 water = FindWater();
                RaycastHit waterHit = CubeHit(root, "Feedback water surface fixture", new Vector3(water.x,
                    MissionBuilder.GetWaterSurfaceHeight(water) - .22f, water.z));
                Teleport(player, waterHit.point + Vector3.up * .1f);
                Require(CombatPresentation.SurfaceAt(waterHit) == CombatSurface.Water, "Real submerged fixture is not classified as water");
                audio.StopAll(); int beforeWaterMarks = presentation.ActiveMarks;
                int beforeWaterCursor = Field<int>(presentation, "markCursor"); before = audio.PlayedCount;
                presentation.SurfaceImpact(waterHit);
                Require(presentation.ActiveMarks == beforeWaterMarks && Field<int>(presentation, "markCursor") == beforeWaterCursor
                    && audio.PlayedCount == before + 1 && HasCue(audio, "step_water_0"),
                    "Water impact creates a ground mark or omits splash audio");

                IEnumerator footsteps = CheckFootsteps(player, presentation, audio, root);
                while (footsteps.MoveNext()) yield return footsteps.Current;
                CheckVoicePressure(player, audio);
                ValidateSharedEnemyFeedback(root, player, audio, presentation);
                CheckHitSemantics(root,player,audio,spawner,faction);
                IEnumerator pause = CheckPause(audio);
                while (pause.MoveNext()) yield return pause.Current;
                CheckExplosions(player, audio, explosions);
                yield return null; // A new rendered frame has its own particle submission budget.
                CaptureFeedback(root, player, presentation, explosions, faction);
                CaptureAtmosphere(spawner,faction);
                IEnumerator styles=CaptureImpactStyles(root,player,faction);
                while(styles.MoveNext()) yield return styles.Current;
                audio.StopAll(); player.TakeDamage(12f); before = audio.PlayedCount;
                yield return null; yield return null;
                Require(HasCue(audio, "player_hurt"), "Real damage health change omitted hurt feedback");
                Debug.Log("COMBAT_FEEDBACK_FACTION_PASS faction=" + faction + " realFireAndReload=PASS colliderSurfaces=PASS waterNoMark=PASS"
                    + " reusableMarks=" + markObjects + " voiceCap=" + CombatAudio.VoiceLimit + " physicalFootsteps=PASS damageObservation=PASS");

                // Deactivation must stop scheduling immediately; destruction must
                // release the mission-owned audio, effects, mesh and materials.
                AudioSource[] sources = Voices(audio);
                ParticleSystem[] emitters = OwnEmitters(explosions);
                Material blastGlow = Field<Material>(explosions, "glow"), blastSmoke = Field<Material>(explosions, "smoke");
                game.ReturnToMenu();
                Require(audio.ActiveVoices == 0 && !audio.IsSuspended, "Menu return does not immediately stop mission voices");
                for (int frame = 0; frame < 3; frame++) yield return null;
                Require(audio == null && presentation == null && explosions == null, "Combat components survive menu return");
                Require(oldAtmosphere==null && oldAtmosphereProfile==null,"Runtime atmosphere/profile survives menu return");
                Require(Array.TrueForAll(sources, source => source == null) && Array.TrueForAll(emitters, emitter => emitter == null)
                    && sharedMarkMesh == null && sharedMarkMaterial == null && blastGlow == null && blastSmoke == null,
                    "Menu return leaks mission audio sources, emitters, meshes or materials");
                CleanupOwned();
            }
            Cleanup();
            CombatFeedbackValidation.Finish(true, "COMBAT_FEEDBACK_PASS factions=2 monoCues=ALL realFire=PASS realReloadPhases=PASS surfaces=SOIL_METAL_WOOD_STONE_WATER"
                + " waterMarks=NONE actualMovementFootsteps=PASS voicePriorityDistancePause=PASS pooledMarks=40 blastEmitters=3 blastLights=2 particleCaps=PASS menuCleanup=PASS");
        }

        private RaycastHit SurfaceFixture(Transform root, CombatSurface surface, Vector3 point)
        {
            if (surface != CombatSurface.Soil)
                return CubeHit(root, surface == CombatSurface.Wood ? "Feedback wood plank" : surface == CombatSurface.Stone ? "Feedback rock block" : "Feedback steel plate", point);
            TerrainData data = new TerrainData { heightmapResolution = 33, size = new Vector3(4f, 1f, 4f) };
            data.SetHeights(0, 0, new float[33, 33]); owned.Add(data);
            GameObject terrain = Terrain.CreateTerrainGameObject(data); terrain.name = "Feedback actual terrain collider";
            terrain.transform.SetParent(root, false); terrain.transform.position = point - new Vector3(2f, 0f, 2f);
            Physics.SyncTransforms(); RaycastHit hit;
            Require(terrain.GetComponent<TerrainCollider>().Raycast(new Ray(point + Vector3.up * 2f, Vector3.down), out hit, 4f),
                "Actual terrain fixture ray did not hit");
            return hit;
        }

        private void CheckAtmosphere(PlayerController player,MissionFaction faction)
        {
            var atmosphere=MissionAtmosphere.Current;
            Require(atmosphere!=null && atmosphere.Robots==(faction==MissionFaction.Automatons),"Wrong runtime faction atmosphere");
            Require(atmosphere.Profile.TryGet<ColorAdjustments>(out var profileColor) && profileColor.postExposure.overrideState
                && atmosphere.Profile.TryGet<Tonemapping>(out var profileTone) && profileTone.mode.overrideState,
                "Atmosphere parameters have no explicit override state");
            // Inspect the evaluated stack, not only the profile's serialized values.
            VolumeManager.instance.Update(player.Camera.transform,~0);
            var stack=VolumeManager.instance.stack;
            Require(stack.GetComponent<Tonemapping>().mode.value==TonemappingMode.Neutral,"Tonemapping override is not effective");
            Require(Mathf.Abs(stack.GetComponent<ColorAdjustments>().postExposure.value-(atmosphere.Robots?.18f:.25f))<.001f,
                "Faction exposure did not reach the evaluated volume stack");
            Require(stack.GetComponent<Bloom>().intensity.value>.1f && stack.GetComponent<WhiteBalance>().temperature.value!=0f,
                "Bloom/white balance are present but inactive");
            var pipeline=(UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            Require(pipeline.supportsSoftShadows && pipeline.shadowCascadeCount==2,"Soft cascaded shadows are not enabled");
            Debug.Log("FACTION_ATMOSPHERE_PASS faction="+faction+" evaluatedStack=PASS exposure="+stack.GetComponent<ColorAdjustments>().postExposure.value
                +" sunSkyAligned=PASS softCascades=2 sharedFogPalette=PASS");
        }
        private void CheckHitSemantics(Transform root,PlayerController player,CombatAudio audio,EnemySpawner spawner,MissionFaction faction)
        {
            bool metal=faction==MissionFaction.Automatons;
            Vector3 point=player.transform.position+Vector3.up*25f+Vector3.forward*6f;
            Teleport(player,point-Vector3.forward*8f);
            var enemy=EnemyController.Spawn(spawner.transform,point,metal ? EnemyKind.Hulk : EnemyKind.Charger,1f,1f,spawner);
            enemy.enabled=false;SetField(enemy,"health",10000f);
            EnemyPartHitbox plate=Array.Find(enemy.GetComponentsInChildren<EnemyPartHitbox>(),p=>p.Kind==EnemyPartKind.Armor);
            Require(plate!=null,"Armored fixture has no actual armor hitbox");
            Collider collider=plate.GetComponent<Collider>();Physics.SyncTransforms();
            Vector3 normal=Vector3.forward;
            Require(collider.Raycast(new Ray(collider.bounds.center+normal*5f,-normal),out RaycastHit hit,10f),"Armor collider ray failed");
            var spec=GameContent.GetWeapon(WeaponType.PrimaryLiberator);spec.Damage=1f;spec.Penetration=ArmorClass.Light;
            audio.StopAll();SetField(game.Hud,"hitMarker",0f);
            PlayerProjectile.ResolveHit(root,player,spec,WeaponType.PrimaryLiberator,-normal,hit);
            Require(enemy.LastHitFeedback==CombatHitFeedback.ArmorResisted && game.Hud.HitFeedback==CombatHitFeedback.ArmorResisted
                && HasCue(audio,metal?"armor_resist_metal":"armor_resist_chitin"),"Light round lacks resisted-armor audio/HUD");
            spec.Damage=plate.Owner.GetPartHealth(plate.PartIndex)+1f;spec.Penetration=ArmorClass.Heavy;
            audio.StopAll();SetField(game.Hud,"hitMarker",0f);
            PlayerProjectile.ResolveHit(root,player,spec,WeaponType.PrimaryLiberator,-normal,hit);
            Require(!enemy.IsDead && plate.Owner.IsPartDestroyed(plate.PartIndex) && enemy.LastHitFeedback==CombatHitFeedback.ArmorBreak
                && game.Hud.HitFeedback==CombatHitFeedback.ArmorBreak && HasCue(audio,metal?"armor_break_metal":"armor_break_chitin"),
                "Actual armor break lacks distinct audio/HUD");
            spec.Damage=1f;spec.Penetration=ArmorClass.Light;SetField(game.Hud,"hitMarker",0f);
            PlayerProjectile.ResolveHit(root,player,spec,WeaponType.PrimaryLiberator,-normal,hit);
            Require(enemy.LastHitFeedback==CombatHitFeedback.Hit && game.Hud.HitFeedback==CombatHitFeedback.Hit,
                "Exposed wound still presents intact-armor resistance");
            spec.Damage=1000000f;spec.Penetration=ArmorClass.Heavy;audio.StopAll();
            PlayerProjectile.ResolveHit(root,player,spec,WeaponType.PrimaryLiberator,-normal,hit);
            Require(enemy.IsDead && game.Hud.HitFeedback==CombatHitFeedback.Kill
                && HasCue(audio,metal?"enemy_death_metal":"enemy_death_bug"),"Killing round lacks kill confirmation");
            game.Hud.ShowHitMarker(CombatHitFeedback.Hit);
            Require(game.Hud.HitFeedback==CombatHitFeedback.Kill,"Later shotgun pellet overwrites kill confirmation");
            Object.DestroyImmediate(enemy.gameObject);
            var effects=ShootingEffects.Get(root);
            for(int i=0;i<400;i++) effects.PartBreak(player.transform.position+Vector3.forward*2f,Vector3.up,metal);
            Require(effects.ImpactParticlesThisFrame<=ShootingEffects.ImpactParticlesPerFrame && effects.CulledImpacts>0,
                "Impact particle submission is not bounded in a single frame");
            for(int i=0;i<100;i++) effects.BeamShot(point,point+Vector3.forward*5f,WeaponType.TacticalArcThrower);
            Require(Field<System.Collections.ICollection>(effects,"beams").Count==ShootingEffects.BeamLimit,"Cosmetic beam pool grows without limit");
            Debug.Log("HIT_OUTCOME_PASS faction="+faction+" actualArmorRay=PASS resistedBreakExposedKill=PASS killPriority=PASS impactSubmissionCap="
                +ShootingEffects.ImpactParticlesPerFrame+" cosmeticBeamCap="+ShootingEffects.BeamLimit);
        }
        private void CaptureAtmosphere(EnemySpawner spawner,MissionFaction faction)
        {
            const string folder="Art/CombatAtmosphere/Previews";Directory.CreateDirectory(folder);
            var camera=new GameObject("Atmosphere review camera").AddComponent<Camera>();camera.enabled=false;
            camera.fieldOfView=66;camera.farClipPlane=1100;camera.nearClipPlane=.08f;camera.allowHDR=true;
            camera.clearFlags=CameraClearFlags.Skybox;camera.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing=true;
            try
            {
                Vector2 center=EnvironmentArt.WoodlandCenters[6];
                Vector3 floor=new Vector3(center.x,0,center.y);floor.y=spawner.Terrain.SampleHeight(floor)+spawner.Terrain.transform.position.y;
                Vector3 eye=floor+new Vector3(-5f,0,-10f);eye.y=spawner.Terrain.SampleHeight(eye)+spawner.Terrain.transform.position.y+1.8f;
                camera.transform.position=eye;camera.transform.LookAt(floor+new Vector3(9f,9f,20f));
                SaveAtmosphere(camera,folder+"/"+faction+"_Forest.png");
                camera.transform.position=floor+new Vector3(-60f,44f,-72f);camera.transform.LookAt(floor+new Vector3(0,7,0));
                SaveAtmosphere(camera,folder+"/"+faction+"_Valley.png");
                var objectives=Object.FindObjectsOfType<NestObjective>();
                if(objectives.Length>0)
                {
                    Vector3 goal=objectives[0].transform.position;
                    camera.transform.position=goal+new Vector3(25f,13f,-31f);camera.transform.LookAt(goal+Vector3.up*5f);
                    SaveAtmosphere(camera,folder+"/"+faction+"_Objective.png");
                }
            }
            finally{Object.DestroyImmediate(camera.gameObject);}
        }
        private static void SaveAtmosphere(Camera camera,string path)
        {
            var target=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGBHalf);
            RenderTexture previous=RenderTexture.active;var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;camera.Render();camera.Render();RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();File.WriteAllBytes(path,pixels.EncodeToPNG());
            }
            finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(pixels);}
        }
        private IEnumerator CaptureImpactStyles(Transform root,PlayerController player,MissionFaction faction)
        {
            var effects=ShootingEffects.Get(root);
            string folder="Art/CombatAtmosphere/Previews";Directory.CreateDirectory(folder);
            var camera=new GameObject("Impact particle review camera").AddComponent<Camera>();camera.enabled=false;
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.07f,.08f,.09f);camera.orthographic=true;camera.orthographicSize=.65f;
            camera.nearClipPlane=.01f;camera.farClipPlane=12f;
            string[] fields={"sparks","dust","blood","fragments","smoke"};
            string[] labels={"Soil","Stone","Wood","Metal","Chitin","ResistedMetal","BrokenMetal","BrokenChitin"};
            Vector3 point=new Vector3(1200f,80f,1200f);Teleport(player,point+Vector3.back*8f);
            camera.transform.position=point+new Vector3(.6f,.5f,-2.2f);camera.transform.LookAt(point);
            try
            {
                for(int style=0;style<labels.Length;style++)
                {
                    yield return null;
                    foreach(string field in fields) Field<ParticleSystem>(effects,field).Clear();
                    if(style<5)
                    {
                        CombatSurface surface=(CombatSurface)style;
                        effects.HitParticles(point,Vector3.back,surface==CombatSurface.Metal,surface==CombatSurface.Chitin,surface);
                    }
                    else if(style==5) effects.EnemyHit(point,Vector3.back,true,CombatHitFeedback.ArmorResisted);
                    else effects.PartBreak(point,Vector3.back,style==6);
                    foreach(string field in fields) Field<ParticleSystem>(effects,field).Simulate(.045f,false,false,true);
                    Texture2D visible=Capture(camera,480,480);
                    foreach(string field in fields) Field<ParticleSystem>(effects,field).GetComponent<ParticleSystemRenderer>().enabled=false;
                    Texture2D hidden=Capture(camera,480,480);
                    try
                    {
                        Color32[] a=visible.GetPixels32(),b=hidden.GetPixels32();int changed=0;
                        for(int i=0;i<a.Length;i++) if(Mathf.Abs(a[i].r-b[i].r)+Mathf.Abs(a[i].g-b[i].g)+Mathf.Abs(a[i].b-b[i].b)>8) changed++;
                        Require(changed>12,"Impact style is not visible in actual rendering: "+labels[style]+" pixels="+changed);
                        if(faction==MissionFaction.Terminids) File.WriteAllBytes(folder+"/Impact_"+labels[style]+".png",visible.EncodeToPNG());
                        Debug.Log("IMPACT_STYLE_RENDER_PASS faction="+faction+" style="+labels[style]+" changedPixels="+changed);
                    }
                    finally
                    {
                        Object.DestroyImmediate(visible);Object.DestroyImmediate(hidden);
                        foreach(string field in fields) Field<ParticleSystem>(effects,field).GetComponent<ParticleSystemRenderer>().enabled=true;
                    }
                }
            }
            finally{Object.DestroyImmediate(camera.gameObject);}
        }
        private static RaycastHit CubeHit(Transform root, string name, Vector3 top)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube); cube.name = name;
            cube.transform.SetParent(root, false); cube.transform.position = top - Vector3.up * .1f; cube.transform.localScale = new Vector3(2f, .2f, 2f);
            Physics.SyncTransforms(); RaycastHit hit;
            Require(cube.GetComponent<Collider>().Raycast(new Ray(top + Vector3.up * 2f, Vector3.down), out hit, 4f), "Actual surface fixture ray did not hit " + name);
            return hit;
        }
        private static Vector3 FindWater()
        {
            for (float z = -300f; z <= 300f; z += 8f)
                for (float x = -300f; x <= 300f; x += 8f)
                {
                    Vector3 point = new Vector3(x, 0f, z);
                    if (MissionBuilder.GetWaterDepth(point) > .35f) return point;
                }
            throw new InvalidOperationException("Faction map has no wet sample for actual water impact");
        }
        private static void Teleport(PlayerController player, Vector3 point)
        {
            CharacterController capsule = player.GetComponent<CharacterController>(); capsule.enabled = false;
            player.transform.position = point; SetField(player, "horizontalVelocity", Vector3.zero); SetField(player, "verticalVelocity", -2f);
            Physics.SyncTransforms(); capsule.enabled = true;
        }

        private IEnumerator CheckFootsteps(PlayerController player, CombatPresentation presentation, CombatAudio audio, Transform root)
        {
            Vector3 start = new Vector3(1140f, 30.035f, 1100f);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Feedback rock walk floor";
            floor.transform.SetParent(root, false); floor.transform.position = start - Vector3.up * .535f; floor.transform.localScale = new Vector3(20f, 1f, 30f);
            Teleport(player, start); audio.StopAll();
            typeof(PlayerController).GetProperty("WaterImmersionDepth").SetValue(player, 0f);
            CharacterController capsule = player.GetComponent<CharacterController>();
            for (int frame = 0; frame < 3; frame++) { capsule.Move(Vector3.down * .06f); yield return null; }
            Require(!player.IsAirborne, "Footstep fixture has no real capsule ground contact");
            int first = presentation.FootstepCount; Vector3 before = player.transform.position; bool heardStep = false;
            for (int frame = 0; frame < 180; frame++)
            {
                capsule.Move((Vector3.forward * 4.35f + Vector3.down * 2f) * Time.deltaTime);
                Vector3 actual = capsule.velocity; actual.y = 0f; SetField(player, "horizontalVelocity", actual);
                yield return null;
                heardStep |= HasCue(audio, "step_rock_0") || HasCue(audio, "step_rock_1");
            }
            float physicalDistance = Vector3.Distance(before, player.transform.position);
            int steps = presentation.FootstepCount - first;
            Require(physicalDistance > 10f && steps >= 5 && steps <= 12 && heardStep,
                "Real capsule movement does not produce distance-based footsteps: distance=" + physicalDistance + " steps=" + steps);
            SetField(player, "horizontalVelocity", Vector3.zero);
            for (int frame = 0; frame < 4; frame++) yield return null;
            int stationary = presentation.FootstepCount;
            for (int frame = 0; frame < 45; frame++) yield return null;
            Require(presentation.FootstepCount == stationary, "Stationary player emits continuing footsteps");
            // Leave the grounded capsule and land it through actual downward movement.
            capsule.Move(Vector3.up * .7f); SetField(player, "verticalVelocity", -5f);
            yield return null; yield return null;
            audio.StopAll();
            for (int frame = 0; frame < 30; frame++)
            {
                capsule.Move(Vector3.down * 5f * Time.deltaTime); SetField(player, "verticalVelocity", -5f);
                yield return null;
                if (!player.IsAirborne) break;
            }
            yield return null;
            Require(HasCue(audio, "landing"), "Actual airborne-to-grounded transition omitted landing sound");
            SetField(player, "verticalVelocity", -2f);
            Debug.Log("COMBAT_FOOTSTEP_OBSERVER_PASS physicalDistance=" + physicalDistance.ToString("F2") + " footsteps=" + steps
                + " actualColliderGround=PASS idleNoSteps=PASS landing=PASS");
        }

        private static void CheckVoicePressure(PlayerController player, CombatAudio audio)
        {
            audio.StopAll(); Vector3 point = player.transform.position;
            for (int i = 0; i < CombatAudio.VoiceLimit; i++) Require(audio.Emit("explosion", point, 1f, 3, 1f), "Cannot fill important voice pool");
            AudioSource[] voices = Voices(audio);
            Require(audio.ActiveVoices == CombatAudio.VoiceLimit, "Active voice count does not match fixed pool");
            int played = audio.PlayedCount, dropped = audio.DroppedCount;
            for (int i = 0; i < 160; i++) audio.Emit("impact_soil", point, .1f, 0, 1f);
            Require(audio.PlayedCount == played && audio.DroppedCount == dropped + 160
                && Array.TrueForAll(voices, voice => voice.clip != null && voice.clip.name == "explosion"),
                "Weak incidental sounds evict important combat sounds");
            for (int i = 0; i < 160; i++) audio.Emit("robot_heavy", point, 1f, 3, 1f);
            Require(audio.ActiveVoices <= CombatAudio.VoiceLimit && Voices(audio).Length == CombatAudio.VoiceLimit,
                "High-concurrency audio creates extra voices");
            played = audio.PlayedCount;
            Require(!audio.Emit("explosion", point + Vector3.right * 170f, 1f, 3, 1f)
                && !audio.Emit("impact_metal", point + Vector3.right * 90f, 1f, 0, 1f) && audio.PlayedCount == played,
                "Audio schedules cues beyond their importance-based distance range");
            audio.StopAll(); Require(audio.ActiveVoices == 0, "StopAll leaves occupied voices");
            Debug.Log("COMBAT_VOICE_PRESSURE_PASS maxVoices=" + CombatAudio.VoiceLimit + " weakPriorityDrops=160 repeatedHighPriority=160 farDistance=REJECTED stopAll=PASS");
        }
        private IEnumerator CheckPause(CombatAudio audio)
        {
            PlayerController player = game.Player;
            Transform root = player.transform.parent;
            EnemyAttackEffects attacks = root.GetComponentInChildren<EnemyAttackEffects>();
            Vector3 launch = player.transform.position + Vector3.up * 5f + Vector3.right * 2f;
            EnemyProjectile enemyProjectile = EnemyProjectile.Spawn(attacks.transform, launch, Vector3.up, 1f, 20f, .075f,
                Color.red, player.transform, EnemyKind.Trooper);
            PlayerProjectile playerProjectile = ShootingEffects.Get(root).Fire(player, GameContent.GetWeapon(WeaponType.PrimaryLiberator),
                WeaponType.PrimaryLiberator, launch + Vector3.left, Vector3.up, 500f);
            audio.StopAll(); audio.Emit("explosion", game.Player.transform.position, 1f, 3, 1f);
            yield return null;
            Require(enemyProjectile.Flying && playerProjectile.Flying && enemyProjectile.Travelled > 0f && playerProjectile.Travelled > 0f,
                "Actual frame updates do not advance the pause projectile fixtures");
            Vector3 enemyPosition = enemyProjectile.transform.position, playerPosition = playerProjectile.transform.position;
            float enemyDistance = enemyProjectile.Travelled, playerDistance = playerProjectile.Travelled;
            AudioSource[] voices = Voices(audio); bool audioDevicePlaying = Array.Exists(voices, voice => voice.isPlaying);
            int active = audio.ActiveVoices; game.PauseGame();
            for (int frame = 0; frame < 4; frame++) yield return null;
            Require(audio.IsSuspended && audio.ActiveVoices == active && Array.TrueForAll(voices, voice => !voice.isPlaying),
                "Pause does not suspend voices and retain their occupied state");
            float[] sampleTimes = Array.ConvertAll(voices, voice => voice.time);
            for (int frame = 0; frame < 6; frame++) yield return null;
            for (int i = 0; i < voices.Length; i++) Require(Mathf.Abs(voices[i].time - sampleTimes[i]) < .015f, "Paused voice advances its playhead");
            Require(enemyProjectile.Flying && playerProjectile.Flying
                && Vector3.Distance(enemyPosition, enemyProjectile.transform.position) < .0001f
                && Vector3.Distance(playerPosition, playerProjectile.transform.position) < .0001f
                && Mathf.Abs(enemyDistance - enemyProjectile.Travelled) < .0001f
                && Mathf.Abs(playerDistance - playerProjectile.Travelled) < .0001f,
                "Pause retires or moves a live enemy/player projectile");
            AudioSource[] missionSources = audio.transform.GetComponentsInChildren<AudioSource>(true);
            Require(Array.FindAll(missionSources, source => source.name == "Battlefield ambience").Length == 1
                && Array.TrueForAll(missionSources, source => !source.isPlaying), "Pause leaves a duplicate or still-playing mission ambience bed");
            game.ResumeGame(); yield return null;
            Require(!audio.IsSuspended && audio.ActiveVoices == active, "Resume discards or remains suspended on occupied voices");
            Require(enemyProjectile.Flying && playerProjectile.Flying && enemyProjectile.Travelled > enemyDistance + .001f
                && playerProjectile.Travelled > playerDistance + .001f, "Live frame resume does not continue retained projectile flight");
            if (audioDevicePlaying) Require(Array.Exists(voices, voice => voice.isPlaying), "Audio sources do not resume playback");
            Debug.Log("COMBAT_AUDIO_PAUSE_PASS voicesRetained=" + active + " pausedPlayheads=STILL resumed=PASS devicePlayback=" + (audioDevicePlaying ? "VERIFIED" : "HEADLESS_NO_OUTPUT"));
            Debug.Log("COMBAT_PROJECTILE_PAUSE_PASS actualFrameUpdates=PASS enemyAndPlayer=RETAINED pausedPositionsAndTravel=STILL resumeFlight=PASS");
            enemyProjectile.Retire(); playerProjectile.Stop();
            audio.StopAll();
        }

        private static void ValidateSharedEnemyFeedback(Transform root, PlayerController player, CombatAudio audio, CombatPresentation presentation)
        {
            // The actual enemy effects service lives below a Projectile Root.
            // Resolving only GetComponent there once created another 24-voice
            // pool and another ambience bed instead of sharing the mission pool.
            EnemyAttackEffects attacks = root.GetComponentInChildren<EnemyAttackEffects>();
            Require(attacks != null && attacks.transform != root, "No nested actual enemy projectile effects service");
            audio.StopAll(); Vector3 point = player.transform.position + Vector3.forward * 3f;
            foreach (EnemyShotStyle style in Enum.GetValues(typeof(EnemyShotStyle)))
            {
                int played = audio.PlayedCount;
                attacks.Muzzle(point, Vector3.forward, style);
                Require(audio.PlayedCount == played + 1, "Nested enemy muzzle does not use the shared mission audio pool: " + style);
                attacks.Impact(point, Vector3.up, style, Color.red);
                if (style == EnemyShotStyle.Rocket || style == EnemyShotStyle.Cannon)
                    Require(HasCue(audio, "explosion"), "Actual enemy explosive impact omits explosion audio: " + style);
            }
            Require(CombatAudio.Get(attacks.transform) == audio && CombatPresentation.Get(attacks.transform) == presentation,
                "Nested projectile feedback does not resolve shared mission presentation/audio");
            Require(root.GetComponentsInChildren<CombatAudio>(true).Length == 1
                && root.GetComponentsInChildren<CombatPresentation>(true).Length == 1,
                "Enemy feedback allocates a second mission voice or presentation pool");
            AudioSource[] sources = root.GetComponentsInChildren<AudioSource>(true);
            OperationMusic[] scores=root.GetComponentsInChildren<OperationMusic>(true);
            Require(scores.Length==1,"Missing or duplicate mission music transport");
            foreach(string cue in OperationMusic.Cues)
                Require(Array.FindAll(sources,source=>source.name==cue && source.clip!=null && source.clip.name==cue).Length==1,
                    "Missing or duplicate phase-aligned music layer: "+cue);
            Require(sources.Length == CombatAudio.VoiceLimit + 1 + OperationMusic.Cues.Length && Voices(audio).Length == CombatAudio.VoiceLimit
                && Array.FindAll(sources, source => source.name == "Battlefield ambience").Length == 1,
                "Nested enemy effects expand the 24 combat voices or create multiple ambience beds");
            Debug.Log("COMBAT_NESTED_ENEMY_POOL_PASS actualMuzzleStyles=5 rocketCannonImpacts=PASS missionPools=1 voices=24 ambienceBeds=1 musicTransports=1 musicLayers=3");
        }

        private void CaptureFeedback(Transform root, PlayerController player, CombatPresentation presentation,
            CombatExplosionEffects explosions, MissionFaction faction)
        {
            string folder = Path.GetFullPath("Art/Audio/Previews"); Directory.CreateDirectory(folder);
            GameObject holder = new GameObject("Feedback screenshot fixture"); holder.transform.SetParent(root, false);
            Camera camera = new GameObject("Feedback validation camera").AddComponent<Camera>();
            camera.transform.SetParent(holder.transform, false); camera.enabled = false;
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.025f, .028f, .035f);
            camera.nearClipPlane = .02f; camera.farClipPlane = 50f;
            TextMesh label = new GameObject("Feedback panel caption").AddComponent<TextMesh>();
            label.transform.SetParent(camera.transform, false);
            label.font = Field<Font>(game.Hud, "font"); label.fontSize = 60; label.characterSize = .055f;
            label.anchor = TextAnchor.UpperLeft; label.color = new Color(.95f, .95f, .9f);
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            Light key = new GameObject("Feedback preview key").AddComponent<Light>(); key.transform.SetParent(holder.transform, false);
            key.type = LightType.Directional; key.intensity = 1.1f; key.color = new Color(1f, .91f, .8f);
            key.transform.rotation = Quaternion.Euler(45f, -32f, 0f);
            Texture2D montage = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            Color[] background = new Color[1600 * 900]; for (int i = 0; i < background.Length; i++) background[i] = camera.backgroundColor;
            montage.SetPixels(background);
            CombatSurface[] kinds = { CombatSurface.Soil, CombatSurface.Stone, CombatSurface.Wood, CombatSurface.Metal };
            Color[] colors = { new Color(.39f, .31f, .20f), new Color(.43f, .47f, .49f), new Color(.40f, .21f, .09f), new Color(.29f, .36f, .4f) };
            var materials = new List<Material>();
            Renderer[] playerRenderers = player.GetComponentsInChildren<Renderer>(true);
            bool[] rendererStates = Array.ConvertAll(playerRenderers, renderer => renderer.enabled);
            foreach (Renderer renderer in playerRenderers) renderer.enabled = false;
            try
            {
                for (int panel = 0; panel < 4; panel++)
                {
                    Vector3 point = new Vector3(1190f + panel * 8f, 30f, 1100f);
                    RaycastHit hit = SurfaceFixture(holder.transform, kinds[panel], point);
                    Material material = new Material(Shader.Find("Universal Render Pipeline/Lit")); materials.Add(material);
                    material.SetColor("_BaseColor", colors[panel]); material.SetFloat("_Smoothness", panel == 3 ? .42f : .08f);
                    material.SetFloat("_Metallic", panel == 3 ? .8f : 0f);
                    Renderer renderer = hit.collider.GetComponent<Renderer>();
                    if (renderer != null) renderer.sharedMaterial = material;
                    else
                    {
                        Terrain ground = hit.collider.GetComponent<Terrain>(); ground.drawHeightmap = false;
                        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube); visual.transform.SetParent(holder.transform, false);
                        visual.transform.position = point - Vector3.up * .101f; visual.transform.localScale = new Vector3(2f, .2f, 2f);
                        visual.GetComponent<Collider>().enabled = false; visual.GetComponent<Renderer>().sharedMaterial = material;
                    }
                    Teleport(player, point + Vector3.up * .1f);
                    for (int mark = 0; mark < 6; mark++)
                    {
                        Vector3 from = point + new Vector3((mark % 3 - 1) * .43f, 2f, (mark / 3 - .5f) * .65f);
                        Require(hit.collider.Raycast(new Ray(from, Vector3.down), out RaycastHit sample, 4f), "Screenshot mark fixture ray missed");
                        presentation.SurfaceImpact(sample);
                    }
                    camera.orthographic = true; camera.orthographicSize = 1.32f; camera.aspect = 1f;
                    camera.transform.SetPositionAndRotation(point + new Vector3(0f, 4.5f, -1.2f), Quaternion.Euler(75f, 0f, 0f));
                    label.text = kinds[panel].ToString().ToUpperInvariant();
                    label.transform.position = camera.ViewportToWorldPoint(new Vector3(.06f, .94f, .5f));
                    Texture2D tile = Capture(camera, 400, 400);
                    try { montage.SetPixels(panel * 400, 500, 400, 400, tile.GetPixels()); }
                    finally { Object.DestroyImmediate(tile); }
                }
                Vector3 blast = new Vector3(1195f, 30.2f, 1120f);
                GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.SetParent(holder.transform, false);
                floor.transform.position = blast - Vector3.up * .7f; floor.transform.localScale = new Vector3(28f, 1f, 22f);
                floor.GetComponent<Renderer>().sharedMaterial = materials[0];
                Teleport(player, blast + Vector3.back * 5f); player.gameObject.SetActive(false);
                foreach (ParticleSystem emitter in OwnEmitters(explosions)) emitter.Clear();
                explosions.Burst(blast, new Color(1f, .52f, .12f), 4f);
                foreach (ParticleSystem emitter in OwnEmitters(explosions)) emitter.Simulate(.11f, false, false, true);
                Require(explosions.LiveParticles > 0, "Screenshot captures no explosion particles");
                camera.orthographic = false; camera.fieldOfView = 43f;
                camera.transform.position = blast + new Vector3(-5.4f, 3.8f, -7f); camera.transform.LookAt(blast + Vector3.up * .9f);
                label.text = "SHARED EXPLOSION EFFECTS";
                label.characterSize = .027f;
                camera.aspect = 1600f / 500f;
                label.transform.position = camera.ViewportToWorldPoint(new Vector3(.035f, .92f, 2f));
                Texture2D explosion = Capture(camera, 1600, 500);
                try { montage.SetPixels(0, 0, 1600, 500, explosion.GetPixels()); }
                finally { Object.DestroyImmediate(explosion); }
                montage.Apply();
                File.WriteAllBytes(Path.Combine(folder, faction + "_CombatFeedback.png"), montage.EncodeToPNG());
                Debug.Log("COMBAT_FEEDBACK_PREVIEW_PASS faction=" + faction + " surfacePanels=SoilStoneWoodMetal explosionParticles=" + explosions.LiveParticles);
                player.gameObject.SetActive(true); player.enabled = false; player.Weapon.enabled = false; player.Stratagem.enabled = false;
            }
            finally
            {
                if (player != null) player.gameObject.SetActive(true);
                for (int i = 0; i < playerRenderers.Length; i++) if (playerRenderers[i] != null) playerRenderers[i].enabled = rendererStates[i];
                Object.DestroyImmediate(montage); Object.DestroyImmediate(holder);
                foreach (Material material in materials) Object.DestroyImmediate(material);
            }
        }

        private static Texture2D Capture(Camera camera, int width, int height)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = new RenderTexture(width, height, 24);
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply(); return texture;
            }
            catch { Object.DestroyImmediate(texture); throw; }
            finally { camera.targetTexture = null; RenderTexture.active = previous; Object.DestroyImmediate(target); }
        }
        private static ParticleSystem[] OwnEmitters(CombatExplosionEffects explosions)
        { return new[] { Field<ParticleSystem>(explosions, "fire"), Field<ParticleSystem>(explosions, "dust"), Field<ParticleSystem>(explosions, "debris") }; }
        private static void CheckExplosions(PlayerController player, CombatAudio audio, CombatExplosionEffects explosions)
        {
            ParticleSystem[] emitters = OwnEmitters(explosions); Light[] lights = Field<Light[]>(explosions, "lights");
            Require(CombatExplosionEffects.Get(explosions.transform) == explosions, "Effect acquisition duplicates its mission component");
            Require(emitters.Length == 3 && lights.Length == 2 && Array.TrueForAll(emitters, emitter => emitter != null)
                && Array.TrueForAll(lights, light => light != null), "Explosion pool does not contain exactly three emitters and two lights");
            int children = explosions.transform.childCount, bursts = explosions.BurstCount, maximum = 0;
            foreach (ParticleSystem emitter in emitters) maximum += emitter.main.maxParticles;
            for (int i = 0; i < 160; i++) explosions.Burst(player.transform.position + Vector3.forward * (2f + i % 5), Color.red, 8f);
            Require(explosions.BurstCount == bursts + 160 && explosions.LiveParticles > 0 && explosions.LiveParticles <= maximum
                && explosions.transform.childCount == children, "Repeated explosions grow objects or exceed shared particle limits");
            foreach (ParticleSystem emitter in emitters) Require(emitter.particleCount <= emitter.main.maxParticles, "Emitter exceeds maxParticles");
            Require(Array.TrueForAll(emitters, emitter => emitter.transform.parent == explosions.transform)
                && Array.TrueForAll(lights, light => light.transform.parent == explosions.transform), "Explosion effects are not mission-owned reusable children");
            Require(Array.FindAll(lights, light => light.enabled).Length <= 2, "Explosions allocate excessive lights");
            int particles = explosions.LiveParticles, played = audio.PlayedCount;
            explosions.Burst(player.transform.position + Vector3.right * 180f, Color.red, 20f);
            Require(explosions.LiveParticles == particles && audio.PlayedCount == played, "Remote explosion still emits particles or schedules distant audio");
            Debug.Log("COMBAT_EXPLOSION_POOL_PASS bursts=160 emitters=3 lights=2 liveParticles=" + particles + " particleCap=" + maximum + " farSuppressed=PASS");
        }
        private void CleanupOwned()
        { foreach (Object value in owned) if (value != null) Object.Destroy(value); owned.Clear(); }
        private void Cleanup()
        { if (game != null && game.State == GameState.Paused) game.ResumeGame(); CombatAudio.MasterVolume = originalVolume; CleanupOwned(); }
    }
}
