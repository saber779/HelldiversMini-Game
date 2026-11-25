using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    internal static class ScavengerModel
    {
        private const string ResourcePath = "Enemies/Scavenger/";

        internal static bool TryBuild(Transform root, EnemyAnimationRig rig)
        {
            GameObject source = DeploymentAssets.Load<GameObject>(ResourcePath + "Scavenger");
            Material chitin = DeploymentAssets.Load<Material>(ResourcePath + "Scavenger_Chitin");
            if (source == null || chitin == null) return false;
            GameObject model = Object.Instantiate(source, root, false);
            model.name = "Blender Scavenger";
            rig.UsesImportedSkin = true;
            // Unity automatically discovers the FBX's _LOD names; replace that group
            // with the gameplay group's thresholds before registering these renderers.
            foreach (LODGroup imported in model.GetComponentsInChildren<LODGroup>())
            {
                imported.SetLODs(new LOD[0]);
                imported.enabled = false;
                Object.Destroy(imported);
            }
            // One manual clip graph supplies body poses; distance-driven IK supplies feet.
            foreach (Animator animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
            Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
            foreach (Transform bone in model.GetComponentsInChildren<Transform>()) bones[bone.name] = bone;
            rig.AddJoint(bones["Thorax"], EnemyJointRole.Thorax, 0, true);
            for (int side = -1; side <= 1; side += 2)
            {
                string suffix = side < 0 ? "L" : "R";
                string[] labels = { "Front", "Middle", "Rear" };
                for (int index = 0; index < labels.Length; index++)
                {
                    string prefix = "Leg." + suffix + "." + labels[index];
                    rig.AddLeg(bones[prefix + ".Upper"], bones[prefix + ".Lower"], bones[prefix + ".Foot"],
                        (index + (side > 0 ? 1 : 0)) % 2 == 0 ? 0f : Mathf.PI, false);
                }
                rig.AddJoint(bones["Jaw." + suffix], EnemyJointRole.Jaw, side, true);
                rig.AddJoint(bones["Antenna." + suffix + ".Base"], EnemyJointRole.Antenna, side, true);
                rig.AddJoint(bones["Antenna." + suffix + ".Tip"], EnemyJointRole.AntennaTip, side, true);
            }
            rig.AddJoint(bones["Head Joint"], EnemyJointRole.Head, 0, true);
            rig.AddJoint(bones["Abdomen"], EnemyJointRole.Abdomen, 0, true);
            List<Renderer> near = new List<Renderer>(), far = new List<Renderer>();
            foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                EnemyModelAsset.ApplyCuticle(skin, chitin);
                skin.updateWhenOffscreen = false;
                // Bounds include the full stride, jaw opening and downward leg adaptation.
                Bounds bounds = skin.localBounds;
                bounds.Expand(new Vector3(0.6f, 0.55f, 0.75f));
                skin.localBounds = bounds;
                skin.enabled = true;
                if (skin.name.EndsWith("LOD1")) far.Add(skin); else near.Add(skin);
            }
            LODGroup lod = root.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.035f, near.ToArray()), new LOD(0f, far.ToArray()) });
            lod.RecalculateBounds();
            rig.BindAuthoredAnimations(model);
            return true;
        }
    }
}
