using UnityEngine;

namespace MiniHelldivers
{
    public static class SupportCatalog
    {
        public static readonly StratagemType[] Offensive = { StratagemType.EagleAirstrike, StratagemType.Eagle500Kg,
            StratagemType.EagleStrafingRun, StratagemType.EagleNapalm, StratagemType.OrbitalPrecision, StratagemType.OrbitalBarrage,
            StratagemType.EagleClusterBomb,StratagemType.EagleRocketPods,StratagemType.OrbitalAirburst,
            StratagemType.OrbitalGasStrike,StratagemType.OrbitalWalkingBarrage };
        public static string Name(StratagemType type)
        {
            switch(type)
            {
                case StratagemType.EagleClusterBomb:return "飞鹰集束轰炸";
                case StratagemType.EagleRocketPods:return "飞鹰 110 mm 火箭巢";
                case StratagemType.OrbitalAirburst:return "轨道空爆打击";
                case StratagemType.OrbitalGasStrike:return "轨道毒气打击";
                case StratagemType.OrbitalWalkingBarrage:return "轨道步进弹幕";
                case StratagemType.Eagle500Kg: return "飞鹰 500 kg 炸弹";
                case StratagemType.EagleStrafingRun: return "飞鹰机炮扫射";
                case StratagemType.EagleNapalm: return "飞鹰凝固汽油空袭";
                case StratagemType.OrbitalPrecision: return "轨道精准打击";
                case StratagemType.OrbitalBarrage: return "轨道火力网";
                case StratagemType.SupplyPod: return "补给仓";
                case StratagemType.TacticalWeapon: return "支援武器 [3]";
                case StratagemType.ExtractionBeacon: return "撤离信标";
                default: return "飞鹰空袭";
            }
        }
        public static string Description(StratagemType type)
        {
            switch(type)
            {
                case StratagemType.EagleClusterBomb:return "横向 21 枚小型炸弹，覆盖宽、清群强，靠近巢口可破坏据点。";
                case StratagemType.EagleRocketPods:return "搜索信标 25 米内最大重甲目标，三发集中反装甲火箭；无目标则命中信标。";
                case StratagemType.OrbitalAirburst:return "三轮空爆破片覆盖 20 米区域，分批压制轻中甲，注意撤离。";
                case StratagemType.OrbitalGasStrike:return "炮弹直接命中可破坏据点，留下 14 米持续毒气区 22 秒。";
                case StratagemType.OrbitalWalkingBarrage:return "沿投掷方向逐段推进的五轮重炮，每轮三发，适合清理据点纵深。";
                case StratagemType.Eagle500Kg: return "单枚重型炸弹，18 米爆炸，可拆巢。";
                case StratagemType.EagleStrafingRun: return "直线机炮扫射，适合清理虫群与巢口。";
                case StratagemType.EagleNapalm: return "横向投弹，留下持续燃烧区域。";
                case StratagemType.OrbitalPrecision: return "单点重甲打击，适合巢穴与工厂。";
                case StratagemType.OrbitalBarrage: return "30 米区域多轮炮击，注意保持距离。";
                default: return "横向连续投弹，摧毁巢穴和装甲。";
            }
        }
        public static KeyCode[] Sequence(StratagemType type)
        {
            string code=type==StratagemType.Eagle500Kg ? "WDSSW" : type==StratagemType.EagleStrafingRun ? "WDDWA"
                : type==StratagemType.EagleNapalm ? "WDSSA" : type==StratagemType.OrbitalPrecision ? "DDWAD"
                : type==StratagemType.OrbitalBarrage ? "DSWAA" : "WDSSS";
            switch(type)
            {
                case StratagemType.EagleClusterBomb:code="WDSSD";break;
                case StratagemType.EagleRocketPods:code="WADWA";break;
                case StratagemType.OrbitalAirburst:code="DDDWA";break;
                case StratagemType.OrbitalGasStrike:code="DDSWD";break;
                case StratagemType.OrbitalWalkingBarrage:code="DSDSDS";break;
            }
            var keys=new KeyCode[code.Length];
            for(int i=0;i<keys.Length;i++) keys[i]=code[i]=='W' ? KeyCode.UpArrow : code[i]=='S' ? KeyCode.DownArrow
                : code[i]=='A' ? KeyCode.LeftArrow : KeyCode.RightArrow;
            return keys;
        }
        public static float Cooldown(StratagemType type) {return type==StratagemType.OrbitalWalkingBarrage ? 90f
            : type==StratagemType.EagleRocketPods ? 48f : type==StratagemType.OrbitalGasStrike ? 55f
            : type==StratagemType.OrbitalAirburst ? 50f : type==StratagemType.EagleClusterBomb ? 42f : type==StratagemType.Eagle500Kg ? 65f
            : type==StratagemType.OrbitalBarrage ? 80f : type==StratagemType.OrbitalPrecision ? 38f : 30f;}
    }
}
