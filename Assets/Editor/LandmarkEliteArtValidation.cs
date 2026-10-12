using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class LandmarkEliteArtValidation
    {
        private static readonly string[] Elites = { "BileSpewer", "PheromoneCaller", "Charger", "BroodCommander", "Hulk", "Devastator", "Titan", "Hunter", "Stalker", "Shrieker", "Warrior", "HiveGuard", "Berserker" };
        public static void Run()
        {
            LandmarkAssetImporter.Prepare();
            RosterAssetImporter.Prepare();
            ValidateAssets();
        }
        public static void ValidateAssets()
        {
            Material shared = Resources.Load<Material>("Environment/Landmarks/Surfaces/Landmark");
            Require(shared != null && shared.GetTexture("_BaseMap") != null && shared.GetTexture("_BumpMap") != null
                && shared.GetTexture("_MetallicGlossMap") != null, "Missing landmark PBR atlas");
            foreach (string model in ObjectiveLandmarkArt.Models)
            {
                int previous = int.MaxValue;
                for (int lod = 0; lod < 3; lod++)
                {
                    Mesh mesh = Resources.Load<Mesh>("Environment/Landmarks/Meshes/" + model + "_LOD" + lod);
                    Require(mesh != null && mesh.vertexCount > 0 && mesh.uv.Length == mesh.vertexCount, "Missing landmark geometry/UV " + model);
                    int triangles = mesh.triangles.Length / 3;
                    Require(triangles < previous, "Landmark LOD not reduced " + model);
                    previous = triangles;
                    float minHeight = model == "IndustrialFactory" ? 20f : .9f;
                    float maxHeight = model == "IndustrialFactory" ? 23f : 2.4f;
                    Require(mesh.bounds.size.y >= minHeight && mesh.bounds.size.y <= maxHeight && mesh.bounds.min.y > -1.1f,
                        "Landmark axis/scale " + model + " " + mesh.bounds);
                }
            }
            foreach (string kind in Elites)
            {
                GameObject asset = Resources.Load<GameObject>("Enemies/Roster/" + kind + "/" + kind);
                Require(asset != null, "Missing refined elite " + kind);
                SkinnedMeshRenderer[] skins = asset.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Require(skins.Length == 2, "Missing elite LODs " + kind);
                int near = 0, far = 0;
                foreach (SkinnedMeshRenderer skin in skins)
                {
                    Mesh mesh = skin.sharedMesh;
                    Require(mesh != null && mesh.subMeshCount == 1 && mesh.uv.Length == mesh.vertexCount, "Invalid elite UV/material " + kind);
                    Require(skin.bones.Length >= 10 && mesh.boneWeights.Length == mesh.vertexCount, "Missing elite weights " + kind);
                    foreach (BoneWeight weight in mesh.boneWeights)
                        Require(Mathf.Abs(weight.weight0 + weight.weight1 + weight.weight2 + weight.weight3 - 1f) < .005f, "Unbound elite vertex " + kind);
                    if (skin.name.EndsWith("LOD0")) near = mesh.triangles.Length;
                    if (skin.name.EndsWith("LOD1")) far = mesh.triangles.Length;
                }
                Require(near > 0 && far > 0 && far < near / 2, "Elite LOD regression " + kind);
            }
            Debug.Log("LANDMARK_ELITE_ART_PASS landmarks=2 lods=6 correctedModels=13 reducedSkins=26 PBR=PASS");
        }
        internal static void ValidateLandmarkRuntime()
        {
            GameObject parent = new GameObject("Landmark art validation");
            try
            {
                NestObjective factory = NestObjective.Create(parent.transform, new Vector3(0, 0, 0), 0, MissionFaction.Automatons);
                Require(factory.GetComponentInChildren<LODGroup>() != null, "Factory falls back to primitive geometry");
                Transform hall = Array.Find(factory.GetComponentsInChildren<Transform>(), t => t.name == "Factory Main Hall");
                Require(hall != null && hall.GetComponent<Collider>() != null && !hall.GetComponent<Renderer>().enabled,
                    "Factory legacy blast hull lost or drawn over detailed art");
                Physics.SyncTransforms();
                foreach (Collider hull in factory.GetComponentsInChildren<Collider>())
                {
                    if (!hull.enabled || hull.isTrigger) continue;
                    Require(Vector3.Distance(hull.ClosestPoint(factory.SpawnPosition + Vector3.up * .7f), factory.SpawnPosition + Vector3.up * .7f) > .5f,
                        "Factory spawn passage obstructed " + hull.name);
                }
                Require(factory.transform.TransformPoint(new Vector3(0, 0, 8.5f)) == factory.SpawnPosition, "Factory facing/spawn changed");
                Require(factory.GetComponentsInChildren<ParticleSystem>().Length == 2, "Factory exhaust missing");
                NestObjective nest = NestObjective.Create(parent.transform, new Vector3(40, 0, 0), 0, MissionFaction.Terminids);
                Require(nest.GetComponentInChildren<LODGroup>() != null && nest.GetComponentInChildren<Light>() != null,
                    "Nest opening/LOD missing");
                foreach (Collider collider in nest.GetComponentsInChildren<Collider>())
                    Require(!collider.enabled || collider.isTrigger, "Decorative nest blocks emergence or introduces standing surfaces");
            }
            finally { Object.DestroyImmediate(parent); }
        }
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Landmark/elite art: " + message);
        }
    }
}
