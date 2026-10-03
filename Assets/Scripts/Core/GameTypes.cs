using UnityEngine;

namespace MiniHelldivers
{
    public enum GameState
    {
        MainMenu,
        LoadoutMenu,
        Playing,
        Paused,
        Victory,
        Defeat
    }

    public enum MissionFaction
    {
        Terminids,
        Automatons
    }

    public enum WeaponType
    {
        PrimaryLiberator,
        PrimaryPunisher,
        PrimaryDiligence,
        PrimaryScorcher,
        SecondaryPeacemaker,
        SecondaryRedeemer,
        SecondarySenator,
        SecondaryVerdict,
        TacticalMachineGun,
        TacticalLaserCannon,
        TacticalArcThrower,
        TacticalFlamethrower
    }

    public enum WeaponSlot
    {
        Primary,
        Secondary,
        Tactical
    }

    public enum ThrowableType
    {
        Stun,
        HighExplosive,
        Gas,
        Incendiary
    }

    public enum StratagemType
    {
        EagleAirstrike,
        SupplyPod,
        TacticalWeapon,
        ExtractionBeacon
    }

    public enum EnemyKind
    {
        Scavenger,
        Warrior,
        Charger,
        Hunter,
        BileSpewer,
        Titan,
        Trooper,
        Berserker,
        Devastator,
        ScoutStrider,
        Hulk
    }

    public enum ArmorClass
    {
        Light,
        Medium,
        Heavy
    }

    public enum MissionPhase
    {
        DestroyNests,
        ExtractionCode,
        ExtractionReady
    }

    public struct WeaponSpec
    {
        public string Name;
        public string ShortName;
        public string Description;
        public bool Automatic;
        public float Damage;
        public float FireInterval;
        public int MagazineSize;
        public int ReserveAmmo;
        public int PelletCount;
        public float Spread;
        public float Range;
        public float ReloadTime;
        public float Recoil;
        public float MoveSpeedMultiplier;
        public ArmorClass Penetration;
        public Color Accent;

        public bool IsShotgun
        {
            get { return PelletCount > 1; }
        }
    }

    public struct WeaponLoadout
    {
        public WeaponType Primary;
        public WeaponType Secondary;
        public WeaponType Tactical;

        public WeaponType Get(WeaponSlot slot)
        {
            switch (slot)
            {
                case WeaponSlot.Secondary:
                    return Secondary;
                case WeaponSlot.Tactical:
                    return Tactical;
                default:
                    return Primary;
            }
        }
    }

    public struct DifficultySpec
    {
        public int Level;
        public string Name;
        public string CodeName;
        public string Description;
        public int ObjectiveCount;
        public int MaxAlive;
        public int WaveBudget;
        public float EnemyHealthMultiplier;
        public float EnemyDamageMultiplier;
        public float SpawnInterval;
        public float ExtractionCountdown;
        public Color Accent;
    }

    public static class GameContent
    {
        public static string GetFactionName(MissionFaction faction)
        {
            return faction == MissionFaction.Automatons ? "自动人机器人" : "终结虫族";
        }

        public static string GetObjectiveName(MissionFaction faction)
        {
            return faction == MissionFaction.Automatons ? "机器人制造机" : "虫巢";
        }

        public static string GetArmorName(ArmorClass armor)
        {
            switch (armor)
            {
                case ArmorClass.Heavy:
                    return "重甲";
                case ArmorClass.Medium:
                    return "中甲";
                default:
                    return "轻甲";
            }
        }

        public static float GetArmorDamageMultiplier(
            ArmorClass penetration,
            ArmorClass targetArmor)
        {
            int difference = (int)penetration - (int)targetArmor;
            if (difference >= 0)
            {
                return 1f;
            }

            if (difference == -1)
            {
                return 0.46f;
            }

            return 0.16f;
        }

        public static readonly WeaponType[] PrimaryWeapons =
        {
            WeaponType.PrimaryLiberator,
            WeaponType.PrimaryPunisher,
            WeaponType.PrimaryDiligence,
            WeaponType.PrimaryScorcher
        };

        public static readonly WeaponType[] SecondaryWeapons =
        {
            WeaponType.SecondaryPeacemaker,
            WeaponType.SecondaryRedeemer,
            WeaponType.SecondarySenator,
            WeaponType.SecondaryVerdict
        };

        public static readonly WeaponType[] TacticalWeapons =
        {
            WeaponType.TacticalMachineGun,
            WeaponType.TacticalLaserCannon,
            WeaponType.TacticalArcThrower,
            WeaponType.TacticalFlamethrower
        };

        public static WeaponType[] GetWeaponChoices(WeaponSlot slot)
        {
            switch (slot)
            {
                case WeaponSlot.Secondary:
                    return SecondaryWeapons;
                case WeaponSlot.Tactical:
                    return TacticalWeapons;
                default:
                    return PrimaryWeapons;
            }
        }

        public static WeaponSlot GetWeaponSlot(WeaponType type)
        {
            int index = (int)type;
            if (index < 4)
            {
                return WeaponSlot.Primary;
            }
            return index < 8 ? WeaponSlot.Secondary : WeaponSlot.Tactical;
        }

        public static WeaponSpec GetWeapon(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.PrimaryPunisher:
                    return Weapon(
                        "SG-8 Punisher",
                        "PUNISHER",
                        "泵动霰弹枪。近距离爆发极高。",
                        false, 19f, 0.82f, 8, 56, 9, 0.072f, 72f, 2.3f, 0.075f, 1f,
                        ArmorClass.Light, new Color(1f, 0.62f, 0.12f));
                case WeaponType.PrimaryDiligence:
                    return Weapon(
                        "R-63 Diligence",
                        "DILIGENCE",
                        "半自动精确步枪。单发伤害高，适合远距离点杀。",
                        false, 120f, 0.42f, 10, 90, 1, 0.004f, 185f, 2.45f, 0.036f, 0.97f,
                        ArmorClass.Medium, new Color(0.35f, 0.75f, 1f));
                case WeaponType.PrimaryScorcher:
                    return Weapon(
                        "PLAS-1 Scorcher",
                        "SCORCHER",
                        "爆炸等离子步枪。中距离单发威力强。",
                        false, 78f, 0.48f, 15, 120, 1, 0.012f, 115f, 2.25f, 0.04f, 0.95f,
                        ArmorClass.Medium, new Color(1f, 0.38f, 0.08f));
                case WeaponType.SecondaryPeacemaker:
                    return Weapon(
                        "P-2 Peacemaker",
                        "PEACEMAKER",
                        "可靠的中型手枪，弹匣容量较大。",
                        false, 34f, 0.28f, 12, 72, 1, 0.018f, 85f, 1.6f, 0.018f, 1f,
                        ArmorClass.Light, new Color(0.72f, 0.78f, 0.72f));
                case WeaponType.SecondaryRedeemer:
                    return Weapon(
                        "P-19 Redeemer",
                        "REDEEMER",
                        "全自动副武器，爆发射速高。",
                        true, 22f, 0.075f, 31, 248, 1, 0.035f, 70f, 1.9f, 0.014f, 1f,
                        ArmorClass.Light, new Color(0.35f, 0.9f, 0.55f));
                case WeaponType.SecondarySenator:
                    return Weapon(
                        "P-4 Senator",
                        "SENATOR",
                        "高威力左轮手枪，具有重甲穿透。",
                        false, 92f, 0.52f, 6, 42, 1, 0.009f, 120f, 2.7f, 0.05f, 0.98f,
                        ArmorClass.Heavy, new Color(0.95f, 0.7f, 0.22f));
                case WeaponType.SecondaryVerdict:
                    return Weapon(
                        "P-113 Verdict",
                        "VERDICT",
                        "中甲穿透的半自动手枪。",
                        false, 55f, 0.18f, 10, 80, 1, 0.014f, 100f, 2f, 0.025f, 1f,
                        ArmorClass.Medium, new Color(0.62f, 0.58f, 0.9f));
                case WeaponType.TacticalMachineGun:
                    return Weapon(
                        "MG-43 Machine Gun",
                        "MACHINE GUN",
                        "高容量轻机枪，持续火力极强。",
                        true, 52f, 0.09f, 100, 300, 1, 0.028f, 145f, 4.2f, 0.027f, 0.82f,
                        ArmorClass.Medium, new Color(0.92f, 0.28f, 0.13f));
                case WeaponType.TacticalLaserCannon:
                    return Weapon(
                        "LAS-98 Laser Cannon",
                        "LASER CANNON",
                        "高精度重甲穿透激光武器。",
                        true, 62f, 0.13f, 80, 240, 1, 0.001f, 210f, 3.8f, 0.012f, 0.86f,
                        ArmorClass.Heavy, new Color(1f, 0.22f, 0.12f));
                case WeaponType.TacticalArcThrower:
                    return Weapon(
                        "ARC-3 Arc Thrower",
                        "ARC THROWER",
                        "近距离电击武器，对重甲有效。",
                        true, 105f, 0.72f, 20, 80, 1, 0.005f, 55f, 3.4f, 0.02f, 0.9f,
                        ArmorClass.Heavy, new Color(0.25f, 0.82f, 1f));
                case WeaponType.TacticalFlamethrower:
                    return Weapon(
                        "FLAM-40 Flamethrower",
                        "FLAMETHROWER",
                        "短距离持续喷射，能够快速清理虫群。",
                        true, 14f, 0.11f, 100, 250, 4, 0.115f, 28f, 4.5f, 0.012f, 0.78f,
                        ArmorClass.Medium, new Color(1f, 0.45f, 0.04f));
                default:
                    return Weapon(
                        "AR-23 Liberator",
                        "LIBERATOR",
                        "全自动突击步枪。弹道稳定，适合中距离。",
                        true, 34f, 0.105f, 45, 270, 1, 0.018f, 125f, 1.85f, 0.018f, 1f,
                        ArmorClass.Light, new Color(0.92f, 0.74f, 0.18f));
            }
        }

        private static WeaponSpec Weapon(
            string name,
            string shortName,
            string description,
            bool automatic,
            float damage,
            float fireInterval,
            int magazineSize,
            int reserveAmmo,
            int pelletCount,
            float spread,
            float range,
            float reloadTime,
            float recoil,
            float moveSpeedMultiplier,
            ArmorClass penetration,
            Color accent)
        {
            return new WeaponSpec
            {
                Name = name,
                ShortName = shortName,
                Description = description,
                Automatic = automatic,
                Damage = damage,
                FireInterval = fireInterval,
                MagazineSize = magazineSize,
                ReserveAmmo = reserveAmmo,
                PelletCount = pelletCount,
                Spread = spread,
                Range = range,
                ReloadTime = reloadTime,
                Recoil = recoil,
                MoveSpeedMultiplier = moveSpeedMultiplier,
                Penetration = penetration,
                Accent = accent
            };
        }

        public static DifficultySpec GetDifficulty(int level)
        {
            switch (Mathf.Clamp(level, 1, 5))
            {
                case 2:
                    return new DifficultySpec
                    {
                        Level = 2,
                        Name = "难度 2",
                        CodeName = "HELLDIVER",
                        Description = "三个目标，巡逻队更密集，重型敌人开始出现。",
                        ObjectiveCount = 3,
                        MaxAlive = 16,
                        WaveBudget = 11,
                        EnemyHealthMultiplier = 1f,
                        EnemyDamageMultiplier = 1f,
                        SpawnInterval = 10f,
                        ExtractionCountdown = 30f,
                        Accent = new Color(1f, 0.65f, 0.12f)
                    };

                case 3:
                    return new DifficultySpec
                    {
                        Level = 3,
                        Name = "难度 3",
                        CodeName = "SUICIDE MISSION",
                        Description = "四个目标，精英单位增多，撤离阶段持续高压。",
                        ObjectiveCount = 4,
                        MaxAlive = 24,
                        WaveBudget = 17,
                        EnemyHealthMultiplier = 1.25f,
                        EnemyDamageMultiplier = 1.3f,
                        SpawnInterval = 7.5f,
                        ExtractionCountdown = 42f,
                        Accent = new Color(0.95f, 0.2f, 0.12f)
                    };

                case 4:
                    return new DifficultySpec
                    {
                        Level = 4,
                        Name = "难度 4",
                        CodeName = "IMPOSSIBLE",
                        Description = "五个目标。重装编队和大批精英同时投入战场。",
                        ObjectiveCount = 5,
                        MaxAlive = 30,
                        WaveBudget = 24,
                        EnemyHealthMultiplier = 1.55f,
                        EnemyDamageMultiplier = 1.5f,
                        SpawnInterval = 6.2f,
                        ExtractionCountdown = 52f,
                        Accent = new Color(0.94f, 0.12f, 0.3f)
                    };

                case 5:
                    return new DifficultySpec
                    {
                        Level = 5,
                        Name = "难度 5",
                        CodeName = "HELLDIVE",
                        Description = "五个目标，最高敌人强度与刷新频率。只建议带满弹药。",
                        ObjectiveCount = 5,
                        MaxAlive = 38,
                        WaveBudget = 32,
                        EnemyHealthMultiplier = 1.9f,
                        EnemyDamageMultiplier = 1.75f,
                        SpawnInterval = 5f,
                        ExtractionCountdown = 65f,
                        Accent = new Color(0.8f, 0.08f, 0.55f)
                    };

                default:
                    return new DifficultySpec
                    {
                        Level = 1,
                        Name = "难度 1",
                        CodeName = "CADET",
                        Description = "两个目标，敌人规模较小，适合熟悉第三人称操作。",
                        ObjectiveCount = 2,
                        MaxAlive = 10,
                        WaveBudget = 6,
                        EnemyHealthMultiplier = 0.85f,
                        EnemyDamageMultiplier = 0.75f,
                        SpawnInterval = 12f,
                        ExtractionCountdown = 20f,
                        Accent = new Color(0.55f, 0.88f, 0.42f)
                    };
            }
        }
    }
}
