using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    internal sealed class ObjectiveCompound : MonoBehaviour
    {
        internal static readonly string[] Models={"FactoryServiceWing","FactoryPipeRack","FactoryBarrier","LoadingCrates",
            "NestRibArch","NestEggBed","NestVeinMat","FactoryRubble","NestCollapse"};
        internal NestObjective Source;
        internal bool Ruined {get;private set;}
        internal readonly List<Transform> Modules=new List<Transform>();
        private Transform ruins;
        private readonly List<GameObject> eggs=new List<GameObject>();
        internal static IEnumerable<object> BuildSteps(MissionContext context)
        {
            foreach(NestObjective objective in context.Nests)
            {
                bool robots=context.Faction==MissionFaction.Automatons;
                var root=new GameObject("Objective Compound "+objective.Ordinal).transform;root.SetParent(context.Root,false);
                root.position=objective.Position;root.rotation=Quaternion.Euler(0,robots?objective.Ordinal*37f:objective.Ordinal*137.5f,0);
                var compound=root.gameObject.AddComponent<ObjectiveCompound>();compound.Source=objective;
                if(robots)
                {
                    compound.Add(context,"FactoryServiceWing",new Vector3(-14f,0,-5f),90f,new Vector3(6f,3.5f,4f));yield return null;
                    compound.Add(context,"FactoryServiceWing",new Vector3(13.8f,0,-7f),-90f,new Vector3(6f,3.5f,4f));yield return null;
                    compound.Add(context,"FactoryPipeRack",new Vector3(0,0,-11.8f),0,Vector3.zero);yield return null;
                    compound.Add(context,"FactoryBarrier",new Vector3(0,0,-17f),0,Vector3.zero);yield return null;
                    foreach(Vector3 p in new[]{new Vector3(-12f,0,10),new Vector3(12f,0,9),new Vector3(15f,0,3),new Vector3(-10f,0,-13f)})
                    {compound.Add(context,"LoadingCrates",p,objective.Ordinal*31f,Vector3.zero);yield return null;}
                }
                else
                {
                    for(int i=0;i<3;i++)
                    {
                        float angle=(i*120f+25f)*Mathf.Deg2Rad;
                        compound.Add(context,"NestRibArch",new Vector3(Mathf.Sin(angle)*8,0,Mathf.Cos(angle)*8),i*120f+25f,Vector3.zero);yield return null;
                    }
                    for(int i=0;i<6;i++)
                    {
                        float a=(i*60f+15)*Mathf.Deg2Rad;
                        Transform bed=compound.Add(context,i%2==0?"NestEggBed":"NestVeinMat",new Vector3(Mathf.Sin(a)*12f,0,Mathf.Cos(a)*12f),i*61f,Vector3.zero);
                        if(bed!=null&&i%2==0)compound.eggs.Add(bed.gameObject);yield return null;
                    }
                }
                compound.ruins=compound.Add(context,robots?"FactoryRubble":"NestCollapse",Vector3.zero,0,Vector3.zero,false);
                if(compound.ruins!=null)compound.ruins.gameObject.SetActive(false);
            }
        }
        private Transform Add(MissionContext context,string model,Vector3 offset,float yaw,Vector3 hull,bool record=true)
        {
            Vector3 world=transform.TransformPoint(offset);
            float radius=model=="FactoryServiceWing"?3.8f:2f;
            float allowedRise=model=="FactoryServiceWing"?2.4f:.7f;
            if(record && !Safe(context.Terrain,world,radius,allowedRise))
            {
                bool found=false;
                for(int i=0;i<48;i++)
                {
                    float a=i*Mathf.PI*.25f;float distance=1.2f*(1+i/8);
                    Vector3 candidate=world+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*distance;
                    Vector3 local=transform.InverseTransformPoint(candidate);
                    // Keep the factory's central assembly exit and the nest mouth open.
                    if(context.Faction==MissionFaction.Automatons
                        ? Mathf.Abs(local.x)<10f+radius && local.z>-8f-radius && local.z<12f+radius
                        : new Vector2(local.x,local.z).magnitude<5f+radius)continue;
                    if(!Safe(context.Terrain,candidate,radius,allowedRise))continue;
                    world=candidate;found=true;break;
                }
                if(!found)return null;
            }
            world.y=MissionBuilder.GetSurfaceHeight(context.Terrain,world.x,world.z)+.015f;
            var module=new GameObject(model).transform;module.SetParent(transform,false);module.position=world;
            module.rotation=transform.rotation*Quaternion.Euler(0,yaw,0);
            if(!ObjectiveLandmarkArt.Build(module,model)){Destroy(module.gameObject);return null;}
            bool organic=model.StartsWith("Nest");
            if(organic)FitOrganicBase(module,context.Terrain);
            if(hull!=Vector3.zero)
            {
                var collider=module.gameObject.AddComponent<BoxCollider>();collider.size=hull;collider.center=Vector3.up*hull.y*.5f;
                BuildFoundation(module,context.Terrain,hull);
            }
            else if(model=="NestRibArch"||model=="NestEggBed"||model=="FactoryRubble"||model=="NestCollapse")
            {
                Mesh collision=organic?module.GetComponentInChildren<LODGroup>().GetLODs()[2].renderers[0].GetComponent<MeshFilter>().sharedMesh
                    :Resources.Load<Mesh>("Environment/Landmarks/Meshes/"+model+"_LOD2");
                if(collision!=null)module.gameObject.AddComponent<MeshCollider>().sharedMesh=collision;
            }
            if(record)Modules.Add(module);
            return module;
        }
        private static void FitOrganicBase(Transform module,Terrain terrain)
        {
            var owner=module.gameObject.AddComponent<EnvironmentMeshOwner>();
            float anchor=MissionBuilder.GetSurfaceHeight(terrain,module.position.x,module.position.z);
            foreach(var filter in module.GetComponentsInChildren<MeshFilter>())
            {
                var mesh=Object.Instantiate(filter.sharedMesh);var vertices=mesh.vertices;
                for(int i=0;i<vertices.Length;i++)
                {
                    float weight=1f-Mathf.SmoothStep(.12f,1.15f,vertices[i].y);
                    Vector3 p=filter.transform.TransformPoint(vertices[i]);
                    vertices[i].y+=(MissionBuilder.GetSurfaceHeight(terrain,p.x,p.z)-anchor)*weight;
                }
                mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
                owner.Own(mesh);filter.sharedMesh=mesh;
            }
            module.GetComponentInChildren<LODGroup>().RecalculateBounds();
        }
        private static void BuildFoundation(Transform module,Terrain terrain,Vector3 hull)
        {
            Vector3[] corners={new Vector3(-hull.x*.55f,0,-hull.z*.59f),new Vector3(hull.x*.55f,0,-hull.z*.59f),
                new Vector3(hull.x*.55f,0,hull.z*.59f),new Vector3(-hull.x*.55f,0,hull.z*.59f)};
            float high=module.position.y;
            foreach(Vector3 c in corners){Vector3 p=module.TransformPoint(c);high=Mathf.Max(high,MissionBuilder.GetSurfaceHeight(terrain,p.x,p.z)+.025f);}
            module.position=new Vector3(module.position.x,high,module.position.z);
            var vertices=new Vector3[8];
            for(int i=0;i<4;i++)
            {
                Vector3 p=module.TransformPoint(corners[i]);vertices[i]=corners[i];
                vertices[i+4]=corners[i]+Vector3.up*(MissionBuilder.GetSurfaceHeight(terrain,p.x,p.z)-high-.12f);
            }
            var triangles=new int[24];
            for(int i=0;i<4;i++){int j=(i+1)%4;int t=i*6;triangles[t]=i;triangles[t+1]=j;triangles[t+2]=i+4;
                triangles[t+3]=j;triangles[t+4]=j+4;triangles[t+5]=i+4;}
            var mesh=new Mesh{name="Terrain fitted service foundation",vertices=vertices,triangles=triangles};mesh.RecalculateNormals();mesh.RecalculateBounds();
            module.gameObject.AddComponent<EnvironmentMeshOwner>().Own(mesh);
            var skirt=new GameObject("Service foundation skirt");skirt.transform.SetParent(module,false);
            skirt.AddComponent<MeshFilter>().sharedMesh=mesh;skirt.AddComponent<MeshRenderer>().sharedMaterial=EnvironmentArt.Surface("Rock");
            skirt.AddComponent<MeshCollider>().sharedMesh=mesh;
        }
        internal static bool Safe(Terrain terrain,Vector3 point,float radius,float allowedRise=.7f)
        {
            if(Mathf.Abs(point.x)>MissionBuilder.MapHalfExtent-radius-3 || Mathf.Abs(point.z)>MissionBuilder.MapHalfExtent-radius-3)return false;
            float low=float.MaxValue,high=float.MinValue;
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI*.25f;Vector3 p=point+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*radius;
                if(MissionBuilder.GetWaterDepth(p)>.01f)return false;
                float y=MissionBuilder.GetSurfaceHeight(terrain,p.x,p.z);low=Mathf.Min(low,y);high=Mathf.Max(high,y);
            }
            return high-low<allowedRise;
        }
        private void Update()
        {
            if(Ruined || Source!=null&&!Source.IsDestroyed)return;
            Ruined=true;if(ruins!=null)ruins.gameObject.SetActive(true);
            foreach(GameObject egg in eggs)if(egg!=null)egg.SetActive(false);
            // Perimeter buildings remain as navigable ruins after the source is destroyed.
            enabled=false;
        }
    }
}
