using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class UnifiedPolishValidation
    {
        private const string Key = "MiniHelldivers.UnifiedPolish";
        public static void Prepare()
        {
            UnifiedSurfaceSetup.Prepare();
            foreach (string name in new[] { "Fabric", "Chitin", "Machined" })
            {
                string path = "Assets/Resources/SurfaceDetails/" + name + "_Normal.png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer.textureType != TextureImporterType.NormalMap || importer.sRGBTexture || !importer.mipmapEnabled)
                    throw new InvalidOperationException("Bad secondary normal import " + name);
                if (Resources.Load<Texture2D>("SurfaceDetails/" + name + "_Normal").width != 1024)
                    throw new InvalidOperationException("Reduced native detail " + name);
            }
            foreach (string path in new[] { "Weapons/Surfaces/Roster_PBR", "Enemies/Roster/Surfaces/Chitin", "Enemies/Roster/Surfaces/Machine",
                "Enemies/Roster/Warrior/Surfaces/Surface", "Enemies/Roster/Trooper/Surfaces/Surface", "Enemies/Scavenger/Scavenger_Chitin" })
            {
                var material = Resources.Load<Material>(path);
                if (!material.IsKeywordEnabled("_DETAIL_SCALED") || material.GetTexture("_DetailNormalMap") == null || ShaderUtil.ShaderHasError(material.shader))
                    throw new InvalidOperationException("Incomplete detail surface " + path);
            }
            foreach (string name in new[] { "MiniHelldivers/EnvironmentSurface", "MiniHelldivers/NaturalGround" })
                if (ShaderUtil.ShaderHasError(Shader.Find(name))) throw new InvalidOperationException("Shader error " + name);
            Debug.Log("UNIFIED_POLISH_ASSETS_PASS textures=7 nativeDetail=1024 materialFamilies=6 shaders=PASS");
        }
        public static void Run()
        {
            var view = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")); view.Show(); view.Focus(); view.maximized = true;
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity"); SessionState.SetBool(Key,true); Resume(); EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        { if (SessionState.GetBool(Key,false)) { EditorApplication.update -= Begin; EditorApplication.update += Begin; } }
        private static void Begin()
        {
            if (!EditorApplication.isPlaying) return;
            var game = Object.FindObjectOfType<GameManager>(); if (game == null) return;
            EditorApplication.update -= Begin; game.gameObject.AddComponent<UnifiedPolishDriver>().Initialize(game);
        }
        internal static void Finish(bool ok, string message)
        { SessionState.SetBool(Key,false); if (ok) Debug.Log(message); else Debug.LogError("UNIFIED_POLISH_FAIL " + message); EditorApplication.Exit(ok ? 0 : 1); }
    }
    internal sealed class UnifiedPolishDriver : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private const string Folder = "Art/UnifiedPolish/Previews/";
        private GameManager game; private DeploymentGuiHarness harness; private int errors;
        private EditorWindow view; private object group; private PropertyInfo selectedSize; private int originalSize, builtinCount, addedSizes;
        private double started;
        private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        private static T Field<T>(object owner, string name) { return (T)owner.GetType().GetField(name,Private).GetValue(owner); }
        private static void Set(object owner, string name, object value) { owner.GetType().GetField(name,Private).SetValue(owner,value); }
        internal void Initialize(GameManager owner)
        { game=owner;started=EditorApplication.timeSinceStartup;Directory.CreateDirectory(Folder);Application.logMessageReceived+=Log;StartCoroutine(Guard(Check())); }
        private void Log(string text,string stack,LogType type) { if (type==LogType.Error || type==LogType.Exception || type==LogType.Assert) errors++; }
        private IEnumerator Guard(IEnumerator work)
        {
            while (true)
            {
                object current;
                try { Require(EditorApplication.timeSinceStartup-started<480,"Timed out");if (!work.MoveNext()) yield break;current=work.Current; }
                catch (Exception e) { Restore();UnifiedPolishValidation.Finish(false,e.ToString());yield break; }
                if (current is IEnumerator nested) yield return Guard(nested); else yield return current;
            }
        }
        private IEnumerator Frames(int count) { for (int i=0;i<count;i++) yield return null; }
        private void SetSize(Vector2Int pixels)
        {
            Assembly assembly=typeof(EditorWindow).Assembly;
            if (view==null)
            {
                view=EditorWindow.GetWindow(assembly.GetType("UnityEditor.GameView"));
                selectedSize=view.GetType().GetProperty("selectedSizeIndex",All);originalSize=(int)selectedSize.GetValue(view);
                Type sizes=assembly.GetType("UnityEditor.GameViewSizes");
                object singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizes).GetProperty("instance",BindingFlags.Public|BindingFlags.Static|BindingFlags.FlattenHierarchy).GetValue(null);
                group=sizes.GetMethod("GetGroup").Invoke(singleton,new[]{Enum.Parse(assembly.GetType("UnityEditor.GameViewSizeGroupType"),"Standalone")});
                builtinCount=(int)group.GetType().GetMethod("GetBuiltinCount").Invoke(group,null);
            }
            Type kind=assembly.GetType("UnityEditor.GameViewSizeType"),sizeType=assembly.GetType("UnityEditor.GameViewSize");
            object size=Activator.CreateInstance(sizeType,All,null,new[]{Enum.Parse(kind,"FixedResolution"),(object)pixels.x,pixels.y,"Guide "+pixels},null);
            int index=builtinCount+(int)group.GetType().GetMethod("GetCustomCount").Invoke(group,null);
            group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});addedSizes++;
            selectedSize.SetValue(view,index);view.Repaint();
        }
        private IEnumerator Click(Vector2 point)
        {
            float scale=HudController.ScaleFor(harness.ScreenSize,HudController.InterfaceScale);
            foreach (EventType type in new[]{EventType.MouseDown,EventType.MouseUp})
            { harness.SendEvent(new Event{type=type,button=0,mousePosition=point*scale/EditorGUIUtility.pixelsPerPoint});harness.Repaint();yield return Frames(2); }
        }
        private IEnumerator Check()
        {
            game.StartMissionAsync(2,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,MissionFaction.Terminids);
            while (game.State==GameState.Deploying) yield return null;
            Require(game.State==GameState.Playing,"Mission failed");
            var spawner=Object.FindObjectOfType<EnemySpawner>();spawner.StopAllCoroutines();spawner.enabled=false;
            foreach (var enemy in EnemyController.Active.ToArray()) Object.DestroyImmediate(enemy.gameObject);
            CheckShoreline(spawner);
            game.PauseGame();yield return Frames(8);
            Vector3 position=game.Player.transform.position;float clock=Time.time;
            game.Hud.enabled=false;harness=ScriptableObject.CreateInstance<DeploymentGuiHarness>();harness.Hud=game.Hud;
            harness.ShowUtility();harness.position=new Rect(0,0,Mathf.Max(960,Screen.width),Mathf.Max(640,Screen.height));yield return Frames(4);
            Vector2 canvas=harness.ScreenSize/HudController.ScaleFor(harness.ScreenSize,HudController.InterfaceScale);
            Rect panel=HudController.GetPausePanelRect(canvas);
            Require(!Field<bool>(game.Hud,"settingsOpen"),"Pause opens detailed guide automatically");
            yield return Click(panel.position+new Vector2(panel.width*.5f,270));
            Require(Field<bool>(game.Hud,"settingsOpen"),"Actual settings click failed");
            float tabWidth=(panel.width-72f)/5f;
            yield return Click(panel.position+new Vector2(24f+4f*(tabWidth+6f)+tabWidth*.5f,89));
            Require(Field<int>(game.Hud,"settingsTab")==4,"Actual control guide click failed");
            harness.SendEvent(new Event{type=EventType.ScrollWheel,mousePosition=(panel.center+Vector2.up*60f)*HudController.ScaleFor(harness.ScreenSize,HudController.InterfaceScale)/EditorGUIUtility.pixelsPerPoint,delta=new Vector2(0,80)});
            yield return Frames(4);Require(Field<Vector2>(game.Hud,"pauseScroll").y>50,"Guide ignores mouse wheel");
            CheckBindings();
            harness.Close();harness=null;game.Hud.enabled=true;
            foreach (Vector2Int pixels in new[]{new Vector2Int(960,640),new Vector2Int(1920,1080),new Vector2Int(3840,2160)})
            {
                SetSize(pixels);yield return Frames(8);
                Set(game.Hud,"pauseScroll",Vector2.zero);yield return Capture("ControlGuide_"+pixels.x+"x"+pixels.y);
                Set(game.Hud,"pauseScroll",new Vector2(0,100000));yield return Capture("ControlGuideEnd_"+pixels.x+"x"+pixels.y);
            }
            Require(game.State==GameState.Paused && Time.time==clock && game.Player.transform.position==position,"Guide advances paused gameplay");
            Require(game.Hud.HandlePauseEscape() && Field<bool>(game.Hud,"settingsOpen") && Field<int>(game.Hud,"settingsTab")==0,"Guide Escape skips settings");
            Require(game.Hud.HandlePauseEscape() && !Field<bool>(game.Hud,"settingsOpen"),"Settings Escape skips pause");
            game.ResumeGame();game.Player.enabled=false;game.Player.Weapon.enabled=false;game.Player.Stratagem.enabled=false;game.Hud.enabled=false;
            SetSize(new Vector2Int(1920,1080));yield return Frames(5);
            for(int i=0;i<60;i++){typeof(PlayerController).GetMethod("UpdateVisualAnimation",Private).Invoke(game.Player,null);yield return null;}
            CheckAnimationTransitions();
            CaptureModels(spawner);
            Require(errors==0,"Runtime errors "+errors);
            Restore();UnifiedPolishValidation.Finish(true,"UNIFIED_POLISH_LIVE_PASS guideNativeClicks=PASS guideWheel=PASS resolutions=3 dynamicBindings=PASS stanceModes=PASS pauseFrozen=PASS animationRates=30/60/144 renderedAssets=PASS errors=0");
        }
        private IEnumerator Capture(string label)
        { yield return Frames(3);ScreenCapture.CaptureScreenshot(Folder+label+".png");yield return Frames(4); }
        private void CheckBindings()
        {
            KeyCode original=GameSettings.Binding(GameAction.Forward);
            string pref="MiniHelldivers.Binding.Forward";bool hadPref=PlayerPrefs.HasKey(pref);int oldPref=PlayerPrefs.GetInt(pref);
            bool crouch=PlayerStanceSettings.CrouchHold,prone=PlayerStanceSettings.ProneHold;
            try
            {
                KeyCode unused=new[]{KeyCode.F10,KeyCode.F11,KeyCode.F12}.First(k=>!GameSettings.Actions.Any(a=>GameSettings.Binding(a)==k));
                Require(GameSettings.TryBind(GameAction.Forward,unused,out string message),"Rebind failed "+message);
                Require(HudController.ControlGuideKeys(GameAction.Forward).Contains(GameSettings.KeyName(unused)),"Movement guide stale after rebind");
                Require(HudController.ControlGuideDescription(GameAction.Stratagem).Contains(GameSettings.KeyName(unused)) && HudController.ControlGuideDescription(GameAction.Sprint).Contains(GameSettings.KeyName(unused)),"Compound guide stale after rebind");
                PlayerStanceSettings.CrouchHold=true;PlayerStanceSettings.ProneHold=false;
                Require(HudController.ControlGuideDescription(GameAction.Crouch).Contains("按住") && HudController.ControlGuideDescription(GameAction.Prone).Contains("按一次"),"Stance mode hints stale");
            }
            finally
            { GameSettings.TryBind(GameAction.Forward,original,out _);if(hadPref)PlayerPrefs.SetInt(pref,oldPref);else PlayerPrefs.DeleteKey(pref);PlayerStanceSettings.CrouchHold=crouch;PlayerStanceSettings.ProneHold=prone;PlayerPrefs.Save(); }
        }
        private void CheckAnimationTransitions()
        {
            int baseline=EnemySkeletalAnimation.LiveGraphCount;
            foreach (EnemyKind kind in new[]{EnemyKind.Warrior,EnemyKind.Hunter,EnemyKind.Devastator})
                foreach (int rate in new[]{30,60,144})
                {
                    var model=Object.Instantiate(Resources.Load<GameObject>("Enemies/Roster/"+kind+"/"+kind));
                    var animation=new EnemySkeletalAnimation();Require(animation.Initialize(model,kind),"No animation "+kind);
                    var bones=model.GetComponentsInChildren<Transform>();Quaternion[] previous=bones.Select(b=>b.localRotation).ToArray();float maxStep=0;
                    try
                    {
                        for(int f=0;f<rate*5;f++)
                        {
                            float t=f/(float)rate;float attack=t>=1 && t<1.7f ? (t-1)/.7f : -1f;
                            float call=t>=2.4f && t<3.2f ? (t-2.4f)/.8f : -1f;
                            animation.Sample(t<.5f || t>=4.3f ? 0f : .8f,t*.8f,t,attack,call,1f/rate);
                            for(int i=0;i<bones.Length;i++)
                            { Quaternion q=bones[i].localRotation;Require(!float.IsNaN(q.x+q.y+q.z+q.w),"Invalid animation "+kind);if(f>2)maxStep=Mathf.Max(maxStep,Quaternion.Angle(previous[i],q));previous[i]=q; }
                        }
                        int evaluations=animation.EvaluationCount;animation.Sample(1,1,1,1,1,0);
                        Require(animation.EvaluationCount==evaluations,"Zero delta changes enemy pose");
            Require(maxStep<35,"Unbounded animation transition "+kind+" "+rate+" "+maxStep);
                        Debug.Log("UNIFIED_TRANSITION_PASS kind="+kind+" fps="+rate+" maxStep="+maxStep.ToString("F2"));
                    }
                    finally { animation.Dispose();Object.DestroyImmediate(model); }
                }
            Require(EnemySkeletalAnimation.LiveGraphCount==baseline,"Transition graphs leaked");
            var avatar=game.Player.Avatar;int count=avatar.ActionAnimation.EvaluationCount;
            avatar.SetPose(1,true,false,false,true,game.Player.transform.position+Vector3.forward*30,true,0,0);
            Require(avatar.ActionAnimation.EvaluationCount==count,"Zero delta changes player pose");
        }
        private static void CheckShoreline(EnemySpawner spawner)
        {
            var bed=new TerrainTriangleSampler(spawner.Terrain);float submergedError=0,samplerError=0;int samples=0;
            foreach(var filter in spawner.GetComponentsInChildren<MeshFilter>())
            {
                if(!(filter.name=="Continuous River" || filter.name=="Crater Lake" || filter.name.StartsWith("Landscape Lake") || filter.name.StartsWith("Natural Pool")))continue;
                Vector3[] vertices=filter.sharedMesh.vertices;
                for(int i=0;i<vertices.Length;i+=Mathf.Max(1,vertices.Length/150))
                {
                    Vector3 p=filter.transform.TransformPoint(vertices[i]);
                    float actual=BattlefieldArt.TriangleGround(spawner.Terrain,p);
                    samplerError=Mathf.Max(samplerError,Mathf.Abs(actual-bed.Height(p.x,p.z)));
                    submergedError=Mathf.Max(submergedError,actual-p.y);samples++;
                }
            }
            Require(samples>500 && samplerError<.002f && submergedError<.04f,"Water/terrain mismatch samples="+samples+" sampler="+samplerError+" water="+submergedError);
            Debug.Log("UNIFIED_SHORELINE_PASS samples="+samples+" samplerError="+samplerError+" submergedError="+submergedError+" renderedTriangles=YES");
        }
        private void CaptureModels(EnemySpawner spawner)
        {
            var key=new GameObject("Model inspection key").AddComponent<Light>();key.type=LightType.Directional;key.intensity=1.2f;key.transform.rotation=Quaternion.Euler(45,-35,0);
            Light previous=RenderSettings.sun;RenderSettings.sun=key;
            try
            {
                foreach(EnemyKind kind in new[]{EnemyKind.Hunter,EnemyKind.BileSpewer,EnemyKind.Charger,EnemyKind.Devastator,EnemyKind.Hulk})
                {
                    var enemy=EnemyController.Spawn(spawner.transform,new Vector3(1100,20,1100),kind,1,1,spawner);
                    enemy.enabled=false;
                    foreach(var lod in enemy.GetComponentsInChildren<LODGroup>())if(lod.enabled)lod.ForceLOD(0);
                    for(int i=0;i<20;i++)enemy.AnimationRig.Tick(Vector3.zero,1f/60f,false,false,-1,0,false,null,false);
                    RenderSubject(enemy.gameObject,"Enemy_"+kind);Object.DestroyImmediate(enemy.gameObject);
                }
                foreach(WeaponType type in new[]{WeaponType.PrimaryLiberator,WeaponType.TacticalMachineGun,WeaponType.TacticalRailgun})
                {
                    var parent=new GameObject("Weapon review");parent.transform.position=new Vector3(1100,20,1100);
                    Require(WeaponModelAsset.TryBuild(parent.transform,type,out GameObject model,out _,out _,out _),"No weapon "+type);
                    RenderSubject(model,"Weapon_"+type);Object.DestroyImmediate(parent);
                }
                RenderSubject(game.Player.Avatar.gameObject,"Player_Current");
            }
            finally { RenderSettings.sun=previous;Object.DestroyImmediate(key.gameObject); }
        }
        private static void RenderSubject(GameObject subject,string label)
        {
            var renderers=subject.GetComponentsInChildren<Renderer>().Where(r=>!r.name.EndsWith("LOD1") && !r.name.Contains("Shadow")).ToArray();
            Require(renderers.Length>0,"No rendered subject "+label);Bounds bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            var camera=new GameObject("Unified review camera").AddComponent<Camera>();camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;
            var data=camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();data.requiresDepthTexture=true;data.requiresColorTexture=true;
            camera.backgroundColor=new Color(.08f,.10f,.12f);camera.fieldOfView=38;camera.nearClipPlane=.03f;camera.farClipPlane=100;
            camera.transform.position=bounds.center+new Vector3(.9f,.3f,1.25f).normalized*bounds.size.magnitude*1.5f;camera.transform.LookAt(bounds.center);
            var target=RenderTexture.GetTemporary(1000,800,24);RenderTexture old=RenderTexture.active;var image=new Texture2D(1000,800,TextureFormat.RGB24,false);
            try { camera.targetTexture=target;camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1000,800),0,0);image.Apply();File.WriteAllBytes(Folder+label+".png",image.EncodeToPNG()); }
            finally { camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(image);Object.DestroyImmediate(camera.gameObject); }
        }
        private void Restore()
        {
            if(harness!=null){harness.Close();harness=null;}
            if(view!=null && selectedSize!=null)selectedSize.SetValue(view,originalSize);
            if(group!=null)for(int i=0;i<addedSizes;i++){int custom=(int)group.GetType().GetMethod("GetCustomCount").Invoke(group,null);group.GetType().GetMethod("RemoveCustomSize").Invoke(group,new object[]{builtinCount+custom-1});}
            addedSizes=0;Application.logMessageReceived-=Log;
        }
        private void OnDestroy(){Restore();}
    }
}
