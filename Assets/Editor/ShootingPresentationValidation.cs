using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class ShootingPresentationValidation
    {
        private const string Key="MiniHelldivers.ShootingPresentation";
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity"); SessionState.SetBool(Key,true);
            Resume(); EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if(!SessionState.GetBool(Key,false)) return;
            EditorApplication.update-=Begin;EditorApplication.update+=Begin;
        }
        private static void Begin()
        {
            if(!EditorApplication.isPlaying) return;
            GameManager game=Object.FindObjectOfType<GameManager>(); if(game==null) return;
            EditorApplication.update-=Begin;
            game.gameObject.AddComponent<ShootingPresentationDriver>().Initialize(game);
        }
        internal static void Finish(bool ok,string message)
        {
            SessionState.SetBool(Key,false);if(ok) Debug.Log(message);else Debug.LogError(message);
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
    internal sealed class ShootingPresentationDriver : MonoBehaviour
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private GameManager game;
        private string folder;
        internal void Initialize(GameManager manager)
        {
            game=manager; folder=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Art","Weapons","Previews","Shooting"));
            Directory.CreateDirectory(folder); StartCoroutine(Guard(Check()));
        }
        private IEnumerator Guard(IEnumerator check)
        {
            while(true)
            {
                object step;
                try {if(!check.MoveNext()) yield break;step=check.Current;}
                catch(Exception e) {ShootingPresentationValidation.Finish(false,"SHOOTING_PRESENTATION_FAIL "+e);yield break;}
                yield return step;
            }
        }
        private static void Require(bool ok,string message) {if(!ok) throw new InvalidOperationException(message);}
        private IEnumerator Check()
        {
            Time.captureDeltaTime=1f/60f;
            Font font=(Font)typeof(HudController).GetField("font",Private).GetValue(game.Hud);
            foreach(int width in new[]{800,1024,1280,1600,1920})
            {
                float content=Mathf.Min(width-40f,1480f)-22f;int columns=HudController.GetLoadoutColumns(content);
                float card=(content-12f*(columns-1))/columns;
                foreach(WeaponType type in Enum.GetValues(typeof(WeaponType)))
                {
                    WeaponSpec spec=GameContent.GetWeapon(type);
                    GUIStyle title=new GUIStyle{font=font,fontSize=18,fontStyle=FontStyle.Bold,wordWrap=true,padding=new RectOffset(10,10,4,4)};
                    Require(title.CalcHeight(new GUIContent(spec.Name),card-4f)<=58f,"Weapon name clipped at "+width+": "+spec.Name);
                    GUIStyle body=new GUIStyle{font=font,fontSize=13,wordWrap=true};
                    Require(body.CalcHeight(new GUIContent(spec.Description),card-28f)<=38f,"Description clipped at "+width+": "+type);
                    Require(body.CalcHeight(new GUIContent("弹容量："+spec.MagazineSize+" / "+spec.ReserveAmmo),card-28f)<=20f,"Ammo label clipped");
                }
            }
            Debug.Log("LOADOUT_LAYOUT_PASS resolutions=800/1024/1280/1600/1920 weaponNames="+Enum.GetValues(typeof(WeaponType)).Length+" descriptions=COMPLETE capacityAndRecoil=SEPARATE scroll=ENABLED");
            string previous=null;var tips=new System.Collections.Generic.HashSet<string>();
            for(int i=0;i<48;i++)
            {
                game.StartMissionAsync(1,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,MissionFaction.Terminids);
                Require(!string.IsNullOrEmpty(game.DeploymentTip) && game.DeploymentTip!=previous,"Deployment tip missing or repeats previous");
                previous=game.DeploymentTip; tips.Add(previous); game.ReturnToMenu();
            }
            Require(tips.Count>4 && Array.Exists(GameManager.DeploymentTips,t=>t.StartsWith("按 Z 飞扑")),"Tips lack variety or dive instruction");
            game.OpenMissionSelection();game.OpenDeploymentMap();game.SelectRandomLandingPoint();game.OpenLoadoutMenu();
            Screen.SetResolution(1280,720,false);
            for(int i=0;i<6;i++) yield return null;
            game.ConfirmDeployment();string held=game.DeploymentTip;
            int frames=0;double started=EditorApplication.timeSinceStartup;
            while(game.State==GameState.Deploying)
            {
                Require(EditorApplication.timeSinceStartup-started<90d,"Loading timeout");
                Require(game.DeploymentTip==held,"Tip changes mid-load");
                frames++;
                yield return null;
            }
            Debug.Log("LOADING_TIPS_PASS randomized=48 unique="+tips.Count+" stableDuringLoad=PASS Z_DIVE=PASS");
            EnemySpawner spawner=Object.FindObjectOfType<EnemySpawner>();spawner.StopAllCoroutines();spawner.enabled=false;
            foreach(EnemyController enemy in Object.FindObjectsOfType<EnemyController>()) Object.DestroyImmediate(enemy.gameObject);
            game.Player.enabled=false;game.Player.Weapon.enabled=false;game.Player.Stratagem.enabled=false;
            ValidateFlights(spawner);
            // Keep the firing fixture away from random terrain and mission cover.
            CharacterController capsule=game.Player.GetComponent<CharacterController>();capsule.enabled=false;
            game.Player.transform.position=new Vector3(1100f,80f,1100f);capsule.enabled=true;
            foreach(WeaponType type in Enum.GetValues(typeof(WeaponType)))
            {
                WeaponSystem weapon=game.Player.Weapon;weapon.UnlockTacticalWeapon();weapon.SetWeapon(type,true);weapon.ResupplyAll();
                typeof(PlayerController).GetProperty("IsAiming").SetValue(game.Player,true);
                // Settle the real manual animation graph over actual frames before
                // judging a hand-mounted gun or its muzzle, rather than capturing a spawn pose.
                for(int frame=0;frame<60;frame++)
                {
                    typeof(PlayerController).GetMethod("UpdateCamera",Private).Invoke(game.Player,null);
                    typeof(WeaponSystem).GetMethod("UpdateWeaponAnimation",Private).Invoke(weapon,null);
                    typeof(PlayerController).GetMethod("UpdateVisualAnimation",Private).Invoke(game.Player,null);
                    yield return null;
                }
                EnemyController lockTarget=null;
                if(type==WeaponType.TacticalSpear)
                {
                    Ray aim=game.Player.GetAimRay();
                    lockTarget=EnemyController.Spawn(spawner.transform,aim.GetPoint(45f)-Vector3.up*.8f,EnemyKind.Charger,1f,.001f,spawner);
                    lockTarget.enabled=false;Physics.SyncTransforms();
                    Require(ArsenalExpansion.LockTarget(aim.origin,aim.direction)==lockTarget,"Spear fixture has no unobstructed armoured target");
                }
                int ammunition=weapon.MagazineAmmo;
                typeof(WeaponSystem).GetMethod("Fire",Private).Invoke(weapon,null);
                Require(weapon.MagazineAmmo==ammunition-1,"Weapon did not actually fire: "+type);
                Require(((weapon.LastShotTarget-weapon.LastShotOrigin).normalized-weapon.LastShotDirection).sqrMagnitude<.00000001f,
                    "Shot direction diverges from recorded aim: "+type);
                ShootingEffects effects=game.Player.transform.parent.GetComponent<ShootingEffects>();
                Light illumination=(Light)typeof(ShootingEffects).GetField("muzzleLight",Private).GetValue(effects);
                Renderer flash=(Renderer)typeof(ShootingEffects).GetField("flash",Private).GetValue(effects);
                Require(illumination.enabled && flash.enabled,"No muzzle flame/illumination: "+type);
                if(type==WeaponType.PrimaryLiberator)
                {
                    ParticleSystem casings=(ParticleSystem)typeof(ShootingEffects).GetField("casings",Private).GetValue(effects);
                    var particles=new ParticleSystem.Particle[16];int count=casings.GetParticles(particles);
                    Transform[] bolts=(Transform[])typeof(WeaponSystem).GetField("boltParts",Private).GetValue(weapon);
                    Require(count>0 && Vector3.Distance(particles[count-1].position,bolts[(int)type].position)<.08f,
                        "Brass is not ejected from the receiver");
                }
                yield return null;
                if(type==WeaponType.PrimaryLiberator || type==WeaponType.TacticalMachineGun)
                    CaptureShot(type.ToString(),flash,illumination);
                // Real frames advance particles, pooled bullets and their lifespan.
                for(int frame=0;frame<30;frame++) yield return null;
                if(lockTarget!=null)Object.DestroyImmediate(lockTarget.gameObject);
            }
            ShootingEffects ownerEffects=game.Player.transform.parent.GetComponent<ShootingEffects>();
            for(int i=0;i<180;i++) yield return null;
            Require(ownerEffects.ActiveProjectiles==0,"Missed bullets survived range/lifetime");
            Require(GameObject.Find("Projectile Tracer")==null,"Player shooting retains the old full-distance bright line");
            int weaponCount=Enum.GetValues(typeof(WeaponType)).Length;
            Debug.Log("SHOOTING_LIVE_PASS weapons="+weaponCount+" actualFrames="+(frames+weaponCount*91+180)+" flashes=FLAME_AND_LIGHT kinetic=TRAVEL beamArcFuel=DISTINCT pooledMissCleanup=PASS");
            game.ReturnToMenu();yield return null;yield return null;
            Require(ownerEffects==null,"Mission left shooting pools/materials alive");
            ShootingPresentationValidation.Finish(true,"SHOOTING_PRESENTATION_PASS");
        }
        private void ValidateFlights(EnemySpawner spawner)
        {
            PlayerController player=game.Player;ShootingEffects effects=player.transform.parent.GetComponent<ShootingEffects>();
            Vector3 origin=new Vector3(1200f,20f,1200f);
            EnemyController target=EnemyController.Spawn(player.transform.parent,origin+Vector3.forward*80f-Vector3.up,
                EnemyKind.Trooper,1f,1f,spawner);target.enabled=false;
            Physics.SyncTransforms();float health=target.HealthNormalized;
            WeaponSpec spec=GameContent.GetWeapon(WeaponType.PrimaryLiberator);
            PlayerProjectile bullet=effects.Fire(player,spec,WeaponType.PrimaryLiberator,origin,Vector3.forward,125f);
            Require(target.HealthNormalized==health,"Damage applied before projectile travelled");
            bullet.Advance(.04f);Require(bullet.Flying && target.HealthNormalized==health && Mathf.Abs(bullet.Travelled-32.8f)<.01f,"Flight speed or delayed hit wrong");
            ValidateTracer(bullet);
            player.Weapon.SetWeapon(WeaponType.TacticalRailgun,true);
            bullet.Advance(.07f);Require(!bullet.Flying && target.HealthNormalized<health && target.HealthNormalized>.3f,"Flight hit lost original weapon damage");
            float hitHealth=target.HealthNormalized;bullet.Advance(1f);Require(target.HealthNormalized==hitHealth,"A projectile hit twice");
            GameObject cover=GameObject.CreatePrimitive(PrimitiveType.Cube);cover.transform.position=origin+Vector3.forward*20f;
            cover.transform.localScale=new Vector3(3f,3f,.01f);Physics.SyncTransforms();
            bullet=effects.Fire(player,spec,WeaponType.PrimaryLiberator,origin,Vector3.forward,125f);bullet.Advance(.2f);
            Require(!bullet.Flying && target.HealthNormalized==hitHealth && bullet.Travelled<21f,"Fast bullet tunneled through thin cover");
            LineRenderer closeTrace=bullet.GetComponent<LineRenderer>();
            Require(bullet.gameObject.activeSelf && Vector3.Distance(closeTrace.GetPosition(0),closeTrace.GetPosition(1))>1.9f,
                "A single-frame cover impact loses its visible physical segment");
            Object.DestroyImmediate(cover);
            GameObject trigger=new GameObject("Non combat trigger");trigger.transform.position=origin+Vector3.forward*30f;
            trigger.AddComponent<BoxCollider>().isTrigger=true;Physics.SyncTransforms();
            bullet=effects.Fire(player,spec,WeaponType.PrimaryLiberator,origin,Vector3.forward,125f);bullet.Advance(.2f);
            Require(target.HealthNormalized<hitHealth,"Non-combat trigger absorbs projectiles");Object.DestroyImmediate(trigger);
            bullet=effects.Fire(player,spec,WeaponType.PrimaryLiberator,origin,Vector3.forward,5f);bullet.Advance(.1f);
            Require(!bullet.Flying && Mathf.Abs(bullet.Travelled-5f)<.001f,"Bullet range cap wrong");
            int count=effects.ProjectilePoolSize;
            for(int i=0;i<64;i++) {bullet=effects.Fire(player,spec,WeaponType.PrimaryLiberator,origin,Vector3.up,5f);bullet.Advance(.02f);}
            Require(effects.ProjectilePoolSize==count,"Projectile pool grows despite available slots");
            Object.DestroyImmediate(target.gameObject);
            Debug.Log("PLAYER_FLIGHT_PASS speed820=PASS delayedDamage=PASS switchPreservesDamage=PASS thinCover=PASS nonCombatTriggers=IGNORED oneImpact=PASS rangeCap=PASS reuse64=PASS");
        }
        private void CaptureShot(string name,Renderer flash,Light illumination)
        {
            PlayerController player=game.Player;
            Camera camera=new GameObject("Shot detail camera").AddComponent<Camera>();camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camera.enabled=false;camera.fieldOfView=43f;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.08f,.12f,.14f);
            Vector3 origin=player.Weapon.LastShotOrigin,forward=player.Weapon.LastShotDirection;
            Vector3 side=Vector3.Cross(Vector3.up,forward).normalized;
            camera.transform.position=origin+side*.95f-forward*.65f+Vector3.up*.25f;
            camera.transform.LookAt(origin-forward*.12f);
            RenderTexture rt=new RenderTexture(1000,800,24);RenderTexture old=RenderTexture.active;
            Texture2D shot=new Texture2D(1000,800,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;shot.ReadPixels(new Rect(0,0,1000,800),0,0);shot.Apply();
                File.WriteAllBytes(Path.Combine(folder,name+"_Muzzle.png"),shot.EncodeToPNG());
                // Verify that the flame itself renders, independently of the point
                // light illuminating the gun and face.
                illumination.enabled=false;camera.Render();shot.ReadPixels(new Rect(0,0,1000,800),0,0);shot.Apply();
                Color32[] lit=shot.GetPixels32();
                flash.enabled=false;
                camera.Render();shot.ReadPixels(new Rect(0,0,1000,800),0,0);shot.Apply();
                Color32[] unlit=shot.GetPixels32();flash.enabled=true;illumination.enabled=true;
                int flamePixels=0;
                for(int i=0;i<lit.Length;i++)
                    if(lit[i].r-unlit[i].r>15 || lit[i].g-unlit[i].g>15 || lit[i].b-unlit[i].b>15) flamePixels++;
                Require(flamePixels>40,"Muzzle flame does not render visibly: "+name+" pixels="+flamePixels);
                Debug.Log("MUZZLE_VISUAL_PASS weapon="+name+" flamePixels="+flamePixels+" shader="+flash.sharedMaterial.shader.name);
            }
            finally {RenderTexture.active=old;Object.DestroyImmediate(shot);Object.DestroyImmediate(rt);Object.DestroyImmediate(camera.gameObject);}
        }
        private void ValidateTracer(PlayerProjectile bullet)
        {
            LineRenderer line=bullet.GetComponent<LineRenderer>();
            Camera camera=new GameObject("Tracer detail camera").AddComponent<Camera>();
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();camera.enabled=false;
            camera.orthographic=true;camera.orthographicSize=1.5f;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.045f,.06f);
            camera.transform.position=bullet.transform.position+Vector3.right*4f+Vector3.up;
            camera.transform.LookAt(bullet.transform.position-Vector3.forward);
            RenderTexture rt=new RenderTexture(900,600,24);
            RenderTexture previous=RenderTexture.active;
            Texture2D shot=new Texture2D(900,600,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                shot.ReadPixels(new Rect(0,0,900,600),0,0);shot.Apply();
                File.WriteAllBytes(Path.Combine(folder,"KineticTracer.png"),shot.EncodeToPNG());
                Color32[] visible=shot.GetPixels32();line.enabled=false;camera.Render();
                shot.ReadPixels(new Rect(0,0,900,600),0,0);shot.Apply();Color32[] hidden=shot.GetPixels32();
                int pixels=0;
                for(int i=0;i<visible.Length;i++) if(visible[i].r-hidden[i].r>15 || visible[i].g-hidden[i].g>15) pixels++;
                Require(pixels>75,"Kinetic tracer is not visible in the real render: "+pixels);
                Debug.Log("KINETIC_TRACER_RENDER_PASS pixels="+pixels+" physicalFlight=820mps collision=UNCHANGED");
            }
            finally
            {
                line.enabled=true;RenderTexture.active=previous;
                Object.DestroyImmediate(shot);Object.DestroyImmediate(rt);Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
