using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    // Navigation data only. Junctions are mission objectives; no visible road mesh is created.
    internal sealed class EnemyRoadNetwork
    {
        internal sealed class Road
        {
            internal NestObjective Source, Destination;
            internal Vector3[] Points;
            internal float Length;
            private Vector3[] forwardPatrol, reversePatrol;
            internal Vector3[] PatrolRoute(bool reverse = false)
            {
                Vector3[] cached = reverse ? reversePatrol : forwardPatrol;
                if (cached != null) return cached;
                // Walk back along the road instead of cutting across the terrain to close a loop.
                Vector3[] route = new Vector3[Points.Length * 2 - 2];
                for (int i = 0; i < Points.Length; i++)
                    route[i] = Points[reverse ? Points.Length - 1 - i : i];
                for (int i = 1; i < Points.Length - 1; i++)
                    route[Points.Length + i - 1] = Points[reverse ? i : Points.Length - 1 - i];
                if (reverse) reversePatrol = route; else forwardPatrol = route;
                return route;
            }
        }

        internal readonly List<Road> Roads = new List<Road>();
        private const float Cell = 12f;
        private readonly Terrain terrain;
        private readonly System.Random random;
        private readonly bool organic;
        private readonly int width;
        private readonly float extent;
        private readonly float[] heights, costs;
        private readonly sbyte[] edgeWalkability;

        internal EnemyRoadNetwork(Terrain ground, MissionFaction faction, List<NestObjective> sources, System.Random rng, bool buildImmediately = true)
        {
            terrain = ground; random = rng; organic = faction == MissionFaction.Terminids;
            extent = MissionBuilder.MapHalfExtent - 12f;
            width = Mathf.CeilToInt(extent * 2f / Cell) + 1;
            heights = new float[width * width]; costs = new float[heights.Length];
            edgeWalkability = new sbyte[heights.Length * 9];
            if (buildImmediately) foreach (object step in BuildSteps(sources)) { }
        }

        internal IEnumerable<object> BuildSteps(List<NestObjective> sources)
        {
            Roads.Clear();
            for (int i = 0; i < heights.Length; i++)
            {
                if (i % 64 == 0) yield return null;
                Vector3 p = GridPoint(i);
                heights[i] = MissionBuilder.GetSurfaceHeight(terrain, p.x, p.z);
                float depth = MissionBuilder.GetWaterDepth(p);
                costs[i] = depth > 0.7f ? float.PositiveInfinity : 1f + depth * 8f;
            }
            // A connected backbone, then faction-specific branches at the objective junctions.
            HashSet<int> connected = new HashSet<int> { 0 };
            while (connected.Count < sources.Count)
            {
                int from = -1, to = -1; float best = float.MaxValue;
                foreach (int a in connected)
                    for (int b = 0; b < sources.Count; b++)
                    {
                        if (connected.Contains(b)) continue;
                        float score = (sources[a].SpawnPosition - sources[b].SpawnPosition).sqrMagnitude * Range(0.75f, 1.25f);
                        if (score < best) { best = score; from = a; to = b; }
                    }
                if (to < 0) break;
                foreach (object step in AddSteps(sources[from], sources[to], sources[to].SpawnPosition)) yield return step;
                connected.Add(to);
            }
            for (int i = 0; i < sources.Count; i++)
            {
                NestObjective source = sources[i];
                int degree = Degree(source);
                float startAngle = Range(0f, 360f);
                int branches = Mathf.Max(organic ? 3 : 2, 4 - degree);
                for (int b = 0; b < branches; b++)
                {
                    Vector3 heading = Quaternion.Euler(0f, startAngle + b * 360f / branches + Range(-22f, 22f), 0f) * Vector3.forward;
                    Vector3 end = source.SpawnPosition + heading * Range(organic ? 140f : 190f, organic ? 265f : 320f);
                    end.x = Mathf.Clamp(end.x, -extent, extent); end.z = Mathf.Clamp(end.z, -extent, extent);
                    foreach (object step in AddSteps(source, null, end)) yield return step;
                }
                // A river can reject a long branch. Keep trying local land routes so
                // every active nest/factory remains a real junction rather than an isolated node.
                for (int retry = 0; Degree(source) < 3 && retry < 16; retry++)
                {
                    Vector3 heading = Quaternion.Euler(0f, Range(0f, 360f), 0f) * Vector3.forward;
                    Vector3 end = source.SpawnPosition + heading * Range(60f, 170f);
                    end.x = Mathf.Clamp(end.x, -extent, extent); end.z = Mathf.Clamp(end.z, -extent, extent);
                    foreach (object step in AddSteps(source, null, end)) yield return step;
                }
            }
        }

        internal int Degree(NestObjective source)
        {
            int count = 0;
            foreach (Road road in Roads) if (road.Source == source || road.Destination == source) count++;
            return count;
        }

        internal Road Nearest(Vector3 point)
        {
            Road chosen = null; float best = float.MaxValue;
            foreach (Road road in Roads)
                foreach (Vector3 p in road.Points)
                {
                    float distance = (p - point).sqrMagnitude;
                    if (distance < best) { best = distance; chosen = road; }
                }
            return chosen;
        }

        internal Road From(NestObjective source)
        {
            Road chosen = null; int count = 0;
            foreach (Road road in Roads)
                if ((road.Source == source || road.Destination == source) && random.Next(++count) == 0) chosen = road;
            return chosen;
        }

        private float Range(float a, float b) { return Mathf.Lerp(a, b, (float)random.NextDouble()); }
        private Vector3 GridPoint(int index)
        {
            return new Vector3(-extent + index % width * Cell, 0f, -extent + index / width * Cell);
        }
        private int Index(Vector3 p)
        {
            return Mathf.Clamp(Mathf.RoundToInt((p.z + extent) / Cell), 0, width - 1) * width
                + Mathf.Clamp(Mathf.RoundToInt((p.x + extent) / Cell), 0, width - 1);
        }
        private int NearestLand(Vector3 point)
        {
            int best = Index(point); float distance = float.MaxValue;
            for (int i = 0; i < costs.Length; i++)
                if (!float.IsInfinity(costs[i]) && (GridPoint(i) - point).sqrMagnitude < distance)
                { distance = (GridPoint(i) - point).sqrMagnitude; best = i; }
            return best;
        }

        private IEnumerable<object> AddSteps(NestObjective source, NestObjective destination, Vector3 end)
        {
            Vector3 start = source.SpawnPosition, side = Vector3.Cross((end - start).normalized, Vector3.up);
            List<Vector3> controls = new List<Vector3> { start };
            int bends = organic ? random.Next(3, 6) : 1;
            float phase = Range(-1f, 1f);
            for (int i = 1; i <= bends; i++)
            {
                float t = (float)i / (bends + 1);
                float bend = organic ? Mathf.Sin(t * Mathf.PI * 3f + phase) * Range(28f, 66f) : Range(-28f, 28f);
                Vector3 control = Vector3.Lerp(start, end, t) + side * bend;
                control.x = Mathf.Clamp(control.x, -extent, extent); control.z = Mathf.Clamp(control.z, -extent, extent);
                controls.Add(control);
            }
            controls.Add(end);
            List<Vector3> path = new List<Vector3>();
            for (int i = 1; i < controls.Count; i++)
            {
                List<Vector3> segment = new List<Vector3>();
                foreach (object step in FindPathSteps(controls[i - 1], controls[i], segment)) yield return step;
                if (segment.Count == 0) yield break;
                if (path.Count > 0) segment.RemoveAt(0);
                path.AddRange(segment);
            }
            // Replace coarse corners with short curves only when the curve remains walkable.
            List<Vector3> smooth = new List<Vector3>();
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector3 p0 = path[Mathf.Max(0, i - 1)], p1 = path[i], p2 = path[i + 1], p3 = path[Mathf.Min(path.Count - 1, i + 2)];
                int subdivisions = Mathf.Max(3, Mathf.CeilToInt(Vector3.Distance(p1, p2) / 3.5f));
                for (int sample = 0; sample < subdivisions; sample++)
                {
                    float t = (float)sample / subdivisions;
                    Vector3 p = 0.5f * (2f * p1 + (-p0 + p2) * t
                        + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t
                        + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
                    if (!Walkable(p) || smooth.Count > 0 && !WalkableSegment(smooth[smooth.Count - 1], p)) p = Vector3.Lerp(p1, p2, t);
                    p.y = MissionBuilder.GetSurfaceHeight(terrain, p.x, p.z) + 0.15f;
                    if (smooth.Count == 0 || (smooth[smooth.Count - 1] - p).sqrMagnitude > 0.5f) smooth.Add(p);
                }
            }
            smooth.Add(path[path.Count - 1]);
            if (smooth.Count < 8) yield break;
            float length = 0f;
            for (int i = 1; i < smooth.Count; i++) length += Vector3.Distance(smooth[i - 1], smooth[i]);
            Roads.Add(new Road { Source = source, Destination = destination, Points = smooth.ToArray(), Length = length });
        }

        private bool Walkable(Vector3 p)
        {
            return Mathf.Abs(p.x) <= extent + 1f && Mathf.Abs(p.z) <= extent + 1f
                && MissionBuilder.GetWaterDepth(p) <= 0.7f;
        }
        private bool WalkableSegment(Vector3 a, Vector3 b)
        {
            float previous = MissionBuilder.GetSurfaceHeight(terrain, a.x, a.z);
            int samples = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 2f));
            float step = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)) / samples;
            for (int i = 1; i <= samples; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (float)i / samples);
                float ground = MissionBuilder.GetSurfaceHeight(terrain, p.x, p.z);
                if (!Walkable(p) || Mathf.Abs(ground - previous) > step * Mathf.Tan(52f * Mathf.Deg2Rad)) return false;
                previous = ground;
            }
            return true;
        }

        private bool GridSegmentWalkable(int from, int to, int dx, int dz)
        {
            int index = from * 9 + (dz + 1) * 3 + dx + 1;
            if (edgeWalkability[index] == 0)
            {
                sbyte allowed = (sbyte)(WalkableSegment(GridPoint(from), GridPoint(to)) ? 1 : -1);
                edgeWalkability[index] = allowed;
                edgeWalkability[to * 9 + (1 - dz) * 3 + 1 - dx] = allowed;
            }
            return edgeWalkability[index] > 0;
        }

        private IEnumerable<object> FindPathSteps(Vector3 start, Vector3 end, List<Vector3> path)
        {
            int from = NearestLand(start), to = NearestLand(end);
            float[] g = new float[costs.Length]; int[] parent = new int[costs.Length]; bool[] closed = new bool[costs.Length];
            for (int i = 0; i < g.Length; i++) { g[i] = float.PositiveInfinity; parent[i] = -1; }
            List<int> open = new List<int> { from }; g[from] = 0f;
            int expanded = 0;
            while (open.Count > 0)
            {
                if (expanded++ % 64 == 0) yield return null;
                int slot = 0; float score = float.MaxValue;
                for (int i = 0; i < open.Count; i++)
                {
                    float f = g[open[i]] + Vector3.Distance(GridPoint(open[i]), GridPoint(to));
                    if (f < score) { score = f; slot = i; }
                }
                int current = open[slot]; open.RemoveAt(slot);
                if (current == to) break;
                closed[current] = true;
                int x = current % width, z = current / width;
                for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0 || x + dx < 0 || x + dx >= width || z + dz < 0 || z + dz >= width) continue;
                    int next = (z + dz) * width + x + dx;
                    if (closed[next] || float.IsInfinity(costs[next])) continue;
                    Vector3 a = GridPoint(current), b = GridPoint(next);
                    if (!GridSegmentWalkable(current, next, dx, dz)) continue;
                    float distance = Vector3.Distance(a, b);
                    float cost = g[current] + distance * costs[next] + Mathf.Abs(heights[current] - heights[next]) * (organic ? 1.5f : 4f);
                    if (cost >= g[next]) continue;
                    g[next] = cost; parent[next] = current;
                    if (!open.Contains(next)) open.Add(next);
                }
            }
            if (from != to && parent[to] < 0) yield break;
            for (int i = to; i >= 0; i = parent[i])
            {
                Vector3 p = GridPoint(i); p.y = heights[i] + 0.15f; path.Add(p);
                if (i == from) break;
            }
            path.Reverse();
            if (WalkableSegment(start, path[0])) path[0] = MissionBuilder.GetSurfacePoint(terrain, start.x, start.z, 0.15f);
            if (WalkableSegment(path[path.Count - 1], end)) path[path.Count - 1] = MissionBuilder.GetSurfacePoint(terrain, end.x, end.z, 0.15f);
        }
    }
}
