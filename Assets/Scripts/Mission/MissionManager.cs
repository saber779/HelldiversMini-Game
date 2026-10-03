using UnityEngine;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed class MissionManager : MonoBehaviour
    {
        public MissionPhase Phase { get; private set; }
        public string ObjectiveText { get; private set; }

        private MissionContext context;
        private float extractionStandTimer;
        private EagleAirstrikeBeacon extractionBeacon;
        private int destroyedNests;

        public void Initialize(MissionContext missionContext, DifficultySpec spec)
        {
            context = missionContext;
            Phase = MissionPhase.DestroyNests;
            extractionStandTimer = 0f;
            extractionBeacon = null;
            destroyedNests = 0;
            UpdateObjectiveText();
        }

        private void Update()
        {
            if (context == null || context.Game == null || context.Game.State != GameState.Playing)
            {
                return;
            }

            if (context.Game.Hud != null)
            {
                context.Game.Hud.SetInteraction(null, 0f);
                context.Game.Hud.SetExtractionProgress(false, 0f);
            }

            PlayerController player = context.Player;
            if (player == null || !player.IsAlive)
            {
                return;
            }

            switch (Phase)
            {
                case MissionPhase.DestroyNests:
                    ShowNestExplosivePrompt(player);
                    if (destroyedNests >= context.Nests.Count)
                    {
                        BeginExtractionCountdown();
                    }
                    break;

                case MissionPhase.ExtractionCode:
                    break;

                case MissionPhase.ExtractionReady:
                    TickExtraction(player);
                    break;
            }

            TickSupplyInteractions(player);
            AnimateExtractionMarker();
            UpdateObjectiveText();
        }

        private void TickSupplyInteractions(PlayerController player)
        {
            SupplyPod nearest = null;
            TacticalWeaponPod nearestWeaponPod = null;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < SupplyPod.Active.Count; i++)
            {
                SupplyPod pod = SupplyPod.Active[i];
                if (pod == null || !pod.IsLanded || pod.IsDepleted)
                {
                    continue;
                }

                float distance = Vector3.Distance(
                    player.transform.position,
                    pod.transform.position);
                if (distance <= 3.8f && distance < nearestDistance)
                {
                    nearest = pod;
                    nearestDistance = distance;
                }
            }

            for (int i = 0; i < TacticalWeaponPod.Active.Count; i++)
            {
                TacticalWeaponPod pod = TacticalWeaponPod.Active[i];
                if (pod == null || !pod.IsLanded || pod.IsCollected)
                {
                    continue;
                }

                float distance = Vector3.Distance(
                    player.transform.position,
                    pod.transform.position);
                if (distance <= 3.8f && distance < nearestDistance)
                {
                    nearest = null;
                    nearestWeaponPod = pod;
                    nearestDistance = distance;
                }
            }

            if (nearest == null && nearestWeaponPod == null)
            {
                return;
            }

            if (nearest != null)
            {
                bool near = nearest.TickInteraction(
                    Time.deltaTime,
                    Input.GetKey(KeyCode.E),
                    player);
                if (near && context.Game.Hud != null)
                {
                    context.Game.Hud.SetInteraction(
                        "按住 E 领取补给  |  剩余 "
                        + nearest.RemainingUses + " 次",
                        nearest.InteractionProgress);
                }
            }
            else
            {
                bool near = nearestWeaponPod.TickInteraction(
                    Time.deltaTime,
                    Input.GetKey(KeyCode.E),
                    player);
                if (near && context.Game.Hud != null)
                {
                    context.Game.Hud.SetInteraction(
                        "按住 E 获取战术武器",
                        nearestWeaponPod.InteractionProgress);
                }
            }
        }

        public void NotifyNestDestroyed(NestObjective nest)
        {
            destroyedNests++;
            if (context.Game != null && context.Game.Hud != null)
            {
                context.Game.Hud.ShowBanner(
                    GameContent.GetObjectiveName(context.Faction) + "已摧毁  "
                    + destroyedNests + " / " + context.Nests.Count,
                    2.8f);
            }

            if (destroyedNests >= context.Nests.Count)
            {
                BeginExtractionCountdown();
            }
        }

        private void ShowNestExplosivePrompt(PlayerController player)
        {
            NestObjective nearest = null;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < context.Nests.Count; i++)
            {
                NestObjective nest = context.Nests[i];
                if (nest == null || nest.IsDestroyed)
                {
                    continue;
                }

                float distance = (nest.Position - player.transform.position).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = nest;
                }
            }

            if (nearest == null)
            {
                return;
            }

            if (nearest.IsNear(player.transform.position)
                && context.Game.Hud != null)
            {
                string prompt = context.Faction == MissionFaction.Automatons
                    ? "使用瞬爆雷或飞鹰空袭摧毁制造机"
                    : "使用瞬爆雷或飞鹰空袭摧毁虫巢";
                context.Game.Hud.SetInteraction(prompt, 0f);
            }
        }

        private void BeginExtractionCountdown()
        {
            if (Phase != MissionPhase.DestroyNests)
            {
                return;
            }

            Phase = MissionPhase.ExtractionCode;
            extractionStandTimer = 0f;
            if (context.Player != null && context.Player.Stratagem != null)
            {
                context.Player.Stratagem.EnableExtractionBeacon();
            }

            if (context.Game != null && context.Game.Hud != null)
            {
                context.Game.Hud.ShowBanner(
                    "所有" + GameContent.GetObjectiveName(context.Faction)
                    + "已摧毁  |  输入随机撤离手势召唤信标",
                    6f);
            }
        }

        public void NotifyExtractionBeaconLanded(EagleAirstrikeBeacon beacon)
        {
            if (beacon == null || Phase != MissionPhase.ExtractionCode)
            {
                return;
            }

            extractionBeacon = beacon;
            extractionStandTimer = 0f;
            Phase = MissionPhase.ExtractionReady;
            if (context.ExtractionMarker != null)
            {
                context.ExtractionMarker.transform.position =
                    beacon.transform.position + Vector3.up * 0.05f;
                context.ExtractionMarker.SetActive(true);
            }

            if (context.Game != null && context.Game.Hud != null)
            {
                context.Game.Hud.ShowBanner(
                    "撤离信标已部署  |  靠近后按住 E 3 秒",
                    4f);
            }
        }

        private void TickExtraction(PlayerController player)
        {
            if (extractionBeacon == null)
            {
                extractionStandTimer = 0f;
                return;
            }

            Vector3 offset = player.transform.position - extractionBeacon.transform.position;
            offset.y = 0f;
            bool inside = offset.sqrMagnitude <= 20.25f;
            if (!inside)
            {
                extractionStandTimer = Mathf.Max(
                    0f,
                    extractionStandTimer - Time.deltaTime * 1.8f);
                return;
            }

            if (!Input.GetKey(KeyCode.E))
            {
                extractionStandTimer = Mathf.Max(
                    0f,
                    extractionStandTimer - Time.deltaTime * 1.2f);
                if (context.Game.Hud != null)
                {
                    context.Game.Hud.SetInteraction(
                        "按住 E 请求撤离",
                        extractionStandTimer / 3f);
                }
                return;
            }

            extractionStandTimer += Time.deltaTime;
            if (context.Game.Hud != null)
            {
                context.Game.Hud.SetExtractionProgress(
                    true,
                    extractionStandTimer / 3f);
            }

            if (extractionStandTimer >= 3f)
            {
                context.Game.CompleteMission();
            }
        }

        private void AnimateExtractionMarker()
        {
            if (context.ExtractionMarker == null || !context.ExtractionMarker.activeSelf)
            {
                return;
            }

            context.ExtractionMarker.transform.Rotate(0f, Time.deltaTime * 18f, 0f, Space.World);
            float scale = 1f + Mathf.Sin(Time.time * 3.5f) * 0.06f;
            context.ExtractionMarker.transform.localScale = Vector3.one * scale;
        }

        private void UpdateObjectiveText()
        {
            switch (Phase)
            {
                case MissionPhase.ExtractionCode:
                    string extractionCode = context.Player != null
                        && context.Player.Stratagem != null
                        ? context.Player.Stratagem.ExtractionSequenceDisplay
                        : string.Empty;
                    ObjectiveText = "撤离指令  Ctrl + " + extractionCode
                        + "  |  投掷信标";
                    break;
                case MissionPhase.ExtractionReady:
                    Vector3 beaconPosition = extractionBeacon != null
                        ? extractionBeacon.transform.position
                        : context.ExtractionPoint;
                    float distance = Vector3.Distance(
                        new Vector3(context.Player.transform.position.x, 0f, context.Player.transform.position.z),
                        new Vector3(beaconPosition.x, 0f, beaconPosition.z));
                    ObjectiveText = distance <= 4.5f
                        ? "按住 E 请求撤离  |  3 秒"
                        : "前往撤离信标  |  " + Mathf.RoundToInt(distance) + " 米";
                    break;
                default:
                    ObjectiveText = "摧毁" + GameContent.GetObjectiveName(context.Faction)
                        + "  " + destroyedNests + " / " + context.Nests.Count;
                    break;
            }
        }
    }
}
