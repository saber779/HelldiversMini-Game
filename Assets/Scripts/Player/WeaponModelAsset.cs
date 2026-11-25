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
                if(renderer.name=="WeaponBody")near.Add(renderer);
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
            foreach (Transform part in model.GetComponentsInChildren<Transform>())
            {
                if (part.name == "Magazine") magazine = part;
                else if (part.name == "Bolt") bolt = part;
                else if (part.name == "MuzzleAnchor") muzzle = part;
                else if (part.name == "SupportGrip" && type != WeaponType.PrimaryLiberator
                    && GameContent.GetWeaponSlot(type) != WeaponSlot.Secondary)
                {
                    // Brace the rear left edge of the handguard. A centred grip
                    // put this avatar's aiming target 11 cm beyond arm reach.
                    part.position -= model.transform.TransformVector(Vector3.forward * .24f+Vector3.right*.065f);
                }
            }
            // FBX's top-level basis can retain a 90-degree conversion. Move the
            // animated attachments to an identity gameplay root so down/back reload
            // offsets use Unity Y/Z axes and the muzzle follows the weapon forward.
            if (magazine != null) magazine.SetParent(model.transform, true);
            if (bolt != null) bolt.SetParent(model.transform, true);
            return true;
        }
    }
}
