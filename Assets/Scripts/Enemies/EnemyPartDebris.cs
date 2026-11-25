using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    // Cosmetic fragments have no colliders, cannot be stood upon, and are recycled.
    // At most 24 fragments / 4096 vertices per fragment; no full enemy BakeMesh.
    internal sealed class EnemyPartDebris : MonoBehaviour
    {
        internal const int Capacity=24;
        private sealed class Piece
        {
            internal Transform Root;
            internal Mesh Mesh;
            internal MeshRenderer Renderer;
            internal Vector3 Velocity,Spin;
            internal float Life,Floor;
            internal bool Settled;
        }
        private readonly List<Piece> pieces=new List<Piece>(Capacity);
        private readonly List<Vector3> vertices=new List<Vector3>(4096),normals=new List<Vector3>(4096);
        private readonly List<Vector2> uv=new List<Vector2>(4096);
        private readonly List<List<int>> indices=new List<List<int>>(2);
        private readonly Dictionary<int,int> remap=new Dictionary<int,int>(4096);
        private int cursor;
        internal int SlotCount { get { return pieces.Count; } }
        internal int ActiveCount { get { int count=0; foreach(Piece piece in pieces) if(piece.Life>0f) count++; return count; } }
        internal static EnemyPartDebris Get(Transform mission)
        {
            EnemyPartDebris pool=mission.GetComponent<EnemyPartDebris>();
            return pool!=null?pool:mission.gameObject.AddComponent<EnemyPartDebris>();
        }

        internal void Emit(SkinnedMeshRenderer skin,EnemyPartGeometry.Geometry geometry,int part,Material[] materials,
            Vector3 point,Vector3 direction,bool metal)
        {
            Piece piece;
            if(pieces.Count<Capacity)
            {
                GameObject root=new GameObject("Severed Enemy Fragment"); root.transform.SetParent(transform,false);
                piece=new Piece{Root=root.transform,Mesh=new Mesh{name="Reusable enemy fragment"},Renderer=root.AddComponent<MeshRenderer>()};
                root.AddComponent<MeshFilter>().sharedMesh=piece.Mesh;
                piece.Mesh.MarkDynamic(); piece.Renderer.shadowCastingMode=ShadowCastingMode.Off;
                pieces.Add(piece);
            }
            else { piece=pieces[cursor]; cursor=(cursor+1)%Capacity; }
            Matrix4x4[] matrices=new Matrix4x4[skin.bones.Length];
            for(int bone=0;bone<matrices.Length;bone++) matrices[bone]=skin.bones[bone].localToWorldMatrix*geometry.Bindposes[bone];
            Vector3 origin=skin.transform.TransformPoint(geometry.Source.bounds.center);
            Quaternion rotation=skin.transform.rotation;
            Matrix4x4 toLocal=Matrix4x4.TRS(origin,rotation,Vector3.one).inverse;
            vertices.Clear(); normals.Clear(); uv.Clear(); remap.Clear();
            while(indices.Count<geometry.SlotCount) indices.Add(new List<int>(8192));
            foreach(var slot in indices) slot.Clear();
            for(int triangle=0;triangle<geometry.TriangleParts.Length;triangle++)
            {
                if(geometry.TriangleParts[triangle]!=part) continue;
                if(vertices.Count>4088) break;
                for(int corner=0;corner<3;corner++)
                {
                    int original=geometry.Triangles[triangle*3+corner];
                    if(!remap.TryGetValue(original,out int index))
                    {
                        BoneWeight weight=geometry.Weights[original]; Vector3 vertex=geometry.Vertices[original];
                        Vector3 normal=geometry.Normals.Length>original?geometry.Normals[original]:Vector3.up;
                        Vector3 world=matrices[weight.boneIndex0].MultiplyPoint3x4(vertex)*weight.weight0;
                        Vector3 worldNormal=matrices[weight.boneIndex0].MultiplyVector(normal)*weight.weight0;
                        if(weight.weight1>0f) { world+=matrices[weight.boneIndex1].MultiplyPoint3x4(vertex)*weight.weight1; worldNormal+=matrices[weight.boneIndex1].MultiplyVector(normal)*weight.weight1; }
                        if(weight.weight2>0f) { world+=matrices[weight.boneIndex2].MultiplyPoint3x4(vertex)*weight.weight2; worldNormal+=matrices[weight.boneIndex2].MultiplyVector(normal)*weight.weight2; }
                        if(weight.weight3>0f) { world+=matrices[weight.boneIndex3].MultiplyPoint3x4(vertex)*weight.weight3; worldNormal+=matrices[weight.boneIndex3].MultiplyVector(normal)*weight.weight3; }
                        index=vertices.Count; remap[original]=index;
                        vertices.Add(toLocal.MultiplyPoint3x4(world)); normals.Add(toLocal.MultiplyVector(worldNormal).normalized);
                        uv.Add(geometry.Uv.Length>original?geometry.Uv[original]:Vector2.zero);
                    }
                    indices[geometry.TriangleSlots[triangle]].Add(index);
                }
            }
            piece.Mesh.Clear(); piece.Mesh.SetVertices(vertices); piece.Mesh.SetNormals(normals); piece.Mesh.SetUVs(0,uv);
            piece.Mesh.subMeshCount=geometry.SlotCount;
            for(int slot=0;slot<geometry.SlotCount;slot++) piece.Mesh.SetTriangles(indices[slot],slot,false);
            piece.Mesh.RecalculateBounds();
            piece.Renderer.sharedMaterials=materials;
            piece.Root.SetPositionAndRotation(origin,rotation); piece.Root.localScale=Vector3.one;
            piece.Root.gameObject.SetActive(true);
            piece.Velocity=direction.normalized*(metal?2.5f:1.8f)+Vector3.up*2.2f;
            piece.Spin=Random.insideUnitSphere*(metal?150f:90f); piece.Life=6f; piece.Settled=false;
            piece.Floor=point.y-.8f;
            EnemySpawner spawner=GetComponent<EnemySpawner>();
            if(spawner!=null && spawner.Terrain!=null)
                piece.Floor=MissionBuilder.GetSurfaceHeight(spawner.Terrain,origin.x,origin.z);
        }

        private void Update()
        {
            if(GameManager.Instance==null || GameManager.Instance.State!=GameState.Playing) return;
            foreach(Piece piece in pieces)
            {
                if(piece.Life<=0f) continue;
                piece.Life-=Time.deltaTime;
                if(piece.Life<=0f) { piece.Root.gameObject.SetActive(false); continue; }
                if(!piece.Settled)
                {
                    piece.Velocity+=Physics.gravity*Time.deltaTime;
                    piece.Root.position+=piece.Velocity*Time.deltaTime;
                    piece.Root.Rotate(piece.Spin*Time.deltaTime,Space.World);
                    float bottom=piece.Renderer.bounds.min.y;
                    if(bottom<piece.Floor+.02f)
                    { piece.Root.position+=Vector3.up*(piece.Floor+.02f-bottom); piece.Settled=true; }
                }
                else if(piece.Life<1f) piece.Root.position-=Vector3.up*(Time.deltaTime*.65f);
            }
        }
        private void OnDestroy() { foreach(Piece piece in pieces) if(piece.Mesh!=null) Destroy(piece.Mesh); }
    }
}
