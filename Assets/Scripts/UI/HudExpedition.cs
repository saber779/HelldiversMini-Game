using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class HudController
    {
        internal bool TacticalMapOpen { get { return tacticalMapOpen; } }
        internal bool CloseTacticalMap() { bool wasOpen=tacticalMapOpen;tacticalMapOpen=false;return wasOpen; }
        private Vector2 reconScroll, workbenchScroll;
        private bool earlyExtractionConfirmation;
        private string fieldMessage;
        private ExpeditionArchive cachedArchive;
        private RectOffset fieldButtonPadding;
        private FieldResources displayedCargo;
        private int displayedModules=-1;
        private string cargoHeader,cargoSummary;
        private GUIStyle FieldButtonStyle(bool selected=false)
        {return CachedStyle(selected?353:352,selected?selectedButtonStyle:buttonStyle,fontSize:14,alignment:TextAnchor.MiddleCenter,padding:fieldButtonPadding ?? (fieldButtonPadding = new RectOffset(8,8,3,3)),wordWrap:true);}
        private ExpeditionArchive Archive { get { return cachedArchive ?? (cachedArchive=ExpeditionArchive.Load()); } }
        internal void RefreshArchive() { cachedArchive=null; }

        private void DrawExpeditionStatus()
        {
            var expedition=game.Mission!=null?game.Mission.Expedition:null;if(expedition==null)return;
            var cargo=expedition.Carried;
            if(displayedModules!=expedition.Modules.Count||displayedCargo.Alloy!=cargo.Alloy||displayedCargo.Chitin!=cargo.Chitin||displayedCargo.Cores!=cargo.Cores||displayedCargo.Samples!=cargo.Samples)
            {
                displayedCargo=cargo;displayedModules=expedition.Modules.Count;cargoSummary=cargo.Summary;
                cargoHeader="物资 "+cargo.Count+" / "+FieldExpedition.Capacity+" · 组件 "+displayedModules+" / 2";
            }
            Rect mini=GetMiniMapRect();
            float width=mini.width;
            Rect panel=new Rect(mini.x,mini.yMax+38f,width,79f);
            DrawRect(panel,new Color(.02f,.035f,.032f,.88f));
            GUI.Label(new Rect(panel.x+8,panel.y+3,width-16,22),cargoHeader,smallStyle);
            GUI.Label(new Rect(panel.x+8,panel.y+27,width-16,44),cargoSummary,
                CachedStyle(340,smallStyle,fontSize:12,wordWrap:true));
            if(expedition.ScanningSite!=null&&!expedition.ScanningSite.Revealed)
            {
                float left=UiWidth*.5f-155f,top=UiHeight*.5f+62f;
                GUI.Label(new Rect(left,top,310f,24f),"侦察 "+expedition.ScanningSite.Title+" · 保持瞄准",centerStyle);
                DrawBar(new Rect(left,top+28f,310f,7f),expedition.ScanProgress,new Color(.2f,.85f,.8f));
            }
        }
        private void DrawReconPanel(Rect map)
        {
            var expedition=game.Mission!=null?game.Mission.Expedition:null;if(expedition==null)return;
            Color oldBackground=GUI.backgroundColor;GUI.backgroundColor=new Color(.15f,.22f,.18f);
            Rect panel=new Rect(map.xMax+14f,map.y,288f,map.height);
            DrawRect(panel,new Color(.035f,.055f,.05f,.98f));
            GUI.Label(new Rect(panel.x+12,panel.y+10,panel.width-24,27),"侦察与路线",subtitleStyle);
            Rect viewport=new Rect(panel.x+6,panel.y+44,panel.width-12,panel.height-52);
            float content=234f+expedition.Sites.Count*42f+(expedition.SelectedSite!=null?240f:0f);
            reconScroll=GUI.BeginScrollView(viewport,reconScroll,new Rect(0,0,viewport.width-20,content));
            float width=viewport.width-30,y=0;
            GUI.Label(new Rect(8,y,width,74),"140米内持续瞄准据点2.5秒完成侦察；也可靠近节点按住交互键读取。地图敌人显示规则保持不变。",
                CachedStyle(341,smallStyle,fontSize:13,wordWrap:true));y+=80;
            for(int i=0;i<expedition.Sites.Count;i++)
            {
                var site=expedition.Sites[i];if(site==null)continue;
                bool destroyed=site.Source==null||site.Source.IsDestroyed;
                string label=site.Title+(destroyed?" · 已清除":site.Sabotaged?" · 已断供":site.Revealed?" · 已侦察":" · 待侦察");
                bool enabled=GUI.enabled;GUI.enabled=site.Revealed&&!destroyed;
                if(GUI.Button(new Rect(8,y,width,34),label,FieldButtonStyle(expedition.SelectedSite==site)))
                    expedition.SelectRecon(site,ReconRouteKind.Direct);
                GUI.enabled=enabled;y+=42;
            }
            var selected=expedition.SelectedSite;
            if(selected!=null)
            {
                GUI.Label(new Rect(8,y,width,60),selected.Weakness,CachedStyle(342,smallStyle,fontSize:13,wordWrap:true));y+=66;
                for(int i=0;i<3;i++)
                {
                    var kind=(ReconRouteKind)i;
                    string label=i==0?"正面接近 · 路程优先":i==1?"隐蔽接近 · 避开巡逻":"先断供 · 前往"+selected.NodeName;
                    if(GUI.Button(new Rect(8,y,width,34),label,FieldButtonStyle(expedition.SelectedRoute==kind)))expedition.SelectRecon(selected,kind);
                    y+=40;
                }
                GUI.Label(new Rect(8,y,width,70),expedition.Routes.Status,CachedStyle(343,smallStyle,fontSize:13,wordWrap:true));y+=78;
            }
            GUI.Label(new Rect(8,y,width,94),"蓝：正面　绿：隐蔽　橙：断供\n扇线：已侦察区域内敌人朝向与视距。\n材：回收物　遗：阵亡物资　改：工作台\n路线基于规划时地形与敌情；敌人仍会移动。",CachedStyle(344,smallStyle,fontSize:12,wordWrap:true));
            GUI.EndScrollView();
            GUI.backgroundColor=oldBackground;
        }
        private void DrawExpeditionMap(Rect rect, bool local)
        {
            var expedition=game.Mission!=null?game.Mission.Expedition:null;if(expedition==null)return;
            Rect bounds=local?MiniMapWorldBounds():new Rect();
            foreach(var pickup in expedition.Pickups)
            {
                if(pickup==null||pickup.Collected)continue;
                bool known=pickup.DeathBag||(pickup.Position-game.Player.transform.position).sqrMagnitude<95f*95f;
                if(!known)foreach(var site in expedition.Sites)if(site!=null&&site.Revealed&&(site.SourcePosition-pickup.Position).sqrMagnitude<70f*70f){known=true;break;}
                if(!known||local&&!bounds.Contains(new Vector2(pickup.Position.x,pickup.Position.z)))continue;
                DrawMapMarker(FieldMapPoint(rect,bounds,pickup.Position,local),pickup.DeathBag?EquipmentGold:new Color(.35f,.9f,.65f),local?13:16,pickup.Marker);
            }
            foreach(var bench in expedition.Benches)
                if(bench!=null&&(!local||bounds.Contains(new Vector2(bench.Position.x,bench.Position.z))))
                    DrawMapMarker(FieldMapPoint(rect,bounds,bench.Position,local),new Color(.3f,.7f,1f),local?14:17,"改");
            foreach(var site in expedition.Sites)
                if(site!=null&&site.Revealed&&site.Source!=null&&!site.Source.IsDestroyed&&(!local||bounds.Contains(new Vector2(site.Position.x,site.Position.z))))
                    DrawMapMarker(FieldMapPoint(rect,bounds,site.Position,local),site.Sabotaged?new Color(.3f,.7f,.55f):new Color(1f,.6f,.15f),local?13:16,site.Sabotaged?"停":"断");
            if(local)return;
            var route=expedition.Routes.Path;
            Color line=expedition.SelectedRoute==ReconRouteKind.Direct?new Color(.2f,.7f,1f):expedition.SelectedRoute==ReconRouteKind.Covered?new Color(.25f,1f,.5f):new Color(1f,.65f,.2f);
            for(int i=1;i<route.Count;i++)DrawFieldLine(FieldMapPoint(rect,bounds,route[i-1],false),FieldMapPoint(rect,bounds,route[i],false),line,2f);
            foreach(var enemy in EnemyController.Active)
            {
                if(enemy==null||enemy.IsDead)continue;
                bool known=false;foreach(var site in expedition.Sites)if(site!=null&&site.Revealed&&(site.SourcePosition-enemy.Position).sqrMagnitude<90f*90f){known=true;break;}
                if(!known)continue;
                Vector3 origin=enemy.Position;float range=enemy.ReconDetectionRange;
                Vector2 a=FieldMapPoint(rect,bounds,origin,false);
                Vector3 left=Quaternion.Euler(0,-48,0)*enemy.transform.forward*range,right=Quaternion.Euler(0,48,0)*enemy.transform.forward*range;
                DrawFieldLine(a,FieldMapPoint(rect,bounds,origin+left,false),new Color(1f,.38f,.2f,.38f),1f);
                DrawFieldLine(a,FieldMapPoint(rect,bounds,origin+right,false),new Color(1f,.38f,.2f,.38f),1f);
                DrawFieldLine(a,FieldMapPoint(rect,bounds,origin+enemy.transform.forward*12f,false),new Color(1f,.65f,.3f,.8f),1.5f);
                if(enemy.HasPatrolRoute&&!enemy.IsInCombat)DrawFieldLine(a,FieldMapPoint(rect,bounds,enemy.PatrolDestination,false),new Color(1f,.7f,.2f,.3f),1f);
            }
        }
        private Vector2 FieldMapPoint(Rect rect,Rect bounds,Vector3 point,bool local)
        {return local?LocalMapWorldToScreen(rect,bounds,point):MapWorldToScreen(rect,new Vector2(Mathf.Clamp(point.x,-MissionBuilder.MapHalfExtent,MissionBuilder.MapHalfExtent),Mathf.Clamp(point.z,-MissionBuilder.MapHalfExtent,MissionBuilder.MapHalfExtent)));}
        private void DrawFieldLine(Vector2 a,Vector2 b,Color color,float thickness)
        {
            var matrix=GUI.matrix;var previous=GUI.color;Vector2 offset=b-a;
            GUI.color=color;GUIUtility.RotateAroundPivot(Mathf.Atan2(offset.y,offset.x)*Mathf.Rad2Deg,a);
            GUI.DrawTexture(new Rect(a.x,a.y-thickness*.5f,offset.magnitude,thickness),whiteTexture);
            GUI.matrix=matrix;GUI.color=previous;
        }
        private void DrawWorkbench()
        {
            var expedition=game.Mission!=null?game.Mission.Expedition:null;if(expedition==null||expedition.OpenBench==null)return;
            Color oldBackground=GUI.backgroundColor;GUI.backgroundColor=new Color(.15f,.22f,.18f);
            DrawRect(new Rect(0,0,UiWidth,UiHeight),new Color(.01f,.02f,.02f,.8f));
            float width=Mathf.Min(720f,UiWidth-40f),height=Mathf.Min(590f,UiHeight-40f);
            Rect panel=new Rect((UiWidth-width)*.5f,(UiHeight-height)*.5f,width,height);
            DrawRect(panel,new Color(.035f,.055f,.05f,.98f));DrawBorder(panel,new Color(.3f,.7f,1f),2f);
            GUI.Label(new Rect(panel.x+20,panel.y+12,width-40,32),"现场改装 · "+expedition.Modules.Count+" / 2",subtitleStyle);
            GUI.Label(new Rect(panel.x+20,panel.y+49,width-40,44),"携带："+expedition.Carried.Summary+"\n组件在本次行动与重部署间保留，返舰后清空；拆除不返还材料。",CachedStyle(345,smallStyle,fontSize:13,wordWrap:true));
            Rect view=new Rect(panel.x+12,panel.y+103,width-24,height-174);
            workbenchScroll=GUI.BeginScrollView(view,workbenchScroll,new Rect(0,0,view.width-20,FieldModuleCatalog.All.Length*122f));
            float rowWidth=view.width-28;
            for(int i=0;i<FieldModuleCatalog.All.Length;i++)
            {
                var module=FieldModuleCatalog.All[i];float y=i*122f;
                GUI.Label(new Rect(10,y,rowWidth-140,24),FieldModuleCatalog.Name(module),bodyStyle);
                GUI.Label(new Rect(10,y+28,rowWidth-20,42),FieldModuleCatalog.Effect(module),CachedStyle(346,smallStyle,fontSize:13,wordWrap:true));
                GUI.Label(new Rect(10,y+73,rowWidth-144,34),FieldModuleCatalog.Cost(module).Summary,CachedStyle(347,smallStyle,fontSize:12,wordWrap:true));
                bool installed=expedition.Has(module);
                bool old=GUI.enabled;GUI.enabled=installed||(expedition.Modules.Count<2&&expedition.Carried.Covers(FieldModuleCatalog.Cost(module)));
                if(GUI.Button(new Rect(rowWidth-120,y+73,116,32),installed?"拆除组件":"安装组件",FieldButtonStyle(installed)))
                {
                    if(installed){if(expedition.RemoveModule(module))fieldMessage="组件已拆除，材料不返还";}
                    else{expedition.TryInstall(module,out string message);fieldMessage=message;}
                }
                GUI.enabled=old;
            }
            GUI.EndScrollView();
            GUI.Label(new Rect(panel.x+20,panel.yMax-62,width-160,45),fieldMessage??"工作台不会暂停战场，请先确认周围安全。",CachedStyle(348,smallStyle,fontSize:13,wordWrap:true));
            if(GUI.Button(new Rect(panel.xMax-130,panel.yMax-52,110,34),"关闭 · Esc",FieldButtonStyle()))expedition.CloseWorkbench();
            GUI.backgroundColor=oldBackground;
        }
        private void DrawEarlyExtractionConfirmation(Rect panel)
        {
            var expedition=game.Mission!=null?game.Mission.Expedition:null;
            GUI.Label(new Rect(24,78,panel.width-48,168),"确认提前撤离？\n\n未完成主线不算胜利，带回携带材料的60%（各项向下取整）。落在地图上的物资不会自动带回。\n仍需输入撤离手势、投掷信标、在撤离区等待25秒并登舰。",bodyStyle);
            if(expedition!=null)GUI.Label(new Rect(24,252,panel.width-48,64),"预计带回："+expedition.SettlementPreview(false).Summary,bodyStyle);
            if(GUI.Button(new Rect(24,334,panel.width-48,44),"确认请求提前撤离",selectedButtonStyle))
            {earlyExtractionConfirmation=false;game.ResumeGame();game.Mission.RequestEarlyExtraction();}
            if(GUI.Button(new Rect(24,392,panel.width-48,44),"取消",buttonStyle))earlyExtractionConfirmation=false;
        }
    }
}
