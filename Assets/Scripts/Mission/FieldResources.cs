using System;
using UnityEngine;

namespace MiniHelldivers
{
    [Serializable]
    public struct FieldResources
    {
        public int Alloy, Chitin, Cores, Samples;
        public FieldResources(int alloy, int chitin, int cores, int samples = 0)
        { Alloy = alloy; Chitin = chitin; Cores = cores; Samples = samples; }
        public int Count { get { return Alloy + Chitin + Cores + Samples; } }
        public bool IsEmpty { get { return Count == 0; } }
        public string Summary { get { return "合金 " + Alloy + "  甲壳 " + Chitin + "  核心 " + Cores + "  样本 " + Samples; } }
        public bool Covers(FieldResources cost)
        { return Alloy >= cost.Alloy && Chitin >= cost.Chitin && Cores >= cost.Cores && Samples >= cost.Samples; }
        public FieldResources Clean()
        { return new FieldResources(Mathf.Clamp(Alloy, 0, 999999), Mathf.Clamp(Chitin, 0, 999999), Mathf.Clamp(Cores, 0, 999999), Mathf.Clamp(Samples, 0, 999999)); }
        public FieldResources Fraction(float fraction, bool roundUp = false)
        {
            fraction = Mathf.Clamp01(fraction);
            return new FieldResources(Part(Alloy, fraction, roundUp), Part(Chitin, fraction, roundUp),
                Part(Cores, fraction, roundUp), Part(Samples, fraction, roundUp));
        }
        private static int Part(int value, float fraction, bool ceil)
        { return ceil ? Mathf.CeilToInt(value * fraction) : Mathf.FloorToInt(value * fraction); }
        public static FieldResources operator +(FieldResources a, FieldResources b)
        { return new FieldResources(a.Alloy+b.Alloy, a.Chitin+b.Chitin, a.Cores+b.Cores, a.Samples+b.Samples).Clean(); }
        public static FieldResources operator -(FieldResources a, FieldResources b)
        { return new FieldResources(a.Alloy-b.Alloy, a.Chitin-b.Chitin, a.Cores-b.Cores, a.Samples-b.Samples).Clean(); }
    }

    public enum FieldModule { Stabilizer, CarapaceLining, ScannerPack, QuickLoader }
    public static class FieldModuleCatalog
    {
        public static readonly FieldModule[] All = { FieldModule.Stabilizer, FieldModule.CarapaceLining, FieldModule.ScannerPack, FieldModule.QuickLoader };
        public static string Name(FieldModule type)
        { return type == FieldModule.Stabilizer ? "反冲稳定器" : type == FieldModule.CarapaceLining ? "甲壳衬层" : type == FieldModule.ScannerPack ? "侦察背包" : "快速装填组件"; }
        public static FieldResources Cost(FieldModule type)
        {
            switch (type)
            {
                case FieldModule.Stabilizer: return new FieldResources(4, 0, 1);
                case FieldModule.CarapaceLining: return new FieldResources(0, 4, 1);
                case FieldModule.ScannerPack: return new FieldResources(2, 0, 2);
                default: return new FieldResources(3, 2, 0);
            }
        }
        public static string Effect(FieldModule type)
        {
            switch (type)
            {
                case FieldModule.Stabilizer: return "所有枪械后坐力降低 22%；换弹耗时增加 12%。";
                case FieldModule.CarapaceLining: return "直接受击伤害降低 15%；奔跑体力消耗增加 12%。不保护溺水或坠落。";
                case FieldModule.ScannerPack: return "小地图侦测半径增加 20 米；移动速度降低 5%。";
                default: return "换弹耗时降低 20%；开火后坐力增加 10%。";
            }
        }
    }

    [Serializable]
    public sealed class ExpeditionArchive
    {
        internal const string PreferenceKey = "MiniHelldivers.Expedition.Archive.v1";
        public FieldResources Materials;
        public int CompletedRuns, EvacuatedRuns;
        public string LastSettlement;
        public static ExpeditionArchive Load()
        {
            try
            {
                var result = JsonUtility.FromJson<ExpeditionArchive>(PlayerPrefs.GetString(PreferenceKey, "{}")) ?? new ExpeditionArchive();
                result.Materials = result.Materials.Clean();
                result.CompletedRuns = Mathf.Max(0, result.CompletedRuns); result.EvacuatedRuns = Mathf.Max(0, result.EvacuatedRuns);
                return result;
            }
            catch (ArgumentException) { return new ExpeditionArchive(); }
        }
        internal static bool Deposit(string mission, FieldResources materials, bool completed)
        {
            var archive = Load(); if (archive.LastSettlement == mission) return false;
            archive.Materials += materials;
            if (completed) archive.CompletedRuns++; else archive.EvacuatedRuns++;
            archive.LastSettlement = mission;
            PlayerPrefs.SetString(PreferenceKey, JsonUtility.ToJson(archive)); PlayerPrefs.Save();
            return true;
        }
    }
}
