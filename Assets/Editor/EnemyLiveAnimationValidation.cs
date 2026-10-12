using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class EnemyLiveAnimationValidation
    {
        private const string Key="MiniHelldivers.EnemyLiveAnimationValidation";
        public static void Run()
        {
            RosterAssetImporter.Prepare();
            EnemySkeletalAssetSetup.Prepare();
            EnemySkeletalValidation.ValidateAssets();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity"); SessionState.SetBool(Key,true);
            Resume(); EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (!SessionState.GetBool(Key,false)) return;
            EditorApplication.update-=Begin; EditorApplication.update+=Begin;
        }
        private static void Begin()
        {
            if (!EditorApplication.isPlaying) return;
            GameManager game=Object.FindObjectOfType<GameManager>(); if (game==null) return;
            EditorApplication.update-=Begin;
            try
            {
                game.StartMission(2,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,MissionFaction.Terminids);
                EnemySpawner spawner=Object.FindObjectOfType<EnemySpawner>(); spawner.StopAllCoroutines(); spawner.enabled=false;
                foreach (EnemyController enemy in Object.FindObjectsOfType<EnemyController>()) Object.DestroyImmediate(enemy.gameObject);
                game.Player.enabled=false; game.Player.Weapon.enabled=false; game.Player.Stratagem.enabled=false; game.Hud.enabled=false;
                new GameObject("Enemy live validation driver").AddComponent<EnemyLiveAnimationDriver>().Initialize(game,spawner);
            }
            catch (Exception e) { Finish(false,e.ToString()); }
        }
        internal static void Finish(bool success,string message)
        {
            SessionState.SetBool(Key,false);
            if (success) Debug.Log(message); else Debug.LogError("ENEMY_LIVE_ANIMATION_FAIL "+message);
            EditorApplication.Exit(success ? 0 : 1);
        }
    }

    [DefaultExecutionOrder(10000)]
    internal sealed class EnemyLiveAnimationDriver : MonoBehaviour
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private readonly List<EnemyController> enemies=new List<EnemyController>();
        private readonly List<Transform[]> bones=new List<Transform[]>();
        private readonly List<Quaternion[]> rendered=new List<Quaternion[]>();
        private readonly List<Vector3[]> restSkin=new List<Vector3[]>();
        private readonly List<SkinnedMeshRenderer> skins=new List<SkinnedMeshRenderer>();
        private readonly List<float> deformation=new List<float>();
        private Camera camera;
        private Mesh baked;
        private int frame,renderCount,baseline;
        private float overwritten;
        private double started;
        internal void Initialize(GameManager game,EnemySpawner spawner)
        {
            baseline=EnemySkeletalAnimation.LiveGraphCount; started=EditorApplication.timeSinceStartup;
            Vector3 center=new Vector3(1100f,20f,1100f);
            GameObject floor=GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position=center-Vector3.up*0.5f;
            floor.transform.localScale=new Vector3(220f,1f,220f);
            CharacterController playerCapsule=game.Player.GetComponent<CharacterController>(); playerCapsule.enabled=false;
            game.Player.transform.position=center;
            foreach (EnemyKind kind in Enum.GetValues(typeof(EnemyKind)))
            {
                int index=enemies.Count;
                Vector3 point=center+new Vector3((index%10-5)*12f,0.1f,(index/10)*17f);
                EnemyController enemy=EnemyController.Spawn(spawner.transform,point,kind,1f,1f,spawner);
                Set(enemy,"stunTimer",999f); enemy.GetComponent<CharacterController>().Move(Vector3.down*0.2f);
                enemies.Add(enemy); bones.Add(enemy.GetComponentsInChildren<Transform>());
                rendered.Add(new Quaternion[bones[index].Length]); deformation.Add(0f);
                skins.Add(Array.Find(enemy.GetComponentsInChildren<SkinnedMeshRenderer>(),s=>s.name.EndsWith("LOD0")));
                Require(enemy.AnimationRig.UsesAuthoredAnimations,"No live skeletal graph: "+kind);
                enemy.transform.Find("Body").GetComponent<LODGroup>().ForceLOD(0);
            }
            camera=new GameObject("Enemy live camera").AddComponent<Camera>(); camera.enabled=false;
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camera.fieldOfView=45f; camera.farClipPlane=65f; camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.11f,.15f,.19f);
            baked=new Mesh(); Time.captureDeltaTime=1f/60f;
            RenderPipelineManager.endCameraRendering+=OnRendered;
        }
        private void Update()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup-started<180d,"Live skeletal check timed out");
                if (frame>=670) return;
                foreach (EnemyController enemy in enemies)
                {
                    Set(enemy,"stunTimer",0f);
                    Vector3 velocity=frame>=120 && frame<300 ? Vector3.forward*2.8f : Vector3.zero;
                    enemy.GetComponent<CharacterController>().Move((velocity+Vector3.down*2f)*Time.deltaTime);
                    Set(enemy,"visualVelocity",velocity); Set(enemy,"hasTarget",frame>=300);
                    Set(enemy,"attackDuration",2f);
                    Set(enemy,"attackTimer",frame>=300 && frame<420 ? 2f*(1f-(frame-300)/120f) : 0f);
                    Set(enemy,"firingBurst",frame>=420 && frame<500);
                    Set(enemy,"callWindup",frame>=500 && frame<620 ? 2.3f*(1f-(frame-500)/120f) : 0f);
                    if (frame>=420 && frame<500 && frame%13==0) enemy.AnimationRig.NotifyShot();
                    if (frame==620) enemy.AnimationRig.NotifyHit(Vector3.right+Vector3.forward,40f);
                }
            }
            catch(Exception e) { Fail(e); }
        }
        private void LateUpdate()
        {
            try
            {
                frame++;
                if (frame<670)
                {
                    for (int i=0;i<enemies.Count;i++)
                    {
                        Set(enemies[i],"stunTimer",999f);
                        for(int b=0;b<bones[i].Length;b++) rendered[i][b]=bones[i][b].localRotation;
                    }
                    if(frame==100) foreach(SkinnedMeshRenderer skin in skins) { skin.BakeMesh(baked,false); restSkin.Add(baked.vertices); }
                    if(frame==250 || frame==385)
                    {
                        for(int i=0;i<skins.Count;i++)
                        {
                            skins[i].BakeMesh(baked,false); Vector3[] moved=baked.vertices;
                            for(int v=0;v<moved.Length;v++) deformation[i]=Mathf.Max(deformation[i],Vector3.Distance(restSkin[i][v],moved[v]));
                        }
                    }
                    if(frame==100 || frame==200 || frame==215 || frame==230 || frame==245 || frame==355 || frame==385 || frame==570)
                        foreach (EnemyKind kind in new[]{EnemyKind.Warrior,EnemyKind.Trooper,EnemyKind.Titan,EnemyKind.AnnihilatorTank})
                            Capture(enemies.Find(e=>e.Kind==kind),frame==100 ? "Idle" : frame<300 ? "Walk_"+frame : frame<400 ? "Attack_"+frame : "Call");
                    Aim(enemies[1]); camera.Render();
                    if(frame%120==0) Debug.Log("ENEMY_LIVE_PROGRESS frames="+frame+" graphs="+EnemySkeletalAnimation.LiveGraphCount+" renderOverwrite="+overwritten);
                    return;
                }
                if(frame==670)
                {
                    for(int i=0;i<enemies.Count;i++) Require(deformation[i]>0.015f,"Rendered skin does not deform: "+enemies[i].Kind+" "+deformation[i]);
                    Require(renderCount>300 && overwritten<0.08f,"Final skeleton overwritten before rendering: "+overwritten);
                    foreach(EnemyController enemy in enemies) enemy.TakeDamage(100000f,enemy.Position,Vector3.forward,ArmorClass.Heavy);
                }
                if(frame==730) foreach(EnemyKind kind in new[]{EnemyKind.Warrior,EnemyKind.Trooper}) Capture(enemies.Find(e=>e.Kind==kind),"Death");
                if(frame<1280) return;
                foreach(EnemyController enemy in enemies) Require(enemy==null,"Dead skeleton survived cleanup deadline");
                Require(EnemySkeletalAnimation.LiveGraphCount==baseline,"Dead enemies leaked animation graphs");
                EnemyLiveAnimationValidation.Finish(true,"ENEMY_LIVE_ANIMATION_PASS types=20 frames="+frame+" renderFrames="+renderCount
                    +" renderOverwrite="+overwritten+" actualSkins=DEFORMED deathAndGraphCleanup=PASS"); enabled=false;
            }
            catch(Exception e) { Fail(e); }
        }
        private void OnRendered(ScriptableRenderContext context,Camera drawn)
        {
            if(drawn!=camera || frame>=670) return;
            renderCount++;
            for(int i=0;i<bones.Count;i++) for(int b=0;b<bones[i].Length;b++)
                overwritten=Mathf.Max(overwritten,Quaternion.Angle(rendered[i][b],bones[i][b].localRotation));
        }
        private void Aim(EnemyController enemy)
        {
            Bounds bounds=skins[enemies.IndexOf(enemy)].bounds;
            float size=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z)*1.1f;
            camera.transform.position=bounds.center+new Vector3(1f,.45f,1.25f).normalized*size*1.75f;
            camera.transform.LookAt(bounds.center);
        }
        private void Capture(EnemyController enemy,string action)
        {
            Aim(enemy);
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Art","Enemies","Previews","Skeletal")); Directory.CreateDirectory(folder);
            RenderTexture rt=new RenderTexture(900,720,24); RenderTexture old=RenderTexture.active;
            Texture2D shot=new Texture2D(900,720,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt; camera.Render(); RenderTexture.active=rt;
                shot.ReadPixels(new Rect(0,0,900,720),0,0); shot.Apply();
                File.WriteAllBytes(Path.Combine(folder,enemy.Kind+"_"+action+".png"),shot.EncodeToPNG());
            }
            finally { camera.targetTexture=null; RenderTexture.active=old; DestroyImmediate(shot); DestroyImmediate(rt); }
        }
        private static void Require(bool ok,string message) { if(!ok) throw new InvalidOperationException(message); }
        private static void Set(object target,string field,object value) { target.GetType().GetField(field,Private).SetValue(target,value); }
        private void Fail(Exception e) { enabled=false; EnemyLiveAnimationValidation.Finish(false,e.ToString()); }
        private void OnDestroy() { RenderPipelineManager.endCameraRendering-=OnRendered; if(baked!=null) DestroyImmediate(baked); }
    }
}
