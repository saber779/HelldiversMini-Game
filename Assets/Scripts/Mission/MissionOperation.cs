using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    // Mission-owned progress survives player death/redeployment.
    public sealed class MissionOperation : MonoBehaviour
    {
        internal const int TypeCount=6;
        public static readonly List<MissionOperation> Active=new List<MissionOperation>();
        public MissionType Type { get; private set; }
        public bool IsComplete { get; private set; }
        public bool IsActivated { get; private set; }
        public bool IsAvailable { get; private set; } = true;
        public bool IsOptional { get; private set; }
        public string DisplayName { get; private set; }
        public string MapMarker { get; private set; }
        public float Progress { get { return lanReplica ? lanProgress : IsComplete ? 1f : !IsActivated ? activation/3f
            : Type==MissionType.SampleRecovery ? (collectedSamples*2f+work)/11f
            : Type==MissionType.DroneEscort ? (escortTravel+work*.6f)/(escortDistance+3f) : work/duration; } }
        public Vector3 Position { get { return transform.position; } }
        public Vector3 InteractionPosition { get { return lanReplica ? lanPosition : !IsActivated ? Position
            : Type==MissionType.SampleRecovery && collectedSamples<samples.Count ? samples[collectedSamples].position
            : Type==MissionType.DroneEscort ? (EscortArrived ? Destination : DroneGroundPosition) : Position; } }
        public Vector3 MapPosition { get { return InteractionPosition; } }
        public Vector3 Destination { get; private set; }
        internal bool EscortArrived { get { return escortTravel>=escortDistance; } }
        internal int CollectedSamples { get { return collectedSamples; } }
        internal float InteractionProgress { get { return !IsActivated ? activation/3f
            : Type==MissionType.SampleRecovery ? work/(collectedSamples<samples.Count?2f:5f)
            : Type==MissionType.DroneEscort && EscortArrived ? work/5f : Progress; } }
        public int Ordinal { get; private set; }
        internal bool RequiresInteraction { get { return !IsActivated || Type==MissionType.DataRecovery
            || Type==MissionType.SampleRecovery || Type==MissionType.DroneEscort && EscortArrived; } }
        private MissionContext context;
        private float activation,work,duration,nextSignal,nextAssault;
        private Renderer status;
        private readonly List<Transform> samples=new List<Transform>(3);
        private readonly List<Vector3> escortRoute=new List<Vector3>(10);
        private int collectedSamples,escortSegment;
        private float escortTravel,escortDistance;
        private Transform drone;
        private Vector3 DroneGroundPosition { get { Vector3 p=drone.position; p.y=MissionBuilder.GetSurfaceHeight(context.Terrain,p.x,p.z); return p; } }
        public static string Name(MissionType type)
        {return type==MissionType.FrontierOperation ? "边境清剿行动" : type==MissionType.DataRecovery ? "战地数据回收" : type==MissionType.UplinkDefense ? "通讯上传防守"
            : type==MissionType.SampleRecovery ? "区域样本调查" : type==MissionType.DroneEscort ? "物资无人机护送" : "摧毁敌方据点";}
        internal static string Marker(MissionType type)
        {return type==MissionType.UplinkDefense?"传":type==MissionType.SampleRecovery?"样":type==MissionType.DroneEscort?"护":"数";}
        public static string Description(MissionType type)
        {return type==MissionType.FrontierOperation ? "预计 10–15 分钟 · 情报 → 清剿 → 上传 → 撤离；可选雷达站提供支援。" : type==MissionType.DataRecovery ? "前往多个终端，按住 E 解锁并回收数据，再召唤撤离。"
            : type==MissionType.UplinkDefense ? "按住 E 启动通讯站，在 16 米内防守至上传完成，再撤离。"
            : type==MissionType.SampleRecovery ? "启动调查站，前往三个采样点按住 E 采集，返回终端提交。"
            : type==MissionType.DroneEscort ? "启动货运无人机，保持在 18 米内护送，抵达后按住 E 签收。"
            : "使用爆炸武器摧毁所有虫巢或工厂，再召唤撤离。";}
        internal static int TargetCount(MissionType type,int difficulty)
        {return type==MissionType.FrontierOperation ? 3 : type==MissionType.UplinkDefense || type==MissionType.DroneEscort ? 1
            : type==MissionType.DataRecovery ? 2+(difficulty-1)/2 : type==MissionType.SampleRecovery ? 1+(difficulty>=4?1:0) : 0;}
        internal static Vector2 PlannedCoordinate(MissionType type,int ordinal)
        {return type==MissionType.FrontierOperation ? FrontierOperation.PlannedStation(ordinal) : type==MissionType.UplinkDefense ? MissionBuilder.GetObjectiveCoordinate(0)+new Vector2(-46f,-12f)
            : MissionBuilder.GetObjectiveCoordinate(ordinal)+new Vector2(42f,-32f);}
        private void OnEnable(){if(!Active.Contains(this))Active.Add(this);}
        private void OnDisable(){Active.Remove(this);}
        internal static void Build(MissionContext context,DifficultySpec difficulty)
        {
            if(context.Type==MissionType.FrontierOperation) { FrontierOperation.Build(context);return; }
            if(context.Type==MissionType.Demolition)return;
            int count=TargetCount(context.Type,difficulty.Level);
            for(int i=0;i<count;i++)
            {
                Vector2 desired=PlannedCoordinate(context.Type,i);
                Vector3 point=FindSite(context,desired);
                var obj=new GameObject("Mission Terminal "+(i+1));obj.transform.SetParent(context.Root,false);obj.transform.position=point;
                MissionOperation op=obj.AddComponent<MissionOperation>();op.context=context;op.Type=context.Type;op.Ordinal=i+1;
                op.duration=context.Type==MissionType.UplinkDefense ? 55f+10f*difficulty.Level : 5f;
                op.DisplayName=Name(op.Type);op.MapMarker=Marker(op.Type);
                op.BuildVisual();context.Operations.Add(op);
                if(op.Type==MissionType.SampleRecovery)op.BuildSamples();
                if(op.Type==MissionType.DroneEscort)op.BuildEscort();
            }
        }
        internal static MissionOperation CreateStation(MissionContext context,Vector2 desired,MissionType type,
            string label,string marker,float duration,bool optional)
        {
            var obj=new GameObject(label);obj.transform.SetParent(context.Root,false);obj.transform.position=FindSite(context,desired);
            var op=obj.AddComponent<MissionOperation>();op.context=context;op.Type=type;op.Ordinal=context.Operations.Count+1;
            op.duration=duration;op.DisplayName=label;op.MapMarker=marker;op.IsOptional=optional;
            op.BuildVisual();context.Operations.Add(op);return op;
        }
        internal void SetAvailable(bool available)
        {
            IsAvailable=available;
            if(!IsComplete && status!=null)status.sharedMaterial=RuntimeAssets.GetMaterial(available ? "terminal_active" : "terminal_pending",
                available ? new Color(.1f,.85f,.75f) : new Color(.12f,.18f,.2f),.25f,.5f,available ? 1.2f : .12f);
        }
        private static Vector3 FindSite(MissionContext context,Vector2 desired)
        {
            for(int i=0;i<180;i++)
            {
                float angle=i*2.399963f,radius=i==0 ? 0f : 4f*Mathf.Sqrt(i);
                Vector2 p=desired+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*radius;
                if(Mathf.Abs(p.x)>MissionBuilder.MapHalfExtent-10 || Mathf.Abs(p.y)>MissionBuilder.MapHalfExtent-10)continue;
                if(MissionBuilder.GetWaterDepth(new Vector3(p.x,0,p.y))>.02f)continue;
                bool clear=true;
                foreach(NestObjective nest in context.Nests)
                    if(Vector2.Distance(p,new Vector2(nest.Position.x,nest.Position.z))<30f){clear=false;break;}
                if(!clear)continue;
                Vector3 point=MissionBuilder.GetSurfacePoint(context.Terrain,p.x,p.y,0f);
                if(Physics.CheckBox(point+Vector3.up*1.5f,new Vector3(3f,1.35f,3f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore))continue;
                Vector3 local=point-context.Terrain.transform.position;
                Vector3 size=context.Terrain.terrainData.size;
                if(context.Terrain.terrainData.GetInterpolatedNormal(local.x/size.x,local.z/size.z).y<.92f)continue;
                return point;
            }
            // The pod clearing is always reserved and on dry traversable terrain.
            Vector3 fallback=context.ExtractionPoint+new Vector3(6f+context.Operations.Count*4f,0,8f);
            return MissionBuilder.GetSurfacePoint(context.Terrain,fallback.x,fallback.z,0f);
        }
        private void BuildVisual()
        {
            Material metal=RuntimeAssets.GetMaterial("terminal_metal",new Color(.14f,.2f,.21f),.65f,.25f);
            Material trim=RuntimeAssets.GetMaterial("terminal_trim",new Color(.6f,.49f,.22f),.55f,.25f);
            Material screen=RuntimeAssets.GetMaterial("terminal_active",new Color(.1f,.85f,.75f),.25f,.5f,1.2f);
            RuntimeAssets.Primitive("Terminal Base",PrimitiveType.Cube,transform,new Vector3(0,.18f,0),new Vector3(1.8f,.36f,1.35f),metal,true);
            RuntimeAssets.Primitive("Terminal Console",PrimitiveType.Cube,transform,new Vector3(0,.88f,0),new Vector3(1.05f,1.1f,.6f),metal,true);
            var display=RuntimeAssets.Primitive("Terminal Status",PrimitiveType.Cube,transform,new Vector3(0,1.12f,-.32f),new Vector3(.76f,.37f,.045f),screen);
            status=display.GetComponent<Renderer>();
            for(int i=0;i<3;i++)RuntimeAssets.Primitive("Console Button",PrimitiveType.Cube,transform,new Vector3(-.26f+i*.26f,.79f,-.34f),new Vector3(.12f,.055f,.05f),trim);
            if(Type==MissionType.UplinkDefense)
            {
                RuntimeAssets.Primitive("Uplink Mast",PrimitiveType.Cylinder,transform,new Vector3(.7f,2.4f,.3f),new Vector3(.12f,2.4f,.12f),metal,true);
                var dish=RuntimeAssets.Primitive("Uplink Antenna",PrimitiveType.Sphere,transform,new Vector3(.7f,4.3f,.3f),new Vector3(1.6f,.19f,1.6f),trim);
                dish.transform.localRotation=Quaternion.Euler(25,0,0);
            }
        }
        private void BuildSamples()
        {
            Material sample=RuntimeAssets.GetMaterial("mission_sample",new Color(.86f,.63f,.12f),.25f,.35f,.5f);
            for(int i=0;i<3;i++)
            {
                float angle=(i*120f+Ordinal*31f)*Mathf.Deg2Rad;
                Vector3 p=FindSite(context,new Vector2(Position.x,Position.z)+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*(23f+i*7f));
                var node=new GameObject("Survey Sample "+(i+1));node.transform.SetParent(transform,true);node.transform.position=p;
                RuntimeAssets.Primitive("Sample Beacon",PrimitiveType.Cylinder,node.transform,new Vector3(0,.32f,0),new Vector3(.18f,.32f,.18f),sample);
                RuntimeAssets.Primitive("Sample Container",PrimitiveType.Cube,node.transform,new Vector3(0,.22f,.28f),new Vector3(.55f,.44f,.4f),sample);
                samples.Add(node.transform);
            }
        }
        private void BuildEscort()
        {
            Destination=FindEscortDestination();
            Material metal=RuntimeAssets.GetMaterial("escort_metal",new Color(.22f,.28f,.3f),.65f,.3f);
            Material glow=RuntimeAssets.GetMaterial("escort_glow",new Color(.1f,.9f,1f),.2f,.5f,1.2f);
            var end=new GameObject("Cargo Receiver");end.transform.SetParent(transform,true);end.transform.position=Destination;
            RuntimeAssets.Primitive("Receiving Platform",PrimitiveType.Cylinder,end.transform,new Vector3(0,.13f,0),new Vector3(3.2f,.13f,3.2f),metal,true);
            RuntimeAssets.Primitive("Receiver Beacon",PrimitiveType.Cube,end.transform,new Vector3(1.5f,1.1f,0),new Vector3(.25f,2.2f,.25f),glow);
            drone=new GameObject("Cargo Escort Drone").transform;drone.SetParent(transform,true);
            RuntimeAssets.Primitive("Drone Cargo",PrimitiveType.Cube,drone,Vector3.zero,new Vector3(1.45f,.6f,1.05f),metal);
            RuntimeAssets.Primitive("Cargo Harness",PrimitiveType.Cube,drone,new Vector3(0,.34f,0),new Vector3(1.6f,.10f,.14f),metal);
            RuntimeAssets.Primitive("Cargo Spine",PrimitiveType.Cube,drone,new Vector3(0,.36f,0),new Vector3(.14f,.10f,1.3f),metal);
            RuntimeAssets.Primitive("Cargo Camera",PrimitiveType.Sphere,drone,new Vector3(0,.14f,.60f),new Vector3(.22f,.22f,.22f),glow);
            for(int stripe=-1;stripe<=1;stripe++)
                RuntimeAssets.Primitive("Cargo Panel Seam",PrimitiveType.Cube,drone,new Vector3(stripe*.42f,.31f,0),new Vector3(.025f,.018f,.9f),metal);
            foreach(float x in new[]{-1f,1f})foreach(float z in new[]{-.65f,.65f})
            {
                RuntimeAssets.Primitive("Drone Thruster",PrimitiveType.Cylinder,drone,new Vector3(x,.25f,z),new Vector3(.45f,.13f,.45f),metal);
                RuntimeAssets.Primitive("Thruster Glow",PrimitiveType.Cylinder,drone,new Vector3(x,.10f,z),new Vector3(.28f,.04f,.28f),glow);
            }
            // A flying cargo route clears scenery, while the escort radius is measured
            // on the ground. Terrain height is sampled continuously during travel.
            for(int i=0;i<=16;i++)
            {
                Vector3 p=Vector3.Lerp(Position,Destination,i/16f);
                float height=MissionBuilder.GetSurfaceHeight(context.Terrain,p.x,p.z)+2.3f;
                if(Physics.Raycast(new Vector3(p.x,height+30f,p.z),Vector3.down,out RaycastHit hit,30f,~0,QueryTriggerInteraction.Ignore))
                    height=Mathf.Max(height,hit.point.y+1.5f);
                p.y=height;escortRoute.Add(p);
            }
            // Sweeping the cargo volume between samples also catches a narrow tree
            // or wall that a point-height ray could otherwise miss.
            RaycastHit[] clearanceHits=new RaycastHit[32];
            for(int pass=0;pass<2;pass++)for(int i=1;i<escortRoute.Count;i++)
            {
                Vector3 from=escortRoute[i-1],to=escortRoute[i],delta=to-from;
                float span=delta.magnitude;if(span<.01f)continue;
                int hits=Physics.BoxCastNonAlloc(from,new Vector3(1.25f,.4f,.95f),delta/span,clearanceHits,
                    Quaternion.identity,span,~0,QueryTriggerInteraction.Ignore);
                float ceiling=0f;
                for(int h=0;h<hits;h++)
                {
                    Collider obstacle=clearanceHits[h].collider;
                    if(obstacle is TerrainCollider || obstacle.GetComponentInParent<EnemyController>()!=null
                        || obstacle.GetComponentInParent<PlayerController>()!=null)continue;
                    ceiling=Mathf.Max(ceiling,obstacle.bounds.max.y+.8f);
                }
                if(ceiling>0f)
                {from.y=Mathf.Max(from.y,ceiling);to.y=Mathf.Max(to.y,ceiling);escortRoute[i-1]=from;escortRoute[i]=to;}
            }
            for(int i=1;i<escortRoute.Count;i++)escortDistance+=Vector3.Distance(escortRoute[i-1],escortRoute[i]);
            drone.position=escortRoute[0];
        }
        private Vector3 FindEscortDestination()
        {
            Vector3 best=Position;float longest=0f;
            for(int candidate=0;candidate<32;candidate++)
            {
                float angle=candidate*2.399963f+.3f;
                float length=candidate<16?85f:50f;
                Vector3 destination=FindSite(context,new Vector2(Position.x+Mathf.Cos(angle)*length,Position.z+Mathf.Sin(angle)*length));
                float run=Vector3.Distance(Position,destination);if(run<35f)continue;
                bool walkable=true;Vector3 previous=Position;
                for(int step=1;step<=24;step++)
                {
                    Vector3 point=Vector3.Lerp(Position,destination,step/24f);
                    point.y=MissionBuilder.GetSurfaceHeight(context.Terrain,point.x,point.z);
                    Vector3 flat=point-previous;flat.y=0;
                    if(MissionBuilder.GetWaterDepth(point)>.25f || !GroundTraversal.CanRise(Mathf.Abs(point.y-previous.y),flat.magnitude))
                    {walkable=false;break;}
                    previous=point;
                }
                if(walkable && run>longest){best=destination;longest=run;}
                if(walkable && candidate<16)return destination;
            }
            // Reserved deployment clearings are used only if all long routes cross
            // deep water or a cliff. A short safe delivery remains completable.
            return longest>0f?best:FindSite(context,new Vector2(Position.x+18f,Position.z+12f));
        }
        internal bool Tick(PlayerController player,float dt,bool interact)
        {
            if(IsComplete || !IsAvailable || player==null || !player.IsAlive)return false;
            Vector3 offset=player.transform.position-InteractionPosition;offset.y=0f;
            bool nearby=offset.sqrMagnitude<=3.8f*3.8f;
            if(!IsActivated)
            {
                if(nearby && interact)activation+=dt;else activation=Mathf.Max(0f,activation-dt*2f);
                if(activation>=3f){IsActivated=true;nextSignal=0;}
            }
            else
            {
                if(Type==MissionType.SampleRecovery)
                {
                    if(nearby && interact)work+=dt;
                    if(collectedSamples<samples.Count && work>=2f)
                    {
                        samples[collectedSamples].gameObject.SetActive(false);collectedSamples++;work=0f;
                        context.Game.Hud?.ShowBanner("样本已采集 "+collectedSamples+" / "+samples.Count,2f);
                    }
                    else if(collectedSamples==samples.Count && work>=5f)Complete();
                    return nearby;
                }
                if(Type==MissionType.DroneEscort)
                {
                    if(!EscortArrived)
                    {
                        if(offset.sqrMagnitude<=18f*18f)AdvanceEscort(dt);
                        SignalEnemies(DroneGroundPosition);
                    }
                    else if(nearby && interact){work+=dt;if(work>=5f)Complete();}
                    return nearby || offset.sqrMagnitude<=22f*22f;
                }
                bool working=Type==MissionType.UplinkDefense ? offset.sqrMagnitude<=16f*16f : nearby && interact;
                if(working)work+=dt; // Leaving the area pauses upload; it never erases completed work.
                if(Type==MissionType.UplinkDefense)SignalEnemies(Position);
                if(work>=duration)Complete();
            }
            return nearby || IsActivated && Type==MissionType.UplinkDefense && offset.sqrMagnitude<=20f*20f;
        }
        private void SignalEnemies(Vector3 point)
        {
            if(Time.time>=nextSignal){nextSignal=Time.time+7f;context.Spawner?.ReportGunfire(point,250f);}
            if(Time.time<nextAssault)return;
            bool dispatched=context.Spawner!=null && context.Spawner.enabled && context.Spawner.RequestObjectiveAssault(point);
            nextAssault=Time.time+(dispatched?24f:8f);
        }
        private void AdvanceEscort(float dt)
        {
            float remaining=Mathf.Max(0f,dt)*2.5f;
            while(remaining>0f && escortSegment<escortRoute.Count-1)
            {
                Vector3 goal=escortRoute[escortSegment+1];float distance=Vector3.Distance(drone.position,goal);
                float step=Mathf.Min(remaining,distance);
                if(distance>.001f)
                {
                    Vector3 direction=(goal-drone.position)/distance;
                    drone.position+=direction*step;
                    Vector3 flat=direction;flat.y=0;if(flat.sqrMagnitude>.001f)drone.rotation=Quaternion.LookRotation(flat);
                }
                escortTravel=Mathf.Min(escortDistance,escortTravel+step);remaining-=step;
                if(distance<=step+.001f)escortSegment++;else break;
            }
            if(escortSegment>=escortRoute.Count-1)escortTravel=escortDistance;
        }
        private bool lanReplica;
        private float lanProgress;
        private Vector3 lanPosition;
        internal void ApplyLanState(bool complete,bool available,float progress,Vector3 position)
        {
            if (IsComplete != complete && complete && status != null)
                status.sharedMaterial=RuntimeAssets.GetMaterial("terminal_complete",new Color(.22f,.85f,.16f),.2f,.5f,1f);
            if (IsAvailable != available) SetAvailable(available);
            lanReplica=true; lanProgress=progress; lanPosition=position; IsComplete=complete;
            if (drone != null && !complete) drone.position=new Vector3(position.x,position.y+1f,position.z);
        }
        private void Complete()
        {
            IsComplete=true;
            context.Expedition?.OperationCleared(this);
            context.Spawner?.GrantRecovery(IsOptional?12f:18f);
            status.sharedMaterial=RuntimeAssets.GetMaterial("terminal_complete",new Color(.22f,.85f,.16f),.2f,.5f,1f);
            CombatAudio.Play(context.Root,"objective_complete",InteractionPosition,.55f,3);
            context.Game.Hud?.ShowBanner("目标 "+Ordinal+" 完成："+DisplayName,3f);
        }
        internal string Prompt
        {get{return !IsActivated ? "按住 E 启动终端" : Type==MissionType.DataRecovery ? "按住 E 回收战地数据"
            : Type==MissionType.SampleRecovery ? collectedSamples<samples.Count ? "按住 E 采集样本 "+(collectedSamples+1)+" / "+samples.Count : "返回调查站 · 按住 E 提交样本"
            : Type==MissionType.DroneEscort ? EscortArrived ? "已到达 · 按住 E 签收物资" : "保持在无人机 18 米内 · 护送中"
            : "保持在通讯站 16 米内 · 上传中";}}
        internal string StatusText
        {get{return !IsActivated ? "E 启动" : Type==MissionType.SampleRecovery ? "采样 "+collectedSamples+" / "+samples.Count
            : Type==MissionType.DroneEscort ? EscortArrived ? "E 签收" : "护送 "+Mathf.RoundToInt(Progress*100f)+"%"
            : "进度 "+Mathf.RoundToInt(Progress*100f)+"%";}}
    }
}
