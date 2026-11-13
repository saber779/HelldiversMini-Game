using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    internal struct ForestDetailPlacement
    { internal string Model;internal Vector3 Position;internal float Scale; }
    internal sealed class ForestDetailCell : MonoBehaviour
    { internal readonly List<ForestDetailPlacement> Placements=new List<ForestDetailPlacement>(); }
    internal static class ForestFloorDetails
    {
        internal static readonly string[] Models={"LeafLitter","MossCushion","RootTangle","Bracken","HollowLog"};
        internal static IEnumerable<object> BuildSteps(Transform parent,Terrain terrain,bool robots)
        {
            var random=new System.Random(88291+(robots?71:0));
            for(int grove=0;grove<EnvironmentArt.WoodlandCenters.Length;grove++)
            {
                bool dense=ForestLandscape.IsOldGrowth(grove);int cells=dense?4:1;
                for(int cell=0;cell<cells;cell++)
                {
                    var root=new GameObject("Forest Floor Detail "+grove+" Cell "+cell).transform;root.SetParent(parent,false);
                    Vector2 center=EnvironmentArt.WoodlandCenters[grove];root.position=new Vector3(center.x,0,center.y);
                    var info=root.gameObject.AddComponent<ForestDetailCell>();
                    var batches=new List<CombineInstance>[3][];
                    for(int material=0;material<3;material++)batches[material]=new[]{new List<CombineInstance>(),new List<CombineInstance>(),new List<CombineInstance>()};
                    int attempts=dense?145:135;
                    for(int i=0;i<attempts;i++)
                    {
                        if(i%22==0)yield return null;
                        float angle=(float)random.NextDouble()*Mathf.PI*2f;
                        float radius=Mathf.Sqrt((float)random.NextDouble())*(ForestLandscape.Radius(grove)+13f);
                        Vector2 local=new Vector2(Mathf.Sin(angle)*radius*1.32f,Mathf.Cos(angle)*radius*.78f);
                        float a=grove*1.17f;Vector2 point=center+new Vector2(local.x*Mathf.Cos(a)-local.y*Mathf.Sin(a),local.x*Mathf.Sin(a)+local.y*Mathf.Cos(a));
                        Vector2 p=ForestLandscape.LocalPoint(point,grove);
                        if(dense && (p.x>0?1:0)+(p.y>0?2:0)!=cell)continue;
                        if(!Safe(terrain,point,grove))continue;
                        float patch=Mathf.PerlinNoise(point.x*.13f+81,point.y*.13f+17);
                        float wet=MissionBuilder.ShoreMoisture(point.x,point.y);
                        int kind=i%43==0?4:i%9==0?2:patch>.62f||wet>.22f?1:patch<.39f?3:0;
                        if(kind==4 && ForestLandscape.IsTrail(point,grove,2.4f))continue;
                        float scale=kind==4?.85f+(float)random.NextDouble()*.25f:.65f+(float)random.NextDouble()*.85f;
                        Vector3 world=new Vector3(point.x,terrain.SampleHeight(new Vector3(point.x,0,point.y))+terrain.transform.position.y+.012f,point.y);
                        Matrix4x4 matrix=Matrix4x4.TRS(world-root.position,Quaternion.Euler(0,(float)random.NextDouble()*360f,0),Vector3.one*scale);
                        int mat=kind==0?0:kind==1||kind==3?1:2;
                        for(int lod=0;lod<3;lod++)
                        {
                            Mesh mesh=EnvironmentArt.Mesh(Models[kind],"Wood",lod);
                            if(mesh!=null)batches[mat][lod].Add(new CombineInstance{mesh=mesh,transform=matrix});
                        }
                        info.Placements.Add(new ForestDetailPlacement{Model=Models[kind],Position=world,Scale=scale});
                        if(kind==4)
                        {
                            var log=new GameObject("Fallen Tree Log Collider").transform;log.SetParent(root,false);
                            log.localPosition=world-root.position;
                            log.localRotation=matrix.rotation;log.localScale=Vector3.one*scale;
                            var hull=log.gameObject.AddComponent<CapsuleCollider>();hull.direction=0;hull.radius=.31f;hull.height=3.4f;hull.center=Vector3.up*.32f;
                        }
                    }
                    var owner=root.gameObject.AddComponent<EnvironmentMeshOwner>();var levels=new LOD[3];
                    for(int lod=0;lod<3;lod++)
                    {
                        yield return null;var renderers=new List<Renderer>();
                        string[] surfaces={"Litter","Moss","Bark"};
                        for(int material=0;material<3;material++)
                            EnvironmentArt.BuildBatch(root,"Forest Detail "+surfaces[material]+" LOD"+lod,batches[material][lod],
                                EnvironmentArt.Surface(surfaces[material]),owner,renderers,terrain,true);
                        foreach(Renderer renderer in renderers)renderer.shadowCastingMode=ShadowCastingMode.Off;
                        levels[lod]=new LOD(lod==0?.60f:lod==1?.33f:.18f,renderers.ToArray());
                    }
                    var group=root.gameObject.AddComponent<LODGroup>();group.SetLODs(levels);group.RecalculateBounds();
                }
            }
        }
        internal static bool Safe(Terrain terrain,Vector2 point,int grove)
        {
            if(Mathf.Abs(point.x)>MissionBuilder.MapHalfExtent-8f||Mathf.Abs(point.y)>MissionBuilder.MapHalfExtent-8f)return false;
            if(ForestLandscape.IsTrail(point,grove,.8f)||MissionBuilder.GetWaterDepth(new Vector3(point.x,0,point.y))>.005f)return false;
            if(EnvironmentArt.WoodlandCover(point.x,point.y)<.06f)return false;
            foreach(Vector2 target in MissionBuilder.GetObjectiveCoordinates())if((target-point).sqrMagnitude<24f*24f)return false;
            if(terrain.terrainData.GetInterpolatedNormal((point.x+390)/780f,(point.y+390)/780f).y<.82f)return false;
            return true;
        }
    }
}
