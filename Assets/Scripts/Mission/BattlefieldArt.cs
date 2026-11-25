using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    internal sealed class BattlefieldSite : MonoBehaviour
    {
        internal string Theme;
        internal int RegionIndex;
        internal string RegionName;
        internal MissionFaction Faction;
        internal float Radius;
        internal System.Random Arrangement;
        internal int Mirror;
        internal readonly List<BattlefieldPlacement> Props=new List<BattlefieldPlacement>();
        internal readonly Mesh[] LodMeshes=new Mesh[3];
        internal bool DamageMeshesDirty;
        internal int DamageMeshRebuildCount;
        private static int rebuildFrame=-1,rebuildsThisFrame;
        private void LateUpdate()
        {
            if(!DamageMeshesDirty)return;
            if(rebuildFrame!=Time.frameCount){rebuildFrame=Time.frameCount;rebuildsThisFrame=0;}
            if(rebuildsThisFrame>=2)return;
            rebuildsThisFrame++;DamageMeshesDirty=false;DamageMeshRebuildCount++;
            BattlefieldArt.RebuildDamagedCover(this);
        }
    }
    internal sealed class BattlefieldPlacement
    {
        internal string Model;
        internal Vector3 Position, Scale;
        internal Quaternion Rotation;
        internal Matrix4x4 Matrix;
        internal bool Broken;
    }
    internal static class BattlefieldArt
    {
        private static readonly Dictionary<string,Mesh> meshes=new Dictionary<string,Mesh>();
        private static readonly Dictionary<Mesh,Vector3[]> vertices=new Dictionary<Mesh,Vector3[]>();
        private static readonly Collider[] overlaps=new Collider[64];
        private static Material surface, scar;
        private static Material atmosphere;
        internal static readonly string[] TerminidThemes={"Hatchery","FossilGully","ErodedArches","OverrunColony","CrashSite","InfestedSurveyCamp"};
        internal static readonly string[] AutomatonThemes={"SupplyDepot","TrenchLine","CommunicationsPost","RefineryYard","ArmorGraveyard","FortifiedRuin"};
        internal static readonly string[] Models={"ChitinSpire","EggClutch","BileVent","RibFossil","RockArch","BasaltColumn",
            "BurrowRim","ColonialRuin","BrokenAntenna","SupplyCrate","FuelBarrels","SandbagWall","ConcreteBarrier",
            "TankWreck","DropshipWreck","RadarMast","PipeManifold","Generator","TrenchWall","SteelHedgehog","RuinedTower","CargoContainer",
            "ReedCluster","DeadwoodRoot","FungalBloom","CableSpool","ServiceGantry","PumpStation"};
        internal static Mesh GetMesh(string name,int lod)
        {
            string key=name+"_LOD"+lod;
            if(!meshes.TryGetValue(key,out Mesh mesh)) {mesh=DeploymentAssets.Load<Mesh>("Environment/Battlefield/Meshes/"+key); meshes[key]=mesh;}
            return mesh;
        }
        internal static Material Surface
        {
            get {if(surface==null) surface=DeploymentAssets.Load<Material>("Environment/Battlefield/Surfaces/Battlefield");return surface;}
        }
        internal static IEnumerable<object> BuildSteps(MissionContext context,Vector2? landing)
        {
            bool robots=context.Faction==MissionFaction.Automatons;
            string[] themes=robots ? AutomatonThemes : TerminidThemes;
            var random=new System.Random(context.SharedMapSeed ?? Guid.NewGuid().GetHashCode());
            var sites=new List<Vector2>();var builtSites=new List<BattlefieldSite>();const int desired=36;
            BattlefieldRegions.Region[] regions=BattlefieldRegions.Get(context.Faction);
            var layout=new GameObject("Battlefield Regional Layout").AddComponent<BattlefieldRegionLayout>();
            layout.transform.SetParent(context.Root,false);layout.Faction=context.Faction;
            for(int attempt=0;attempt<4000 && sites.Count<desired;attempt++)
            {
                if(attempt%24==0) yield return null;
                int regionIndex=sites.Count%regions.Length;BattlefieldRegions.Region region=regions[regionIndex];
                float angle=Range(random,0,Mathf.PI*2f),spread=Mathf.Sqrt(Range(random,.04f,.97f));
                Vector3 offset=Quaternion.Euler(0,region.Heading,0)*new Vector3(Mathf.Sin(angle)*region.Extent.x*spread,0,Mathf.Cos(angle)*region.Extent.y*spread);
                Vector2 point=region.Center+new Vector2(offset.x,offset.z);
                if(BattlefieldRegions.Dominant(context.Faction,point)!=regionIndex)continue;
                float radius=Range(random,13f,19f);
                if(!CanSite(context,point,radius,landing)) continue;
                bool crowded=false;
                foreach(Vector2 previous in sites) if((previous-point).sqrMagnitude<40f*40f) {crowded=true;break;}
                if(crowded) continue;
                sites.Add(point);
                string theme=region.Theme;
                Transform root=new GameObject("Battlefield "+theme+" "+sites.Count).transform;root.SetParent(context.Root,false);
                root.position=Ground(context.Terrain,point);root.rotation=Quaternion.Euler(0,robots ? region.Heading+Range(random,-22,22) : Range(random,0,360),0);
                BattlefieldSite site=root.gameObject.AddComponent<BattlefieldSite>();site.Theme=theme;site.Faction=context.Faction;site.Radius=radius;
                site.RegionIndex=regionIndex;site.RegionName=region.Name;site.Arrangement=random;site.Mirror=random.Next(2)==0 ? -1 : 1;builtSites.Add(site);
                EnvironmentMeshOwner owner=root.gameObject.AddComponent<EnvironmentMeshOwner>();
                Populate(context,site,random);
                for(int i=0;i<site.Props.Count;i++)
                {
                    if(i%2==0) yield return null;
                    AddCollision(site,site.Props[i],context.Terrain,owner);
                }
                var levels=new LOD[3];
                for(int lod=0;lod<3;lod++)
                {
                    yield return null;
                    var combine=new List<CombineInstance>();
                    foreach(BattlefieldPlacement prop in site.Props)
                    {
                        Mesh original=GetMesh(prop.Model,lod); if(original==null) throw new InvalidOperationException("Missing battlefield mesh "+prop.Model);
                        combine.Add(new CombineInstance{mesh=original,transform=prop.Matrix});
                    }
                    Mesh mesh=new Mesh{name=theme+" combined LOD"+lod,indexFormat=IndexFormat.UInt32};
                    mesh.CombineMeshes(combine.ToArray(),true,true);
                    FitBatch(mesh,site,context.Terrain,lod); owner.Own(mesh);
                    site.LodMeshes[lod]=mesh;
                    var obj=new GameObject("Battlefield Props LOD"+lod);obj.transform.SetParent(root,false);
                    obj.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=Surface;
                    levels[lod]=new LOD(lod==0 ? .22f : lod==1 ? .075f : .007f,new Renderer[]{renderer});
                }
                var group=root.gameObject.AddComponent<LODGroup>();group.SetLODs(levels);group.RecalculateBounds();
                yield return null;
                BuildScars(site,context.Terrain,random,owner);
                if(robots) IndustrialGroundArt.BuildSite(site, context.Terrain, owner);
                if(sites.Count%4==0) BuildAtmosphere(site);
                Physics.SyncTransforms();
            }
            foreach(object step in BattlefieldGroundTransitions.BuildSteps(context,builtSites,layout,random,landing))yield return step;
            // Decorate a wide crescent around objectives while their entrances and exits stay open.
            foreach(NestObjective objective in context.Nests)
            {
                for(int i=0;i<5;i++)
                {
                    yield return null;
                    Vector3 offset=Quaternion.Euler(0,50f+i*55f+Range(random,-13f,13f),0)*Vector3.forward*Range(random,robots ? 32f : 27f,robots ? 43f : 37f);
                    Vector2 p=new Vector2(objective.Position.x+offset.x,objective.Position.z+offset.z);
                    if(!CanDetail(context,p,3f,landing)) continue;
                    string model=robots ? i%2==0 ? "ConcreteBarrier" : "SteelHedgehog" : i%2==0 ? "ChitinSpire" : "EggClutch";
                    BuildAccent(context,model,p,Range(random,0,360),robots ? .85f : .75f);
                }
            }
            Debug.Log("BATTLEFIELD_LAYOUT faction="+context.Faction+" sites="+sites.Count+" themes="+themes.Length+" regions="+regions.Length
                +" naturalConnections="+layout.Links.Count+" batchedLods=3 seededVariation=YES");
        }
        private static void Populate(MissionContext context,BattlefieldSite site,System.Random random)
        {
            switch(site.Theme)
            {
                case "Hatchery":
                    Place(context,site,"ChitinSpire",-7,-5,15,1.1f);Place(context,site,"ChitinSpire",7,7,194,.8f);
                    Place(context,site,"BileVent",-8,5,20,1.1f);Place(context,site,"BurrowRim",7,-5,10,1);
                    for(int i=0;i<7;i++) Place(context,site,"EggClutch",Range(random,-9,9),Range(random,-9,9),Range(random,0,360),Range(random,.55f,.95f));break;
                case "FossilGully":
                    Place(context,site,"RibFossil",-7,-2,35,1.2f);Place(context,site,"RibFossil",6,5,-40,.85f);
                    Place(context,site,"BasaltColumn",-9,8,10,.85f);Place(context,site,"BurrowRim",7,-7,0,1.2f);
                    for(int i=0;i<3;i++) Place(context,site,"EggClutch",-6+i*5,Range(random,7,10),Range(random,0,360),.55f);break;
                case "ErodedArches":
                    Place(context,site,"RockArch",0,3,0,1.25f);Place(context,site,"BasaltColumn",-9,-5,30,1.1f);
                    Place(context,site,"BasaltColumn",10,7,-35,.8f);Place(context,site,"RibFossil",7,-7,-15,.9f);break;
                case "OverrunColony":
                    Place(context,site,"ColonialRuin",-6,-6,0,1.1f);Place(context,site,"ColonialRuin",7,6,170,1);
                    Place(context,site,"CargoContainer",-8,5,15,.8f);Place(context,site,"BileVent",7,-5,0,1);
                    Place(context,site,"BrokenAntenna",8,7,45,1);Place(context,site,"EggClutch",-5,-2,30,.7f);break;
                case "CrashSite":
                    Place(context,site,"DropshipWreck",-5,0,25,1.1f);Place(context,site,"BrokenAntenna",8,-4,-20,.9f);
                    Place(context,site,"ColonialRuin",6,7,200,.8f);Place(context,site,"SupplyCrate",7,-7,45,1);
                    Place(context,site,"FuelBarrels",-9,8,15,1);break;
                case "InfestedSurveyCamp":
                    Place(context,site,"BrokenAntenna",-7,-5,0,1.15f);Place(context,site,"CargoContainer",7,6,90,.9f);
                    Place(context,site,"Generator",-6,7,0,.8f);Place(context,site,"ChitinSpire",8,-6,200,.9f);
                    Place(context,site,"EggClutch",5,-3,30,.85f);Place(context,site,"SupplyCrate",-8,3,0,.9f);break;
                case "SupplyDepot":
                    Place(context,site,"CargoContainer",-7,-5,0,1);Place(context,site,"CargoContainer",7,7,90,1);
                    Place(context,site,"FuelBarrels",-8,6,0,1.2f);Place(context,site,"Generator",7,-6,180,1);
                    for(int i=0;i<4;i++) Place(context,site,"SupplyCrate",-6+i*4,Range(random,9,12),Range(random,-15,15),Range(random,.8f,1.1f));break;
                case "TrenchLine":
                    Place(context,site,"TrenchWall",-7,-3,-10,1);Place(context,site,"TrenchWall",7,3,15,1);
                    Place(context,site,"SandbagWall",-7,4,-10,1.1f);Place(context,site,"SandbagWall",7,-4,15,1.1f);
                    Place(context,site,"SteelHedgehog",-10,-10,20,1);Place(context,site,"SteelHedgehog",10,10,40,1);
                    Place(context,site,"SupplyCrate",-10,4,0,.8f);break;
                case "CommunicationsPost":
                    Place(context,site,"RadarMast",-6,-4,0,1);Place(context,site,"CargoContainer",7,7,90,.85f);
                    Place(context,site,"Generator",-7,6,0,1);Place(context,site,"ConcreteBarrier",6,-6,45,1.15f);
                    Place(context,site,"SandbagWall",-8,-9,-15,1);Place(context,site,"BrokenAntenna",9,2,45,.8f);break;
                case "RefineryYard":
                    Place(context,site,"PipeManifold",-7,-4,0,1.3f);Place(context,site,"PipeManifold",7,6,110,1);
                    Place(context,site,"Generator",-6,7,0,1.2f);Place(context,site,"CargoContainer",7,-7,0,.9f);
                    Place(context,site,"FuelBarrels",-10,-9,0,1);Place(context,site,"FuelBarrels",10,3,0,1);break;
                case "ArmorGraveyard":
                    Place(context,site,"TankWreck",-7,-4,35,1.15f);Place(context,site,"TankWreck",7,6,-50,.9f);
                    Place(context,site,"SteelHedgehog",-8,6,0,1);Place(context,site,"ConcreteBarrier",6,-7,-20,1);
                    Place(context,site,"BrokenAntenna",-10,-9,0,1);Place(context,site,"SupplyCrate",10,-3,0,1);break;
                case "FortifiedRuin":
                    Place(context,site,"RuinedTower",-7,-5,0,1);Place(context,site,"ColonialRuin",7,7,190,1.1f);
                    Place(context,site,"TrenchWall",8,-5,0,1);Place(context,site,"SandbagWall",-6,7,0,1.1f);
                    Place(context,site,"ConcreteBarrier",5,11,0,1);Place(context,site,"SteelHedgehog",-10,8,0,1);break;
            }
            // Ecology and machinery belong to each faction's sites; keep the central aisle open.
            if(site.Faction==MissionFaction.Terminids)
            {
                Place(context,site,"DeadwoodRoot",-12,9,Range(random,0,360),Range(random,.8f,1.15f));
                Place(context,site,"FungalBloom",11,-10,Range(random,0,360),Range(random,.7f,1.1f));
                for(int i=0;i<3;i++) Place(context,site,"ReedCluster",-11+i*.9f,-11+i*.35f,
                    Range(random,0,360),Range(random,.75f,1.2f));
            }
            else
            {
                Place(context,site,"CableSpool",12,-10,Range(random,0,360),Range(random,.75f,1f));
                Place(context,site,"PumpStation",-12,9,Range(random,-20,20),Range(random,.8f,1f));
                if(site.Theme=="RefineryYard" || site.Theme=="SupplyDepot")
                    Place(context,site,"ServiceGantry",11,9,Range(random,-20,20),.9f);
            }
            for(int i=0;i<4;i++)
            {
                float x=(i%2==0 ? -1 : 1)*Range(random,6,12), z=Range(random,-12,12);
                Place(context,site,site.Faction==MissionFaction.Automatons ? "SupplyCrate" : "BurrowRim",x,z,Range(random,0,360),Range(random,.32f,.55f));
            }
        }
        private static void Place(MissionContext context,BattlefieldSite site,string model,float x,float z,float yaw,float scale)
        {
            if(site.Arrangement!=null && model!="RockArch")
            {
                x=x*site.Mirror+Range(site.Arrangement,-.9f,.9f);
                z+=Range(site.Arrangement,-1.1f,1.1f);
                yaw=yaw*site.Mirror+Range(site.Arrangement,-12f,12f);
                scale*=Range(site.Arrangement,.92f,1.08f);
            }
            Vector3 world=site.transform.TransformPoint(new Vector3(x,0,z));
            Vector2 point=new Vector2(world.x,world.z);Mesh mesh=GetMesh(model,0);if(mesh==null) throw new InvalidOperationException("Missing prop "+model);
            float radius=Mathf.Max(mesh.bounds.extents.x,mesh.bounds.extents.z)*scale;
            if(!CanDetail(context,point,radius,null)) return;
            // An open aisle crosses every site, with side paths around independent props.
            if(Mathf.Abs(x)<3.1f && model!="RockArch") return;
            Vector3 anchor=Ground(context.Terrain,point)-Vector3.up*.015f;
            Quaternion rotation=site.transform.rotation*Quaternion.Euler(0,yaw,0);
            var prop=new BattlefieldPlacement{Model=model,Position=anchor,Rotation=rotation,Scale=Vector3.one*scale};
            prop.Matrix=site.transform.worldToLocalMatrix*Matrix4x4.TRS(anchor,rotation,prop.Scale);site.Props.Add(prop);
        }
        private static bool CanSite(MissionContext context,Vector2 point,float radius,Vector2? landing)
        {
            if(!CanDetail(context,point,radius+2f,landing)) return false;
            float baseHeight=Ground(context.Terrain,point).y;
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI*.25f;Vector2 p=point+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*radius*.7f;
                if(!CanDetail(context,p,2f,landing) || Mathf.Abs(Ground(context.Terrain,p).y-baseHeight)>3.2f) return false;
            }
            return true;
        }
        private static bool CanDetail(MissionContext context,Vector2 point,float radius,Vector2? landing)
        {
            float extent=MissionBuilder.MapHalfExtent-8f;
            if(Mathf.Abs(point.x)+radius>extent || Mathf.Abs(point.y)+radius>extent) return false;
            if(Vector2.Distance(point,new Vector2(context.ExtractionPoint.x,context.ExtractionPoint.z))<radius+24f) return false;
            if(landing.HasValue && (landing.Value-point).magnitude<radius+10f) return false;
            // Leave all potential mission slots open, including slots used by harder missions.
            foreach(Vector2 objective in MissionBuilder.GetObjectiveCoordinates()) if((objective-point).magnitude<radius+24f) return false;
            foreach(MissionOperation objective in context.Operations)
                if(Vector2.Distance(point,new Vector2(objective.Position.x,objective.Position.z))<radius+10f) return false;
            for(int i=0;i<9;i++)
            {
                float a=(i-1)*Mathf.PI*.25f;Vector2 sample=point+(i==0 ? Vector2.zero : new Vector2(Mathf.Sin(a),Mathf.Cos(a))*radius);
                if(MissionBuilder.GetWaterDepth(new Vector3(sample.x,0,sample.y))>.015f) return false;
                Vector3 normal=context.Terrain.terrainData.GetInterpolatedNormal((sample.x+390)/780f,(sample.y+390)/780f);
                if(normal.y<.78f) return false;
            }
            // Reject existing large cover and trunks. Terrain itself is the intended support.
            Vector3 center=Ground(context.Terrain,point)+Vector3.up*1.5f;
            int count=Physics.OverlapBoxNonAlloc(center,new Vector3(Mathf.Max(.35f,radius*.55f),1.35f,Mathf.Max(.35f,radius*.55f)),overlaps,
                Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++) if(!(overlaps[i] is TerrainCollider)) return false;
            return count<overlaps.Length;
        }
        private static void FitBatch(Mesh mesh,BattlefieldSite site,Terrain terrain,int lod)
        {
            Vector3[] baked=mesh.vertices;int start=0;
            foreach(var prop in site.Props)
            {
                Mesh original=GetMesh(prop.Model,lod);Vector3[] source=Source(original);
                for(int i=0;i<source.Length;i++)
                {
                    float weight=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.75f,source[i].y));
                    if(weight<=0) continue;
                    Vector3 world=site.transform.TransformPoint(baked[start+i]);
                    world.y+=(MissionBuilder.GetSurfaceHeight(terrain,world.x,world.z)-prop.Position.y-.015f)*weight;
                    baked[start+i]=site.transform.InverseTransformPoint(world);
                }
                start+=source.Length;
            }
            mesh.vertices=baked;mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
        }
        private static Vector3[] Source(Mesh mesh)
        {if(!vertices.TryGetValue(mesh,out Vector3[] result)) {result=mesh.vertices;vertices[mesh]=result;}return result;}
        private static void AddCollision(BattlefieldSite site,BattlefieldPlacement prop,Terrain terrain,EnvironmentMeshOwner owner)
        {
            // Soft vegetation does not obstruct patrols, bullets, or the player's feet.
            if(prop.Model=="ReedCluster" || prop.Model=="FungalBloom") return;
            if(prop.Scale.x<.6f && (prop.Model=="BurrowRim" || prop.Model=="SupplyCrate")) return;
            Mesh source=GetMesh(prop.Model,1);Mesh collision=UnityEngine.Object.Instantiate(source);collision.name=prop.Model+" fitted collision";
            Vector3[] original=Source(source), fitted=new Vector3[original.Length];
            Matrix4x4 world=Matrix4x4.TRS(prop.Position,prop.Rotation,prop.Scale),inverse=world.inverse;
            for(int i=0;i<original.Length;i++)
            {
                float weight=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.75f,original[i].y));
                Vector3 p=world.MultiplyPoint3x4(original[i]);p.y+=(MissionBuilder.GetSurfaceHeight(terrain,p.x,p.z)-prop.Position.y-.015f)*weight;
                fitted[i]=inverse.MultiplyPoint3x4(p);
            }
            collision.vertices=fitted;collision.RecalculateBounds();owner.Own(collision);
            var obj=new GameObject("Battlefield Collision "+prop.Model);obj.transform.SetParent(site.transform,false);
            obj.transform.SetPositionAndRotation(prop.Position,prop.Rotation);obj.transform.localScale=prop.Scale;
            MeshCollider collider=obj.AddComponent<MeshCollider>();collider.sharedMesh=collision;
            if(DestructibleCover.Supports(prop.Model))
                obj.AddComponent<DestructibleCover>().Initialize(site,prop,collider);
        }
        // Keep one draw call per site/LOD. Destruction removes the prop's triangles
        // from all three already-grounded batches; the shared source stays intact.
        internal static void RemoveCover(BattlefieldSite site,BattlefieldPlacement broken)
        {
            broken.Broken=true;
            site.DamageMeshesDirty=true;
        }
        internal static void RebuildDamagedCover(BattlefieldSite site)
        {
            for(int lod=0;lod<3;lod++)
            {
                Mesh batch=site.LodMeshes[lod];if(batch==null)continue;
                var triangles=new List<int>();int vertexOffset=0;
                foreach(BattlefieldPlacement prop in site.Props)
                {
                    Mesh source=GetMesh(prop.Model,lod);
                    if(!prop.Broken)foreach(int index in source.triangles)triangles.Add(index+vertexOffset);
                    vertexOffset+=source.vertexCount;
                }
                batch.SetTriangles(triangles,0,false);
            }
        }
        private static void BuildAccent(MissionContext context,string name,Vector2 point,float yaw,float scale)
        {
            var root=new GameObject("Battlefield Objective Accent "+name);root.transform.SetParent(context.Root,false);
            root.transform.position=Ground(context.Terrain,point);
            var site=root.AddComponent<BattlefieldSite>();site.Theme="ObjectivePerimeter";site.Faction=context.Faction;
            var owner=root.AddComponent<EnvironmentMeshOwner>();
            var prop=new BattlefieldPlacement{Model=name,Position=root.transform.position,Rotation=Quaternion.Euler(0,yaw,0),Scale=Vector3.one*scale};
            prop.Matrix=Matrix4x4.TRS(Vector3.zero,prop.Rotation,prop.Scale);site.Props.Add(prop);
            var group=root.AddComponent<LODGroup>();var levels=new LOD[3];
            for(int lod=0;lod<3;lod++)
            {
                Mesh mesh=new Mesh{name=name+" grounded accent LOD"+lod};mesh.CombineMeshes(new[]{new CombineInstance{mesh=GetMesh(name,lod),transform=prop.Matrix}});
                FitBatch(mesh,site,context.Terrain,lod);owner.Own(mesh);
                site.LodMeshes[lod]=mesh;
                var obj=new GameObject("Battlefield Accent LOD"+lod);obj.transform.SetParent(root.transform,false);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=Surface;
                levels[lod]=new LOD(lod==0 ? .15f : lod==1 ? .05f : .007f,new Renderer[]{renderer});
            }
            group.SetLODs(levels);group.RecalculateBounds();AddCollision(site,prop,context.Terrain,owner);
        }
        private static void BuildScars(BattlefieldSite site,Terrain terrain,System.Random random,EnvironmentMeshOwner owner)
        {
            if(scar==null)
            {
                scar=new Material(Shader.Find("MiniHelldivers/BattlefieldGroundDetail")){name="Battlefield ground wear"};
                scar.SetTexture("_BaseMap",EnvironmentArt.Surface("Rock").GetTexture("_BaseMap"));
            }
            var positions=new List<Vector3>();var uv=new List<Vector2>();var colors=new List<Color>();var indices=new List<int>();
            float spacing=MissionBuilder.TerrainSize/(terrain.terrainData.heightmapResolution-1f);
            for(int patch=0;patch<3+site.Props.Count;patch++)
            {
                bool footprint=patch>=3;
                BattlefieldPlacement prop=footprint ? site.Props[patch-3] : null;
                Vector3 center=footprint ? prop.Position : site.transform.TransformPoint(new Vector3(Range(random,-6f,6f),0,Range(random,-6f,6f)));
                float radius=footprint ? Mathf.Clamp(GetMesh(prop.Model,2).bounds.extents.magnitude*prop.Scale.x+1.25f,2f,7f) : Range(random,3.4f,6f);
                int start=positions.Count;
                int resolution=Mathf.CeilToInt(radius*2f/spacing)+1;
                float baseX=terrain.transform.position.x+Mathf.Floor((center.x-radius-terrain.transform.position.x)/spacing)*spacing;
                float baseZ=terrain.transform.position.z+Mathf.Floor((center.z-radius-terrain.transform.position.z)/spacing)*spacing;
                for(int z=0;z<=resolution;z++) for(int x=0;x<=resolution;x++)
                {
                    Vector3 world=new Vector3(baseX+x*spacing,0,baseZ+z*spacing);
                    world.y=TriangleGround(terrain,world)+.018f;
                    positions.Add(site.transform.InverseTransformPoint(world));uv.Add(new Vector2((world.x-center.x)/radius*.5f+.5f,(world.z-center.z)/radius*.5f+.5f));
                    colors.Add(footprint ? site.Faction==MissionFaction.Automatons ? new Color(.71f,.68f,.62f,.32f) : new Color(.78f,.67f,.45f,.30f)
                        : site.Faction==MissionFaction.Automatons ? new Color(.36f,.36f,.33f,.55f) : new Color(.55f,.43f,.24f,.44f));
                }
                for(int z=0;z<resolution;z++) for(int x=0;x<resolution;x++)
                {
                    int a=start+z*(resolution+1)+x,b=a+resolution+1;
                    indices.AddRange(new[]{a,b,a+1,a+1,b,b+1});
                }
            }
            Mesh mesh=new Mesh{name="Terrain conforming battle scars"};mesh.SetVertices(positions);mesh.SetUVs(0,uv);mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();owner.Own(mesh);
            var obj=new GameObject("Battlefield Ground Wear");obj.transform.SetParent(site.transform,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=scar;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;
        }
        internal static float TriangleGround(Terrain terrain,Vector3 point)
        {
            // The visible terrain uses a fixed triangle split, whereas SampleHeight
            // interpolates bilinearly. Match the rendered triangles to prevent z-fighting.
            float spacing=MissionBuilder.TerrainSize/(terrain.terrainData.heightmapResolution-1f);
            float gx=(point.x-terrain.transform.position.x)/spacing,gz=(point.z-terrain.transform.position.z)/spacing;
            int x=Mathf.FloorToInt(gx),z=Mathf.FloorToInt(gz);float u=gx-x,v=gz-z;
            float wx=terrain.transform.position.x+x*spacing,wz=terrain.transform.position.z+z*spacing;
            float a=MissionBuilder.GetSurfaceHeight(terrain,wx,wz),b=MissionBuilder.GetSurfaceHeight(terrain,wx+spacing,wz);
            float c=MissionBuilder.GetSurfaceHeight(terrain,wx,wz+spacing),d=MissionBuilder.GetSurfaceHeight(terrain,wx+spacing,wz+spacing);
            return u+v<=1f ? a+(b-a)*u+(c-a)*v : d+(c-d)*(1f-u)+(b-d)*(1f-v);
        }
        private static Vector3 Ground(Terrain terrain,Vector2 p) {return MissionBuilder.GetSurfacePoint(terrain,p.x,p.y,0f);}
        private static void BuildAtmosphere(BattlefieldSite site)
        {
            bool organic=site.Faction==MissionFaction.Terminids;
            BattlefieldPlacement anchor=site.Props.Find(p=>p.Model==(organic ? "BileVent" : "Generator"));
            if(anchor==null) anchor=site.Props.Find(p=>p.Model==(organic ? "BurrowRim" : "TankWreck"));
            if(anchor==null) return;
            if(atmosphere==null) atmosphere=new Material(Shader.Find("MiniHelldivers/IndustrialSmoke")){name="Battlefield residual haze"};
            var obj=new GameObject(organic ? "Bile vent vapor" : "Residual exhaust");obj.transform.SetParent(site.transform,false);
            obj.transform.position=anchor.Position+Vector3.up*(organic ? .45f : 1.7f);obj.transform.rotation=Quaternion.Euler(-90f,0,0);
            var particles=obj.AddComponent<ParticleSystem>();var main=particles.main;
            main.startLifetime=new ParticleSystem.MinMaxCurve(2.5f,4f);main.startSpeed=new ParticleSystem.MinMaxCurve(.18f,.42f);
            main.startSize=new ParticleSystem.MinMaxCurve(.35f,.65f);main.maxParticles=24;
            main.startColor=organic ? new Color(.45f,.5f,.19f,.16f) : new Color(.26f,.27f,.28f,.24f);
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.cullingMode=ParticleSystemCullingMode.PauseAndCatchup;
            var emission=particles.emission;emission.rateOverTime=2f;
            var shape=particles.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=.24f;shape.angle=12f;
            var size=particles.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0,1,1,3.5f));
            var fade=particles.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.2f),new GradientAlphaKey(0,1)});fade.color=gradient;
            var renderer=particles.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=atmosphere;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        }
        private static float Range(System.Random rng,float a,float b) {return Mathf.Lerp(a,b,(float)rng.NextDouble());}
    }
}
