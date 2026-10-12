using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    // Combined geometry belongs to the mission, source FBX/mesh assets remain shared.
    internal sealed class EnvironmentMeshOwner : MonoBehaviour
    {
        private readonly List<Object> meshes=new List<Object>();
        internal void Own(Mesh mesh) { meshes.Add(mesh); }
        internal void Own(TerrainData data) { meshes.Add(data); }
        internal IEnumerable<Mesh> OwnedMeshes
        { get { foreach(Object asset in meshes) if(asset is Mesh mesh) yield return mesh; } }
        private void OnDestroy()
        { foreach(Object mesh in meshes) if(mesh!=null) Destroy(mesh); meshes.Clear(); }
    }
}
