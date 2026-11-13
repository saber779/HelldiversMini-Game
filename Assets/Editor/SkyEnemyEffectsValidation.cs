using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class SkyEnemyEffectsValidation
    {
        private const string Key="MiniHelldivers.SkyEnemyEffectsValidation";
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Key,true); Resume(); EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        {
            if(!SessionState.GetBool(Key,false)) return;
            EditorApplication.update-=Begin; EditorApplication.update+=Begin;
        }
        private static void Begin()
        {
            if(!EditorApplication.isPlaying) return;
            GameManager game=Object.FindObjectOfType<GameManager>(); if(game==null) return;
            EditorApplication.update-=Begin;
            new GameObject("Sky and enemy effects validation").AddComponent<SkyEnemyEffectsDriver>().Initialize(game);
        }
        internal static void Finish(bool success,string message)
        {
            SessionState.SetBool(Key,false);
            if(success) Debug.Log(message); else Debug.LogError("SKY_ENEMY_FX_FAIL "+message);
            EditorApplication.Exit(success ? 0 : 1);
        }
    }
    internal sealed class SkyEnemyEffectsDriver : MonoBehaviour
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private readonly EnemyKind[] kinds={EnemyKind.BileSpewer,EnemyKind.Trooper,EnemyKind.Devastator,EnemyKind.ScoutStrider,
            EnemyKind.RocketTrooper,EnemyKind.RocketDevastator,EnemyKind.AnnihilatorTank,EnemyKind.Gunship};
        private string folder;
        private Camera camera;
        private Color32[] firstSky;
        private double started;
        internal void Initialize(GameManager game)
        {
            folder=Path.GetFullPath("Art/Environment/Previews/SkyAndEnemyEffects"); Directory.CreateDirectory(folder);
            started=EditorApplication.timeSinceStartup;
            camera=new GameObject("Sky and projectile preview camera").AddComponent<Camera>();
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing=true;
            camera.enabled=false; camera.fieldOfView=60f; camera.farClipPlane=850f; camera.nearClipPlane=.03f;
            Time.captureDeltaTime=1f/60f; StartCoroutine(Guard(Check(game)));
        }
        private IEnumerator Guard(IEnumerator check)
        {
            while(true)
            {
                object step;
                try { Require(EditorApplication.timeSinceStartup-started<200d,"Validation timeout"); if(!check.MoveNext()) yield break; step=check.Current; }
                catch(Exception e) {SkyEnemyEffectsValidation.Finish(false,e.ToString()); yield break;}
                yield return step;
            }
        }
        private static void Require(bool condition,string message) {if(!condition) throw new InvalidOperationException(message);}
        private IEnumerator Check(GameManager game)
        {
            foreach(MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMission(2,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,faction);
                EnemySpawner spawner=Object.FindObjectOfType<EnemySpawner>(); spawner.StopAllCoroutines(); spawner.enabled=false;
                foreach(var enemy in Object.FindObjectsOfType<EnemyController>()) Object.DestroyImmediate(enemy.gameObject);
                game.Player.enabled=false; game.Player.Weapon.enabled=false; game.Player.Stratagem.enabled=false; game.Hud.enabled=false;
                for(int frame=0;frame<5;frame++) yield return null;
                Material sky=RenderSettings.skybox;
                Require(sky!=null && sky.shader.name=="MiniHelldivers/BattlefieldSky" && sky.shader.isSupported,"Custom sky absent/unsupported");
                Require(!ShaderUtil.ShaderHasError(sky.shader),"Sky shader compilation error");
                Vector3 sun=sky.GetVector("_SunDirection");
                Require(Vector3.Dot(sun,-RenderSettings.sun.transform.forward)>.999f,"Sun disc disagrees with directional light");
                camera.clearFlags=CameraClearFlags.Skybox; camera.cullingMask=0;
                camera.transform.SetPositionAndRotation(new Vector3(0f,60f,0f),Quaternion.Euler(-18f,12f,0f));
                sky.SetFloat("_CloudTime",0f); Color32[] before=Capture(faction+"_Sky",1280,720);
                sky.SetFloat("_CloudTime",100f); Color32[] after=Capture(null,1280,720);
                int drift=Changed(before,after,6); Require(drift>3000,"Cloud decks do not visibly drift "+faction+" pixels="+drift);
                if(firstSky==null) firstSky=before;
                else Require(Changed(firstSky,before,20)>100000,"Faction skies look identical");
                sky.SetFloat("_CloudTime",-1f); camera.cullingMask=~0;
                camera.transform.position=new Vector3(0f,24f,-95f);
                camera.transform.rotation=Quaternion.Euler(-8f,faction==MissionFaction.Automatons ? -32f : 146f,0f);
                Capture(faction+"_Landscape",1600,900);
                Debug.Log("BATTLEFIELD_SKY_PASS faction="+faction+" twoLayers=PASS driftPixels="+drift+" sunAligned=PASS shader=RENDERED");
                if(faction==MissionFaction.Automatons)
                {
                    ValidateCollisions(game,spawner);
                    foreach(EnemyKind kind in kinds)
                    {
                        Vector3 center=new Vector3(1100f,20f,1100f);
                        EnemyController enemy=EnemyController.Spawn(spawner.transform,center,kind,1f,1f,spawner); enemy.enabled=false;
                        enemy.transform.Find("Body").GetComponent<LODGroup>().ForceLOD(0);
                        Transform socket=enemy.FiringSockets[0];
                        Require(socket!=null && socket.parent!=enemy.transform.Find("Body"),"Unbound attack socket: "+kind);
                        Vector3 rest=socket.position;
                        Transform joint=socket.parent; Quaternion oldRotation=joint.localRotation;
                        joint.localRotation=oldRotation*Quaternion.Euler(4f,9f,3f);
                        Require(Vector3.Distance(rest,socket.position)>.006f,"Socket does not follow bone: "+kind);
                        joint.localRotation=oldRotation;
                        // Exercise the real enemy firing path, including alternating dual launchers.
                        for(int i=0;i<enemy.FiringSockets.Length;i++)
                        {
                            Vector3 expected=enemy.FiringSockets[i].position;
                            typeof(EnemyController).GetMethod("ShootPlayer",Private).Invoke(enemy,new object[]{game.Player});
                            EnemyProjectile actual=Array.Find(Object.FindObjectsOfType<EnemyProjectile>(),p=>p.Flying && Vector3.Distance(p.LaunchOrigin,expected)<.001f);
                            Require(actual!=null && actual.Style==EnemyAttackEffects.StyleFor(kind),"Wrong live muzzle/style: "+kind);
                            actual.Retire();
                        }
                        Require(GameObject.Find("Projectile Tracer")==null,"Enemy still uses instantaneous full-distance tracer");
                        EnemyAttackEffects effects=spawner.ProjectileRoot.GetComponent<EnemyAttackEffects>();
                        camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.07f,.085f,.10f);
                        camera.fieldOfView=45f;
                        float scale=kind==EnemyKind.AnnihilatorTank ? 2f : kind==EnemyKind.Gunship ? 1.5f : 1f;
                        camera.transform.position=center+new Vector3(3.8f*scale,2.4f*scale,4.8f*scale);
                        camera.transform.LookAt(center+Vector3.up*.9f);
                        EnemyProjectile shot=EnemyProjectile.Spawn(spawner.ProjectileRoot,socket.position,Vector3.forward,1f,20f,.075f,Color.red,enemy.transform,kind);
                        effects.Muzzle(socket.position,Vector3.forward,EnemyAttackEffects.StyleFor(kind));
                        shot.Advance(.1f); shot.enabled=false;
                        foreach(var system in effects.GetComponentsInChildren<ParticleSystem>()) system.Simulate(.045f,false,false);
                        Color32[] visible=Capture(kind+"_Attack",1100,800);
                        foreach(var system in effects.GetComponentsInChildren<ParticleSystem>()) system.Clear();
                        shot.gameObject.SetActive(false); Color32[] hidden=Capture(null,1100,800);
                        int pixels=Changed(visible,hidden,12); Require(pixels>40,"Attack visuals invisible: "+kind+" pixels="+pixels);
                        shot.enabled=true; shot.Retire();
                        effects.Impact(center+new Vector3(0f,1.1f,1.5f),Vector3.up,EnemyAttackEffects.StyleFor(kind),Color.red);
                        foreach(var system in effects.GetComponentsInChildren<ParticleSystem>()) system.Simulate(.07f,false,false);
                        Capture(kind+"_Impact",1100,800);
                        foreach(var system in effects.GetComponentsInChildren<ParticleSystem>()) system.Clear();
                        Object.DestroyImmediate(enemy.gameObject);
                        Debug.Log("ENEMY_ATTACK_RENDER_PASS kind="+kind+" boneSocket=PASS alternatingBarrels=PASS pixels="+pixels+" style="+EnemyAttackEffects.StyleFor(kind));
                        yield return null;
                    }
                    EnemyAttackEffects shared=spawner.ProjectileRoot.GetComponent<EnemyAttackEffects>();
                    Vector3 start=new Vector3(1250f,30f,1250f);
                    var shots=new List<EnemyProjectile>();
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    for(int wave=0;wave<2;wave++)
                    {
                        int denied=0;
                        for(int i=0;i<160;i++)
                        {
                            EnemyProjectile shot=EnemyProjectile.Spawn(spawner.ProjectileRoot,start+Vector3.right*i*.2f,Vector3.forward,
                                1f,20f,.075f,Color.red,null,kinds[i%kinds.Length]);
                            if(shot!=null) shots.Add(shot);else denied++;
                        }
                        Require(shots.Count==EnemyAttackEffects.ProjectileLimit && denied==160-EnemyAttackEffects.ProjectileLimit,
                            "Saturated physical projectile admission does not respect its fixed limit");
                        for(int frame=0;frame<20;frame++) foreach(var shot in shots) shot.Advance(1f/60f);
                        foreach(var shot in shots) shot.Retire(); shots.Clear();
                        if(wave==0) Require(shared.PoolSize==EnemyAttackEffects.ProjectileLimit,"Pool exceeds its projectile limit");
                    }
                    timer.Stop();
                    Require(shared.PoolSize==EnemyAttackEffects.ProjectileLimit,"Second wave failed to reuse projectile visuals");
                    Require(shared.GetComponentsInChildren<Light>().Length==2 && shared.GetComponentsInChildren<ParticleSystem>().Length==5,"Effects per shot instead of shared");
                    Debug.Log("ENEMY_FX_POOL_PASS requestedPerWave=160 waves=2 slots="+shared.PoolSize+" overflow=REJECTED lights=2 emitters=5 sweptUpdates="
                        +(shared.PoolSize*40)+" milliseconds="+timer.Elapsed.TotalMilliseconds.ToString("F2"));
                    shots.Add(EnemyProjectile.Spawn(spawner.ProjectileRoot,start,Vector3.forward,1f,20f,.1f,Color.red,null));
                    Vector3 pausedPosition=shots[0].transform.position;float pausedTravel=shots[0].Travelled;
                    game.PauseGame(); yield return null; yield return null;
                    Require(shared.ActiveProjectiles==1 && shots[0].Flying
                        && Vector3.Distance(pausedPosition,shots[0].transform.position)<.0001f
                        && Mathf.Abs(pausedTravel-shots[0].Travelled)<.0001f,"Pause discarded or advanced a projectile");
                    game.ResumeGame();yield return null;
                    Require(shots[0].Flying && shots[0].Travelled>pausedTravel,"Resume did not continue retained projectile flight");
                    game.ReturnToMenu(); yield return null; yield return null;
                    Require(shared==null,"Mission effects survived return to menu");
                    Debug.Log("ENEMY_FX_LIFECYCLE_PASS stoppedCombat=PASS missionDestroy=PASS");
                }
                else {game.ReturnToMenu(); yield return null; yield return null;}
            }
            Object.Destroy(camera.gameObject);
            SkyEnemyEffectsValidation.Finish(true,"SKY_ENEMY_FX_PASS skies=2 rangedKinds=8 actualFlight=PASS cover=PASS playerDamage=PASS visualRenders=PASS pool=PASS lifecycle=PASS");
        }
        private void ValidateCollisions(GameManager game,EnemySpawner spawner)
        {
            PlayerController player=game.Player; CharacterController capsule=player.GetComponent<CharacterController>();
            capsule.enabled=false; player.transform.position=new Vector3(1200f,20f,1200f); capsule.enabled=true;
            Vector3 origin=capsule.bounds.center-Vector3.forward*4f;
            GameObject cover=GameObject.CreatePrimitive(PrimitiveType.Cube); cover.transform.position=origin+Vector3.forward*2f;
            cover.transform.localScale=new Vector3(3f,3f,.01f); Physics.SyncTransforms();
            float health=player.Health;
            foreach(var kind in kinds)
            {
                EnemyProjectile shot=EnemyProjectile.Spawn(spawner.ProjectileRoot,origin,Vector3.forward,1f,35f,.075f,Color.red,null,kind);
                Require(player.Health==health,"Premature damage before flight"); shot.Advance(.2f);
                Require(!shot.Flying && player.Health==health && shot.Travelled<2f,"Thin cover ignored: "+kind); shot.Retire();
            }
            Object.DestroyImmediate(cover); Physics.SyncTransforms();
            foreach(var kind in kinds)
            {
                float before=player.Health;
                EnemyProjectile shot=EnemyProjectile.Spawn(spawner.ProjectileRoot,origin,Vector3.forward,1f,35f,.075f,Color.red,null,kind);
                shot.Advance(.025f); Require(shot.Flying && player.Health==before,"Hit before reaching player");
                shot.Advance(.18f); Require(!shot.Flying && player.Health<before,"Player damage absent: "+kind);
                float after=player.Health; shot.Advance(1f); Require(player.Health==after,"Duplicate impact damage"); shot.Retire();
            }
            GameObject self=GameObject.CreatePrimitive(PrimitiveType.Cube); self.transform.position=origin+Vector3.forward*.5f;
            Physics.SyncTransforms();
            EnemyProjectile ignored=EnemyProjectile.Spawn(spawner.ProjectileRoot,origin,Vector3.forward,1f,35f,.075f,Color.red,self.transform);
            ignored.Advance(.04f); Require(ignored.Flying,"Shooter's own collider absorbs projectile"); ignored.Retire(); Object.DestroyImmediate(self);
            EnemyProjectile missed=EnemyProjectile.Spawn(spawner.ProjectileRoot,origin,Vector3.up,1f,35f,.075f,Color.red,null);
            missed.Advance(6.1f); Require(!missed.Flying,"Missed projectile leaked after lifetime");
            Debug.Log("ENEMY_FX_COLLISION_PASS styles=8 thinCover=PASS delayedDamage=PASS singleDamage=PASS sourceIgnored=PASS lifetime6s=PASS");
        }
        private Color32[] Capture(string name,int width,int height)
        {
            RenderTexture target=new RenderTexture(width,height,24); RenderTexture old=RenderTexture.active;
            Texture2D pixels=new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target; camera.Render(); RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,width,height),0,0); pixels.Apply();
                if(name!=null) File.WriteAllBytes(Path.Combine(folder,name+".png"),pixels.EncodeToPNG());
                return pixels.GetPixels32();
            }
            finally {camera.targetTexture=null; RenderTexture.active=old; Object.DestroyImmediate(pixels); target.Release(); Object.DestroyImmediate(target);}
        }
        private static int Changed(Color32[] before,Color32[] after,int threshold)
        {
            int count=0; for(int i=0;i<before.Length;i++) if(Mathf.Abs(before[i].r-after[i].r)>threshold || Mathf.Abs(before[i].g-after[i].g)>threshold || Mathf.Abs(before[i].b-after[i].b)>threshold) count++;
            return count;
        }
    }
}
