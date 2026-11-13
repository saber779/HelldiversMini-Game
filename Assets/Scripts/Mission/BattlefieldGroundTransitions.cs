using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    internal sealed class BattlefieldRegionLayout : MonoBehaviour
    {
        internal MissionFaction Faction;
        internal readonly List<BattlefieldRegionLink> Links=new List<BattlefieldRegionLink>();
        internal int GroundDetails,GroundPatches,ShoreDetails;
    }
    internal sealed class BattlefieldRegionLink
    {
        internal BattlefieldSite From,To;
        internal Vector3[] Points;
    }
    // Subtle habitat strips connect scenery, rather than drawing the conceptual
    // AI patrol roads. Small details never introduce navigation collision.
    internal static class BattlefieldGroundTransitions
    {
        private static Material sediment;
        private static readonly Mesh[] Pebbles=new Mesh[4];
        internal static IEnumerable<object> BuildSteps(MissionContext context,List<BattlefieldSite> sites,
            BattlefieldRegionLayout layout,System.Random random,Vector2? landing)
        {
            foreach(BattlefieldSite site in sites)
            {
                yield return null;
                var stones=Lists();var plants=Lists();
                for(int i=0;i<28;i++)
                {
                    float angle=Range(random,0,Mathf.PI*2f),radius=Range(random,site.Radius*.75f,site.Radius+12f);
                    Vector2 p=new Vector2(site.transform.position.x+Mathf.Sin(angle)*radius,site.transform.position.z+Mathf.Cos(angle)*radius);
                    if(!Safe(context,p,landing))continue;
                    float patch=Mathf.PerlinNoise(p.x*.11f+23f,p.y*.13f+43f);
                    if(patch<.32f || patch>.81f)continue;
                    AddDetail(context,p,site.transform.position,stones,plants,random,layout);
                }
                foreach(object step in BuildGroup(site.transform,"Battlefield Fringe",stones,plants))yield return step;
            }
            for(int region=0;region<BattlefieldRegions.Get(context.Faction).Length;region++)
            {
                var members=sites.FindAll(s=>s.RegionIndex==region);if(members.Count<2)continue;
                var connected=new HashSet<BattlefieldSite>{members[0]};
                var root=new GameObject("Habitat Transition Region "+region).transform;root.SetParent(layout.transform,false);
                root.position=new Vector3(BattlefieldRegions.Get(context.Faction)[region].Center.x,0,BattlefieldRegions.Get(context.Faction)[region].Center.y);
                var stones=Lists();var plants=Lists();var patches=new List<Vector3>();
                while(connected.Count<members.Count)
                {
                    BattlefieldSite from=null,to=null;float distance=float.MaxValue;
                    foreach(BattlefieldSite a in connected)foreach(BattlefieldSite b in members)
                    {if(connected.Contains(b))continue;float d=(a.transform.position-b.transform.position).sqrMagnitude;if(d<distance){distance=d;from=a;to=b;}}
                    if(to==null)break;connected.Add(to);yield return null;
                    // Strong curvature differs on each deployment and follows the
                    // open land. Gaps at water/targets are intentional clearances.
                    Vector3 delta=to.transform.position-from.transform.position;delta.y=0;
                    Vector3 side=new Vector3(-delta.z,0,delta.x).normalized;
                    Vector3 control=(from.transform.position+to.transform.position)*.5f+side*Range(random,-22f,22f);
                    int segments=Mathf.Max(4,Mathf.CeilToInt(delta.magnitude/9f));var points=new List<Vector3>();
                    for(int i=1;i<segments;i++)
                    {
                        float t=i/(float)segments;Vector3 p=Vector3.Lerp(Vector3.Lerp(from.transform.position,control,t),Vector3.Lerp(control,to.transform.position,t),t);
                        Vector2 ground=new Vector2(p.x,p.z);if(!Safe(context,ground,landing)){continue;}
                        p.y=BattlefieldArt.TriangleGround(context.Terrain,p);points.Add(p);
                        if(i%3==0)patches.Add(p);
                        for(int edge=-1;edge<=1;edge+=2)
                        {
                            Vector3 candidate=p+side*Range(random,4f,9f)*edge;Vector2 q=new Vector2(candidate.x,candidate.z);
                            if(Safe(context,q,landing))AddDetail(context,q,root.position,stones,plants,random,layout);
                        }
                        if(i%8==0)yield return null;
                    }
                    if(points.Count>=2)layout.Links.Add(new BattlefieldRegionLink{From=from,To=to,Points=points.ToArray()});
                }
                foreach(object step in BuildGroup(root,"Regional Habitat Details",stones,plants))yield return step;
                yield return null;BuildPatches(root,context,patches,layout,random);
            }
            foreach(object step in BuildShoreline(context,layout,random,landing))yield return step;
            Debug.Log("REGIONAL_GROUND_TRANSITIONS faction="+context.Faction+" links="+layout.Links.Count+" details="+layout.GroundDetails
                +" patches="+layout.GroundPatches+" shoreDetails="+layout.ShoreDetails+" colliders=0 invisiblePatrolRoads=PRESERVED");
        }
        private static IEnumerable<object> BuildShoreline(MissionContext context,BattlefieldRegionLayout layout,
            System.Random random,Vector2? landing)
        {
            for(int strip=0;strip<8;strip++)
            {
                float z0=-378f+strip*96f;
                var root=new GameObject("Natural Shoreline "+strip).transform;root.SetParent(layout.transform,false);
                root.position=new Vector3(0,0,z0);
                var stones=Lists();var plants=Lists();var reeds=Lists();
                for(float z=z0;z<Mathf.Min(z0+96f,378f);z+=8f)
                {
                    yield return null;
                    for(float x=-378f;x<378f;x+=8f)
                    {
                        Vector2 p=new Vector2(x+Range(random,-3f,3f),z+Range(random,-3f,3f));
                        float wet=MissionBuilder.ShoreMoisture(p.x,p.y);
                        if(wet<.16f || random.NextDouble()>.60 || !Safe(context,p,landing))continue;
                        Vector3 world=new Vector3(p.x,0,p.y);world.y=BattlefieldArt.TriangleGround(context.Terrain,world);
                        float scale=Range(random,.5f,.95f)*(context.Faction==MissionFaction.Automatons ? .75f : 1f);
                        Quaternion yaw=Quaternion.Euler(0,Range(random,0,360),0);
                        Matrix4x4 matrix=Matrix4x4.TRS(world-root.position,yaw,Vector3.one*scale);
                        for(int lod=0;lod<3;lod++)reeds[lod].Add(new CombineInstance{
                            mesh=BattlefieldArt.GetMesh("ReedCluster",lod),transform=matrix});
                        layout.ShoreDetails++;
                        if(random.NextDouble()<.4)AddDetail(context,p+new Vector2(.6f,.4f),root.position,stones,plants,random,layout);
                    }
                }
                foreach(object step in BuildGroup(root,"Shore Vegetation",stones,plants,reeds))yield return step;
            }
        }
        private static bool Safe(MissionContext context,Vector2 point,Vector2? landing)
        {
            if(Mathf.Abs(point.x)>MissionBuilder.MapHalfExtent-12f || Mathf.Abs(point.y)>MissionBuilder.MapHalfExtent-12f)return false;
            if(MissionBuilder.GetWaterDepth(new Vector3(point.x,0,point.y))>.015f)return false;
            if(landing.HasValue && Vector2.Distance(landing.Value,point)<12f)return false;
            if(Vector2.Distance(new Vector2(context.ExtractionPoint.x,context.ExtractionPoint.z),point)<26f)return false;
            foreach(Vector2 target in MissionBuilder.GetObjectiveCoordinates())if(Vector2.Distance(target,point)<26f)return false;
            return context.Terrain.terrainData.GetInterpolatedNormal((point.x+390f)/780f,(point.y+390f)/780f).y>.75f;
        }
        private static void AddDetail(MissionContext context,Vector2 point,Vector3 origin,List<CombineInstance>[] stones,
            List<CombineInstance>[] plants,System.Random random,BattlefieldRegionLayout layout)
        {
            bool organic=context.Faction==MissionFaction.Terminids;
            BattlefieldRegions.SurfaceSample field=BattlefieldRegions.Sample(context.Faction,point.x,point.y);
            bool vegetation=Range(random,0,1)<Mathf.Lerp(.15f,.61f,field.Woodland*1.8f);
            string model=vegetation ? Range(random,0,1)<.25f ? "Fern" : "Grass" : "Boulder"+random.Next(4);
            float scale=vegetation ? Range(random,.28f,.68f)*(organic ? 1f : .8f) : Range(random,.045f,.12f);
            Vector3 position=new Vector3(point.x,0,point.y);position.y=BattlefieldArt.TriangleGround(context.Terrain,position);
            if(!vegetation)position.y-=EnvironmentArt.Mesh(model,"Stone",2).bounds.min.y*scale+.016f;
            Quaternion yaw=Quaternion.Euler(0,Range(random,0,360),0);
            Matrix4x4 matrix=Matrix4x4.TRS(position-origin,yaw,Vector3.one*scale);
            for(int lod=0;lod<3;lod++)
            {
                Mesh mesh=vegetation ? EnvironmentArt.Mesh(model,"Foliage",lod==0 ? 1 : 2) : Pebble(model[model.Length-1]-'0');
                if(mesh!=null)(vegetation ? plants[lod] : stones[lod]).Add(new CombineInstance{mesh=mesh,transform=matrix});
            }
            layout.GroundDetails++;
        }
        private static List<CombineInstance>[] Lists()
        {return new[]{new List<CombineInstance>(),new List<CombineInstance>(),new List<CombineInstance>()};}
        private static Mesh Pebble(int variant)
        {
            if(Pebbles[variant]!=null)return Pebbles[variant];
            float g=(1f+Mathf.Sqrt(5f))*.5f;
            var positions=new[]{new Vector3(-1,g,0),new Vector3(1,g,0),new Vector3(-1,-g,0),new Vector3(1,-g,0),
                new Vector3(0,-1,g),new Vector3(0,1,g),new Vector3(0,-1,-g),new Vector3(0,1,-g),
                new Vector3(g,0,-1),new Vector3(g,0,1),new Vector3(-g,0,-1),new Vector3(-g,0,1)};
            int[] triangles={0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,10,7,6,7,1,8,
                3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1};
            var uv=new Vector2[positions.Length];
            Bounds bounds=EnvironmentArt.Mesh("Boulder"+variant,"Stone",2).bounds;
            for(int i=0;i<positions.Length;i++)
            {
                Vector3 p=positions[i].normalized;
                p*=.89f+Mathf.PerlinNoise(i*2.8f+variant*17f,23f)*.18f;
                positions[i]=bounds.center+Vector3.Scale(p,bounds.extents);uv[i]=new Vector2(p.x,p.z);
            }
            var mesh=new Mesh{name="Shared weathered pebble "+variant,vertices=positions,uv=uv,triangles=triangles};
            mesh.RecalculateNormals();mesh.RecalculateBounds();Pebbles[variant]=mesh;return mesh;
        }
        private static IEnumerable<object> BuildGroup(Transform parent,string name,List<CombineInstance>[] stones,List<CombineInstance>[] plants,List<CombineInstance>[] reeds=null)
        {
            if(stones[0].Count+plants[0].Count+(reeds!=null ? reeds[0].Count : 0)==0)yield break;
            var root=new GameObject(name).transform;root.SetParent(parent,false);root.rotation=Quaternion.identity;
            var owner=root.gameObject.AddComponent<EnvironmentMeshOwner>();
            var levels=new LOD[3];
            for(int lod=0;lod<3;lod++)
            {
                yield return null;var renderers=new List<Renderer>();
                if(lod<2)
                {
                    Combine(root,"Pebbles LOD"+lod,stones[lod],EnvironmentArt.Surface("Rock"),owner,renderers);
                    Combine(root,"Plants LOD"+lod,plants[lod],EnvironmentArt.Surface("Foliage"),owner,renderers);
                    if(reeds!=null)Combine(root,"Reeds LOD"+lod,reeds[lod],BattlefieldArt.Surface,owner,renderers);
                }
                levels[lod]=new LOD(lod==0 ? .22f : lod==1 ? .07f : .001f,renderers.ToArray());
            }
            var group=root.gameObject.AddComponent<LODGroup>();group.SetLODs(levels);group.RecalculateBounds();
        }
        private static void Combine(Transform root,string name,List<CombineInstance> instances,Material material,EnvironmentMeshOwner owner,List<Renderer> renderers)
        {
            if(instances.Count==0)return;var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(instances.ToArray(),true,true);owner.Own(mesh);
            var obj=new GameObject(name);obj.transform.SetParent(root,false);obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderers.Add(renderer);
        }
        private static void BuildPatches(Transform root,MissionContext context,List<Vector3> patches,BattlefieldRegionLayout layout,System.Random random)
        {
            if(patches.Count==0)return;
            if(sediment==null)
            {
                sediment=new Material(Shader.Find("MiniHelldivers/BattlefieldGroundDetail")){name="Habitat sediment"};
                sediment.SetTexture("_BaseMap",EnvironmentArt.Surface("Rock").GetTexture("_BaseMap"));
            }
            var positions=new List<Vector3>();var uv=new List<Vector2>();var colors=new List<Color>();var triangles=new List<int>();
            float spacing=MissionBuilder.TerrainSize/(context.Terrain.terrainData.heightmapResolution-1f);
            foreach(Vector3 center in patches)
            {
                float radius=Range(random,2.4f,4f);int resolution=Mathf.CeilToInt(radius*2f/spacing)+1,start=positions.Count;
                float x0=-390f+Mathf.Floor((center.x-radius+390f)/spacing)*spacing,z0=-390f+Mathf.Floor((center.z-radius+390f)/spacing)*spacing;
                for(int z=0;z<=resolution;z++)for(int x=0;x<=resolution;x++)
                {
                    Vector3 p=new Vector3(x0+x*spacing,0,z0+z*spacing);p.y=BattlefieldArt.TriangleGround(context.Terrain,p)+.018f;
                    positions.Add(p-root.position);uv.Add(new Vector2((p.x-center.x)/radius*.5f+.5f,(p.z-center.z)/radius*.5f+.5f));
                    colors.Add(context.Faction==MissionFaction.Automatons ? new Color(.82f,.79f,.72f,.15f) : new Color(.85f,.75f,.54f,.17f));
                }
                for(int z=0;z<resolution;z++)for(int x=0;x<resolution;x++)
                {int a=start+z*(resolution+1)+x,b=a+resolution+1;triangles.AddRange(new[]{a,b,a+1,a+1,b,b+1});}
                layout.GroundPatches++;
            }
            var mesh=new Mesh{name="Continuous habitat sediment"};mesh.SetVertices(positions);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();var obj=new GameObject("Regional Ground Sediment");obj.transform.SetParent(root,false);
            obj.AddComponent<EnvironmentMeshOwner>().Own(mesh);obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=sediment;renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
        private static float Range(System.Random random,float minimum,float maximum)
        {return Mathf.Lerp(minimum,maximum,(float)random.NextDouble());}
    }
}
