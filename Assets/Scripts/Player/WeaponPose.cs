using UnityEngine;

namespace MiniHelldivers
{
    internal enum WeaponPoseFamily { Rifle, Pistol, Heavy }
    internal static class WeaponPose
    {
        internal static WeaponPoseFamily Family(WeaponType type)
        {
            if (GameContent.GetWeaponSlot(type)==WeaponSlot.Secondary) return WeaponPoseFamily.Pistol;
            if (WeaponHandling.Get(type).Suppression>0f || ArsenalExpansion.IsRocket(type)
                || type==WeaponType.TacticalAutocannon || type==WeaponType.TacticalAntiMaterielRifle)
                return WeaponPoseFamily.Heavy;
            return WeaponPoseFamily.Rifle;
        }
        internal static Vector3 ReloadHand(WeaponType type,float t,Vector3 support,Vector3 magazine,
            Vector3 belt,Vector3 bolt,Vector3 up,Vector3 outward)
        {
            WeaponPoseFamily family=Family(type);
            if(family==WeaponPoseFamily.Rifle)return PlayerMotionTransitions.ReloadHand(t,support,magazine,belt,bolt,up,outward);
            Vector3 removed=magazine-up*(family==WeaponPoseFamily.Pistol?.065f:.11f);
            if(t<.16f)return Arc(support,magazine,t/.16f,outward*.025f);
            if(t<.28f)return Arc(magazine,removed,(t-.16f)/.12f,outward*.018f);
            if(t<.42f)return Arc(removed,belt,(t-.28f)/.14f,outward*(family==WeaponPoseFamily.Heavy?.085f:.04f));
            if(t<.62f)return Arc(belt,magazine,(t-.42f)/.20f,outward*(family==WeaponPoseFamily.Heavy?.085f:.035f));
            if(t<.70f)return magazine;
            if(t<.78f)return Arc(magazine,bolt,(t-.70f)/.08f,up*(family==WeaponPoseFamily.Heavy?.065f:.015f));
            if(t<.90f)return bolt;
            return Arc(bolt,support,(t-.90f)/.10f,outward*.025f);
        }
        private static Vector3 Arc(Vector3 a,Vector3 b,float t,Vector3 clearance)
        {float eased=Mathf.SmoothStep(0,1,Mathf.Clamp01(t));return Vector3.Lerp(a,b,eased)+clearance*(4*eased*(1-eased));}
    }
}
