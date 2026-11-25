using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    internal static class BattlefieldRouteArt
    {
        private static readonly Vector2 TerminidBend = new Vector2(107f, 194f);
        private static readonly Vector2 AutomatonBend = new Vector2(105f, 165f);
        private static readonly Vector2 Nest = MissionBuilder.GetObjectiveCoordinates()[0];

        internal static float Disturbance(float x, float z, bool robots)
        {
            var point = new Vector2(x, z);
            float compound = (point - Nest).sqrMagnitude;
            if (x < -18f || x > 214f || z < 125f || z > 221f) return 0f;
            Vector2 bank = new Vector2(robots ? 19f : -12f, 154f);
            Vector2 bend = robots ? AutomatonBend : TerminidBend;
            point.y += (Mathf.PerlinNoise(x * .11f + 81f, z * .12f + 62f) - .5f) * (robots ? 3.8f : 7.5f);
            float lane = Mathf.Min(Distance(point, bank, bend), Distance(point, bend, Nest));
            float wear = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.1f, robots ? 4.9f : 3.8f, lane));
            float spoil = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(7f, robots ? 25f : 21f, Mathf.Sqrt(compound)));
            return Mathf.Max(wear * .82f, spoil);
        }

        private static float Distance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            return (p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)).magnitude;
        }

        // Batches are anchored to the existing lanes and entrances, with a fixed
        // local seed so they never change patrol RNG or the shared map layout.
        internal static IEnumerable<object> BuildSteps(MissionContext context)
        {
            if (context.Nests.Count == 0) yield break;
            bool robots = context.Faction == MissionFaction.Automatons;
            Terrain terrain = context.Terrain;
            var random = new System.Random(robots ? 55027 : 80551);
            var model = new GameObject(robots ? "Industrial wash and discarded aggregate" : "River gravel, forest shoulder and nest spoil");
            model.transform.SetParent(context.Root, false);
            var owner = model.AddComponent<EnvironmentMeshOwner>();
            Material rock = EnvironmentArt.Surface("Rock");
            Material spoil = SpoilMaterial(rock, robots);
            Material greenery = EnvironmentArt.Surface("Foliage");
            for (int station = 0; station < 11; station++)
            {
                float t = station / 10f;
                Vector2 start = new Vector2(robots ? 19 : -12, 154);
                Vector2 middle = robots ? AutomatonBend : TerminidBend;
                Vector2 a = t < .5f ? start : middle, b = t < .5f ? middle : Nest;
                Vector2 centre = Vector2.Lerp(a, b, Mathf.Repeat(t * 2f, 1f));
                if (station == 10) centre = Nest;
                Vector2 direction = (b - a).normalized;
                Vector2 cross = new Vector2(-direction.y, direction.x);
                var parts = new List<CombineInstance>(40);
                var grit = new List<CombineInstance>(35);
                var plants = new List<CombineInstance>(26);
                for (int piece = 0; piece < 38; piece++)
                {
                    float side = (piece & 1) == 0 ? 1f : -1f;
                    float off = side * Range(random, 3.1f, station > 8 ? 19f : 9.5f);
                    Vector2 p = centre + direction * Range(random, -8.5f, 8.5f) + cross * off;
                    if (station == 10 && (p - Nest).sqrMagnitude < 58f) continue;
                    float h = MissionBuilder.GetSurfaceHeight(terrain, p.x, p.y);
                    var world = new Vector3(p.x, h, p.y);
                    if (MissionBuilder.GetWaterDepth(world) > .14f) continue;
                    bool shelf = piece < 6 && Mathf.Abs(off) > 5f && station < 10;
                    float size = shelf ? Range(random, .55f, 1.52f) : Range(random, .08f, .42f);
                    float yaw = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
                    Quaternion rotation = Quaternion.Euler(Range(random, -12f, 12f), yaw + Range(random, -28f, 28f), Range(random, -11f, 11f));
                    Mesh mesh = EnvironmentArt.Mesh("Boulder" + random.Next(4), "Stone", shelf ? 1 : 2);
                    if (mesh == null) continue;
                    (shelf && station < 9 ? parts : grit).Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(world - Vector3.up * (size * .09f), rotation,
                        new Vector3(size * (robots ? .78f : 1f), size * (shelf ? .33f : .40f), size * (shelf ? 1.8f : 1.21f))) });
                }
                // Patchy banks follow the meander. Thin exposed lenses of gravel
                // sit between the wet edge and the dry forest floor.
                if (station < 5)
                {
                    for (int cluster = 0; cluster < 4; cluster++)
                    {
                        float z = 149f + station * 8.2f + Range(random, -5.5f, 5.5f);
                        float x = MissionBuilder.EastRiverBank(z) + Range(random, .25f, 4.2f);
                        for (int piece = 0; piece < 8; piece++)
                        {
                            float px = x + Range(random, -.8f, .95f), pz = z + Range(random, -2.7f, 2.7f);
                            Vector3 ground = new Vector3(px, MissionBuilder.GetSurfaceHeight(terrain, px, pz), pz);
                            if (MissionBuilder.GetWaterDepth(ground) > .13f) continue;
                            float size = Range(random, .11f, .49f);
                            Add(grit, EnvironmentArt.Mesh("Boulder" + random.Next(4), "Stone", 2),
                                ground - Vector3.up * (size*.09f), Quaternion.Euler(0f, Range(random, 0f, 360f), 0f),
                                new Vector3(size, size*.42f, size*1.21f));
                            if (!robots && piece < 3 && MissionBuilder.GetWaterDepth(ground) < .015f)
                                Add(plants, EnvironmentArt.Mesh("Grass", "Foliage", 0), ground,
                                    Quaternion.Euler(0f, Range(random, 0f, 360f), 0f), Vector3.one * Range(random, .35f, .93f));
                        }
                    }
                }
                if (!robots && station >= 5 && station <= 7)
                {
                    for (int stem = 0; stem < 22; stem++)
                    {
                        Vector2 p = centre + direction*Range(random,-9f,9f) + cross*Range(random,5.4f,13.7f);
                        Vector3 world = new Vector3(p.x, MissionBuilder.GetSurfaceHeight(terrain,p.x,p.y),p.y);
                        Add(plants, EnvironmentArt.Mesh("Fern", "Foliage", 1), world,
                            Quaternion.Euler(0f, Range(random, 0f, 360f), 0f), Vector3.one * Range(random,.56f,1.35f));
                    }
                }
                var renderers = new List<Renderer>(3);
                EnvironmentArt.BuildBatch(model.transform, "Weathered shoulder " + station, parts, rock, owner, renderers, terrain, false);
                EnvironmentArt.BuildBatch(model.transform, "Washed and excavated fragments " + station, grit, spoil, owner, renderers, terrain, false);
                if (greenery != null) EnvironmentArt.BuildBatch(model.transform, "Ground cover " + station, plants, greenery, owner, renderers, terrain, true);
                foreach (Renderer renderer in renderers) renderer.shadowCastingMode = ShadowCastingMode.Off;
                yield return null;
            }
        }

        private static Material organicSpoil, industrialSpoil;
        private static Material SpoilMaterial(Material rock, bool robots)
        {
            if (rock == null) return null;
            if (robots && industrialSpoil != null) return industrialSpoil;
            if (!robots && organicSpoil != null) return organicSpoil;
            var material = new Material(rock) { name = robots ? "Furnace slag" : "Weathered riverbed sediment" };
            material.SetColor("_BaseColor", robots ? new Color(.40f,.42f,.44f) : new Color(.61f,.46f,.30f));
            if (robots) industrialSpoil = material; else organicSpoil = material;
            return material;
        }

        private static void Add(List<CombineInstance> parts, Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            if (mesh != null) parts.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(position,rotation,scale) });
        }

        private static float Range(System.Random random, float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
    }
}
