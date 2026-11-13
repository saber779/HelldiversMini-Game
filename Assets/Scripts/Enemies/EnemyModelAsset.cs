using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    internal static class EnemyModelAsset
    {
        private static Material surface;
        private static Material chitinSurface, machineSurface;
        private static readonly Dictionary<EnemyKind,Material> dedicatedSurfaces=new Dictionary<EnemyKind,Material>();
        internal static bool TryBuild(Transform root, EnemyKind kind, EnemyAnimationRig rig)
        {
            GameObject asset = DeploymentAssets.Load<GameObject>("Enemies/Roster/" + kind + "/" + kind);
            if (asset == null) return false;
            GameObject instance = UnityEngine.Object.Instantiate(asset, root, false);
            instance.name = "Blender " + kind;
            foreach (Animator animator in instance.GetComponentsInChildren<Animator>()) animator.enabled = false;
            foreach (LODGroup imported in instance.GetComponentsInChildren<LODGroup>())
            {
                imported.SetLODs(new LOD[0]); imported.enabled = false; UnityEngine.Object.Destroy(imported);
            }
            rig.UsesImportedSkin = true;
            Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
            foreach (Transform part in instance.GetComponentsInChildren<Transform>()) bones[part.name] = part;
            bool mechanical = GameContent.GetEnemyFaction(kind) == MissionFaction.Automatons;
            // Register parent joints before their child joints so local rotations remain coherent.
            foreach (Transform part in instance.GetComponentsInChildren<Transform>())
            {
                string name = part.name;
                int side = name.EndsWith(".L", StringComparison.Ordinal) ? -1 : 1;
                if (name == "Head Joint") rig.AddJoint(part, EnemyJointRole.Head, 0, true);
                else if (name == "Thorax") rig.AddJoint(part, EnemyJointRole.Thorax, 0, true);
                else if (name == "Pelvis") rig.AddJoint(part, EnemyJointRole.Pelvis, 0, true);
                else if (name == "Spine") rig.AddJoint(part, EnemyJointRole.Spine, 0, true);
                else if (name == "Chest") rig.AddJoint(part, EnemyJointRole.Chest, 0, true);
                else if (name == "Barrel Recoil") rig.AddJoint(part, EnemyJointRole.Barrel, 0, true);
                else if (name.StartsWith("Wheel.")) rig.AddJoint(part, EnemyJointRole.Wheel, side, true);
                else if (name.StartsWith("Abdomen.")) rig.AddJoint(part, EnemyJointRole.Abdomen, 0, true);
                else if (name == "Turret Joint") rig.AddJoint(part, EnemyJointRole.Turret, 0, true);
                else if (name.StartsWith("Jaw.")) rig.AddJoint(part, EnemyJointRole.Jaw, side, true);
                else if (name.StartsWith("Antenna.")) rig.AddJoint(part, EnemyJointRole.Antenna, side, true);
                else if (name.StartsWith("Arm.")) rig.AddJoint(part, EnemyJointRole.Arm, side, true);
                else if (name.StartsWith("Forearm.")) rig.AddJoint(part, EnemyJointRole.Forearm, side, true);
                else if (name.StartsWith("Wing.")) rig.AddJoint(part, EnemyJointRole.Wing, side, true);
                else if (name.StartsWith("Leg.") && name.EndsWith(".Upper"))
                {
                    string prefix = name.Substring(0, name.Length - 6);
                    bool right = prefix.StartsWith("Leg.R.");
                    int.TryParse(prefix.Substring(prefix.LastIndexOf('.') + 1), out int pair);
                    if (bones.TryGetValue(prefix + ".Lower", out Transform knee)
                        && bones.TryGetValue(prefix + ".Foot", out Transform foot))
                        rig.AddLeg(part, knee, foot, (pair + (right ? 1 : 0)) % 2 == 0 ? 0f : Mathf.PI, mechanical);
                    else Debug.LogWarning("Enemy limb missing child joints: " + kind + "/" + prefix);
                }
            }
            if (surface == null) surface = DeploymentAssets.Load<Material>("Enemies/Roster/Surfaces/Roster_PBR");
            if (chitinSurface == null) chitinSurface = DeploymentAssets.Load<Material>("Enemies/Roster/Surfaces/Chitin");
            if (machineSurface == null) machineSurface = DeploymentAssets.Load<Material>("Enemies/Roster/Surfaces/Machine");
            Material modelSurface=null;
            if(kind==EnemyKind.Warrior || kind==EnemyKind.Trooper || EliteEnemyAssets.Dedicated(kind))
            {
                if(!dedicatedSurfaces.TryGetValue(kind,out modelSurface))
                {modelSurface=DeploymentAssets.Load<Material>("Enemies/Roster/"+kind+"/Surfaces/Surface");if(modelSurface!=null)dedicatedSurfaces[kind]=modelSurface;}
            }
            List<Renderer> near = new List<Renderer>(), far = new List<Renderer>();
            foreach (SkinnedMeshRenderer skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.sharedMaterial = modelSurface != null ? modelSurface : (mechanical ? machineSurface : chitinSurface) ?? surface;
                Bounds bounds = skin.localBounds; bounds.Expand(bounds.size * 0.25f + Vector3.one * 0.4f);
                skin.localBounds = bounds; skin.enabled = true;
                skin.updateWhenOffscreen = false;
                skin.quality = SkinQuality.Bone2;
                if (skin.name.EndsWith("LOD1")) far.Add(skin); else near.Add(skin);
            }
            LODGroup lod = root.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.035f, near.ToArray()), new LOD(0f, far.ToArray()) });
            lod.RecalculateBounds();
            rig.BindAuthoredAnimations(instance);
            return true;
        }
    }
}
