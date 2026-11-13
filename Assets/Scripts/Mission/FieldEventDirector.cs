using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    public enum FieldEventKind { LostSupply, SurveyRelay, PatrolIntercept }
    // Optional opportunities are owned by the mission, not the respawned player.
    // A shuffled deck gives variety without duplicating events or spawning armies.
    public sealed class FieldEventDirector : MonoBehaviour
    {
        public FieldEvent Current {get;private set;}
        public int Completed {get;private set;}
        public int Offered {get;private set;}
        public float RadarBonus {get{return radarSeconds>0f?25f:0f;}}
        public float RadarSeconds {get{return radarSeconds;}}
        public string Status {get{return Current!=null && !Current.IsComplete ? "可选事件 · "+Current.Title : radarSeconds>0?"侦察中继在线 · "+Mathf.CeilToInt(radarSeconds)+"秒":"";}}
        private MissionContext context;
        private readonly List<FieldEventKind> deck=new List<FieldEventKind>();
        private readonly List<EnemyController> neighbours=new List<EnemyController>(32);
        private readonly Collider[] checks=new Collider[32];
        private System.Random random;
        private float remaining,radarSeconds;
        internal void Initialize(MissionContext mission,int seed)
        {
            context=mission;random=new System.Random(seed^0x49af23);deck.Clear();
            deck.Add(FieldEventKind.LostSupply);deck.Add(FieldEventKind.SurveyRelay);deck.Add(FieldEventKind.PatrolIntercept);
            for(int i=deck.Count-1;i>0;i--){int j=random.Next(i+1);var value=deck[i];deck[i]=deck[j];deck[j]=value;}
            remaining=90f+(float)random.NextDouble()*60f;
        }
        internal void Tick(float dt)
        {
            if(context==null || context.Game.State!=GameState.Playing || context.Player==null || !context.Player.IsAlive || dt<=0)return;
            radarSeconds=Mathf.Max(0,radarSeconds-dt);
            if(Current!=null && !Current.IsComplete)return;
            if(Offered>=deck.Count || context.Mission.Phase==MissionPhase.ExtractionCode || context.Mission.Phase==MissionPhase.ExtractionReady)return;
            remaining-=dt;
            if(remaining>0 || context.Mission.CombatIntensity>.68f || context.Player.IsDiving)return;
            if(!FindSite(out Vector3 site)){remaining=20f;return;}
            Offer(deck[Offered],site);
        }
        private bool FindSite(out Vector3 result)
        {
            result=Vector3.zero;Vector3 player=context.Player.transform.position;
            // Only 24 candidates at an event boundary; never search every frame.
            for(int i=0;i<24;i++)
            {
                float angle=(float)random.NextDouble()*Mathf.PI*2f,radius=48f+(float)random.NextDouble()*34f;
                Vector3 p=player+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*radius;
                if(Mathf.Abs(p.x)>MissionBuilder.MapHalfExtent-16 || Mathf.Abs(p.z)>MissionBuilder.MapHalfExtent-16 || MissionBuilder.GetWaterDepth(p)>.02f)continue;
                p.y=MissionBuilder.GetSurfaceHeight(context.Terrain,p.x,p.z);
                Vector3 terrainPosition=p-context.Terrain.transform.position,size=context.Terrain.terrainData.size;
                if(context.Terrain.terrainData.GetInterpolatedNormal(terrainPosition.x/size.x,terrainPosition.z/size.z).y<.91f)continue;
                if((p-context.ExtractionPoint).sqrMagnitude<28f*28f)continue;
                bool safe=true;
                foreach(var nest in context.Nests)if((nest.Position-p).sqrMagnitude<30f*30f){safe=false;break;}
                foreach(var op in context.Operations)if((op.Position-p).sqrMagnitude<22f*22f){safe=false;break;}
                if(!safe)continue;
                int count=Physics.OverlapBoxNonAlloc(p+Vector3.up*1.1f,new Vector3(2f,.85f,2f),checks,Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
                if(count>=checks.Length)continue;
                for(int c=0;c<count;c++)if(!(checks[c] is TerrainCollider) && checks[c].bounds.max.y>p.y+.3f){safe=false;break;}
                if(!safe)continue;
                result=p;return true;
            }
            return false;
        }
        internal FieldEvent Offer(FieldEventKind kind,Vector3 point)
        {
            if(Current!=null && !Current.IsComplete)return Current;
            Current=FieldEvent.Create(context.Root,this,kind,point);Offered++;
            remaining=135f+(float)random.NextDouble()*80f;
            context.Game.Hud?.ShowBanner("发现可选事件："+Current.Title+" · 按 "+GameSettings.Hint(GameAction.Map)+" 查看，完成可获奖励",5f);
            if(kind==FieldEventKind.PatrolIntercept && context.Spawner!=null)
            {
                context.Spawner.GetNeighbours(point,neighbours,65f);int ordered=0;
                foreach(var enemy in neighbours)
                {
                    if(enemy==null || enemy.IsDead || enemy.IsInCombat || enemy.Kind==EnemyKind.PheromoneCaller || (enemy.Position-point).sqrMagnitude>65f*65f)continue;
                    enemy.OrderObjectiveAssault(point);if(++ordered>=3+context.Spawner.DifficultyLevel/2)break;
                }
            }
            return Current;
        }
        internal void Complete(FieldEvent fieldEvent,PlayerController player)
        {
            if(fieldEvent!=Current || fieldEvent.IsComplete || player==null || !player.IsAlive)return;
            fieldEvent.MarkComplete();Completed++;
            context.Expedition?.EventCleared(fieldEvent);
            string reward;
            if(fieldEvent.Kind==FieldEventKind.LostSupply){player.Resupply();reward="补充弹药、投掷物和急救针";}
            else if(fieldEvent.Kind==FieldEventKind.SurveyRelay){radarSeconds=150f;reward="侦察半径 +25米，持续150秒";}
            else{context.Spawner?.GrantRecovery(25f);reward="截断追踪信号 · 敌方增援暂缓25秒";}
            CombatAudio.Play(context.Root,"objective_complete",fieldEvent.transform.position,.55f,3);
            context.Game.Hud?.ShowBanner("支线完成 · "+reward,4f);
        }
    }
    public sealed class FieldEvent : MonoBehaviour
    {
        public FieldEventKind Kind {get;private set;}
        public bool IsComplete {get;private set;}
        public string Title {get{return Kind==FieldEventKind.LostSupply?"遗失补给箱":Kind==FieldEventKind.SurveyRelay?"失联侦察中继":"敌军追踪信标";}}
        public string Marker {get{return Kind==FieldEventKind.LostSupply?"补":Kind==FieldEventKind.SurveyRelay?"讯":"截";}}
        public float Progress {get{return IsComplete?1f:progress/Duration;}}
        public string Prompt {get{return "按住 "+GameSettings.Hint(GameAction.Interact)+" · "+Title+"（可选）";}}
        private float progress;
        private FieldEventDirector owner;
        private float Duration {get{return Kind==FieldEventKind.LostSupply?2f:Kind==FieldEventKind.SurveyRelay?4f:6f;}}
        internal static FieldEvent Create(Transform parent,FieldEventDirector director,FieldEventKind kind,Vector3 point)
        {
            var root=new GameObject("Optional Field Event "+kind);root.transform.SetParent(parent,false);root.transform.position=point;
            var item=root.AddComponent<FieldEvent>();item.owner=director;item.Kind=kind;
            string model=kind==FieldEventKind.LostSupply?"SupplyCrate":kind==FieldEventKind.SurveyRelay?"RadarMast":"Generator";
            Mesh mesh=BattlefieldArt.GetMesh(model,0);
            if(mesh==null)mesh=BattlefieldArt.GetMesh("SupplyCrate",0);
            var visual=new GameObject("Event equipment");visual.transform.SetParent(root.transform,false);
            visual.AddComponent<MeshFilter>().sharedMesh=mesh;visual.AddComponent<MeshRenderer>().sharedMaterial=BattlefieldArt.Surface;
            if(mesh!=null){float size=mesh.bounds.size.magnitude;visual.transform.localScale=Vector3.one*Mathf.Min(1f,2.4f/Mathf.Max(.01f,size));
                visual.transform.localPosition=Vector3.up*(-mesh.bounds.min.y*visual.transform.localScale.y);}
            // Visual only; an optional event never blocks a route or landing zone.
            Material glow=RuntimeAssets.GetMaterial("event_signal",new Color(.2f,.8f,.95f),0,.3f,1.2f);
            RuntimeAssets.Primitive("Event signal lamp",PrimitiveType.Sphere,root.transform,Vector3.up*1.1f,Vector3.one*.15f,glow);
            return item;
        }
        internal bool Tick(PlayerController player,float dt,bool interact)
        {
            if(IsComplete || player==null || !player.IsAlive || dt<=0 || GameManager.Instance!=null && GameManager.Instance.State!=GameState.Playing)return false;
            bool near=(player.transform.position-transform.position).sqrMagnitude<3.8f*3.8f;
            progress=near && interact ? Mathf.Min(Duration,progress+dt) : Mathf.Max(0,progress-dt*.6f);
            if(progress>=Duration)owner.Complete(this,player);
            return near && !IsComplete;
        }
        internal void MarkComplete(){IsComplete=true;gameObject.SetActive(false);}
    }
}
