using UnityEngine;

namespace MiniHelldivers
{
    // Shared snapshot for an entire water build. Match the visible terrain's
    // triangle split without native Terrain.SampleHeight calls per water vertex.
    internal sealed class TerrainTriangleSampler
    {
        private readonly float[,] heights;
        private readonly Vector3 origin, size;
        private readonly int last;
        internal TerrainTriangleSampler(Terrain terrain)
        {
            TerrainData data=terrain.terrainData;last=data.heightmapResolution-1;
            heights=data.GetHeights(0,0,last+1,last+1);origin=terrain.transform.position;size=data.size;
        }
        internal float Height(float worldX,float worldZ)
        {
            float gx=Mathf.Clamp((worldX-origin.x)/size.x*last,0,last-.0001f);
            float gz=Mathf.Clamp((worldZ-origin.z)/size.z*last,0,last-.0001f);
            int x=(int)gx,z=(int)gz;float u=gx-x,v=gz-z;
            float a=heights[z,x],b=heights[z,x+1],c=heights[z+1,x],d=heights[z+1,x+1];
            float h=u+v<=1f ? a+(b-a)*u+(c-a)*v : d+(c-d)*(1-u)+(b-d)*(1-v);
            return origin.y+h*size.y;
        }
    }
}
