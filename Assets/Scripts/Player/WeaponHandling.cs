using UnityEngine;

namespace MiniHelldivers
{
    internal readonly struct WeaponHandlingProfile
    {
        internal readonly string Name, CycleCue;
        internal readonly float ReturnSpeed, Lateral, VisualKick, ShakeRate, Suppression;
        internal WeaponHandlingProfile(string name,float recovery,float lateral,float kick,float shake,float suppression=0f,string cycle=null)
        {Name=name;ReturnSpeed=recovery;Lateral=lateral;VisualKick=kick;ShakeRate=shake;Suppression=suppression;CycleCue=cycle;}
    }
    internal static class WeaponHandling
    {
        internal static WeaponHandlingProfile Get(WeaponType type)
        {
            switch(type)
            {
                case WeaponType.TacticalMachineGun:
                case WeaponType.TacticalHeavyMachineGun:
                    return new WeaponHandlingProfile("持续压制",3.4f,.19f,1.12f,2.4f,.65f);
                case WeaponType.TacticalStalwart:
                    return new WeaponHandlingProfile("轻型压制",4.2f,.16f,.95f,2.2f,.48f);
                case WeaponType.PrimaryPunisher:
                case WeaponType.PrimarySlugger:
                    return new WeaponHandlingProfile("泵动重击",4.1f,.12f,1.08f,1.5f,0f,"weapon_cycle_pump");
                case WeaponType.PrimaryBreaker:
                    return new WeaponHandlingProfile("近距连发",4.2f,.16f,1.02f,2f);
                case WeaponType.PrimaryDiligence:
                case WeaponType.TacticalAntiMaterielRifle:
                    return new WeaponHandlingProfile("稳定点射",5.2f,.10f,.95f,1.3f);
                case WeaponType.PrimaryEruptor:
                    return new WeaponHandlingProfile("栓动爆破",3.8f,.09f,1.1f,1.2f,0f,"weapon_cycle_bolt");
                case WeaponType.SecondaryPeacemaker:
                case WeaponType.SecondaryVerdict:
                case WeaponType.SecondarySenator:
                case WeaponType.SecondaryRedeemer:
                    return new WeaponHandlingProfile("快速回正",6.1f,.14f,.78f,2.5f);
                default:
                    if(ArsenalExpansion.IsEnergy(type))return new WeaponHandlingProfile("平稳蓄能",5.4f,.08f,.72f,1.3f);
                    if(ArsenalExpansion.IsRocket(type) || type==WeaponType.TacticalAutocannon || type==WeaponType.TacticalGrenadeLauncher)
                        return new WeaponHandlingProfile("重型发射",3.7f,.10f,1.10f,1.2f);
                    return new WeaponHandlingProfile("均衡操控",4.8f,.14f,.90f,1.9f);
            }
        }
        internal static float BurstImpulse(WeaponType type,int shot)
        {
            // A settled first shot is calmer; a sustained belt reaches the original recoil.
            bool belt=Get(type).Suppression>0f;
            return belt?Mathf.Lerp(.78f,1f,Mathf.Clamp01((shot-1)/6f)):1f;
        }
    }
}
