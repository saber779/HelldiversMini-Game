using UnityEngine;

namespace MiniHelldivers
{
    internal static class WeaponBallistics
    {
        internal static float EffectiveRange(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.PrimaryPunisher: return 16f;
                case WeaponType.PrimaryBreaker: return 19f;
                case WeaponType.PrimarySlugger: return 65f;
                case WeaponType.PrimaryAdjudicator: return 80f;
                case WeaponType.PrimarySickle: return 75f;
                case WeaponType.PrimaryEruptor: return 135f;
                case WeaponType.TacticalStalwart: return 65f;
                case WeaponType.SecondaryRedeemer: return 20f;
                case WeaponType.SecondaryPeacemaker: return 25f;
                case WeaponType.SecondaryVerdict: return 32f;
                case WeaponType.SecondarySenator: return 45f;
                case WeaponType.PrimaryLiberator: return 65f;
                case WeaponType.PrimaryDiligence: return 110f;
                case WeaponType.TacticalMachineGun: return 75f;
                case WeaponType.TacticalHeavyMachineGun: return 90f;
                case WeaponType.TacticalAntiMaterielRifle: return 160f;
                case WeaponType.TacticalRailgun: return 170f;
                default: return GameContent.GetWeapon(type).Range;
            }
        }

        internal static float DamageMultiplier(WeaponType type, float distance)
        {
            float effective = EffectiveRange(type);
            float maximum = GameContent.GetWeapon(type).Range;
            if (effective >= maximum || distance <= effective) return 1f;
            float minimum = type == WeaponType.PrimaryPunisher || type == WeaponType.PrimaryBreaker ? .28f
                : GameContent.GetWeaponSlot(type) == WeaponSlot.Secondary ? .58f
                : type == WeaponType.TacticalAntiMaterielRifle || type == WeaponType.TacticalRailgun ? .85f : .72f;
            return Mathf.Lerp(1f, minimum, Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(effective, maximum, distance)));
        }

        internal static float RecoilMultiplier(PlayerController player)
        {
            return player.IsProne ? .58f : player.IsCrouching ? .78f : 1f;
        }
    }
}
