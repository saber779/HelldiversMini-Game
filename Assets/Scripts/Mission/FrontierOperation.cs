using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    public enum FrontierStage { Intelligence, ClearSources, Upload, Extraction }

    // Progress belongs to the mission, so death never rebuilds stations or resets work.
    [DisallowMultipleComponent]
    public sealed class FrontierOperation : MonoBehaviour
    {
        public static readonly Vector2 RecommendedLanding = new Vector2(110f,-240f);
        public FrontierStage Stage { get; private set; }
        public MissionOperation Intelligence { get; private set; }
        public MissionOperation Uplink { get; private set; }
        public MissionOperation Radar { get; private set; }
        public readonly List<NestObjective> Targets = new List<NestObjective>(2);
        public bool RadarOnline { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public float ExtractionProgress { get; private set; }
        public float ExtractionDuration { get { return RadarOnline ? 70f : 90f; } }
        public float ExtractionSecondsRemaining { get { return Mathf.Max(0f,ExtractionDuration-ExtractionProgress); } }
        public bool ExtractionArrived { get { return ExtractionProgress>=ExtractionDuration; } }
        public int ExtractionWaves { get; private set; }
        public bool MainComplete { get { return Stage==FrontierStage.Extraction; } }
        public int DestroyedTargets { get { int n=0;foreach(var target in Targets)if(target==null || target.IsDestroyed)n++;return n; } }
        public string Briefing { get { return "回收情报 → 清除两处据点 → 上传防守 → 撤离\n可选雷达：侦测范围 +30 米，撤离等待缩短 20 秒。"; } }
        public string StatusText
        {
            get
            {
                string text=Stage==FrontierStage.Intelligence ? "1/4 回收前线情报 · "+Intelligence.StatusText
                    : Stage==FrontierStage.ClearSources ? "2/4 清除标记据点 · "+DestroyedTargets+" / "+Targets.Count
                    : Stage==FrontierStage.Upload ? "3/4 上传防守 · "+Uplink.StatusText : "4/4 呼叫撤离";
                return text+(RadarOnline ? " · 雷达在线" : "");
            }
        }
        private MissionContext context;
        private float nextAssault;
        private int extractionCue;
        public static Vector2 PlannedStation(int ordinal)
        { return ordinal==0 ? new Vector2(126f,-146f) : ordinal==1 ? new Vector2(133f,128f) : new Vector2(90f,-20f); }
        internal static void Build(MissionContext mission)
        {
            var operation=mission.Root.gameObject.AddComponent<FrontierOperation>();mission.Frontier=operation;operation.context=mission;
            operation.Intelligence=MissionOperation.CreateStation(mission,PlannedStation(0),MissionType.DataRecovery,"前线情报终端","情",18f,false);
            operation.Uplink=MissionOperation.CreateStation(mission,PlannedStation(1),MissionType.UplinkDefense,"前线通讯站","传",100f,false);
            operation.Radar=MissionOperation.CreateStation(mission,PlannedStation(2),MissionType.DataRecovery,"可选雷达中继站","雷",12f,true);
            operation.Uplink.SetAvailable(false);
            if(mission.Nests.Count>2)operation.Targets.Add(mission.Nests[2]);
            if(mission.Nests.Count>0)operation.Targets.Add(mission.Nests[0]);
            if(operation.Targets.Count<2 && mission.Nests.Count>1)operation.Targets.Add(mission.Nests[1]);
            operation.AddStationScenery(operation.Intelligence,"CargoContainer",new Vector3(6f,0,5f),90f);
            operation.AddStationScenery(operation.Radar,"RadarMast",new Vector3(6f,0,5f),0f);
            operation.AddStationScenery(operation.Uplink,"SupplyCrate",new Vector3(-5f,0,4f),25f);
        }
        private void AddStationScenery(MissionOperation station,string model,Vector3 offset,float yaw)
        {
            Vector3 point=station.Position+offset;
            if(MissionBuilder.GetWaterDepth(point)>.02f)return;
            point.y=BattlefieldArt.TriangleGround(context.Terrain,point);
            var root=new GameObject("Station "+model).transform;root.SetParent(station.transform,true);root.position=point;root.rotation=Quaternion.Euler(0,yaw,0);
            var levels=new LOD[3];
            for(int i=0;i<3;i++)
            {
                Mesh mesh=BattlefieldArt.GetMesh(model,i);if(mesh==null){Destroy(root.gameObject);return;}
                var child=new GameObject(model+" LOD"+i);child.transform.SetParent(root,false);
                child.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=child.AddComponent<MeshRenderer>();renderer.sharedMaterial=BattlefieldArt.Surface;
                levels[i]=new LOD(i==0 ? .2f : i==1 ? .06f : .001f,new Renderer[]{renderer});
                if(i==1)child.AddComponent<MeshCollider>().sharedMesh=mesh;
            }
            var group=root.gameObject.AddComponent<LODGroup>();group.SetLODs(levels);group.RecalculateBounds();
        }
        internal void BeginPresentation()
        {
            var score=gameObject.AddComponent<OperationMusic>();score.Initialize(context);
            context.Game.Hud?.ShowBanner("边境清剿 · 按 M 查看任务顺序，沿岸选择行进路线",5f);
        }
        internal void Tick(float dt)
        {
            ElapsedSeconds+=Mathf.Max(0f,dt);
            if(!RadarOnline && Radar.IsComplete)
            {
                RadarOnline=true;
                context.Spawner?.GrantRecovery(18f);
                context.Game.Hud?.ShowBanner("雷达在线 · 侦测范围 +30 米 · 撤离等待 -20 秒",4f);
            }
            if(Stage==FrontierStage.Intelligence && Intelligence.IsComplete)Advance(FrontierStage.ClearSources,"情报已回收 · 清除地图上标记的两处据点");
            if(Stage==FrontierStage.ClearSources && DestroyedTargets>=Targets.Count)
            {Uplink.SetAvailable(true);Advance(FrontierStage.Upload,"据点已清除 · 前往通讯站上传，先补给再启动");}
            if(Stage==FrontierStage.Upload && Uplink.IsComplete)Advance(FrontierStage.Extraction,"上传完成 · 输入撤离指令，投掷信标建立撤离区");
        }
        private void Advance(FrontierStage stage,string message)
        {
            Stage=stage;context.Spawner?.GrantRecovery(stage==FrontierStage.Upload ? 24f : 16f);
            context.Game.Hud?.ShowBanner(message,5f);
        }
        internal void TickExtraction(PlayerController player,Vector3 beacon,float dt)
        {
            Vector3 offset=player.transform.position-beacon;offset.y=0;
            if(offset.sqrMagnitude>35f*35f || ExtractionArrived)return;
            ExtractionProgress+=Mathf.Max(0f,dt);
            if(Time.time>=nextAssault && ExtractionWaves<3)
            {
                bool sent=context.Spawner!=null && context.Spawner.enabled && context.Spawner.RequestExtractionAssault(beacon);
                if(sent)ExtractionWaves++;
                nextAssault=Time.time+(sent ? 22f : 5f);
                context.Spawner?.ReportGunfire(beacon,250f);
            }
            int cue=ExtractionArrived ? 3 : ExtractionSecondsRemaining<=10f ? 2 : ExtractionSecondsRemaining<=30f ? 1 : 0;
            if(cue>extractionCue)
            {
                extractionCue=cue;
                CombatAudio.Play(context.Root,"extraction_ready",beacon,.7f,3);
                context.Game.Hud?.ShowBanner(cue==3 ? "接应已到达 · 靠近信标按住 E 登舰" : "接应倒计时 · "+Mathf.CeilToInt(ExtractionSecondsRemaining)+" 秒",3f);
            }
        }
        internal bool IsPrimaryTarget(NestObjective target) {return Targets.Contains(target);}
    }
}
