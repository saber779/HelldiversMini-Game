using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace MiniHelldivers.Editor
{
    public static class DeploymentFlowValidation
    {
        private const string Key="MiniHelldivers.DeploymentFlow";
        public static void Run()
        {
            var view=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));view.Show();view.Focus();view.maximized=true;
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);Resume();EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod]private static void Resume(){if(SessionState.GetBool(Key,false))EditorApplication.update+=Begin;}
        private static void Begin(){if(!EditorApplication.isPlaying)return;var game=Object.FindObjectOfType<GameManager>();if(game==null)return;EditorApplication.update-=Begin;game.gameObject.AddComponent<DeploymentFlowDriver>().Initialize(game);}
        internal static void Finish(bool ok,string text){SessionState.SetBool(Key,false);if(ok)Debug.Log(text);else Debug.LogError("DEPLOYMENT_FLOW_FAIL "+text);EditorApplication.Exit(ok?0:1);}
    }
    internal sealed class DeploymentGuiHarness:EditorWindow
    {
        internal HudController Hud;
        internal Vector2 ScreenSize;
        private void OnGUI()
        {
            ScreenSize=new Vector2(Screen.width,Screen.height);
            // Editor utility windows use logical points; the player HUD uses
            // framebuffer pixels. Match the Game View's DPI conversion.
            Matrix4x4 previous=GUI.matrix;
            float pointsPerPixel=1f/EditorGUIUtility.pixelsPerPoint;
            GUI.matrix=previous*Matrix4x4.Scale(new Vector3(pointsPerPixel,pointsPerPixel,1));
            try {if(Hud!=null)typeof(HudController).GetMethod("OnGUI",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(Hud,null);}
            finally {GUI.matrix=previous;}
        }
    }
    // Send native editor GUI events to the production HUD control tree.
    internal sealed class DeploymentFlowDriver:MonoBehaviour
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private GameManager game;private DeploymentGuiHarness harness;private int errors;
        private static void Require(bool ok,string text){if(!ok)throw new InvalidOperationException(text);}
        private static void Set(object target,string name,object value){target.GetType().GetField(name,Private).SetValue(target,value);}
        private static T Field<T>(object target,string name){return (T)target.GetType().GetField(name,Private).GetValue(target);}
        private float Scale {get {return HudController.ScaleFor(harness.ScreenSize,HudController.InterfaceScale);} }
        private Vector2 Canvas {get {return harness.ScreenSize/Scale;} }
        internal void Initialize(GameManager value)
        {game=value;game.Hud.enabled=false;harness=ScriptableObject.CreateInstance<DeploymentGuiHarness>();harness.Hud=game.Hud;harness.ShowUtility();
            harness.position=new Rect(0,0,Mathf.Max(960,Screen.width),Mathf.Max(640,Screen.height));Application.logMessageReceived+=Log;StartCoroutine(Guard(Check()));}
        private void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)errors++;}
        private void OnDestroy(){Application.logMessageReceived-=Log;if(harness!=null)harness.Close();}
        private IEnumerator Guard(IEnumerator routine)
        {
            while(true){object item;try{if(!routine.MoveNext())yield break;item=routine.Current;}catch(Exception e){DeploymentFlowValidation.Finish(false,e.ToString());yield break;}
                if(item is IEnumerator child)yield return Guard(child);else yield return item;}
        }
        private IEnumerator Mouse(EventType type,Vector2 point,Vector2 delta=default)
        {
            harness.SendEvent(new Event{type=type,button=0,mousePosition=point*Scale/EditorGUIUtility.pixelsPerPoint,delta=delta});harness.Repaint();
            yield return null;yield return null;
        }
        private IEnumerator Click(Vector2 point){yield return Mouse(EventType.MouseDown,point);yield return Mouse(EventType.MouseUp,point);}
        private IEnumerator Capture(string name)
        {
            harness.Repaint();for(int i=0;i<3;i++)yield return null;
        }
        private IEnumerator Check()
        {
            for(int i=0;i<5;i++)yield return null;
            Require(game.SelectedSupports.Count==0 && !Field<bool>(game.Hud,"hasInspectedSupport"),"Fire support starts with an implicit selection");
            game.SelectFrontierPreset();Require(game.SelectedSupports.Count==0,"Recommended task silently equips fire support");
            game.BackToMainMenu();
            // The recommended task intentionally supplies a landing point. Clear
            // that fixture before exercising the separate no-landing guard.
            typeof(GameManager).GetProperty("HasSelectedLandingPoint").SetValue(game,false);
            foreach(Vector2 resolution in new[]{new Vector2(1920,1080),new Vector2(2560,1440),new Vector2(3840,2160)})
            {
                float factor=HudController.ScaleFor(resolution);
                Vector2 logical=resolution/factor;
                Require(factor>1f && logical.x>=960 && logical.y>=640,"Fullscreen UI does not scale safely "+resolution);
                Require(Mathf.Abs(350f*factor/resolution.x-.21875f)<.001f,"HUD size changes relative to fullscreen resolution");
            }
            Debug.Log("DEPLOYMENT_GUI_FIXTURE screen="+harness.ScreenSize+" window="+harness.position+" canvas="+Canvas+" scale="+Scale);
            game.OpenLoadoutMenu();game.ConfirmDeployment();Require(game.State==GameState.MainMenu,"Main menu bypasses mission and landing");
            game.OpenMissionSelection();Require(game.State==GameState.MissionSelection,"Mission page missing");
            float missionWidth=Mathf.Min(Canvas.x-48,1320),missionLeft=(Canvas.x-missionWidth)*.5f;
            yield return Click(new Vector2(missionLeft+(missionWidth-32)*.5f+45,148));
            yield return Capture("TaskSelection");
            Require(game.SelectedMissionType==MissionType.DataRecovery,"Task card click did not select data recovery");
            yield return Click(new Vector2(missionLeft+missionWidth-85,Canvas.y-38));
            Require(game.State==GameState.DeploymentMap,"Mission continuation skips landing map");
            game.OpenLoadoutMenu();Require(game.State==GameState.DeploymentMap,"No landing still permits loadout");
            HudController.DeploymentLayout(Canvas,out Rect map,out Rect info);
            float landingButtons = HudController.DeploymentFooterTop(Canvas.y,map)+22f;
            yield return Click(new Vector2(info.x+info.width*.24f,landingButtons));
            Require(game.HasSelectedLandingPoint,"Random landing button failed");Vector2 landing=game.SelectedLandingPoint;
            yield return Click(new Vector2(info.center.x+info.width*.25f,landingButtons));
            Require(game.State==GameState.LoadoutMenu,"Landing continuation does not open loadout");
            var scroll=Field<Vector2[]>(game.Hud,"weaponScroll");
            float width=Mathf.Min(Canvas.x-40,1480),left=(Canvas.x-width)*.5f;
            var body=new Vector2(width,Canvas.y-222);HudController.EquipmentLayout(body,40,out Rect grid,out Rect detail);
            Vector2 pointer=new Vector2(left+grid.width*.5f,148+grid.y+90);
            yield return Mouse(EventType.ScrollWheel,pointer,new Vector2(0,30));
            for(int i=0;i<4;i++)yield return null;
            Require(scroll[0].y>30,"Primary list ignores actual mouse wheel");
            yield return Mouse(EventType.ScrollWheel,pointer,new Vector2(0,1000));
            for(int i=0;i<4;i++)yield return null;
            float tile=HudController.EquipmentTileHeight(grid);int last=GameContent.PrimaryWeapons.Length-1;
            Vector2 lastCard=new Vector2(left+40,148+grid.y+(last/2)*(tile+10)-scroll[0].y+40);
            yield return Click(lastCard);
            Require(game.SelectedPrimary==GameContent.PrimaryWeapons[last],"Last weapon cannot be selected after wheel scrolling");
            yield return Capture("PrimaryWheelEnd");
            yield return Click(new Vector2(left+width*.5f,115));
            Require(Field<int>(game.Hud,"loadoutPage")==1,"Tactical tab click failed");
            yield return Mouse(EventType.ScrollWheel,pointer,new Vector2(0,60));
            Require(scroll[2].y>30,"Tactical list ignores wheel");
            yield return Click(new Vector2(left+width*.84f,115));
            Require(game.SelectedSupports.Count==0 && !Field<bool>(game.Hud,"hasInspectedSupport"),"Opening support page selects Eagle Airstrike");
            HudController.EquipmentLayout(body,82,out Rect supportGrid,out Rect supportDetail);
            yield return Click(new Vector2(left+40,148+supportGrid.y+35));
            Require(Field<bool>(game.Hud,"hasInspectedSupport") && game.SelectedSupports.Count==0,"Inspecting support automatically equips it");
            Vector2 equip=new Vector2(left+supportDetail.center.x,148+supportDetail.yMax-35);
            yield return Click(equip);Require(game.SelectedSupports.Count==1,"Manual equip failed");
            yield return Click(equip);Require(game.SelectedSupports.Count==0,"Cannot remove final support");
            yield return Mouse(EventType.ScrollWheel,pointer+Vector2.up*45,new Vector2(0,60));
            Require(Field<Vector2>(game.Hud,"supportScroll").y>30,"Support list ignores wheel");
            yield return Click(new Vector2(left+60,Canvas.y-38));
            Require(game.State==GameState.DeploymentMap&&game.SelectedLandingPoint==landing,"Back loses landing / wrong step");
            yield return Click(new Vector2(map.x+65,landingButtons));
            Require(game.State==GameState.MissionSelection&&game.SelectedMissionType==MissionType.DataRecovery,"Back loses selected task");
            game.BackToMainMenu();game.Hud.OpenSettings();Set(game.Hud,"settingsTab",3);yield return Capture("DisplaySettings");
            Require(game.Hud.HandlePauseEscape()&&game.State==GameState.MainMenu,"Settings Escape does not return to main menu");
            foreach(var mode in new[]{FullScreenMode.Windowed,FullScreenMode.FullScreenWindow})
                foreach(var size in DisplaySettings.Sizes)
                {var fitted=DisplaySettings.Fit(size,mode,1366,768);Require(fitted.x<=1366&&fitted.y<=768&&fitted.x>=640&&fitted.y>=480,"Window preset exceeds display");}
            Require(errors==0,"GUI/runtime errors="+errors);
            DeploymentFlowValidation.Finish(true,"DEPLOYMENT_FLOW_PASS taskLandingLoadout=PASS actualWheelAndLastWeapon=PASS tacticalAndSupportWheel=PASS backPreservesChoices=PASS menuDisplaySettings=PASS safeResolutionPresets=PASS guiErrors=0");
        }
    }
}
