using UnityEngine;

namespace MiniHelldivers
{
    // Visual overlay on the final hand contacts. This has no effect on camera recoil or aim rays.
    internal struct WeaponShotMotion
    {
        internal float Travel, Pitch, Shoulder, Action, Trigger;

        internal static WeaponShotMotion Sample(WeaponType type, float age, float interval, bool ads, PlayerStance stance)
        {
            if (age < 0f || age > .58f) return default;
            float travel = .021f, pitch = 3.1f, shoulder = 1.35f, recovery = .15f;
            float stroke = .032f, delay = 0f, cycle = .086f;
            bool manual = false;
            switch (type)
            {
                case WeaponType.SecondaryPeacemaker:
                case WeaponType.SecondaryRedeemer:
                case WeaponType.SecondaryVerdict:
                case WeaponType.SecondarySenator:
                    travel = .014f; pitch = 5.4f; shoulder = .60f; recovery = .13f; stroke = .041f; cycle = .073f;
                    if (type == WeaponType.SecondarySenator) { pitch = 6.2f; stroke = 0f; recovery = .18f; }
                    if (type == WeaponType.SecondaryRedeemer) { pitch = 4.2f; stroke = .031f; }
                    break;
                case WeaponType.PrimaryPunisher:
                case WeaponType.PrimarySlugger:
                    travel = .038f; pitch = 5.7f; shoulder = 2.2f; recovery = .24f;
                    stroke = .046f; delay = .13f; cycle = .29f; manual = true;
                    break;
                case WeaponType.PrimaryEruptor:
                case WeaponType.TacticalAntiMaterielRifle:
                    travel = .043f; pitch = 5.3f; shoulder = 2.65f; recovery = .27f;
                    if (type == WeaponType.PrimaryEruptor) { stroke = .058f; delay = .16f; cycle = .32f; manual = true; }
                    break;
                case WeaponType.PrimaryBreaker:
                    travel = .032f; pitch = 4.65f; shoulder = 1.95f; recovery = .17f; stroke = .042f;
                    break;
                case WeaponType.TacticalMachineGun:
                case WeaponType.TacticalStalwart:
                case WeaponType.TacticalHeavyMachineGun:
                    bool heavy = type == WeaponType.TacticalHeavyMachineGun;
                    travel = heavy ? .038f : .026f; pitch = heavy ? 4.3f : 2.7f;
                    shoulder = heavy ? 2.35f : 1.65f; recovery = .12f; stroke = heavy ? .048f : .028f;
                    break;
                case WeaponType.TacticalAutocannon:
                case WeaponType.TacticalGrenadeLauncher:
                    travel = .044f; pitch = 4.7f; shoulder = 2.7f; recovery = .26f; stroke = .053f;
                    break;
                case WeaponType.TacticalRailgun:
                    travel = .032f; pitch = 3.6f; shoulder = 1.8f; recovery = .21f; stroke = 0f;
                    break;
                default:
                    if (ArsenalExpansion.IsRocket(type))
                    { travel = .035f; pitch = 3.8f; shoulder = 2.55f; recovery = .28f; stroke = 0f; }
                    else if (ArsenalExpansion.IsEnergy(type))
                    { travel = .009f; pitch = 1.3f; shoulder = .55f; recovery = .12f; stroke = 0f; }
                    else if (type == WeaponType.TacticalFlamethrower)
                    { travel = .004f; pitch = .7f; shoulder = .35f; recovery = .09f; stroke = 0f; }
                    break;
            }
            if (type == WeaponType.TacticalQuasar)
            { travel = .04f; pitch = 4.15f; shoulder = 2.55f; recovery = .27f; }

            // Get most of the movement in the shot frame, then ease back to the current hold.
            float kick = 1f - Mathf.SmoothStep(0f, 1f, age / recovery);
            float brace = (ads ? .81f : 1f) * (stance == PlayerStance.Prone ? .53f : stance == PlayerStance.Crouching ? .78f : 1f);
            float action;
            if (manual)
            {
                float t = (age - delay) / cycle;
                action = t < 0f || t >= 1f ? 0f : t < .38f ? Mathf.SmoothStep(0f,1f,t/.38f)
                    : 1f-Mathf.SmoothStep(0f,1f,(t-.38f)/.62f);
            }
            else action = 1f - Mathf.SmoothStep(0f, 1f, age / Mathf.Min(cycle, Mathf.Max(.035f, interval * .9f)));
            return new WeaponShotMotion { Travel = travel * brace * kick, Pitch = -pitch * brace * kick,
                Shoulder = shoulder * brace * kick, Action = stroke * action,
                Trigger = 1f - Mathf.SmoothStep(0f, 1f, age / .09f) };
        }
    }
}
