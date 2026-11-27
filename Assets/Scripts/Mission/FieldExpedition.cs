using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    // Materials, reconnaissance and modules survive a replacement player, and
    // are discarded only when this mission root is destroyed.
    [DisallowMultipleComponent]
    public sealed class FieldExpedition : MonoBehaviour
    {
        public const int Capacity = 80, PickupLimit = 24, DeathBagLimit = 6;
        public FieldResources Carried { get; private set; }
        public FieldResources Banked { get; private set; }
        public FieldResources LeftBehind { get; private set; }
        public bool Settled { get; private set; }
        public bool CompletedMain { get; private set; }
        public readonly List<ExpeditionPickup> Pickups = new List<ExpeditionPickup>();
        public readonly List<FieldWorkbench> Benches = new List<FieldWorkbench>();
        public readonly List<FieldReconSite> Sites = new List<FieldReconSite>();
        public readonly List<FieldModule> Modules = new List<FieldModule>(2);
        public FieldReconSite SelectedSite { get; private set; }
        public ReconRouteKind SelectedRoute { get; private set; }
        public ExpeditionRoutePlanner Routes { get; private set; }
        public FieldWorkbench OpenBench { get; private set; }
        public FieldReconSite ScanningSite { get; private set; }
        public float ScanProgress { get { return ScanningSite != null ? ScanningSite.ScanProgress : 0f; } }
        public bool CanAct { get { return context != null && context.Game.State == GameState.Playing && context.Player != null && context.Player.IsAlive && !Settled; } }
        public float RadarBonus { get { return Has(FieldModule.ScannerPack) ? 20f : 0f; } }
        public float DamageMultiplier { get { return Has(FieldModule.CarapaceLining) ? .85f : 1f; } }
        public float StaminaMultiplier { get { return Has(FieldModule.CarapaceLining) ? 1.12f : 1f; } }
        public float MovementMultiplier { get { return Has(FieldModule.ScannerPack) ? .95f : 1f; } }
        public float RecoilMultiplier { get { return (Has(FieldModule.Stabilizer) ? .78f : 1f) * (Has(FieldModule.QuickLoader) ? 1.1f : 1f); } }
        public float ReloadMultiplier { get { return (Has(FieldModule.Stabilizer) ? 1.12f : 1f) * (Has(FieldModule.QuickLoader) ? .8f : 1f); } }
        private MissionContext context;
        private readonly HashSet<int> rewardedSources = new HashSet<int>(), rewardedOperations = new HashSet<int>(), rewardedEvents = new HashSet<int>();
        private System.Random random;
        private string missionId;
        private float nextScanCheck;
        private readonly RaycastHit[] scanHits = new RaycastHit[32];
        private readonly Collider[] siteColliders = new Collider[32];
        private struct PendingSalvage { internal Vector3 Point; internal FieldResources Contents; }
        private readonly List<PendingSalvage> pendingSalvage = new List<PendingSalvage>(32);
        internal MissionContext Context { get { return context; } }

        internal void Initialize(MissionContext mission)
        {
            context = mission; missionId = Guid.NewGuid().ToString("N"); random = new System.Random(mission.SharedMapSeed.HasValue ? mission.SharedMapSeed.Value ^ 0x157ab2 : missionId.GetHashCode());
            Routes = new ExpeditionRoutePlanner(mission);
        }
        internal IEnumerable<object> PrepareSteps(Vector3? sharedLanding = null)
        {
            Vector3 landing = sharedLanding ?? context.Player.transform.position;
            for (int i = 0; i < context.Nests.Count; i++)
            {
                var source = context.Nests[i]; Vector3 from = landing-source.Position; from.y = 0;
                if (from.sqrMagnitude < 1f) from = Vector3.back;
                Vector3 desired = source.Position + from.normalized * 30f;
                if (FindSite(desired, out Vector3 site)) Sites.Add(FieldReconSite.Create(context.Root, this, source, site));
                yield return null;
            }
            for (int i = 0; i < 3; i++)
            {
                Vector3 desired = i == 0 ? landing + Vector3.right * 8f :
                    Vector3.Lerp(landing, context.Nests[Mathf.Min(i-1, context.Nests.Count-1)].Position, .55f);
                if (FindSite(desired, out Vector3 site))
                {
                    Benches.Add(FieldWorkbench.Create(context.Root, site));
                    AddPickup(site + Vector3.forward * 2.8f, new FieldResources(4,4,2,1), false);
                }
                yield return null;
            }
        }
        internal bool FindSite(Vector3 desired, out Vector3 result)
        {
            for (int i = 0; i < 64; i++)
            {
                float angle = i * 2.399963f, radius = i == 0 ? 0f : 2.4f * Mathf.Sqrt(i);
                Vector3 point = desired + new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle)) * radius;
                if (Mathf.Abs(point.x) > MissionBuilder.MapHalfExtent-8 || Mathf.Abs(point.z) > MissionBuilder.MapHalfExtent-8) continue;
                point.y = MissionBuilder.GetSurfaceHeight(context.Terrain,point.x,point.z);
                if (MissionBuilder.GetWaterDepthAtGround(point) > .02f) continue;
                bool clear = true;
                for (int side = 0; side < 4; side++)
                {
                    Vector3 edge = point + new Vector3(Mathf.Sin(side*Mathf.PI*.5f),0,Mathf.Cos(side*Mathf.PI*.5f)) * 1.2f;
                    edge.y = MissionBuilder.GetSurfaceHeight(context.Terrain,edge.x,edge.z);
                    if (Mathf.Abs(edge.y-point.y) > .65f || MissionBuilder.GetWaterDepthAtGround(edge) > .02f) { clear = false; break; }
                }
                if (!clear) continue;
                int count = Physics.OverlapBoxNonAlloc(point+Vector3.up*.9f,new Vector3(1.15f,.7f,1.15f),siteColliders,Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
                if (count >= siteColliders.Length) continue;
                for (int c = 0; c < count; c++)
                    if (!(siteColliders[c] is TerrainCollider) && siteColliders[c].GetComponentInParent<PlayerController>() == null
                        && siteColliders[c].GetComponentInParent<EnemyController>() == null && siteColliders[c].bounds.max.y > point.y+.3f)
                    { clear = false; break; }
                if (clear) { result = point; return true; }
            }
            result = Vector3.zero; return false;
        }
        internal void Tick(float dt)
        {
            if (!CanAct || dt <= 0f) return;
            if(SelectedSite!=null&&(SelectedSite.Source==null||SelectedSite.Source.IsDestroyed))
            {SelectedSite=null;Routes.Cancel("据点已清除 · 选择其他已侦察目标");}
            int processed = Mathf.Min(2,pendingSalvage.Count);
            for (int i=0;i<processed;i++) AddPickup(pendingSalvage[i].Point,pendingSalvage[i].Contents,false);
            if(processed>0)pendingSalvage.RemoveRange(0,processed);
            Routes.Tick();
            if (OpenBench != null && (context.Player.transform.position-OpenBench.Position).sqrMagnitude > 4.5f*4.5f) CloseWorkbench();
            if (Time.time >= nextScanCheck)
            {
                nextScanCheck = Time.time+.12f; ScanningSite = null;
                PlayerController player = context.Player;
                if (player.IsAiming && !player.Weapon.IsFiringRecently && OpenBench == null)
                {
                    Ray ray = player.GetAimRay(); float best = .987f;
                    foreach (var site in Sites)
                    {
                        if (site == null || site.Revealed || site.Source == null || site.Source.IsDestroyed) continue;
                        Vector3 target = site.Source.Position + Vector3.up * (context.Faction == MissionFaction.Automatons ? 3.5f : 1.6f);
                        Vector3 offset = target-ray.origin; float distance = offset.magnitude;
                        float dot = Vector3.Dot(ray.direction,offset.normalized);
                        if (distance > 140f || dot <= best || !ScanVisible(ray.origin,target,site)) continue;
                        best = dot; ScanningSite = site;
                    }
                }
            }
            foreach (var site in Sites) if (site != null) site.TickScan(dt,site == ScanningSite);
        }
        internal bool TickInteractions(PlayerController player, float dt, bool held, float nearer)
        {
            float best = Mathf.Min(3.8f,nearer); ExpeditionPickup selectedPickup = null; FieldReconSite selectedSite = null; FieldWorkbench selectedBench = null;
            bool available = !player.BlocksInput;
            foreach (var pickup in Pickups)
                if (pickup != null && !pickup.Collected && available)
                { float d=Vector3.Distance(player.transform.position,pickup.Position); if(d<best){best=d;selectedPickup=pickup;} }
            foreach (var site in Sites)
                if (site != null && !site.Sabotaged && site.Source != null && !site.Source.IsDestroyed && available)
                {float d=Vector3.Distance(player.transform.position,site.Position);if(d<best){best=d;selectedPickup=null;selectedSite=site;}}
            foreach (var bench in Benches)
                if (bench != null && available && !player.LanRemote)
                {float d=Vector3.Distance(player.transform.position,bench.Position);if(d<best){best=d;selectedPickup=null;selectedSite=null;selectedBench=bench;}}
            foreach (var pickup in Pickups) if(pickup!=null)pickup.Tick(this,player,dt,held&&pickup==selectedPickup);
            foreach (var site in Sites) if(site!=null)site.TickInteraction(player,dt,held&&site==selectedSite);
            if(selectedPickup!=null&&!selectedPickup.Collected)context.Game.Hud?.SetInteraction("按住 "+GameSettings.Hint(GameAction.Interact)
                + (selectedPickup.DeathBag?" 回收阵亡物资 · ":" 回收材料 · ")+selectedPickup.Contents.Summary,selectedPickup.Progress);
            if(selectedSite!=null&&!selectedSite.Sabotaged)context.Game.Hud?.SetInteraction(selectedSite.Prompt,selectedSite.InteractionProgress);
            if(selectedBench!=null)
            {
                context.Game.Hud?.SetInteraction("按 "+GameSettings.Hint(GameAction.Interact)+" 打开现场改装台 · 最多两项组件",0f);
                if(held&&GameSettings.Down(GameAction.Interact))OpenWorkbench(selectedBench);
            }
            return selectedPickup!=null || selectedSite!=null || selectedBench!=null;
        }
        private bool ScanVisible(Vector3 origin, Vector3 target, FieldReconSite site)
        {
            Vector3 offset = target-origin;
            int count = Physics.RaycastNonAlloc(origin,offset.normalized,scanHits,offset.magnitude,~0,QueryTriggerInteraction.Ignore);
            if (count >= scanHits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                Collider collider = scanHits[i].collider;
                if (collider.GetComponentInParent<PlayerController>() != null || collider.GetComponentInParent<EnemyController>() != null
                    || collider.GetComponentInParent<NestObjective>() == site.Source) continue;
                return false;
            }
            return true;
        }
        public bool SelectRecon(FieldReconSite site, ReconRouteKind kind)
        {
            if (!CanAct || site == null || !Sites.Contains(site) || !site.Revealed || site.Source==null || site.Source.IsDestroyed) return false;
            SelectedSite = site; SelectedRoute = kind;
            Routes.Request(context.Player.transform.position,site,kind);
            return true;
        }
        internal bool DefenceDisrupted(Vector3 position)
        {
            foreach (var site in Sites)
                if (site != null && site.Sabotaged && (site.Source == null || !site.Source.IsDestroyed) && (site.SourcePosition-position).sqrMagnitude < 55f*55f) return true;
            return false;
        }
        public bool Has(FieldModule module) { return Modules.Contains(module); }
        public bool TryInstall(FieldModule module, out string message)
        {
            if (!CanAct || OpenBench == null || (context.Player.transform.position-OpenBench.Position).sqrMagnitude > 4.5f*4.5f)
            { message = "请靠近工作台操作"; return false; }
            if (!Enum.IsDefined(typeof(FieldModule),module)) { message = "无效组件"; return false; }
            if (Has(module)) { message = "此组件已安装"; return false; }
            if (Modules.Count >= 2) { message = "本次行动最多安装两项；可拆除旧组件，不返还材料"; return false; }
            var cost = FieldModuleCatalog.Cost(module);
            if (!Carried.Covers(cost)) { message = "材料不足 · " + cost.Summary; return false; }
            Carried -= cost; Modules.Add(module); RefreshModuleVisual();
            message = "已安装 · " + FieldModuleCatalog.Name(module); return true;
        }
        public bool RemoveModule(FieldModule module)
        {
            if (!CanAct || OpenBench == null || (context.Player.transform.position-OpenBench.Position).sqrMagnitude > 4.5f*4.5f || !Modules.Remove(module)) return false;
            RefreshModuleVisual(); return true;
        }
        public bool OpenWorkbench(FieldWorkbench bench)
        {
            if (!CanAct || bench == null || !Benches.Contains(bench) || (context.Player.transform.position-bench.Position).sqrMagnitude > 3.8f*3.8f) return false;
            OpenBench = bench; return true;
        }
        public void CloseWorkbench() { OpenBench = null; }
        internal void RefreshModuleVisual()
        {
            if (context.Player == null) return;
            var visual = context.Player.GetComponent<FieldModuleVisual>() ?? context.Player.gameObject.AddComponent<FieldModuleVisual>();
            visual.Apply(this,context.Player);
        }
        internal FieldResources Collect(FieldResources offered)
        {
            offered = offered.Clean(); int free = Mathf.Max(0,Capacity-Carried.Count);
            var taken = new FieldResources();
            taken.Samples = Mathf.Min(offered.Samples,free); free -= taken.Samples;
            taken.Cores = Mathf.Min(offered.Cores,free); free -= taken.Cores;
            taken.Alloy = Mathf.Min(offered.Alloy,free); free -= taken.Alloy;
            taken.Chitin = Mathf.Min(offered.Chitin,free);
            Carried += taken; return taken;
        }
        internal ExpeditionPickup AddPickup(Vector3 desired, FieldResources contents, bool deathBag)
        {
            contents = contents.Clean(); if (contents.IsEmpty) return null;
            Pickups.RemoveAll(p => p == null);
            foreach (var old in Pickups)
                if (old.DeathBag == deathBag && !old.Collected && (old.Position-desired).sqrMagnitude < 6f*6f)
                { old.Contents += contents; return old; }
            Vector3 point;
            if (!FindSite(desired,out point))
            {
                if (!FindSite(context.Player.transform.position,out point))
                    point = MissionBuilder.FindRedeploymentSpawn(context,context.Game.CurrentDifficulty.Level,context.Game.SelectedLandingPoint);
            }
            ExpeditionPickup reusable = null; int live = 0;
            foreach (var old in Pickups)
            {
                if (old.Collected && reusable == null) reusable = old;
                if (!old.Collected && old.DeathBag == deathBag) live++;
            }
            if (live >= (deathBag ? DeathBagLimit : PickupLimit))
            {
                ExpeditionPickup nearest = null; float distance = float.MaxValue;
                foreach (var old in Pickups)
                    if (!old.Collected && old.DeathBag == deathBag && (old.Position-point).sqrMagnitude < distance)
                    { nearest = old; distance = (old.Position-point).sqrMagnitude; }
                nearest.Contents += contents;
                if (deathBag) nearest.transform.position = point;
                return nearest;
            }
            if (reusable != null) { Pickups.Remove(reusable); Destroy(reusable.gameObject); }
            var pickup = ExpeditionPickup.Create(context.Root,point,contents,deathBag); Pickups.Add(pickup); return pickup;
        }
        internal void ApplyLanResources(FieldResources resources,FieldResources banked,FieldResources lost,bool settled)
        {
            Carried = resources; Banked = banked; LeftBehind = lost; Settled = settled;
        }
        internal void OnDeath(Vector3 position)
        {
            if (Settled) return; CloseWorkbench(); ScanningSite = null;
            FieldResources dropped = Carried.Fraction(.5f,true); Carried -= dropped;
            AddPickup(position,dropped,true);
        }
        internal void SourceCleared(NestObjective source)
        {
            if (source == null || !rewardedSources.Add(source.GetInstanceID()) || Settled) return;
            AddPickup(source.SpawnPosition+Vector3.forward*12f,context.Faction == MissionFaction.Automatons
                ? new FieldResources(5,0,2,3) : new FieldResources(0,5,2,3),false);
        }
        internal void OperationCleared(MissionOperation operation)
        {
            if (operation == null || !rewardedOperations.Add(operation.GetInstanceID()) || Settled) return;
            AddPickup(operation.InteractionPosition+Vector3.right*3f,new FieldResources(2,2,1,3),false);
        }
        internal void EventCleared(FieldEvent item)
        {
            if (item == null || !rewardedEvents.Add(item.GetInstanceID()) || Settled) return;
            AddPickup(item.transform.position,new FieldResources(2,2,1,2),false);
        }
        internal void EnemyCleared(EnemyController enemy)
        {
            if (!CanAct || enemy == null || (enemy.Position-context.Player.transform.position).sqrMagnitude > 90f*90f) return;
            bool elite = EnemySpawner.KindCost(enemy.Kind) >= 8;
            if (!elite && random.NextDouble() > .32) return;
            var drop=new PendingSalvage{Point=enemy.Position,Contents=enemy.Faction == MissionFaction.Automatons
                ? new FieldResources(elite?2:1,0,elite?1:0) : new FieldResources(0,elite?2:1,elite?1:0)};
            if(pendingSalvage.Count<32)pendingSalvage.Add(drop);
            else{var merged=pendingSalvage[31];merged.Contents+=drop.Contents;pendingSalvage[31]=merged;}
        }
        public FieldResources SettlementPreview(bool completed)
        { return completed ? Carried : Carried.Fraction(.6f); }
        internal void Settle(bool completed)
        {
            if (Settled) return;
            CompletedMain = completed; Banked = SettlementPreview(completed); LeftBehind = Carried-Banked;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (!LanSmoke.Running)
#endif
                ExpeditionArchive.Deposit(missionId,Banked,completed);
            Settled = true; CloseWorkbench();
        }
        internal void Show(string message) { context.Game.Hud?.ShowBanner(message,3f); }
    }

    internal sealed class FieldModuleVisual : MonoBehaviour
    {
        private GameObject root;
        internal void Apply(FieldExpedition expedition, PlayerController player)
        {
            if (root != null) { root.SetActive(false); Destroy(root); }
            if (expedition.Modules.Count == 0 || player.WeaponMount == null) return;
            root = new GameObject("Temporary field modules"); root.transform.SetParent(player.WeaponMount,false);
            for (int i = 0; i < expedition.Modules.Count; i++)
            {
                var module = expedition.Modules[i]; Color color = module == FieldModule.CarapaceLining ? new Color(.45f,.5f,.2f) : new Color(.25f,.48f,.55f);
                var material = RuntimeAssets.GetMaterial("field_module_"+module,color,.5f,.3f);
                RuntimeAssets.Primitive(module.ToString(),PrimitiveType.Cube,root.transform,
                    new Vector3(-.05f-i*.035f,-.06f,.14f),new Vector3(.045f,.055f,.09f),material);
            }
        }
    }
}
