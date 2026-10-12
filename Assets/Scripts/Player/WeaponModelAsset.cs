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
            foreach (Transform part in model.GetComponentsInChildren<Transform>())
            {
                if (part.name == "Magazine") magazine = part;
                else if (part.name == "Bolt") bolt = part;
                else if (part.name == "MuzzleAnchor") muzzle = part;
                else if (part.name == "SupportGrip" && GameContent.GetWeaponSlot(type) != WeaponSlot.Secondary)
                {
                    // Hold the rear of the lower handguard rail (.24-.54), rather
                    // than its middle. This lets this avatar shoulder the rifle
                    // beside the torso without stretching the left arm past reach.
                    part.position -= model.transform.TransformVector(Vector3.forward * 0.13f);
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
