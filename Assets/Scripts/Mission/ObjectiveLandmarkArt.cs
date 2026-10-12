using UnityEngine;

namespace MiniHelldivers
{
    // Detailed objective scenery is static and shared. Existing objective colliders,
    // spawn exits, illumination and destruction remain on the gameplay root.
    internal static class ObjectiveLandmarkArt
    {
        internal static readonly string[] Models = { "IndustrialFactory", "TerminidNest" };
        private static Material surface;
        internal static bool Build(Transform parent, string model)
        {
            if (surface == null) surface = Resources.Load<Material>("Environment/Landmarks/Surfaces/Landmark");
            Mesh[] meshes = new Mesh[3];
            for (int i = 0; i < meshes.Length; i++)
            {
                meshes[i] = Resources.Load<Mesh>("Environment/Landmarks/Meshes/" + model + "_LOD" + i);
                if (meshes[i] == null) return false;
            }
            if (surface == null) return false;
            Transform root = new GameObject("Detailed " + model).transform;
            root.SetParent(parent, false);
            LOD[] levels = new LOD[3];
            for (int i = 0; i < meshes.Length; i++)
            {
                GameObject obj = new GameObject(model + "_LOD" + i);
                obj.transform.SetParent(root, false);
                obj.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                MeshRenderer renderer = obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = surface;
                levels[i] = new LOD(i == 0 ? .19f : i == 1 ? .065f : .008f, new Renderer[] { renderer });
            }
            LODGroup group = root.gameObject.AddComponent<LODGroup>();
            group.SetLODs(levels);
            group.fadeMode = LODFadeMode.None;
            group.RecalculateBounds();
            return true;
        }
    }
}
