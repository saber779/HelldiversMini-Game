using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    // Mission-owned, incremental A*. Only blocked steering requests a route.
    // Every route uses the capsule footprint; no teleport or root-motion correction.
    internal sealed class EnemyNavigation
    {
        internal const float CellSize=2.4f;
        internal const int ProbeBudget=24, ExpansionBudget=72, MaxJobs=12, MaxNodes=3600;
        private readonly Terrain terrain;
        private readonly TerrainTriangleSampler ground;
        private readonly Dictionary<long,Cell> cells=new Dictionary<long,Cell>();
        private readonly Dictionary<EnemyController,Job> jobs=new Dictionary<EnemyController,Job>();
        private readonly List<EnemyController> remove=new List<EnemyController>();
        private readonly Collider[] overlaps=new Collider[32];
        private readonly RaycastHit[] edgeHits=new RaycastHit[16];
        private int probes,expansions,frame=-1,roundRobin;
        internal int ProbesThisFrame {get {return probes;}}
        internal int ExpansionsThisFrame {get {return expansions;}}
        internal int ActiveJobs {get {return jobs.Count;}}
        internal int CompletedRoutes {get;private set;}
        private struct Cell {internal bool Clear;internal float Height,Until;}
        private sealed class Node
        {internal int Key,Parent;internal float Cost,Estimate;internal bool Closed;}
        private sealed class Job
        {
            internal EnemyController Owner;internal Vector3 Goal;internal int Start,End,Profile;
            internal float Radius,Height,Touched,Created,Finished;
            internal bool Done,Success;
            internal readonly Dictionary<int,Node> Nodes=new Dictionary<int,Node>();
            internal readonly List<Node> Open=new List<Node>();
            internal readonly List<Vector3> Path=new List<Vector3>();
            internal int Waypoint,Current=-1,Neighbour;
        }
        private static readonly Vector2Int[] Neighbours={new Vector2Int(1,0),new Vector2Int(0,1),new Vector2Int(-1,0),new Vector2Int(0,-1),
            new Vector2Int(1,1),new Vector2Int(-1,1),new Vector2Int(-1,-1),new Vector2Int(1,-1)};
        internal EnemyNavigation(Terrain value){terrain=value;ground=new TerrainTriangleSampler(value);}
        private static int Key(Vector3 p){return Key(Mathf.RoundToInt(p.x/CellSize),Mathf.RoundToInt(p.z/CellSize));}
        private static int Key(int x,int z){return (x+512)*1024+z+512;}
        private static Vector3 Point(int key){return new Vector3((key/1024-512)*CellSize,0,(key%1024-512)*CellSize);}
        private static int Profile(float radius){return radius<=.3f?0:radius<=.55f?1:radius<=1f?2:radius<=1.6f?3:4;}
        private static float Radius(int profile){return profile==0?.3f:profile==1?.55f:profile==2?1f:profile==3?1.6f:2.3f;}
        private static float Height(int profile){return profile==0?1.1f:profile==1?2f:profile==2?3f:profile==3?4.5f:6.5f;}
        private void BeginFrame(){if(frame==Time.frameCount)return;frame=Time.frameCount;probes=expansions=0;}
        internal bool SteerExisting(EnemyController owner,Vector3 destination,out Vector3 direction)
        {direction=Vector3.zero;return jobs.ContainsKey(owner) && Steer(owner,destination,out direction);}
        internal bool Steer(EnemyController owner,Vector3 destination,out Vector3 direction)
        {
            direction=Vector3.zero;
            if(owner==null || owner.IsDead)return false;
            BeginFrame();
            if(jobs.TryGetValue(owner,out Job job))
            {
                job.Touched=Time.time;
                Vector3 delta=destination-job.Goal;delta.y=0;
                if(delta.sqrMagnitude>12f*12f || job.Done && Time.time-job.Finished>(job.Success?7f:2f))
                {jobs.Remove(owner);job=null;}
                else if(job.Done && job.Success)
                {
                    while(job.Waypoint<job.Path.Count && Horizontal(owner.Position-job.Path[job.Waypoint]).sqrMagnitude<.85f*.85f)job.Waypoint++;
                    if(job.Waypoint>=job.Path.Count){jobs.Remove(owner);return false;}
                    Vector3 to=Horizontal(job.Path[job.Waypoint]-owner.Position);
                    // A knockback can displace the capsule off its corridor.
                    if(to.sqrMagnitude>CellSize*CellSize*16f){jobs.Remove(owner);return false;}
                    direction=to.normalized;return true;
                }
            }
            if(job==null && jobs.Count<MaxJobs)
            {
                Vector3 goal=destination;Vector3 offset=Horizontal(goal-owner.Position);
                if(offset.magnitude>100f)goal=owner.Position+offset.normalized*100f;
                int profile=Profile(owner.NavigationRadius);
                job=new Job{Owner=owner,Goal=goal,Start=Key(owner.Position),End=Key(goal),Profile=profile,
                    Radius=Radius(profile),Height=Mathf.Max(Height(profile),owner.NavigationHeight),Touched=Time.time,Created=Time.time};
                var start=new Node{Key=job.Start,Parent=-1,Cost=0,Estimate=Heuristic(job.Start,job.End)};
                job.Nodes.Add(start.Key,start);Push(job.Open,start);jobs.Add(owner,job);
            }
            return false;
        }
        private static Vector3 Horizontal(Vector3 p){p.y=0;return p;}
        private static float Heuristic(int a,int b){return Horizontal(Point(a)-Point(b)).magnitude;}
        internal void Release(EnemyController owner){if(!ReferenceEquals(owner,null))jobs.Remove(owner);}
        internal bool InspectRoute(EnemyController owner,List<Vector3> output)
        {output.Clear();if(!jobs.TryGetValue(owner,out Job job) || !job.Done || !job.Success)return false;output.AddRange(job.Path);return true;}
        internal void Invalidate(Bounds changed)
        {
            // Cover destruction is uncommon. One bounded cache invalidation avoids
            // retaining a wall in existing routes after its collider is disabled.
            cells.Clear();foreach(var job in jobs.Values)if(changed.SqrDistance(job.Owner.Position)<100f*100f)
            {job.Done=true;job.Success=false;job.Finished=Time.time-3f;}
        }
        internal void Tick()
        {
            BeginFrame();if(jobs.Count==0)return;
            remove.Clear();foreach(var pair in jobs)
                if(pair.Key==null || pair.Key.IsDead || !pair.Key.gameObject.activeInHierarchy || Time.time-pair.Value.Touched>3f)remove.Add(pair.Key);
            foreach(var owner in remove)jobs.Remove(owner);
            if(jobs.Count==0)return;
            int count=jobs.Count,start=roundRobin++%count;
            for(int pass=0;pass<8 && probes<ProbeBudget && expansions<ExpansionBudget;pass++)
            {
                int i=0;
                foreach(var job in jobs.Values)
                {
                    int index=i++;if(pass==0 && index<start)continue;
                    if(job.Done)continue;
                    Step(job,4);
                    if(probes>=ProbeBudget || expansions>=ExpansionBudget)return;
                }
            }
        }
        private void Step(Job job,int quota)
        {
            if(Time.time-job.Created>12f || job.Nodes.Count>=MaxNodes){Fail(job);return;}
            int advanced=0;
            while(advanced<quota && probes<ProbeBudget && expansions<ExpansionBudget)
            {
                Node current;
                if(job.Current<0)
                {
                    do{if(job.Open.Count==0){Fail(job);return;}current=Pop(job.Open);}
                    while(current.Closed || !ReferenceEquals(job.Nodes[current.Key],current));
                    current.Closed=true;job.Current=current.Key;job.Neighbour=0;expansions++;advanced++;
                    if(current.Key==job.End || Heuristic(current.Key,job.End)<CellSize*.75f){Complete(job,current);return;}
                }
                else current=job.Nodes[job.Current];
                Vector3 from=Point(current.Key);from.y=ground.Height(from.x,from.z);
                for(;job.Neighbour<Neighbours.Length;job.Neighbour++)
                {
                    Vector2Int d=Neighbours[job.Neighbour];Vector3 to=from+new Vector3(d.x*CellSize,0,d.y*CellSize);int key=Key(to);
                    if(job.Nodes.TryGetValue(key,out Node existing) && existing.Closed)continue;
                    if(Heuristic(key,job.Start)>125f)continue;
                    if(!TryCell(key,job,out Cell cell))return;
                    if(!cell.Clear)continue;to.y=cell.Height;
                    float run=Horizontal(to-from).magnitude;
                    if(!GroundTraversal.CanRise(Mathf.Abs(to.y-from.y),run))continue;
                    // Midpoint sampling and a swept capsule-radius sphere prevent
                    // a diagonal from cutting a wall, tree or narrow cliff edge.
                    if(probes>=ProbeBudget)return;
                    probes++;
                    Vector3 mid=(from+to)*.5f;
                    if(MissionBuilder.GetWaterDepth(mid)>1.05f || Mathf.Abs(ground.Height(mid.x,mid.z)-mid.y)>.75f)continue;
                    Vector3 edge=to-from;Vector3 origin=from+Vector3.up*(job.Radius+.45f);
                    int hits=Physics.SphereCastNonAlloc(origin,job.Radius*.85f,edge.normalized,edgeHits,edge.magnitude,~0,QueryTriggerInteraction.Ignore);
                    bool blocked=hits>=edgeHits.Length;
                    for(int h=0;h<hits && !blocked;h++)
                    {
                        var hit=edgeHits[h];Collider obstacle=hit.collider;
                        if(Ignore(obstacle,job.Owner,from.y))continue;
                        if(GroundTraversal.IsWalkableNormal(hit.normal) && GroundTraversal.CanRise(hit.point.y-from.y,hit.distance))continue;
                        blocked=true;
                    }
                    if(blocked)continue;
                    float cost=current.Cost+edge.magnitude+Mathf.Abs(to.y-from.y)*.3f;
                    if(existing!=null && cost>=existing.Cost)continue;
                    var next=new Node{Key=key,Parent=current.Key,Cost=cost,Estimate=cost+Heuristic(key,job.End)};
                    job.Nodes[key]=next;Push(job.Open,next);
                }
                job.Current=-1;
            }
        }
        private bool TryCell(int key,Job job,out Cell cell)
        {
            long cache=((long)job.Profile<<32)|(uint)key;
            if(cells.TryGetValue(cache,out cell) && cell.Until>Time.time)return true;
            if(probes>=ProbeBudget)return false;probes++;
            Vector3 p=Point(key);p.y=ground.Height(p.x,p.z);bool clear=Mathf.Abs(p.x)<MissionBuilder.MapHalfExtent-job.Radius-1
                && Mathf.Abs(p.z)<MissionBuilder.MapHalfExtent-job.Radius-1 && MissionBuilder.GetWaterDepth(p)<=1.05f;
            if(clear)
            {
                float r=job.Radius;
                Vector3 a=p+Vector3.up*(r+.10f),b=p+Vector3.up*Mathf.Max(r+.11f,job.Height-r);
                int count=Physics.OverlapCapsuleNonAlloc(a,b,r,overlaps,~0,QueryTriggerInteraction.Ignore);
                clear=count<overlaps.Length;
                for(int i=0;i<count && clear;i++)if(!Ignore(overlaps[i],job.Owner,p.y))clear=false;
            }
            cell=new Cell{Clear=clear,Height=p.y,Until=Time.time+2.5f};
            if(cells.Count>16000)cells.Clear();cells[cache]=cell;return true;
        }
        private static bool Ignore(Collider collider,EnemyController owner,float height)
        {return collider is TerrainCollider || collider.GetComponentInParent<EnemyController>()!=null
            || collider.GetComponentInParent<PlayerController>()!=null || collider.bounds.max.y<=height+GroundTraversal.StepHeight;}
        private void Complete(Job job,Node end)
        {
            job.Path.Clear();int key=end.Key;
            while(key!=job.Start && job.Nodes.TryGetValue(key,out Node node) && job.Path.Count<512)
            {Vector3 p=Point(key);p.y=ground.Height(p.x,p.z);job.Path.Add(p);key=node.Parent;}
            job.Path.Reverse();job.Done=true;job.Success=job.Path.Count>0;job.Finished=Time.time;job.Waypoint=0;CompletedRoutes++;
        }
        private static void Fail(Job job){job.Done=true;job.Success=false;job.Finished=Time.time;}
        private static void Push(List<Node> heap,Node value)
        {
            heap.Add(value);int i=heap.Count-1;
            while(i>0){int p=(i-1)/2;if(heap[p].Estimate<=value.Estimate)break;heap[i]=heap[p];i=p;}heap[i]=value;
        }
        private static Node Pop(List<Node> heap)
        {
            Node result=heap[0],last=heap[heap.Count-1];heap.RemoveAt(heap.Count-1);if(heap.Count==0)return result;
            int i=0;while(i*2+1<heap.Count){int child=i*2+1;if(child+1<heap.Count && heap[child+1].Estimate<heap[child].Estimate)child++;
                if(last.Estimate<=heap[child].Estimate)break;heap[i]=heap[child];i=child;}heap[i]=last;return result;
        }
    }
}
