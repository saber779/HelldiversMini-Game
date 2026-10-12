using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class BattlefieldRegionValidation
    {
        private const string Key="MiniHelldivers.BattlefieldRegionValidation";
        public static void Run()
        {
            Require(!ShaderUtil.ShaderHasError(Shader.Find("MiniHelldivers/NaturalGround")),"Regional ground shader failed");
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);Resume();EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod]private static void Resume()
        {if(SessionState.GetBool(Key,false)){EditorApplication.update-=Begin;EditorApplication.update+=Begin;}}
        private static void Begin()
        {
            if(!EditorApplication.isPlaying)return;GameManager game=Object.FindObjectOfType<GameManager>();if(game==null)return;
            EditorApplication.update-=Begin;new GameObject("Region Validation").AddComponent<BattlefieldRegionValidationDriver>().Initialize(game);
        }
        internal static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        internal static void Finish(bool ok,string message)
        {SessionState.SetBool(Key,false);if(ok)Debug.Log(message);else Debug.LogError("REGIONAL_MAP_FAIL "+message);EditorApplication.Exit(ok ? 0 : 1);}
        internal static void Validate(GameManager game,Terrain terrain,Transform mission,bool capture)
        {
            BattlefieldRegionLayout layout=mission.GetComponentInChildren<BattlefieldRegionLayout>();Require(layout!=null,"Regional layout missing");
            BattlefieldRegions.Region[] regions=BattlefieldRegions.Get(game.SelectedFaction);int[] count=new int[regions.Length];
            foreach(BattlefieldSite site in mission.GetComponentsInChildren<BattlefieldSite>())
            {
                if(site.Theme=="ObjectivePerimeter")continue;Require(site.RegionIndex>=0 && site.RegionIndex<regions.Length,"Invalid scene region");
                BattlefieldRegions.Region region=regions[site.RegionIndex];count[site.RegionIndex]++;
                Require(site.Theme==region.Theme && site.RegionName==region.Name,"Theme detached from its region");
                Require(BattlefieldRegions.Dominant(game.SelectedFaction,new Vector2(site.transform.position.x,site.transform.position.z))==site.RegionIndex,"Scene crosses unrelated region");
                Require(Vector2.Distance(new Vector2(site.transform.position.x,site.transform.position.z),region.Center)<155f,"Theme dispersed across whole map");
                Transform fringe=site.transform.Find("Battlefield Fringe");Require(fringe!=null,"Missing prop-ground transition");
                Require(fringe.GetComponentsInChildren<Collider>().Length==0,"Low ground details add navigation blockers");
            }
            foreach(int n in count)Require(n>=5,"Regional composition too sparse: "+string.Join(",",count));
            Require(layout.Links.Count>=24 && layout.GroundDetails>=400,"Missing connected habitat transitions");
            Require(layout.GroundDetails<2400 && layout.GroundPatches<220,"Ground detail budget exceeded");
            int curved=0;
            foreach(BattlefieldRegionLink link in layout.Links)
            {
                Require(link.From.RegionIndex==link.To.RegionIndex,"Unrelated scene regions connected");
                Vector3 direction=link.To.transform.position-link.From.transform.position;direction.y=0;direction.Normalize();
                float maximumOffset=0f;
                foreach(Vector3 p in link.Points)
                {
                    Require(MissionBuilder.GetWaterDepth(p)<.02f,"Habitat details placed under water");
                    foreach(Vector2 objective in MissionBuilder.GetObjectiveCoordinates())Require(Vector2.Distance(objective,new Vector2(p.x,p.z))>=26f,"Connection blocks objective clearance");
                    maximumOffset=Mathf.Max(maximumOffset,Mathf.Abs(Vector3.Cross(p-link.From.transform.position,direction).y));
                }
                if(Mathf.Abs(maximumOffset)>.7f)curved++;
            }
            Require(curved>=6,"Connections form conspicuous rigid grids");
            Transform surface=mission.Find(game.SelectedFaction==MissionFaction.Automatons ? "Automaton Ground Surface" : "Terminid Ground Surface");
            var mesh=surface.GetComponent<MeshFilter>().sharedMesh;var uv=new List<Vector4>();mesh.GetUVs(1,uv);
            Require(uv.Count==mesh.vertexCount,"Regional surface tint/rock weights missing");
            ValidatePartitions(surface,mesh,uv);
            for(int i=0;i<uv.Count;i+=19)
            {Vector4 value=uv[i];Require(value.x>.6f && value.y>.6f && value.z>.6f && value.w>=0 && value.w<=1,"Invalid regional weights");}
            float maximumChange=0f;
            for(float z=-370;z<370;z+=7)for(float x=-370;x<370;x+=7)
            {
                var a=BattlefieldRegions.Sample(game.SelectedFaction,x,z);var b=BattlefieldRegions.Sample(game.SelectedFaction,x+1,z);
                maximumChange=Mathf.Max(maximumChange,Mathf.Abs(a.Tint.r-b.Tint.r),Mathf.Abs(a.Tint.g-b.Tint.g),Mathf.Abs(a.Tint.b-b.Tint.b));
            }
            Require(maximumChange<.02f,"Biome color transition has abrupt boundaries");
            long triangles=0;
            foreach(var filter in layout.GetComponentsInChildren<MeshFilter>())
            {
                Mesh detail=filter.sharedMesh;triangles+=detail.triangles.Length/3;
                if(!filter.name.Contains("Sediment"))continue;
                foreach(Vector3 vertex in detail.vertices)
                {Vector3 p=filter.transform.TransformPoint(vertex);Require(Mathf.Abs(p.y-BattlefieldArt.TriangleGround(terrain,p)-.018f)<.001f,"Regional sediment floats over ground");}
            }
            foreach(BattlefieldSite site in mission.GetComponentsInChildren<BattlefieldSite>())
            {
                Transform fringe=site.transform.Find("Battlefield Fringe");if(fringe==null)continue;
                foreach(var filter in fringe.GetComponentsInChildren<MeshFilter>())triangles+=filter.sharedMesh.triangles.Length/3;
            }
            Require(triangles<160000,"Small detail triangle budget exceeded "+triangles);
            if(capture)Capture(game,terrain,mission,regions);
            Debug.Log("REGIONAL_MAP_RUNTIME_PASS faction="+game.SelectedFaction+" regions="+regions.Length+" sitesPerRegion="+string.Join(",",count)
                +" links="+layout.Links.Count+" details="+layout.GroundDetails+" groundPatches="+layout.GroundPatches+" allDetailLodTriangles="+triangles
                +" maximumTintChangePerMetre="+maximumChange.ToString("F5")+" objectivesClear=PASS waterClear=PASS groundAlignment=PASS");
        }
        private static void ValidatePartitions(Transform surface,Mesh source,List<Vector4> regionalUv)
        {
            GroundSurfaceChunk[] chunks=surface.GetComponentsInChildren<GroundSurfaceChunk>();
            Require(chunks.Length==64 && !surface.GetComponent<MeshRenderer>().enabled,"Large ground renderer remains active");
            Vector3[] positions=source.vertices,normals=source.normals;Vector4[] tangents=source.tangents;
            Vector2[] uv=source.uv;Color[] colors=source.colors;int resolution=Mathf.RoundToInt(Mathf.Sqrt(source.vertexCount));
            long total=0;var visibleChunks=new HashSet<Vector2Int>();
            foreach(GroundSurfaceChunk chunk in chunks)
            {
                Require(visibleChunks.Add(new Vector2Int(chunk.Column,chunk.Row)),"Duplicate chunk region");
                Mesh mesh=chunk.GetComponent<MeshFilter>().sharedMesh;int side=chunk.CellCount+1;
                Require(mesh.vertexCount==side*side && mesh.indexFormat==UnityEngine.Rendering.IndexFormat.UInt16,"Chunk fails to use compact vertex grid");
                Require(mesh.bounds.size.x<99f && mesh.bounds.size.z<99f,"Ground retains whole-map render bounds");
                Require(chunk.GetComponent<MeshRenderer>().enabled && chunk.GetComponent<Collider>()==null,"Chunk changes rendering/physics contract");
                Vector3[] local=mesh.vertices,localNormals=mesh.normals;Vector4[] localTangents=mesh.tangents;
                Vector2[] localUv=mesh.uv;Color[] localColors=mesh.colors;var localRegions=new List<Vector4>();mesh.GetUVs(1,localRegions);
                total+=mesh.triangles.Length/3;
                for(int i=0;i<local.Length;i+=17)
                {
                    int z=i/side,x=i%side,original=(chunk.Row*chunk.CellCount+z)*resolution+chunk.Column*chunk.CellCount+x;
                    Require(local[i]==positions[original] && localNormals[i]==normals[original] && localTangents[i]==tangents[original]
                        && localUv[i]==uv[original] && localColors[i]==colors[original] && localRegions[i]==regionalUv[original],"Chunk seam changes ground/normal/UV1 "+chunk.name);
                    Require(mesh.bounds.Contains(local[i]),"Chunk vertex outside its culling bounds");
                }
                int[] triangles=mesh.triangles;
                for(int cell=0;cell<chunk.CellCount*chunk.CellCount;cell+=131)
                {
                    int z=cell/chunk.CellCount,x=cell%chunk.CellCount,a=z*side+x,index=cell*6;
                    Require(triangles[index]==a && triangles[index+1]==a+side && triangles[index+2]==a+1
                        && triangles[index+3]==a+1 && triangles[index+4]==a+side && triangles[index+5]==a+side+1,"Chunk changes terrain triangle split");
                }
            }
            Require(total==source.triangles.Length/3,"Ground partition adds/removes terrain triangles");
            var camera=new GameObject("Ground culling verification").AddComponent<Camera>();camera.enabled=false;
            int visible=0;
            try
            {
                camera.transform.position=new Vector3(0,14,-150);camera.transform.LookAt(new Vector3(0,3,-120));
                camera.fieldOfView=58;camera.aspect=16f/9f;camera.nearClipPlane=.1f;camera.farClipPlane=340f;
                Plane[] planes=GeometryUtility.CalculateFrustumPlanes(camera);
                foreach(GroundSurfaceChunk chunk in chunks)if(GeometryUtility.TestPlanesAABB(planes,chunk.GetComponent<MeshRenderer>().bounds))visible++;
                Require(visible>0 && visible<32,"Ground partition fails to cull off-screen geometry "+visible);
            }
            finally{Object.DestroyImmediate(camera.gameObject);}
            Debug.Log("GROUND_PARTITION_PASS chunks="+chunks.Length+" totalTriangles="+total+" sampleVisibleChunks="+visible
                +" sampleSubmittedTriangles="+(visible*8192)+" sourceAttributes=EXACT triangleSplit=UNCHANGED collision=UNCHANGED localBounds=PASS");
        }
        private static void Capture(GameManager game,Terrain terrain,Transform mission,BattlefieldRegions.Region[] regions)
        {
            string folder=Path.GetFullPath("Art/Environment/Battlefield/Previews/Regions");Directory.CreateDirectory(folder);
            var camera=new GameObject("Regional preview").AddComponent<Camera>();camera.enabled=false;camera.farClipPlane=1300;camera.nearClipPlane=.1f;
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing=true;
            try
            {
                // An aerial diagnostic must expose the spatial layout rather
                // than looking through 600m of the ground-level gameplay fog.
                bool fog=RenderSettings.fog;
                try
                {
                    RenderSettings.fog=false;camera.transform.position=new Vector3(0,680,-75);camera.transform.LookAt(Vector3.zero);camera.fieldOfView=65;
                    Save(camera,Path.Combine(folder,game.SelectedFaction+"_RegionalOverview.png"));
                }
                finally{RenderSettings.fog=fog;}
                foreach(BattlefieldRegions.Region region in regions)
                {
                    BattlefieldSite site=Array.Find(mission.GetComponentsInChildren<BattlefieldSite>(),s=>s.Theme==region.Theme && s.Props.Count>=4);
                    Require(site!=null,"Empty regional preview "+region.Theme);
                    Vector3 focus=site.transform.position+Vector3.up*2.4f,eye=Vector3.zero;int minimumObstruction=int.MaxValue;
                    for(int direction=0;direction<12;direction++)
                    {
                        Vector3 candidate=site.transform.position+Quaternion.Euler(0,30f*direction+40f,0)*Vector3.forward*23f;
                        candidate.y=MissionBuilder.GetSurfaceHeight(terrain,candidate.x,candidate.z)+4.2f;
                        RaycastHit[] hits=Physics.RaycastAll(candidate,(focus-candidate).normalized,Vector3.Distance(candidate,focus)-3f,~0,QueryTriggerInteraction.Ignore);
                        if(hits.Length>=minimumObstruction)continue;minimumObstruction=hits.Length;eye=candidate;
                        if(minimumObstruction==0)break;
                    }
                    camera.transform.position=eye;camera.transform.LookAt(focus);camera.fieldOfView=68;
                    Save(camera,Path.Combine(folder,game.SelectedFaction+"_"+region.Theme+"_GroundTransition.png"));
                }
            }
            finally{Object.DestroyImmediate(camera.gameObject);}
        }
        private static void Save(Camera camera,string path)
        {
            var target=new RenderTexture(1440,900,24);RenderTexture old=RenderTexture.active;var image=new Texture2D(1440,900,TextureFormat.RGB24,false);
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1440,900),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{camera.targetTexture=null;RenderTexture.active=old;Object.DestroyImmediate(image);target.Release();Object.DestroyImmediate(target);}
        }
    }
    internal sealed class BattlefieldRegionValidationDriver:MonoBehaviour
    {
        internal void Initialize(GameManager game){StartCoroutine(Guard(Check(game)));}
        private IEnumerator Guard(IEnumerator check)
        {
            while(true)
            {
                object step;try{if(!check.MoveNext())yield break;step=check.Current;}
                catch(Exception e){BattlefieldRegionValidation.Finish(false,e.ToString());yield break;}yield return step;
            }
        }
        private IEnumerator Check(GameManager game)
        {
            foreach(MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                for(int deployment=0;deployment<2;deployment++)
                {
                    game.StartMission(5,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,faction);
                    EnemySpawner spawner=Object.FindObjectOfType<EnemySpawner>();spawner.StopAllCoroutines();spawner.enabled=false;
                    foreach(EnemyController enemy in Object.FindObjectsOfType<EnemyController>())Object.DestroyImmediate(enemy.gameObject);
                    game.Player.enabled=false;game.Player.Weapon.enabled=false;game.Player.Stratagem.enabled=false;game.Hud.enabled=false;
                    yield return null;yield return null;
                    Transform root=spawner.transform;BattlefieldRegionValidation.Validate(game,spawner.Terrain,root,deployment==0);
                    var owned=new List<Mesh>();foreach(EnvironmentMeshOwner owner in root.GetComponentsInChildren<EnvironmentMeshOwner>())owned.AddRange(owner.OwnedMeshes);
                    game.ReturnToMenu();yield return null;yield return null;
                    foreach(Mesh mesh in owned)BattlefieldRegionValidation.Require(mesh==null,"Native map geometry survives mission exit");
                }
            }
            BattlefieldRegionValidation.Finish(true,"REGIONAL_MAP_PASS factions=2 deployments=4 coherentRegions=PASS softGroundTransitions=PASS detailBudget=PASS meshCleanup=PASS");
        }
    }
}
