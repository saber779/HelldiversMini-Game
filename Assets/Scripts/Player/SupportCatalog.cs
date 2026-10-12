using UnityEngine;

namespace MiniHelldivers
{
    public static class SupportCatalog
    {
        public static readonly StratagemType[] Offensive = { StratagemType.EagleAirstrike, StratagemType.Eagle500Kg,
            StratagemType.EagleStrafingRun, StratagemType.EagleNapalm, StratagemType.OrbitalPrecision, StratagemType.OrbitalBarrage };
        public static string Name(StratagemType type)
        {
            switch(type)
            {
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
            var keys=new KeyCode[code.Length];
            for(int i=0;i<keys.Length;i++) keys[i]=code[i]=='W' ? KeyCode.UpArrow : code[i]=='S' ? KeyCode.DownArrow
                : code[i]=='A' ? KeyCode.LeftArrow : KeyCode.RightArrow;
            return keys;
        }
        public static float Cooldown(StratagemType type) {return type==StratagemType.Eagle500Kg ? 65f
            : type==StratagemType.OrbitalBarrage ? 80f : type==StratagemType.OrbitalPrecision ? 38f : 30f;}
    }
}
