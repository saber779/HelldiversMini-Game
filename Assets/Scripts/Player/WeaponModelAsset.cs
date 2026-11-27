using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    internal static class WeaponModelAsset
    {
        private static Material surface;
        internal static bool TryBuild(Transform parent, WeaponType type, out GameObject model,
            out Transform magazine, out Transform bolt, out Transform muzzle)
        {
            GameObject asset = DeploymentAssets.Load<GameObject>("Weapons/" + type);
            model = null; magazine = null; bolt = null; muzzle = null;
            if (asset == null) return false;
            model = new GameObject("Blender " + type);
            model.transform.SetParent(parent, false);
            model.transform.localScale = Vector3.one * 0.88f;
            GameObject geometry = Object.Instantiate(asset, model.transform, false);
            model.name = "Blender " + type;
            if (surface == null) surface = DeploymentAssets.Load<Material>("Weapons/Surfaces/Roster_PBR");
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = surface;
            var near=new List<Renderer>();var far=new List<Renderer>();
            foreach(Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                if(renderer.name=="WeaponBody" || renderer.name=="ShotCycle")near.Add(renderer);
                else if(renderer.name=="WeaponBody_LOD1")far.Add(renderer);
                else {near.Add(renderer);far.Add(renderer);}
            }
            bool hasReducedBody=false;
            foreach(Renderer renderer in far)if(renderer.name=="WeaponBody_LOD1")hasReducedBody=true;
            if(hasReducedBody)
            {
                var lod=model.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.08f,near.ToArray()),new LOD(.001f,far.ToArray())});lod.RecalculateBounds();
            }
            Transform support = null, cycle = null;
            bool pump = type == WeaponType.PrimaryPunisher || type == WeaponType.PrimarySlugger;
            foreach (Transform part in model.GetComponentsInChildren<Transform>())
            {
                if (part.name == "Magazine") magazine = part;
                else if (part.name == "Bolt") bolt = part;
                else if (part.name == "MuzzleAnchor") muzzle = part;
                else if (part.name == "ShotCycle") cycle = part;
                else if (part.name == "SupportGrip") support = part;
            }
            if (support != null && type != WeaponType.PrimaryLiberator && GameContent.GetWeaponSlot(type) != WeaponSlot.Secondary)
            {
                // Put the support palm on the rear left edge of the handguard.
                float rearward = pump && cycle != null ? .125f : .24f;
                support.position -= model.transform.TransformVector(Vector3.forward * rearward + Vector3.right * .065f);
            }
            // FBX's top-level basis can retain a 90-degree conversion. Move the
            // animated attachments to an identity gameplay root so down/back reload
            // offsets use Unity Y/Z axes and the muzzle follows the weapon forward.
            if (magazine != null) magazine.SetParent(model.transform, true);
            if (bolt != null) bolt.SetParent(model.transform, true);
            if (cycle != null)
            {
                cycle.SetParent(model.transform, true);
                if (pump && support != null) support.SetParent(cycle, true);
            }
            return true;
        }
    }
}
