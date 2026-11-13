using UnityEngine;

namespace MiniHelldivers
{
    public enum GameState
    {
        MainMenu,
        LoadoutMenu,
        DeploymentMap,
        Playing,
        Paused,
        Victory,
        Defeat,
        Deploying,
        MissionSelection,
        Evacuated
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
        TacticalFlamethrower,
        TacticalRailgun,
        TacticalAutocannon,
        TacticalGrenadeLauncher,
        TacticalAntiMaterielRifle,
        TacticalHeavyMachineGun,
        TacticalRecoillessRifle,
        TacticalCommando,
        PrimaryBreaker,
        PrimarySlugger,
        PrimaryAdjudicator,
        PrimarySickle,
        PrimaryEruptor,
        TacticalStalwart,
        TacticalExpendableAT,
        TacticalSpear,
        TacticalQuasar,
        TacticalAirburstLauncher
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
        ExtractionBeacon,
        Eagle500Kg,
        EagleStrafingRun,
        EagleNapalm,
        OrbitalPrecision,
        OrbitalBarrage,
        EagleClusterBomb,
        EagleRocketPods,
        OrbitalAirburst,
        OrbitalGasStrike,
        OrbitalWalkingBarrage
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
        Hulk,
        HiveGuard,
        BroodCommander,
        Stalker,
        Shrieker,
        RocketTrooper,
        RocketDevastator,
        AnnihilatorTank,
        Gunship,
        PheromoneCaller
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
        ExtractionReady,
        FieldOperations
    }

    public enum MissionType { Demolition, DataRecovery, UplinkDefense, SampleRecovery, DroneEscort, FrontierOperation }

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
        public float EnemyAttackCooldownMultiplier;
        public float RangedAccuracy;
        public Color Accent;
    }

    public static class GameContent
    {
        public static MissionFaction GetEnemyFaction(EnemyKind kind)
        {
            return (kind <= EnemyKind.Titan || kind == EnemyKind.HiveGuard
                || kind == EnemyKind.BroodCommander || kind == EnemyKind.Stalker
                || kind == EnemyKind.Shrieker || kind == EnemyKind.PheromoneCaller) ? MissionFaction.Terminids : MissionFaction.Automatons;
        }

        public static EnemyKind GetEnemyModelKind(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.HiveGuard: return EnemyKind.Warrior;
                case EnemyKind.PheromoneCaller: return EnemyKind.BileSpewer;
                case EnemyKind.BroodCommander: return EnemyKind.Warrior;
                case EnemyKind.Stalker: return EnemyKind.Hunter;
                case EnemyKind.Shrieker: return EnemyKind.Hunter;
                case EnemyKind.RocketTrooper: return EnemyKind.Trooper;
                case EnemyKind.RocketDevastator: return EnemyKind.Devastator;
                default: return kind;
            }
        }

        public static KeyCode[] GetTacticalSequence(WeaponType type)
        {
            // W/A/S/D map to up/left/down/right. Prefixes may be shared.
            string code;
            switch (type)
            {
                case WeaponType.TacticalLaserCannon: code = "SASWA"; break;
                case WeaponType.TacticalArcThrower: code = "SDSWAA"; break;
                case WeaponType.TacticalFlamethrower: code = "SAWSW"; break;
                case WeaponType.TacticalRailgun: code = "SDSAWD"; break;
                case WeaponType.TacticalAutocannon: code = "SASWWD"; break;
                case WeaponType.TacticalGrenadeLauncher: code = "SAWAS"; break;
                case WeaponType.TacticalAntiMaterielRifle: code = "SADWS"; break;
                case WeaponType.TacticalHeavyMachineGun: code = "SAWSSD"; break;
                case WeaponType.TacticalRecoillessRifle: code = "SADDA"; break;
                case WeaponType.TacticalCommando: code = "SASDS"; break;
                case WeaponType.TacticalStalwart: code = "SAWWA"; break;
                case WeaponType.TacticalExpendableAT: code = "SSAWD"; break;
                case WeaponType.TacticalSpear: code = "SSWSS"; break;
                case WeaponType.TacticalQuasar: code = "SSWAD"; break;
                case WeaponType.TacticalAirburstLauncher: code = "SWWAD"; break;
                default: code = "SAWSD"; break;
            }
            KeyCode[] keys = new KeyCode[code.Length];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = code[i] == 'W' ? KeyCode.UpArrow : code[i] == 'S'
                    ? KeyCode.DownArrow : code[i] == 'A' ? KeyCode.LeftArrow : KeyCode.RightArrow;
            return keys;
        }

        public static string GetTacticalSequenceDisplay(WeaponType type)
        {
            KeyCode[] keys = GetTacticalSequence(type);
            string result = "";
            foreach (KeyCode key in keys)
                result += (result.Length > 0 ? " " : "") + (key == KeyCode.UpArrow ? "W"
                    : key == KeyCode.DownArrow ? "S" : key == KeyCode.LeftArrow ? "A" : "D");
            return result;
        }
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
            WeaponType.PrimaryScorcher,
            WeaponType.PrimaryBreaker, WeaponType.PrimarySlugger, WeaponType.PrimaryAdjudicator,
            WeaponType.PrimarySickle, WeaponType.PrimaryEruptor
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
            WeaponType.TacticalFlamethrower,
            WeaponType.TacticalRailgun,
            WeaponType.TacticalAutocannon,
            WeaponType.TacticalGrenadeLauncher,
            WeaponType.TacticalAntiMaterielRifle,
            WeaponType.TacticalHeavyMachineGun,
            WeaponType.TacticalRecoillessRifle,
            WeaponType.TacticalCommando,
            WeaponType.TacticalStalwart, WeaponType.TacticalExpendableAT, WeaponType.TacticalSpear,
            WeaponType.TacticalQuasar, WeaponType.TacticalAirburstLauncher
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
            if(type>=WeaponType.PrimaryBreaker && type<=WeaponType.PrimaryEruptor)return WeaponSlot.Primary;
            int index = (int)type;
            if (index < 4)
            {
                return WeaponSlot.Primary;
            }
            return index < 8 ? WeaponSlot.Secondary : WeaponSlot.Tactical;
        }

        public static WeaponSpec GetWeapon(WeaponType type)
        {
            WeaponSpec expanded;
            if(ArsenalExpansion.TryGet(type,out expanded))return expanded;
            switch (type)
            {
                case WeaponType.TacticalHeavyMachineGun:
                    return Weapon("MG-206 Heavy Machine Gun", "HEAVY MACHINE GUN", "重机枪，中甲穿透，后坐较高。", true,
                        95f,.12f,75,225,1,.028f,175f,5f,.066f,.76f,ArmorClass.Medium,new Color(.82f,.45f,.18f));
                case WeaponType.TacticalRecoillessRifle:
                    return Weapon("GR-8 Recoilless Rifle", "RECOILLESS RIFLE", "重甲反坦克火箭，爆炸可摧毁巢穴。", false,
                        900f,1.2f,1,6,1,.003f,260f,4.8f,.038f,.8f,ArmorClass.Heavy,new Color(.75f,.72f,.35f));
                case WeaponType.TacticalCommando:
                    return Weapon("MLS-4X Commando", "COMMANDO", "四发反装甲火箭，可拆巢和工厂。", false,
                        480f,.8f,4,12,1,.005f,220f,4.2f,.026f,.88f,ArmorClass.Heavy,new Color(.5f,.73f,.48f));
                case WeaponType.TacticalRailgun:
                    return Weapon("RS-422 Railgun", "RAILGUN", "单发重甲穿透，射击后重新装填。", false,
                        560f, 1.1f, 1, 24, 1, 0.003f, 220f, 1.75f, 0.04f, 0.91f,
                        ArmorClass.Heavy, new Color(0.42f, 0.82f, 1f));
                case WeaponType.TacticalAutocannon:
                    return Weapon("AC-8 Autocannon", "AUTOCANNON", "中甲穿透爆炸炮弹，对集群和装甲有效。", false,
                        170f, 0.6f, 10, 80, 1, 0.009f, 190f, 3.6f, 0.064f, 0.82f,
                        ArmorClass.Medium, new Color(0.88f, 0.68f, 0.22f));
                case WeaponType.TacticalGrenadeLauncher:
                    return Weapon("GL-21 Grenade Launcher", "GRENADE LAUNCHER", "榴弹沿抛物线飞行并爆炸，适合清理集群。", true,
                        95f, 0.48f, 10, 60, 1, 0.019f, 85f, 3f, 0.029f, 0.91f,
                        ArmorClass.Medium, new Color(0.65f, 0.78f, 0.3f));
                case WeaponType.TacticalAntiMaterielRifle:
                    return Weapon("APW-1 Anti-Materiel Rifle", "ANTI-MATERIEL", "远距离精确点杀，蹲伏或匍匐可进一步降低后坐。", false,
                        290f, 0.72f, 7, 49, 1, 0.0035f, 240f, 2.8f, 0.045f, 0.91f,
                        ArmorClass.Medium, new Color(0.56f, 0.67f, 0.62f));
                case WeaponType.PrimaryPunisher:
                    return Weapon(
                        "SG-8 Punisher",
                        "PUNISHER",
                        "近距离爆发极高，远距离伤害明显衰减。",
                        false, 19f, 0.82f, 8, 56, 9, 0.072f, 72f, 2.3f, 0.075f, 1f,
                        ArmorClass.Light, new Color(1f, 0.62f, 0.12f));
                case WeaponType.PrimaryDiligence:
                    return Weapon(
                        "R-63 Diligence",
                        "DILIGENCE",
                        "半自动精确步枪。单发伤害高，适合远距离点杀。",
                        false, 120f, 0.42f, 10, 90, 1, 0.004f, 185f, 2.45f, 0.030f, 0.97f,
                        ArmorClass.Medium, new Color(0.35f, 0.75f, 1f));
                case WeaponType.PrimaryScorcher:
                    return Weapon(
                        "PLAS-1 Scorcher",
                        "SCORCHER",
                        "爆炸等离子步枪。中距离单发威力强。",
                        false, 78f, 0.48f, 15, 120, 1, 0.012f, 115f, 2.25f, 0.032f, 0.95f,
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
                        true, 52f, 0.09f, 100, 300, 1, 0.028f, 145f, 4.2f, 0.052f, 0.82f,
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
                        true, 34f, 0.105f, 45, 270, 1, 0.018f, 125f, 1.85f, 0.021f, 1f,
                        ArmorClass.Light, new Color(0.92f, 0.74f, 0.18f));
            }
        }

        public static string GetRecoilDisplay(WeaponType type)
        {
            WeaponSpec spec = GetWeapon(type);
            string rating = spec.Recoil >= 0.06f ? "\u5f88\u9ad8"
                : spec.Recoil >= 0.045f ? "\u9ad8" : spec.Recoil >= 0.028f ? "\u4e2d"
                : spec.Recoil >= 0.018f ? "\u4f4e" : "\u5f88\u4f4e";
            return "\u540e\u5750\u529b\uff1a" + rating;
        }

        public static float GetRecoilBarValue(WeaponType type)
        {
            // Use the same scale for every weapon so selection cards can be compared directly.
            return Mathf.Clamp01(GetWeapon(type).Recoil / 0.075f);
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
                        Description = "四个目标，巡逻队更密集，重型敌人开始出现。",
                        ObjectiveCount = 4,
                        MaxAlive = 14,
                        WaveBudget = 8,
                        EnemyHealthMultiplier = 1f,
                        EnemyDamageMultiplier = 1f,
                        SpawnInterval = 22f,
                        ExtractionCountdown = 30f,
                        EnemyAttackCooldownMultiplier = 2.25f,
                        RangedAccuracy = 0.13f,
                        Accent = new Color(1f, 0.65f, 0.12f)
                    };

                case 3:
                    return new DifficultySpec
                    {
                        Level = 3,
                        Name = "难度 3",
                        CodeName = "SUICIDE MISSION",
                        Description = "五个目标，精英单位增多，撤离阶段持续高压。",
                        ObjectiveCount = 5,
                        MaxAlive = 20,
                        WaveBudget = 12,
                        EnemyHealthMultiplier = 1.25f,
                        EnemyDamageMultiplier = 1.3f,
                        SpawnInterval = 20f,
                        ExtractionCountdown = 42f,
                        EnemyAttackCooldownMultiplier = 2.15f,
                        RangedAccuracy = 0.15f,
                        Accent = new Color(0.95f, 0.2f, 0.12f)
                    };

                case 4:
                    return new DifficultySpec
                    {
                        Level = 4,
                        Name = "难度 4",
                        CodeName = "IMPOSSIBLE",
                        Description = "六个目标。重装编队和大批精英同时投入战场。",
                        ObjectiveCount = 6,
                        MaxAlive = 26,
                        WaveBudget = 16,
                        EnemyHealthMultiplier = 1.55f,
                        EnemyDamageMultiplier = 1.5f,
                        SpawnInterval = 18f,
                        ExtractionCountdown = 52f,
                        EnemyAttackCooldownMultiplier = 2.05f,
                        RangedAccuracy = 0.17f,
                        Accent = new Color(0.94f, 0.12f, 0.3f)
                    };

                case 5:
                    return new DifficultySpec
                    {
                        Level = 5,
                        Name = "难度 5",
                        CodeName = "HELLDIVE",
                        Description = "七个目标，最高敌人强度与刷新频率。只建议带满弹药。",
                        ObjectiveCount = 7,
                        MaxAlive = 32,
                        WaveBudget = 20,
                        EnemyHealthMultiplier = 1.9f,
                        EnemyDamageMultiplier = 1.75f,
                        SpawnInterval = 16f,
                        ExtractionCountdown = 65f,
                        EnemyAttackCooldownMultiplier = 1.95f,
                        RangedAccuracy = 0.19f,
                        Accent = new Color(0.8f, 0.08f, 0.55f)
                    };

                default:
                    return new DifficultySpec
                    {
                        Level = 1,
                        Name = "难度 1",
                        CodeName = "CADET",
                        Description = "三个目标，敌人规模较小，适合熟悉第三人称操作。",
                        ObjectiveCount = 3,
                        MaxAlive = 10,
                        WaveBudget = 6,
                        EnemyHealthMultiplier = 0.85f,
                        EnemyDamageMultiplier = 0.75f,
                        SpawnInterval = 25f,
                        ExtractionCountdown = 20f,
                        EnemyAttackCooldownMultiplier = 2.4f,
                        RangedAccuracy = 0.11f,
                        Accent = new Color(0.55f, 0.88f, 0.42f)
                    };
            }
        }
    }
}
