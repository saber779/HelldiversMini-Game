using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    // A bounded, resumable player route search. All visible segments come from
    // sampled, swept terrain edges; a failed search never draws a straight line.
    public sealed class ExpeditionRoutePlanner
    {
        private const float Extent = 378f, MaxWaterDepth = 1.2f;
        private const int Budget = 28;
        private float cell = 3f;
        private int width = 253;
        private readonly MissionContext context;
        private readonly TerrainTriangleSampler ground;
        private readonly Dictionary<int, Vector3> points = new Dictionary<int, Vector3>();
        private readonly HashSet<int> blocked = new HashSet<int>();
        private readonly Dictionary<int, Node> nodes = new Dictionary<int, Node>();
        private readonly List<Node> open = new List<Node>();
        private readonly RaycastHit[] sweepHits = new RaycastHit[32];
        private readonly Collider[] overlaps = new Collider[24];
        private readonly List<Vector3> path = new List<Vector3>();
        private readonly List<Vector3> threatPoints = new List<Vector3>();
        private int destination, expansions, currentKey = -1, neighbour;
        private FieldReconSite site;
        private Vector3 routeStart,routeGoal;
        private ReconRouteKind kind;
        public bool Searching { get; private set; }
        public string Status { get; private set; } = "完成侦察后选择路线";
        public IReadOnlyList<Vector3> Path { get { return path; } }
        public int ExpansionsLastFrame { get; private set; }
        public float Length { get; private set; }
        public float ThreatExposure { get; private set; }
        private sealed class Node { internal int Key, Parent; internal float Cost, Score; internal bool Closed; }
        private static readonly Vector2Int[] Directions = {
            new Vector2Int(1,0),new Vector2Int(0,1),new Vector2Int(-1,0),new Vector2Int(0,-1),
            new Vector2Int(1,1),new Vector2Int(-1,1),new Vector2Int(1,-1),new Vector2Int(-1,-1) };
        internal ExpeditionRoutePlanner(MissionContext mission) { context = mission; ground = new TerrainTriangleSampler(mission.Terrain); }
        private int Key(Vector3 point)
        { return Mathf.Clamp(Mathf.RoundToInt((point.z+Extent)/cell),0,width-1)*width+Mathf.Clamp(Mathf.RoundToInt((point.x+Extent)/cell),0,width-1); }
        private Vector3 Raw(int key) { return new Vector3((key%width)*cell-Extent,0,(key/width)*cell-Extent); }
        private float Heuristic(int a, int b) { return Vector3.Distance(Raw(a),Raw(b))*(kind==ReconRouteKind.Covered?1.8f:1.1f); }
        internal void Request(Vector3 start, FieldReconSite target, ReconRouteKind route)
        {
            site = target; kind = route; path.Clear(); points.Clear(); blocked.Clear(); nodes.Clear(); open.Clear(); threatPoints.Clear();
            expansions = 0; currentKey = -1; Length = ThreatExposure = 0; Searching = false;
            foreach (var enemy in EnemyController.Active)
                if (enemy != null && !enemy.IsDead && (enemy.Position-target.SourcePosition).sqrMagnitude < 130f*130f) threatPoints.Add(enemy.Position);
            if (route == ReconRouteKind.Sabotage && target.Sabotaged) { Status = "节点已破坏 · 可选择正面或隐蔽接近"; return; }
            Vector3 aim = route == ReconRouteKind.Sabotage ? target.Position : target.SourcePosition + (target.Position-target.SourcePosition).normalized*15f;
            routeStart=start;routeGoal=aim;
            if(!BeginSearch(3f)&&!BeginSearch(1.5f))Status="当前起点或目标附近无安全路线，请移动后重算";
        }
        private bool BeginSearch(float spacing)
        {
            cell=spacing;width=Mathf.RoundToInt(Extent*2f/cell)+1;
            points.Clear();blocked.Clear();nodes.Clear();open.Clear();expansions=0;currentKey=-1;
            if (!Nearest(routeStart,true,out int from) || !Nearest(routeGoal,false,out destination)) return false;
            var first = new Node { Key=from, Parent=-1, Cost=0, Score=Heuristic(from,destination) }; nodes.Add(from,first); Push(first);
            Searching = true; Status = cell<2f ? "正在细查窄口与浅滩…" : "正在分析地形与障碍…";return true;
        }
        private bool Nearest(Vector3 desired, bool connect, out int result)
        {
            int center = Key(desired); float best = float.MaxValue; result = -1;
            for (int z = -2; z <= 2; z++) for (int x = -2; x <= 2; x++)
            {
                int gx = center%width+x, gz = center/width+z;
                if (gx<0 || gz<0 || gx>=width || gz>=width) continue;
                int key = gz*width+gx;
                if (!Point(key,out Vector3 point)) continue;
                float distance = (point-desired).sqrMagnitude;
                // Connect the real player/goal to a clear nearby grid point.
                Vector3 actual = desired; actual.y = ground.Height(actual.x,actual.z);
                if (distance >= best || connect && !Edge(actual,point)) continue;
                best = distance; result = key;
            }
            return result >= 0;
        }
        internal void Tick()
        {
            ExpansionsLastFrame = 0; if (!Searching) return;
            // Resuming a neighbour is also work; cap edge probes separately from nodes.
            int edges = 0;
            while (ExpansionsLastFrame < Budget && edges < Budget && Searching)
            {
                if (currentKey < 0)
                {
                    if (open.Count == 0 || expansions >= (cell<2f?24000:12000)) { Fail(); break; }
                    Node current = Pop(); if (current.Closed || !ReferenceEquals(nodes[current.Key],current)) continue;
                    current.Closed = true; expansions++; ExpansionsLastFrame++;
                    if (current.Key == destination) { Finish(current); break; }
                    currentKey = current.Key; neighbour = 0;
                }
                Node parent = nodes[currentKey]; Point(parent.Key,out Vector3 a);
                if (neighbour >= Directions.Length) { currentKey = -1; continue; }
                var delta = Directions[neighbour++]; int x = parent.Key%width+delta.x,z = parent.Key/width+delta.y;
                if (x<0 || z<0 || x>=width || z>=width) continue;
                int key = z*width+x;
                if (nodes.TryGetValue(key,out Node existing) && existing.Closed) continue;
                edges++;
                if (!Point(key,out Vector3 b) || !Edge(a,b)) continue;
                float cost = parent.Cost + Vector3.Distance(a,b)*Cost(b);
                if (existing != null && cost >= existing.Cost) continue;
                // Heap entries are immutable snapshots, avoiding a decrease-key bug.
                var next = new Node { Key=key, Parent=parent.Key, Cost=cost, Score=cost+Heuristic(key,destination) };
                nodes[key] = next; Push(next);
            }
        }
        private float Cost(Vector3 point)
        {
            float cost = 1f + Mathf.Max(0,MissionBuilder.GetWaterDepthAtGround(point))*3f;
            if (kind == ReconRouteKind.Covered)
            {
                float forest = 0f;
                foreach (var center in EnvironmentArt.WoodlandCenters)
                    forest = Mathf.Max(forest,Mathf.Clamp01(1f-Vector2.Distance(new Vector2(point.x,point.z),center)/65f));
                cost += (1f-forest)*1.5f;
                foreach (Vector3 threat in threatPoints) cost += Mathf.Clamp01(1f-Vector3.Distance(threat,point)/48f)*2f;
                cost += Mathf.Clamp01(1f-Vector3.Distance(site.SourcePosition,point)/65f)*2f;
            }
            return cost;
        }
        private bool Point(int key, out Vector3 point)
        {
            if (points.TryGetValue(key,out point)) return true;
            if (blocked.Contains(key)) return false;
            point = Raw(key); point.y = ground.Height(point.x,point.z);
            bool clear = MissionBuilder.GetWaterDepthAtGround(point) <= MaxWaterDepth;
            if (clear)
            {
                int count = Physics.OverlapCapsuleNonAlloc(point+Vector3.up*.42f,point+Vector3.up*1.42f,.4f,overlaps,~0,QueryTriggerInteraction.Ignore);
                clear = count < overlaps.Length;
                for (int i = 0; i < count && clear; i++) if (!Ignore(overlaps[i],point.y)) clear = false;
            }
            if (clear) { points[key] = point; return true; }
            blocked.Add(key); return false;
        }
        private static bool Ignore(Collider collider, float floor)
        { return collider is TerrainCollider || collider.GetComponentInParent<EnemyController>() != null
            || collider.GetComponentInParent<PlayerController>() != null || collider.bounds.max.y <= floor+.25f; }
        internal bool Edge(Vector3 a, Vector3 b)
        {
            float flat = new Vector2(b.x-a.x,b.z-a.z).magnitude;
            if (Mathf.Abs(b.y-a.y) > flat*.72f+.1f) return false;
            Vector3 previous = a;
            for (int i = 1; i <= 6; i++)
            {
                Vector3 sample = Vector3.Lerp(a,b,i/6f); sample.y = ground.Height(sample.x,sample.z);
                float horizontal = new Vector2(sample.x-previous.x,sample.z-previous.z).magnitude;
                if (MissionBuilder.GetWaterDepthAtGround(sample) > MaxWaterDepth || Mathf.Abs(sample.y-previous.y) > horizontal*.78f+.12f) return false;
                Vector3 offset = sample-previous;
                int count = Physics.CapsuleCastNonAlloc(previous+Vector3.up*.42f,previous+Vector3.up*1.42f,.4f,offset.normalized,sweepHits,offset.magnitude,~0,QueryTriggerInteraction.Ignore);
                if (count >= sweepHits.Length) return false;
                for (int hit = 0; hit < count; hit++) if (!Ignore(sweepHits[hit].collider,Mathf.Min(sample.y,previous.y))) return false;
                previous = sample;
            }
            return true;
        }
        private void Finish(Node end)
        {
            var reverse = new List<Vector3>(); Node current = end;
            while (true) { Point(current.Key,out Vector3 point); reverse.Add(point); if (current.Parent<0) break; current = nodes[current.Parent]; }
            reverse.Reverse(); path.AddRange(reverse);
            for (int i = 1; i < path.Count; i++)
            {
                Length += Vector3.Distance(path[i-1],path[i]);
                foreach (var threat in threatPoints) if ((threat-path[i]).sqrMagnitude < 35f*35f) { ThreatExposure += cell; break; }
            }
            Searching = false;
            Status = "约 "+Mathf.RoundToInt(Length)+" 米 · 巡逻邻近路段 "+Mathf.RoundToInt(ThreatExposure)+" 米 · 地形建议，留意实时敌情";
        }
        private void Fail()
        {
            Searching=false;path.Clear();
            if(cell>2f&&BeginSearch(1.5f))return;
            Status="未找到安全通路，请移动后重算或改选路线";
        }
        internal void Cancel(string message)
        {Searching=false;path.Clear();open.Clear();nodes.Clear();Status=message;}
        private void Push(Node node)
        {
            int index = open.Count; open.Add(node);
            while (index>0) { int parent = (index-1)/2; if (open[parent].Score<=node.Score) break; open[index]=open[parent]; index=parent; }
            open[index]=node;
        }
        private Node Pop()
        {
            Node result=open[0],last=open[open.Count-1];open.RemoveAt(open.Count-1);if(open.Count==0)return result;
            int index=0;while(index*2+1<open.Count){int child=index*2+1;if(child+1<open.Count&&open[child+1].Score<open[child].Score)child++;
                if(open[child].Score>=last.Score)break;open[index]=open[child];index=child;}open[index]=last;return result;
        }
    }
}
