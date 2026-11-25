using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class MissionManager
    {
        private bool lanMainComplete;
        private void EnableSquadExtraction()
        {
            if (!context.Game.Lan.Hosting) { context.Player?.Stratagem.EnableExtractionBeacon(); return; }
            foreach (var player in context.Game.Lan.Soldiers) if (player != null) player.Stratagem.EnableExtractionBeacon();
        }
        private PlayerController SelectSquadInteractor()
        {
            PlayerController best = context.Player != null && context.Player.IsAlive ? context.Player : null;
            PlayerController holdingPlayer = null;
            float bestDistance = float.PositiveInfinity, passiveDistance = float.PositiveInfinity;
            foreach (var p in context.Game.Lan.Soldiers)
            {
                if (p == null || !p.IsAlive) continue;
                bool holding;
                using (p.OwnerInput()) holding = GameSettings.Held(GameAction.Interact) && !p.BlocksInput;
                Vector3 pos = p.transform.position;
                float objective = float.PositiveInfinity;
                if (Phase == MissionPhase.ExtractionReady && extractionBeacon != null)
                    objective = (pos - extractionBeacon.transform.position).sqrMagnitude;
                foreach (var op in context.Operations)
                    if (op.IsAvailable && !op.IsComplete) objective = Mathf.Min(objective,(pos-op.InteractionPosition).sqrMagnitude);
                if ((best == null || objective < passiveDistance) && objective < 36f*36f)
                { best = p; passiveDistance = objective; }
                if (best == null) best = p;
                if (!holding) continue;
                FindSupplyTarget(p,out _,out _,out float supply);
                float distance = Mathf.Min(objective,supply*supply);
                foreach (var pickup in context.Expedition.Pickups)
                    if (pickup != null && !pickup.Collected) distance = Mathf.Min(distance,(pos-pickup.Position).sqrMagnitude);
                foreach (var site in context.Expedition.Sites)
                    if (site != null && !site.Sabotaged) distance = Mathf.Min(distance,(pos-site.Position).sqrMagnitude);
                if (holdingPlayer == null || distance < bestDistance) { holdingPlayer = p; bestDistance = distance; }
            }
            return bestDistance <= 4.5f*4.5f ? holdingPlayer : best;
        }
        internal void CaptureLanState(LanWorld world)
        {
            world.phase = (int)Phase; world.objective = ObjectiveText;
            world.mainComplete = MainObjectiveComplete; world.early = EarlyExtraction;
            world.extractionActive = extractionBeacon != null;
            world.extraction = extractionBeacon != null ? extractionBeacon.transform.position : context.ExtractionPoint;
            world.resources = Expedition.Carried; world.banked = Expedition.Banked; world.leftBehind = Expedition.LeftBehind; world.settled = Expedition.Settled;
        }
        internal void ApplyLanState(LanWorld world)
        {
            Phase = (MissionPhase)world.phase; ObjectiveText = world.objective;
            lanMainComplete = world.mainComplete; EarlyExtraction = world.early;
            Expedition.ApplyLanResources(world.resources,world.banked,world.leftBehind,world.settled);
            if (Phase == MissionPhase.ExtractionCode && context.Player.Stratagem.ExtractionBeaconAvailable)
                ObjectiveText = (EarlyExtraction ? "提前撤离　" : "撤离指令　") + "Ctrl + " + context.Player.Stratagem.ExtractionSequenceDisplay;
            if (world.complete != null && world.available != null && world.operationProgress != null && world.operationPositions != null)
            {
                int count = Mathf.Min(context.Operations.Count, world.complete.Length, world.available.Length,
                    world.operationProgress.Length, world.operationPositions.Length);
                for (int i = 0; i < count; i++) context.Operations[i].ApplyLanState(world.complete[i],world.available[i],
                    world.operationProgress[i],world.operationPositions[i]);
            }
            if (world.extractionActive && context.ExtractionMarker != null &&
                (!context.ExtractionMarker.activeSelf || (context.ExtractionMarker.transform.position-world.extraction).sqrMagnitude > .1f))
            {
                context.ExtractionMarker.transform.position = world.extraction + Vector3.up * .05f;
                var line = context.ExtractionMarker.GetComponent<LineRenderer>();
                if (line != null) for (int i = 0; i < line.positionCount; i++)
                {
                    float angle = i * Mathf.PI*2f/line.positionCount;
                    var point = world.extraction + new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle))*4.5f;
                    point.y = MissionBuilder.GetSurfaceHeight(context.Terrain,point.x,point.z) + .08f; line.SetPosition(i,point);
                }
                context.ExtractionMarker.SetActive(true);
            }
            if (context.Game.State != GameState.Playing) return;
            Vector3 pos = context.Player.transform.position;
            string prompt = null;
            var localBench = false;
            if (Phase == MissionPhase.ExtractionReady && (pos-world.extraction).sqrMagnitude < 21f)
                prompt = "按住 E 登舰撤离";
            foreach (var op in context.Operations) if (op.IsAvailable && !op.IsComplete && (pos-op.InteractionPosition).sqrMagnitude < 15f)
            { prompt = "按住 E 操作任务目标"; break; }
            foreach (var prop in context.Game.Lan.WorldProps) if ((prop.Target-pos).sqrMagnitude < 14f && (prop.Kind == 1 || prop.Kind == 2 || prop.Kind == 4 || prop.Kind == 5))
            { prompt = prop.Kind == 1 ? "按住 E 补给" : prop.Kind == 2 ? "按住 E 领取战术武器" : "按住 E 回收材料 / 操作事件"; break; }
            if (prompt == null) foreach (var bench in context.Expedition.Benches)
                if ((bench.Position-pos).sqrMagnitude < 14f) { localBench = true; break; }
            context.Game.Hud.SetInteraction(prompt ?? (localBench ? "现场改装台由房主操作" : null),0f);
        }
    }
}
