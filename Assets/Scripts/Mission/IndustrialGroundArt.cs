using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    // Marks and weathering sit on the collision surface. None adds cover,
    // modifies water, or consumes a random number used by the mission layout.
    internal static class IndustrialGroundArt
    {
        private static Material material;
        private static readonly Color Wash = new Color(.19f, .20f, .21f, .66f);
        private static readonly Color Track = new Color(.104f, .105f, .102f, .58f);
        private static readonly Color Oxide = new Color(.26f, .164f, .113f, .55f);
        private static readonly Color Concrete = new Color(.38f, .37f, .33f, .73f);
        private static readonly Color Paint = new Color(.66f, .40f, .11f, .83f);

        internal static void BuildSite(BattlefieldSite site, Terrain terrain, EnvironmentMeshOwner owner)
        {
            var batch = new Batch(site.transform, terrain);
            switch (site.Theme)
            {
                case "SupplyDepot":
                    batch.Patch(-2.8f, -11, 2.8f, 11, 3.6f, Concrete);
                    for (int i = 0; i < 4; i++)
                    {
                        float z = -7.5f + i * 4.65f;
                        batch.Patch(3.4f, z, 6.1f, z, .38f, Paint);
                        batch.Patch(-3.4f, z+.35f, -5.5f, z+.35f, .36f, Paint);
                    }
                    break;
                case "TrenchLine":
                    for (int side = -1; side <= 1; side += 2)
                    {
                        batch.Patch(side*4.4f,-11,side*6.8f,10,2.1f,Wash);
                        batch.Patch(side*4.45f,-10,side*6.84f,9,.58f,Track);
                    }
                    break;
                case "CommunicationsPost":
                    batch.Patch(-1.6f, -12, -.65f, 3, 3.1f, Wash);
                    batch.Patch(-6, -5, .15f, -2, .72f, Oxide);
                    batch.Patch(-5.8f,-5.8f,-.1f,-2.67f,.41f,Concrete);
                    batch.Patch(2.5f,-6.4f,2.45f,2.7f,.39f,Paint);
                    break;
                case "RefineryYard":
                    batch.Patch(-2, -10, 1.8f, 10, 5f, Concrete);
                    batch.Patch(-6.45f,-4.9f,-2.2f,3.4f,2.65f,Oxide);
                    batch.Patch(-2.1f,-4.1f,3.1f,9.5f,1.1f,Track);
                    for (int i = 0; i < 6; i++)
                        batch.Patch(-3.9f + i*1.46f,-8,-3.36f+i*1.46f,-7.2f,.43f,Paint);
                    break;
                case "ArmorGraveyard":
                    for (int side = -1; side <= 1; side += 2)
                    {
                        batch.Patch(side*6.9f,-10,side*1.5f,11,3.35f,Oxide);
                        batch.Patch(side*4.2f,-10,side*.55f,10,.86f,Track);
                    }
                    batch.Patch(-5.1f,-3.6f,3.2f,5.6f,2.5f,Wash);
                    break;
                case "FortifiedRuin":
                    batch.Patch(-6.6f, -5.6f, 5.9f, 6.9f, 4.5f, Wash);
                    batch.Patch(-5.3f,-9.5f,-3.9f,3.5f,1.4f,Concrete);
                    batch.Patch(1.9f,-6.1f,4.7f,-4.4f,1.22f,Concrete);
                    break;
            }
            batch.Finish(site.Theme + " Industrial ground finish", owner);
        }

        internal static IEnumerable<object> BuildFactoryApproaches(MissionContext context)
        {
            if (context.Faction != MissionFaction.Automatons) yield break;
            foreach (NestObjective objective in context.Nests)
            {
                // Objective.Position can be offset to suit the targeting system.
                // Place the runway against the factory hull, oriented by its real exit.
                Transform factory = objective.transform.Find("Automaton Industrial Factory");
                if (factory == null) continue;
                var batch = new Batch(factory, context.Terrain);
                batch.Patch(0, 7, 0, 20, 5.9f, Concrete);
                batch.Patch(-1.65f, 6.9f,-1.22f, 21, .84f, Track);
                batch.Patch(1.65f, 6.9f,1.22f, 21, .84f, Track);
                for (int side = -1; side <= 1; side += 2)
                {
                    batch.Patch(side*5.5f,6.9f,side*4.6f,16.6f,.50f,Paint);
                    batch.Patch(side*6.1f,-2f,side*8.5f,11,2.1f,Oxide);
                }
                batch.Finish("Factory ground and loading lanes", factory.gameObject.AddComponent<EnvironmentMeshOwner>());
                yield return null;
            }
        }

        private sealed class Batch
        {
            private readonly Transform root;
            private readonly Terrain terrain;
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<Color32> colors = new List<Color32>();
            private readonly List<int> indices = new List<int>();
            internal Batch(Transform root, Terrain terrain) { this.root = root; this.terrain = terrain; }

            internal void Patch(float x0, float z0, float x1, float z1, float width, Color tint)
            {
                Vector2 a = new Vector2(x0, z0), b = new Vector2(x1, z1), line = b-a;
                Vector2 cross = new Vector2(-line.y,line.x).normalized;
                int length = Mathf.Max(2, Mathf.CeilToInt(line.magnitude / .85f));
                int columns = Mathf.Max(2, Mathf.CeilToInt(width/.72f));
                int first = vertices.Count;
                var dry = new bool[(length+1)*(columns+1)];
                for (int row = 0; row <= length; row++)
                    for (int column=0; column<=columns; column++)
                    {
                        float t=(float)row/length, u=(float)column/columns;
                        Vector2 p=a+line*t+cross*((u-.5f)*width);
                        Vector3 world=root.TransformPoint(new Vector3(p.x,0,p.y));
                        world.y=MissionBuilder.GetSurfaceHeight(terrain,world.x,world.z);
                        dry[vertices.Count-first]=MissionBuilder.GetWaterDepth(world)<.018f;
                        vertices.Add(root.InverseTransformPoint(world+Vector3.up*.051f));
                        uv.Add(new Vector2(u,t)); colors.Add(tint);
                    }
                for (int row=0;row<length;row++)
                    for (int column=0;column<columns;column++)
                    {
                        int i=row*(columns+1)+column,j=i+columns+1;
                        if(!dry[i] || !dry[i+1] || !dry[j] || !dry[j+1]) continue;
                        float maximum=Mathf.Max(Mathf.Abs(vertices[first+i].y-vertices[first+j].y),
                            Mathf.Abs(vertices[first+i].y-vertices[first+i+1].y));
                        if(maximum>.68f) continue;
                        indices.Add(first+i); indices.Add(first+i+1); indices.Add(first+j);
                        indices.Add(first+i+1); indices.Add(first+j+1); indices.Add(first+j);
                    }
            }

            internal void Finish(string label, EnvironmentMeshOwner owner)
            {
                if (indices.Count == 0) return;
                if (material == null)
                {
                    material=new Material(Shader.Find("MiniHelldivers/BattlefieldGroundDetail")) { name="Industrial ground finish" };
                    material.SetFloat("_IndustrialFinish", 1f);
                    material.SetTexture("_BaseMap",EnvironmentArt.Surface("Rock").GetTexture("_BaseMap"));
                }
                var mesh=new Mesh { name=label };
                mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0,uv); mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds(); owner.Own(mesh);
                var go=new GameObject(label); go.transform.SetParent(root,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>(); renderer.sharedMaterial=material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                var lod=go.AddComponent<LODGroup>(); lod.SetLODs(new[]{new LOD(.075f,new Renderer[]{renderer})});
                lod.RecalculateBounds();
            }
        }
    }
}
