using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    internal static class EnvironmentArt
    {
        internal static readonly Vector2[] WoodlandCenters =
        {
            new Vector2(-210f,240f),new Vector2(200f,220f),new Vector2(-320f,-160f),new Vector2(330f,-180f),
            new Vector2(-125f,170f),new Vector2(120f,-225f),new Vector2(-215f,55f),new Vector2(225f,55f),
            new Vector2(-110f,-285f),new Vector2(140f,300f),new Vector2(-335f,100f),new Vector2(320f,340f)
        };
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<Mesh, Vector3[]> SourceVertices = new Dictionary<Mesh, Vector3[]>();
        private static readonly Dictionary<string, Material> Surfaces = new Dictionary<string, Material>();
        internal static Mesh Mesh(string model, string part, int lod)
        {
            string key = model + "_" + part + "_LOD" + lod;
            if (!Meshes.TryGetValue(key, out Mesh mesh))
            { mesh = Resources.Load<Mesh>("Environment/Meshes/" + key); Meshes[key] = mesh; }
            return mesh;
        }
        internal static Material Surface(string name)
        {
            if (!Surfaces.TryGetValue(name, out Material material))
            { material = Resources.Load<Material>("Environment/Surfaces/" + name); Surfaces[name] = material; }
            return material;
        }
        internal static float WoodlandCover(float x, float z)
        {
            float cover = 0f;
            for (int index = 0; index < WoodlandCenters.Length; index++)
            {
                float distance = ForestLandscape.LocalPoint(new Vector2(x,z), index).magnitude;
                float radius = ForestLandscape.Radius(index);
                if (distance > radius + 9f) continue;
                float edge = Mathf.PerlinNoise(x * .045f + 17f, z * .045f + 43f);
                cover = Mathf.Max(cover, (1f - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(radius*.45f,radius+9f,distance)))
                    * Mathf.Lerp(.7f, 1f, edge));
            }
            return cover;
        }
        internal static IEnumerable<object> BuildWoodlandsSteps(Transform parent, Terrain terrain, bool robots)
        {
            System.Random random = new System.Random(4107 + (robots ? 73 : 0));
            for (int index = 0; index < WoodlandCenters.Length; index++)
            {
                yield return null;
                Transform grove = new GameObject("Woodland Grove " + index).transform;
                grove.SetParent(parent,false); grove.position = new Vector3(WoodlandCenters[index].x,0,WoodlandCenters[index].y);
                bool oldGrowth = ForestLandscape.IsOldGrowth(index);
                float radius = ForestLandscape.Radius(index);
                int cells = oldGrowth ? 4 : 1;
                var woodCells = new List<CombineInstance>[cells][];
                var canopyCells = new List<CombineInstance>[cells][];
                var groundCells = new List<CombineInstance>[cells][];
                var stoneCells = new List<CombineInstance>[cells][];
                for (int cell=0;cell<cells;cell++)
                { woodCells[cell]=NewLists(); canopyCells[cell]=NewLists(); groundCells[cell]=NewLists(); stoneCells[cell]=NewLists(); }
                var planted = new List<Vector2>();
                var trunkRadii = new List<float>();
                for (int attempt = 0; attempt < 1400 && planted.Count < (oldGrowth ? 80 : 32); attempt++)
                {
                    if (attempt % 80 == 0) yield return null;
                    Vector2 point = GrovePoint(random, index, radius);
                    if (!CanPlant(terrain,point)) continue;
                    // A winding opening and irregular grove edge create useful sight lanes.
                    if (ForestLandscape.IsTrail(point,index,.9f)
                        || WoodlandCover(point.x, point.y) < .2f) continue;
                    bool giant = oldGrowth && planted.Count < 30;
                    float spacing = giant ? 9f : 3.8f;
                    bool crowded = false;
                    for (int p=0;p<planted.Count;p++)
                        if ((point-planted[p]).sqrMagnitude < Mathf.Pow(Mathf.Max(spacing,trunkRadii[p]),2)) { crowded=true; break; }
                    if (crowded) continue;
                    planted.Add(point);
                    trunkRadii.Add(giant ? 5.5f : 3.8f);
                    double choice = random.NextDouble();
                    MissionFaction faction = robots ? MissionFaction.Automatons : MissionFaction.Terminids;
                    BattlefieldRegions.SurfaceSample habitat = BattlefieldRegions.Sample(faction, point.x, point.y);
                    float moisture = MissionBuilder.ShoreMoisture(point.x, point.y);
                    // Match the ground's regional masks: sheltered moist soil
                    // favours broad leaves; exposed mineral ground favours conifers.
                    float conifer = Mathf.Clamp((robots ? .48f : .25f) + habitat.Rock * .24f - moisture * .12f, .15f, .68f);
                    string species = choice < conifer ? "Pine" : choice < conifer + .20 ? "Birch"
                        : choice > (robots ? .87 : .95) ? "DeadTree" : "Broadleaf";
                    if (giant) species = choice < (robots ? .65 : .28) ? "GiantConifer" : "GiantBroadleaf";
                    else if (oldGrowth && choice > .72) species = "UnderstoryTree";
                    float scale = Range(random,giant ? .84f : .7f,giant ? 1.13f : 1.16f);
                    Vector3 position = Ground(terrain,point) - Vector3.up*.03f;
                    Quaternion rotation = Quaternion.Euler(0,Range(random,0,360),0);
                    Matrix4x4 matrix = Matrix4x4.TRS(position-grove.position,rotation,new Vector3(scale*Range(random,.88f,1.12f),scale,scale));
                    int cellIndex = Cell(point,index,oldGrowth);
                    Add(woodCells[cellIndex],species,"Wood",matrix); Add(canopyCells[cellIndex],species,"Foliage",matrix);
                    float height = (species == "GiantConifer" ? 37f : species == "GiantBroadleaf" ? 33f
                        : species == "UnderstoryTree" ? 6.4f : species == "Pine" ? 12.2f : species == "Broadleaf" ? 11.8f : species == "Birch" ? 10.5f : 7.5f)*scale;
                    GameObject trunkObject = new GameObject("Tree Trunk Collider"); trunkObject.transform.SetParent(grove,false);
                    trunkObject.transform.position = position; trunkObject.transform.rotation = rotation;
                    CapsuleCollider capsule = trunkObject.AddComponent<CapsuleCollider>();
                    capsule.radius = (giant ? species == "GiantConifer" ? .79f : .95f : species == "Broadleaf" ? .32f : species == "Pine" ? .25f : .18f)*scale;
                    capsule.height = height*.76f; capsule.center = new Vector3(.10f*scale,capsule.height*.5f,0);
                    WoodlandTreeInfo info=trunkObject.AddComponent<WoodlandTreeInfo>();
                    info.Species=species;info.Height=height;info.OldGrowth=giant;
                    info.CrownRadius=(giant ? species=="GiantConifer" ? 9.2f : 11f : 3.8f)*scale;
                }
                // Patchy ground cover leaves openings for navigation; leaves have no
                // colliders, while the visible tree trunks retain physical collision.
                for (int i = 0; i < (oldGrowth ? 1000 : 210); i++)
                {
                    if (i%90==0) yield return null;
                    Vector2 point=GrovePoint(random,index,radius+4f);
                    if (!CanPlant(terrain,point)) continue;
                    if (ForestLandscape.IsTrail(point,index,-.5f)) continue;
                    float patch = Mathf.PerlinNoise(point.x*.10f+31f,point.y*.10f+67f);
                    if (patch < .37f || patch > .78f) continue;
                    MissionFaction faction = robots ? MissionFaction.Automatons : MissionFaction.Terminids;
                    BattlefieldRegions.SurfaceSample habitat = BattlefieldRegions.Sample(faction, point.x, point.y);
                    float moisture = MissionBuilder.ShoreMoisture(point.x, point.y);
                    if (habitat.Rock > .3f && patch < .51f) continue;
                    bool fern = moisture > .18f || habitat.Woodland > .4f && i%2==0;
                    string plant = i%8==0 ? "Shrub" : fern || i%3==0 ? "Fern" : "Grass";
                    float scale=Range(random,.7f,1.35f);
                    Mesh plantMesh=Mesh(plant,"Foliage",0);
                    float rootInset=plantMesh!=null ? Mathf.Max(0f,plantMesh.bounds.min.y)*scale+.055f : .055f;
                    Matrix4x4 matrix=Matrix4x4.TRS(Ground(terrain,point)-grove.position-Vector3.up*rootInset,
                        Quaternion.Euler(0,Range(random,0,360),0),Vector3.one*scale);
                    int cellIndex=Cell(point,index,oldGrowth);
                    Add(woodCells[cellIndex],plant,"Wood",matrix); Add(groundCells[cellIndex],plant,"Foliage",matrix);
                }
                for (int i=0;i<(oldGrowth ? 65 : 28);i++)
                {
                    Vector2 point=GrovePoint(random,index,radius-2f);
                    if (!CanPlant(terrain,point)) continue;
                    if (ForestLandscape.IsTrail(point,index,.2f)) continue;
                    bool log=i<2, stump=i>=2 && i<5;
                    float scale=log ? Range(random,.65f,1.1f) : stump ? Range(random,.8f,1.2f) : Range(random,.055f,.16f);
                    Matrix4x4 matrix=Matrix4x4.TRS(Ground(terrain,point)-grove.position,
                        Quaternion.Euler(0,Range(random,0,360),0),Vector3.one*scale);
                    int cellIndex=Cell(point,index,oldGrowth);
                    if (log || stump) Add(woodCells[cellIndex],log ? "FallenLog" : "Stump","Wood",matrix);
                    else for(int lod=0;lod<3;lod++) stoneCells[cellIndex][lod].Add(new CombineInstance { mesh=Mesh("Boulder"+(i%4),"Stone",2),transform=matrix });
                }
                for (int cell=0;cell<cells;cell++)
                {
                    Transform sector=new GameObject("Woodland Cell "+cell).transform;sector.SetParent(grove,false);
                    LODGroup group=sector.gameObject.AddComponent<LODGroup>();LOD[] levels=new LOD[3];
                    EnvironmentMeshOwner owner=sector.gameObject.AddComponent<EnvironmentMeshOwner>();
                    for(int lod=0;lod<3;lod++)
                    {
                        yield return null;
                        var renderers=new List<Renderer>();
                        BuildBatch(sector,"Woodland Trunks LOD"+lod,woodCells[cell][lod],Surface("Bark"),owner,renderers,terrain,true);
                        BuildBatch(sector,"Woodland Canopy LOD"+lod,canopyCells[cell][lod],Surface("Canopy"),owner,renderers,terrain,false);
                        BuildBatch(sector,"Woodland Understory LOD"+lod,groundCells[cell][lod],Surface("Foliage"),owner,renderers,terrain,true);
                        BuildBatch(sector,"Woodland Pebbles LOD"+lod,stoneCells[cell][lod],Surface("Rock"),owner,renderers,terrain,false);
                        levels[lod]=new LOD(lod==0 ? .46f : lod==1 ? .18f : 0f,renderers.ToArray());
                    }
                    group.SetLODs(levels); group.RecalculateBounds();
                }
            }
        }
        private static int Cell(Vector2 point,int grove,bool oldGrowth)
        { Vector2 local=ForestLandscape.LocalPoint(point,grove);return oldGrowth ? (local.x>0f ? 1:0)+(local.y>0f ? 2:0) : 0; }
        private static List<CombineInstance>[] NewLists()
        { return new[] { new List<CombineInstance>(),new List<CombineInstance>(),new List<CombineInstance>() }; }
        private static void Add(List<CombineInstance>[] lists,string name,string part,Matrix4x4 matrix)
        { for(int lod=0;lod<3;lod++) { Mesh mesh=Mesh(name,part,lod); if(mesh!=null) lists[lod].Add(new CombineInstance {mesh=mesh,transform=matrix}); } }
        internal static void BuildBatch(Transform root,string name,List<CombineInstance> parts,Material material,
            EnvironmentMeshOwner owner,List<Renderer> renderers,Terrain terrain,bool fitRoots)
        {
            if(parts.Count==0) return;
            Mesh mesh=new Mesh {name=name,indexFormat=IndexFormat.UInt32}; mesh.CombineMeshes(parts.ToArray(),true,true); mesh.RecalculateBounds();
            if(fitRoots)
            {
                Vector3[] vertices=mesh.vertices; int offset=0;
                foreach(CombineInstance part in parts)
                {
                    if(!SourceVertices.TryGetValue(part.mesh,out Vector3[] original))
                    { original=part.mesh.vertices; SourceVertices[part.mesh]=original; }
                    Vector3 origin=root.position+part.transform.MultiplyPoint3x4(Vector3.zero);
                    float anchor=terrain.SampleHeight(origin)+terrain.transform.position.y;
                    for(int v=0;v<original.Length;v++)
                    {
                        float weight=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.48f,original[v].y));
                        if(weight<=0) continue;
                        Vector3 world=root.position+vertices[offset+v];
                        vertices[offset+v].y+=(terrain.SampleHeight(world)+terrain.transform.position.y-anchor)*weight;
                    }
                    offset+=original.Length;
                }
                mesh.vertices=vertices; mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            }
            owner.Own(mesh);
            if(name.StartsWith("Woodland Canopy"))
            { Bounds bounds=mesh.bounds;bounds.Expand(.5f);mesh.bounds=bounds; }
            GameObject obj=new GameObject(name); obj.transform.SetParent(root,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh; MeshRenderer renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material; renderers.Add(renderer);
        }
        private static Vector2 RandomPoint(System.Random r,Vector2 center,float radius)
        { float angle=Range(r,0,Mathf.PI*2); return center+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*Mathf.Sqrt((float)r.NextDouble())*radius; }
        private static Vector2 GrovePoint(System.Random random,int index,float radius)
        {
            Vector2 local=RandomPoint(random,Vector2.zero,radius);
            local.x*=1.32f;local.y*=.78f;
            float a=index*1.17f;
            return WoodlandCenters[index]+new Vector2(local.x*Mathf.Cos(a)-local.y*Mathf.Sin(a),
                local.x*Mathf.Sin(a)+local.y*Mathf.Cos(a));
        }
        private static float Range(System.Random r,float a,float b) { return Mathf.Lerp(a,b,(float)r.NextDouble()); }
        private static Vector3 Ground(Terrain terrain,Vector2 point)
        { return new Vector3(point.x,terrain.SampleHeight(new Vector3(point.x,0,point.y))+terrain.transform.position.y,point.y); }
        private static bool CanPlant(Terrain terrain,Vector2 point)
        {
            if(Mathf.Abs(point.x)>MissionBuilder.MapHalfExtent-5 || Mathf.Abs(point.y)>MissionBuilder.MapHalfExtent-5
                || MissionBuilder.GetWaterDepth(new Vector3(point.x,0,point.y))>.01f) return false;
            if(terrain.terrainData.GetInterpolatedNormal((point.x+390)/780f,(point.y+390)/780f).y<.66f) return false;
            foreach(Vector2 site in MissionBuilder.GetObjectiveCoordinates()) if((site-point).sqrMagnitude<20f*20f) return false;
            return true;
        }
        internal static bool TryBuildRock(GameObject rock,int seed,Material material,bool collision)
        {
            string name="Boulder"+((seed%4+4)%4);
            if(Mesh(name,"Stone",0)==null) return false;
            LODGroup group=rock.AddComponent<LODGroup>(); LOD[] levels=new LOD[3];
            for(int lod=0;lod<3;lod++)
            {
                GameObject child=new GameObject("Weathered Stone LOD"+lod); child.transform.SetParent(rock.transform,false);
                child.AddComponent<MeshFilter>().sharedMesh=Mesh(name,"Stone",lod);
                MeshRenderer renderer=child.AddComponent<MeshRenderer>(); renderer.sharedMaterial=material;
                levels[lod]=new LOD(lod==0 ? .17f : lod==1 ? .045f : 0f,new Renderer[] { renderer });
            }
            group.SetLODs(levels); group.RecalculateBounds();
            if(collision) rock.AddComponent<MeshCollider>().sharedMesh=Mesh(name,"Stone",1);
            return true;
        }
        internal static void BuildBoundaryCliffs(Transform parent,Terrain terrain)
        {
            const int sections=320, rows=6;
            var positions=new Vector3[(sections+1)*rows]; var uv=new Vector2[positions.Length];
            var colors=new Color[positions.Length]; var triangles=new int[sections*(rows-1)*6]; int index=0;
            for(int i=0;i<=sections;i++)
            {
                float angle=i/(float)sections*Mathf.PI*2f,s=Mathf.Sin(angle),c=Mathf.Cos(angle);
                float square=1f/Mathf.Max(Mathf.Abs(s),Mathf.Abs(c));
                float noise=Mathf.PerlinNoise(s*4.2f+14f,c*4.2f+63f);
                float fracture=Mathf.PerlinNoise(s*17f+82f,c*17f+21f);
                float baseExtent=MissionBuilder.TerrainSize*.5f-5f;
                Vector3 edge=new Vector3(s*baseExtent*square,0,c*baseExtent*square);
                float ground=MissionBuilder.GetSurfaceHeight(terrain,edge.x,edge.z);
                for(int row=0;row<rows;row++)
                {
                    float t=row/(rows-1f);
                    float distance=row==0 ? 0f : row==1 ? 2.8f : row==2 ? 8f : row==3 ? 17f : row==4 ? 28f : 40f;
                    float extent=baseExtent+distance+(fracture-.5f)*5f*t;
                    float height=row==0 ? ground-.12f : row==1 ? ground+8f+fracture*7f :
                        ground+(15f+noise*16f+fracture*9f)*Mathf.Pow(Mathf.Sin(t*Mathf.PI),.8f);
                    if(row==rows-1) height=-9.5f;
                    int v=i*rows+row;positions[v]=new Vector3(s*extent*square,height,c*extent*square);
                    uv[v]=new Vector2(i*.7f,t*9f);colors[v]=new Color(.45f,.47f,.4f);
                    if(i<sections && row<rows-1)
                    {
                        triangles[index++]=v;triangles[index++]=v+1;triangles[index++]=v+rows;
                        triangles[index++]=v+1;triangles[index++]=v+rows+1;triangles[index++]=v+rows;
                    }
                }
            }
            var mesh=new Mesh{name="Eroded border escarpment",vertices=positions,uv=uv,colors=colors,triangles=triangles};
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            var obj=new GameObject("Natural Border Escarpment");obj.transform.SetParent(parent,false);
            if(!Surfaces.TryGetValue("BorderRock",out Material borderRock))
            {
                borderRock=new Material(Surface("Rock")){name="Weathered border rock"};
                borderRock.SetColor("_BaseColor",new Color(.65f,.64f,.57f));Surfaces["BorderRock"]=borderRock;
            }
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterial=borderRock;
            obj.AddComponent<MeshCollider>().sharedMesh=mesh;obj.AddComponent<EnvironmentMeshOwner>().Own(mesh);
        }
        internal static void BuildMountainRing(Transform parent,float radius,int sections,float height,float width,int seed)
        {
            int count=sections*6; const int rows=13;
            Vector3[] vertices=new Vector3[(count+1)*rows]; Vector2[] uv=new Vector2[vertices.Length]; Color[] colors=new Color[vertices.Length];
            int[] triangles=new int[count*(rows-1)*6]; int triangle=0;
            for(int i=0;i<=count;i++)
            {
                float angle=i/(float)count*Mathf.PI*2f, s=Mathf.Sin(angle), c=Mathf.Cos(angle);
                float noise=Mathf.PerlinNoise(s*2.7f+seed*.01f,c*2.7f+53f);
                float ridge=Mathf.PerlinNoise(s*8.2f+67f,c*8.2f+seed*.021f);
                float ravine=Mathf.SmoothStep(.12f,1f,Mathf.InverseLerp(.22f,.65f,ridge));
                float peak=height*(.40f+noise*.90f)*ravine;
                for(int row=0;row<rows;row++)
                {
                    float t=row/(rows-1f);
                    float crest=Mathf.Lerp(.30f,.67f,noise);
                    float face=t<crest ? t/crest : (1f-t)/(1f-crest);
                    float grain=Mathf.PerlinNoise(s*58f+t*8f+12f,c*58f+t*13f+seed*.03f);
                    float profile=Mathf.Pow(Mathf.Clamp01(face),t<crest ? 1.22f : .79f);
                    float strata=(grain-.52f)*height*.21f*Mathf.Sin(t*Mathf.PI)*ravine;
                    // Follow the square map perimeter so distant scenery stays outside
                    // playable corners, rather than forming an invisible obstacle there.
                    float extent=radius+width*t*2f+(ridge-.5f)*width*.37f;
                    float r=extent/Mathf.Max(Mathf.Abs(s),Mathf.Abs(c));
                    int v=i*rows+row;
                    vertices[v]=new Vector3(s*r,-9.65f+peak*profile+strata,c*r);
                    uv[v]=new Vector2(i/(float)count*80f,t*8f);
                    float shade=Mathf.Lerp(.65f,1f,grain)*Mathf.Lerp(.77f,1f,ravine);
                    colors[v]=new Color(shade,shade*.97f,shade*.92f);
                    if(i<count && row<rows-1)
                    { triangles[triangle++]=v;triangles[triangle++]=v+1;triangles[triangle++]=v+rows;
                        triangles[triangle++]=v+1;triangles[triangle++]=v+rows+1;triangles[triangle++]=v+rows; }
                }
            }
            Mesh mesh=new Mesh {name="Weathered Mountain Range"};mesh.vertices=vertices;mesh.uv=uv;mesh.colors=colors;mesh.triangles=triangles;
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            GameObject range=new GameObject("Distant Mountain Range "+seed);range.transform.SetParent(parent,false);
            range.AddComponent<MeshFilter>().sharedMesh=mesh;range.AddComponent<MeshRenderer>().sharedMaterial=Surface("Rock");
            range.AddComponent<EnvironmentMeshOwner>().Own(mesh);
        }
    }
}
