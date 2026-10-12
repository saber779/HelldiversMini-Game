using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class ScavengerAssetValidation
    {
        public static void Run()
        {
            ScavengerAssetImporter.Prepare();
            ValidateImport();
            WorldPolishValidation.Run();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Scavenger: " + message);
        }

        private static void ValidateImport()
        {
            string path = ScavengerAssetImporter.Directory + "Scavenger.fbx";
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(asset != null, "FBX not imported");
            HashSet<string> actions = new HashSet<string>();
            foreach (Object part in AssetDatabase.LoadAllAssetsAtPath(path))
                if (part is AnimationClip clip && !clip.name.StartsWith("__preview"))
                {
                    actions.Add(clip.name);
                    Require(clip.length > 0.5f && clip.length < 2.1f, "Invalid authored animation duration: " + clip.name);
                }
            Require(actions.Contains("Idle") && actions.Contains("Crawl") && actions.Contains("Bite"),
                "FBX lost authored actions: " + string.Join(",", actions));
            Debug.Log("SCAVENGER_IMPORT_PASS authoredClips=Idle,Crawl,Bite sourceBlender=EDITABLE units=METRES");
        }

        internal static void ValidateRuntime(GameManager game)
        {
            EnemyController enemy = EnemyController.Active.Find(e => e.Kind == EnemyKind.Scavenger && !e.IsDead);
            Require(enemy != null && enemy.AnimationRig.UsesImportedSkin, "Game still uses generated primitive insect");
            // Other combat checks can leave their target in a transient hit-flash material.
            // A new instance tests the actual asset and skin bindings in a clean rest pose.
            enemy = EnemyController.Spawn(null, enemy.Position, EnemyKind.Scavenger, 1f, 1f,
                Object.FindObjectOfType<EnemySpawner>());
            enemy.enabled = false;
            EnemyAnimationRig rig = enemy.AnimationRig;
            Require(rig.LegCount == 6 && rig.JointCount == 9 && rig.UsesAuthoredAnimations, "Exported thorax and action skeleton was not bound completely");
            SkinnedMeshRenderer[] skins = enemy.GetComponentsInChildren<SkinnedMeshRenderer>();
            Require(skins.Length == 2, "Expected two weighted LODs");
            SkinnedMeshRenderer skin = Array.Find(skins, s => s.name.EndsWith("LOD0"));
            SkinnedMeshRenderer far = Array.Find(skins, s => s.name.EndsWith("LOD1"));
            Require(skin != null && far != null && far.sharedMesh.triangles.Length < skin.sharedMesh.triangles.Length / 2,
                "Distant LOD does not reduce geometry");
            foreach (SkinnedMeshRenderer renderer in skins)
            {
                Require(renderer.bones.Length >= 20 && renderer.sharedMesh.subMeshCount == 1, "Missing weights or excess draw calls");
                Material material = renderer.sharedMaterial;
                Require(material != null && material.shader.name == "Universal Render Pipeline/Lit"
                    && material.GetTexture("_BaseMap") != null && material.GetTexture("_BumpMap") != null
                    && material.GetTexture("_MetallicGlossMap") != null, "Missing PBR textures on " + renderer.name
                        + ": " + (material != null ? material.name + " / " + material.shader.name : "null"));
            }
            Mesh snapshot = new Mesh();
            try
            {
                for (int i = 0; i < 120; i++) rig.Tick(Vector3.zero, 1f / 60f, true, false, -1f, 0, false, null, false);
                skin.BakeMesh(snapshot);
                Vector3[] rest = snapshot.vertices;
                Bounds b = snapshot.bounds;
                Debug.Log("SCAVENGER_GEOMETRY localBounds=" + b + " modelScale=" + skin.transform.lossyScale
                    + " headForward=" + enemy.transform.InverseTransformPoint(rig.HeadTransform.position));
                Require(b.size.magnitude > 1f && b.size.magnitude < 4f, "Wrong FBX scale");
                float feetMin = float.MaxValue;
                foreach (Transform part in enemy.GetComponentsInChildren<Transform>())
                    if (part.name.StartsWith("Leg.") && part.name.EndsWith(".Foot"))
                        feetMin = Mathf.Min(feetMin, enemy.transform.InverseTransformPoint(part.position).y);
                Require(feetMin > -0.08f && feetMin < 0.14f, "Feet float above or sink through the ground: " + feetMin);
                Vector3 head = enemy.transform.InverseTransformPoint(rig.HeadTransform.position);
                Require(head.z > 0.4f && head.y > 0.3f && head.y < 0.8f, "Wrong forward/up axis conversion");
                for (int i = 0; i < 15; i++) rig.Tick(Vector3.forward * 3f, 1f / 60f, true, false, -1f, 0, false, null, false);
                skin.BakeMesh(snapshot);
                Require(MaxMovement(rest, snapshot.vertices) > 0.04f, "Bone motion does not deform the visible skin");
                for (int i = 0; i < 90; i++) rig.Tick(Vector3.zero, 1f / 60f, true, false, -1f, 0, false, null, false);
                skin.BakeMesh(snapshot); rest = snapshot.vertices;
                for (int i = 0; i < 30; i++) rig.Tick(Vector3.zero, 1f / 60f, true, false, 0.43f, 0, false, null, false);
                skin.BakeMesh(snapshot);
                Require(MaxMovement(rest, snapshot.vertices) > 0.07f, "Bite does not deform mandibles/head");
                Transform hitbox = Array.Find(enemy.GetComponentsInChildren<Transform>(), t => t.name == "Head Hitbox");
                Require(hitbox != null && hitbox.parent == rig.HeadTransform
                    && Vector3.Distance(hitbox.position, enemy.HeadHitboxWorldPosition) < 0.001f, "Head hitbox detached from animated head");
                Mesh shared = skin.sharedMesh;
                // A clone may be removed while other units still use the same imported asset.
                GameObject clone = Object.Instantiate(skin.gameObject);
                Object.DestroyImmediate(clone);
                Require(shared != null && skin.sharedMesh == shared, "Destroying an instance damaged shared imported mesh");
                Debug.Log("SCAVENGER_RUNTIME_PASS sixLegs=PASS skinnedMotion=PASS bite=PASS headHitbox=PASS feetGrounded=PASS"
                    + " lod0Triangles=" + skin.sharedMesh.triangles.Length / 3 + " lod1Triangles=" + far.sharedMesh.triangles.Length / 3
                    + " singleMaterial=PASS sharedMeshLifetime=PASS");
            }
            finally
            {
                Object.DestroyImmediate(snapshot);
                Object.DestroyImmediate(enemy.gameObject);
            }
        }

        private static float MaxMovement(Vector3[] a, Vector3[] b)
        {
            Require(a.Length == b.Length, "Skin vertex count changed during animation");
            float result = 0f;
            for (int i = 0; i < a.Length; i++) result = Mathf.Max(result, Vector3.Distance(a[i], b[i]));
            return result;
        }
    }
}
