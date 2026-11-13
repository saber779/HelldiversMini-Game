using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class HudController
    {
        private Vector2 missionScroll;
        private string displayMessage;
        private void DrawMissionSelection()
        {
            Matrix4x4 previous=GUI.matrix;Color background=GUI.backgroundColor;
            float scale=Mathf.Min(1f,UiWidth/960f,UiHeight/640f);
            Vector2 canvas=new Vector2(UiWidth/scale,UiHeight/scale);
            GUI.matrix=previous*Matrix4x4.Scale(new Vector3(scale,scale,1));GUI.backgroundColor=new Color(.15f,.20f,.17f);
            DrawRect(new Rect(0,0,canvas.x,canvas.y),new Color(.018f,.026f,.024f,.99f));
            float width=Mathf.Min(canvas.x-48f,1320f),left=(canvas.x-width)*.5f;
            DrawRect(new Rect(left,26,4,58),EquipmentGold);
            GUI.Label(new Rect(left+18,20,width-18,45),"选择任务",CachedStyle(240,titleStyle,fontSize:32));
            GUI.Label(new Rect(left+18,68,width-18,28),"① 任务  →  ② 落点  →  ③ 配装     ·     "+GameContent.GetFactionName(game.SelectedFaction)
                +" · "+GameContent.GetDifficulty(game.SelectedDifficulty).Name,smallStyle);
            Rect viewport=new Rect(left,116,width,canvas.y-194);
            float cardWidth=(width-32f)*.5f,cardHeight=Mathf.Clamp((viewport.height-20f)/3f,148,210);
            missionScroll=GUI.BeginScrollView(viewport,missionScroll,new Rect(0,0,width-20f,3*(cardHeight+10f)),false,true);
            for(int i=0;i<MissionOperation.TypeCount;i++)
            {
                MissionType type=(MissionType)i;Rect card=new Rect(i%2*(cardWidth+10),i/2*(cardHeight+10),cardWidth,cardHeight);
                bool selected=game.SelectedMissionType==type;EquipmentPanel(card,selected,EquipmentGold);
                if(GUI.Button(card,GUIContent.none,GUIStyle.none))game.SelectedMissionType=type;
                GUI.Label(new Rect(card.x+16,card.y+12,card.width-32,32),MissionOperation.Name(type),
                    CachedStyle(241,bodyStyle,fontSize:20,fontStyle:FontStyle.Bold,color:selected?EquipmentGold:Color.white));
                GUI.Label(new Rect(card.x+16,card.y+54,card.width-32,card.height-92),GameSettings.FormatHints(MissionOperation.Description(type)),
                    CachedStyle(242,smallStyle,fontSize:15,wordWrap:true));
                GUI.Label(new Rect(card.x+16,card.yMax-29,card.width-32,23),selected?"● 已选择":type==MissionType.FrontierOperation?"多阶段任务 · 推荐试玩":"点击选择行动",smallStyle);
            }
            GUI.EndScrollView();
            if(GUI.Button(new Rect(left,canvas.y-56,140,38),"← 返回战线",buttonStyle))game.BackToMainMenu();
            if(GUI.Button(new Rect(left+width-190,canvas.y-56,190,38),"选择落地点 →",selectedButtonStyle))game.OpenDeploymentMap();
            GUI.matrix=previous;GUI.backgroundColor=background;
        }
        private void DrawDisplaySettings(float width)
        {
            GUI.Label(new Rect(16,4,width-32,28),"显示模式",bodyStyle);
            float half=(width-40)/2f;
            GUIStyle regular=CachedStyle(243,buttonStyle,fontSize:16,alignment:TextAnchor.MiddleCenter,padding:stanceButtonPadding);
            GUIStyle selectedMode=CachedStyle(249,selectedButtonStyle,fontSize:16,alignment:TextAnchor.MiddleCenter,padding:stanceButtonPadding);
            if(GUI.Button(new Rect(16,38,half,34),"窗口模式",DisplaySettings.Mode==FullScreenMode.Windowed?selectedMode:regular))
                ApplyDisplay(new Vector2Int(Screen.width,Screen.height),FullScreenMode.Windowed);
            if(GUI.Button(new Rect(24+half,38,half,34),"无边框全屏",DisplaySettings.Mode!=FullScreenMode.Windowed?selectedMode:regular))
                ApplyDisplay(new Vector2Int(Screen.currentResolution.width,Screen.currentResolution.height),FullScreenMode.FullScreenWindow);
            GUI.Label(new Rect(16,84,width-32,25),"窗口大小 / 渲染分辨率",bodyStyle);
            float itemWidth=(width-48)/3f;
            for(int i=0;i<DisplaySettings.Sizes.Length;i++)
            {
                Vector2Int size=DisplaySettings.Sizes[i];
                bool selected=Screen.width==size.x&&Screen.height==size.y;
                if(GUI.Button(new Rect(16+i%3*(itemWidth+8),116+i/3*38,itemWidth,32),size.x+" × "+size.y,
                    CachedStyle(selected?250:244,selected?selectedButtonStyle:buttonStyle,fontSize:13,alignment:TextAnchor.MiddleCenter,padding:stanceButtonPadding)))ApplyDisplay(size,DisplaySettings.Mode);
            }
            GUI.Label(new Rect(16,204,width*.34f,26),"界面大小",bodyStyle);
            InterfaceScale = GUI.HorizontalSlider(new Rect(width*.34f,208,width*.66f-104f,20),InterfaceScale,.85f,1.4f);
            GUI.Label(new Rect(width-84,202,68,28),Mathf.RoundToInt(InterfaceScale*100f)+"%",CachedStyle(252,bodyStyle,alignment:TextAnchor.MiddleRight));
            GUI.Label(new Rect(16,250,width-32,60),displayMessage??"当前 "+Screen.width+" × "+Screen.height+"。界面随分辨率自动放大，可进一步调整；设置自动保留。",
                CachedStyle(245,smallStyle,fontSize:13,wordWrap:true));
        }
        private void ApplyDisplay(Vector2Int size,FullScreenMode mode)
        {
            Vector2Int applied=DisplaySettings.Apply(size,mode);
            displayMessage="已应用 "+applied.x+" × "+applied.y+" · "+(mode==FullScreenMode.Windowed?"窗口":"无边框全屏");
        }
    }
}
