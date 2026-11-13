using UnityEngine;

namespace MiniHelldivers
{
    public enum ReconRouteKind { Direct, Covered, Sabotage }

    public sealed class FieldReconSite : MonoBehaviour
    {
        public NestObjective Source { get; private set; }
        public Vector3 SourcePosition { get; private set; }
        public int Ordinal { get; private set; }
        public bool Revealed { get; private set; }
        public bool Sabotaged { get; private set; }
        public float ScanProgress { get; private set; }
        public float InteractionProgress { get; private set; }
        public Vector3 Position { get { return transform.position; } }
        public string Title { get { return (organic ? "虫巢 " : "工厂 ") + (Ordinal+1); } }
        public string NodeName { get { return organic ? "信息素节点" : "供电节点"; } }
        public string Weakness { get { return organic ? "巢口：使用爆炸物；甲壳下方为薄弱区。" : "装配出口：使用爆炸物；切断供电可降低周边守卫侦察效率。"; } }
        public string Prompt { get { return "按住 " + GameSettings.Hint(GameAction.Interact) + (Revealed ? " · 破坏"+NodeName+"（6秒，停止本据点增援）" : " · 读取"+Title+"情报（2秒）"); } }
        private FieldExpedition owner;
        private bool organic;
        private Renderer signal;
        internal static FieldReconSite Create(Transform parent, FieldExpedition expedition, NestObjective source, Vector3 point)
        {
            var root = new GameObject("Recon and sabotage node " + source.Ordinal); root.transform.SetParent(parent,false); root.transform.position = point;
            var site = root.AddComponent<FieldReconSite>(); site.owner = expedition; site.Source = source;
            site.Ordinal = source.Ordinal; site.SourcePosition = source.Position; site.organic = source.Faction == MissionFaction.Terminids;
            FieldEquipmentVisual.Build(root.transform,site.organic ? "EggClutch" : "Generator",1.7f);
            FieldEquipmentVisual.Lamp(root.transform,new Color(.9f,.52f,.18f),1f);
            site.signal = root.GetComponentInChildren<Renderer>(); return site;
        }
        internal void TickScan(float dt, bool scanning)
        {
            if (Revealed || Source == null || Source.IsDestroyed) return;
            ScanProgress = scanning ? Mathf.Clamp01(ScanProgress+dt/2.5f) : Mathf.Max(0,ScanProgress-dt*.4f);
            if (ScanProgress >= 1f) Reveal();
        }
        internal void Reveal()
        {
            if (Revealed) return;
            Revealed = true; ScanProgress = 1f;
            owner.Show(Title+" 已侦察 · 按 "+GameSettings.Hint(GameAction.Map)+" 查看巡逻、弱点和可选路线");
            owner.SelectRecon(this,ReconRouteKind.Direct);
        }
        internal bool TickInteraction(PlayerController player, float dt, bool selected)
        {
            if (Sabotaged || Source == null || Source.IsDestroyed || !owner.CanAct || dt <= 0) return false;
            bool near = (player.transform.position-Position).sqrMagnitude <= 3.8f*3.8f;
            float duration = Revealed ? 6f : 2f;
            InteractionProgress = near && selected ? Mathf.Clamp01(InteractionProgress+dt/duration) : Mathf.Max(0,InteractionProgress-dt*.3f);
            if (InteractionProgress >= 1f)
            {
                InteractionProgress = 0f;
                if (!Revealed) Reveal(); else Sabotage();
            }
            return near && !Sabotaged;
        }
        internal void Sabotage()
        {
            if (Sabotaged || Source == null || Source.IsDestroyed) return;
            Sabotaged = true; Revealed = true; Source.DisableSpawn();
            if (signal != null) signal.sharedMaterial = RuntimeAssets.GetMaterial("sabotage_complete",new Color(.14f,.22f,.2f),.1f,.2f);
            owner.Context.Spawner?.GrantRecovery(12f);
            owner.AddPickup(Position+Vector3.right*3f,organic ? new FieldResources(0,3,1,1) : new FieldResources(3,0,1,1),false);
            owner.Show(NodeName+"已破坏 · 本据点停止增援，55米内守卫侦察变慢；主目标仍需摧毁");
        }
    }
}
