using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    internal sealed class GroundSurfaceChunk:MonoBehaviour
    {
        internal int Column,Row,CellCount;
    }
    // Exact copies of the visible heightfield, with independent render bounds.
    // Physics continues to use the same TerrainCollider and triangle layout.
    internal static class GroundSurfacePartition
    {
        internal const int Count=8;
        internal static IEnumerable<object> BuildSteps(Transform parent,Material material,EnvironmentMeshOwner owner,
            int resolution,Vector3[] positions,Vector3[] normals,Vector4[] tangents,Vector2[] uv,Color[] colors,List<Vector4> regions)
        {
            int cells=(resolution-1)/Count;int side=cells+1;
            for(int row=0;row<Count;row++)for(int column=0;column<Count;column++)
            {
                yield return null;
                var vertices=new Vector3[side*side];var localNormals=new Vector3[vertices.Length];var localTangents=new Vector4[vertices.Length];
                var localUv=new Vector2[vertices.Length];var localColors=new Color[vertices.Length];var localRegions=new List<Vector4>(vertices.Length);
                var triangles=new int[cells*cells*6];Vector3 minimum=new Vector3(float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity);
                Vector3 maximum=new Vector3(float.NegativeInfinity,float.NegativeInfinity,float.NegativeInfinity);
                for(int z=0;z<side;z++)for(int x=0;x<side;x++)
                {
                    int destination=z*side+x,source=(row*cells+z)*resolution+column*cells+x;Vector3 p=positions[source];
                    vertices[destination]=p;localNormals[destination]=normals[source];localTangents[destination]=tangents[source];
                    localUv[destination]=uv[source];localColors[destination]=colors[source];localRegions.Add(regions[source]);
                    minimum=Vector3.Min(minimum,p);maximum=Vector3.Max(maximum,p);
                }
                int index=0;
                for(int z=0;z<cells;z++)for(int x=0;x<cells;x++)
                {
                    int a=z*side+x;triangles[index++]=a;triangles[index++]=a+side;triangles[index++]=a+1;
                    triangles[index++]=a+1;triangles[index++]=a+side;triangles[index++]=a+side+1;
                }
                var mesh=new Mesh{name="Terrain render chunk "+column+","+row,indexFormat=IndexFormat.UInt16};
                mesh.vertices=vertices;mesh.normals=localNormals;mesh.tangents=localTangents;mesh.uv=localUv;mesh.colors=localColors;
                mesh.SetUVs(1,localRegions);mesh.SetTriangles(triangles,0,false);
                Bounds bounds=new Bounds((minimum+maximum)*.5f,maximum-minimum);bounds.Expand(.02f);mesh.bounds=bounds;owner.Own(mesh);
                var obj=new GameObject(mesh.name);obj.transform.SetParent(parent,false);obj.isStatic=true;
                var chunk=obj.AddComponent<GroundSurfaceChunk>();chunk.Column=column;chunk.Row=row;chunk.CellCount=cells;
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterial=material;
            }
        }
    }
}
