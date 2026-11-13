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
        private float nextObjectiveRefresh;
        private bool objectiveDirty;
        public float CombatIntensity { get; private set; }
        public bool IsRecoveryWindow { get { return context!=null && context.Spawner!=null && context.Spawner.IsRecoveryPeriod; } }
        public float RecoveryTimeRemaining { get { return context!=null && context.Spawner!=null ? context.Spawner.RecoverySeconds : 0f; } }
        public string PacingText { get; private set; }
        public MissionType Type { get { return context!=null ? context.Type : MissionType.Demolition; } }
        public int CompletedOperations { get { int count=0;if(context!=null)foreach(var op in context.Operations)if(op.IsComplete)count++;return count; } }
        public int OperationCount { get { return context!=null ? context.Operations.Count : 0; } }
        public FrontierOperation Frontier { get { return context!=null ? context.Frontier : null; } }
        public FieldEventDirector Events {get{return context!=null?context.Events:null;}}
        public FieldExpedition Expedition { get { return context != null ? context.Expedition : null; } }
        public bool EarlyExtraction { get; private set; }
        public bool MainObjectiveComplete { get { return context != null && (context.Type == MissionType.Demolition
            ? destroyedNests >= context.Nests.Count : context.Frontier != null ? context.Frontier.MainComplete : CompletedOperations >= context.Operations.Count); } }
        public float EarlyExtractionWait { get; private set; }

        public void RestorePlayerCallIns()
        {
            if (Phase == MissionPhase.ExtractionCode && context.Player != null)
                context.Player.Stratagem.EnableExtractionBeacon();
        }

        public void Initialize(MissionContext missionContext, DifficultySpec spec)
        {
            context = missionContext;
            Phase = context.Type==MissionType.Demolition ? MissionPhase.DestroyNests : MissionPhase.FieldOperations;
            extractionStandTimer = 0f;
            extractionBeacon = null;
            destroyedNests = 0;
            CombatAudio.Get(context.Root);
            CombatPresentation presentation=context.Root.gameObject.GetComponent<CombatPresentation>()
                ?? context.Root.gameObject.AddComponent<CombatPresentation>();
            presentation.Initialize(context);
            CombatExplosionEffects.Get(context.Root);
            RuntimeVisualPool.Get(context.Root);
            context.Frontier?.BeginPresentation();
            context.Events=context.Root.gameObject.GetComponent<FieldEventDirector>() ?? context.Root.gameObject.AddComponent<FieldEventDirector>();
            context.Events.Initialize(context,System.Guid.NewGuid().GetHashCode());
            context.Expedition = context.Root.gameObject.AddComponent<FieldExpedition>();
            context.Expedition.Initialize(context);
            if(context.Frontier==null)
            {
                var score=context.Root.GetComponent<OperationMusic>() ?? context.Root.gameObject.AddComponent<OperationMusic>();
                score.Initialize(context);
            }
            objectiveDirty=true;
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
            TickInteractions(player,Time.deltaTime,GameSettings.Held(GameAction.Interact) && !context.Game.FieldInterfaceOpen);
            context.Events?.Tick(Time.deltaTime);
            context.Expedition?.Tick(Time.deltaTime);
            AnimateExtractionMarker();
            if(objectiveDirty || Time.time>=nextObjectiveRefresh)
            {
                nextObjectiveRefresh=Time.time+.2f;objectiveDirty=false;
                TickPacing();UpdateObjectiveText();
            }
        }

        internal void TickInteractions(PlayerController player,float deltaTime,bool holdingInteract)
        {
            if (context.Game.State != GameState.Playing || player == null || !player.IsAlive || deltaTime <= 0) return;
            holdingInteract &= !context.Game.FieldInterfaceOpen;
            FindSupplyTarget(player,out SupplyPod supply,out TacticalWeaponPod weaponPod,out float supplyDistance);
            MissionOperation terminal=null;
            if(Phase==MissionPhase.FieldOperations || EarlyExtraction)
            {
                float nearest=supplyDistance;
                foreach(MissionOperation op in context.Operations)
                {
                    float distance=Vector3.Distance(player.transform.position,op.InteractionPosition);
                    if(!op.IsComplete && op.IsAvailable && op.RequiresInteraction && distance<=3.8f && distance<nearest)
                    {terminal=op;nearest=distance;}
                }
            }
            Vector3 extractionOffset=extractionBeacon!=null ? player.transform.position-extractionBeacon.transform.position : Vector3.one*1000f;
            extractionOffset.y=0f;
            bool extractionConsumesInput=Phase==MissionPhase.ExtractionReady && extractionBeacon!=null
                && extractionOffset.sqrMagnitude<=20.25f;
            if (EarlyExtraction && (Phase==MissionPhase.ExtractionCode || Phase==MissionPhase.ExtractionReady))
            {
                foreach (var op in context.Operations) if (!op.IsComplete) op.Tick(player,deltaTime,op==terminal && !extractionConsumesInput && holdingInteract);
                context.Frontier?.Tick(deltaTime);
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

                case MissionPhase.FieldOperations:
                    foreach(MissionOperation op in context.Operations)
                        if(op.Tick(player,deltaTime,op==terminal && holdingInteract) && !op.IsComplete
                            && (op==terminal || !op.RequiresInteraction))
                            context.Game.Hud?.SetInteraction(op.Prompt,op.InteractionProgress);
                    context.Frontier?.Tick(deltaTime);
                    if(context.Frontier!=null ? context.Frontier.MainComplete : CompletedOperations>=context.Operations.Count)BeginExtractionCountdown();
                    break;

                case MissionPhase.ExtractionReady:
                    TickExtraction(player,deltaTime,holdingInteract);
                    break;
            }

            // One E press belongs to the nearest interaction. Automatic uploads
            // continue independently; extraction takes priority inside its beacon.
            FieldEvent fieldEvent=context.Events!=null?context.Events.Current:null;
            float fieldDistance = fieldEvent != null && !fieldEvent.IsComplete ? Vector3.Distance(player.transform.position,fieldEvent.transform.position) : float.MaxValue;
            bool expeditionSelected = context.Expedition != null && context.Expedition.TickInteractions(player,deltaTime,
                holdingInteract,terminal == null && !extractionConsumesInput ? Mathf.Min(supplyDistance,fieldDistance) : 0f);
            bool eventSelected=fieldEvent!=null && !fieldEvent.IsComplete && terminal==null && !extractionConsumesInput
                && !expeditionSelected && Vector3.Distance(player.transform.position,fieldEvent.transform.position)<Mathf.Min(3.8f,supplyDistance);
            if(fieldEvent!=null && fieldEvent.Tick(player,deltaTime,eventSelected && holdingInteract) && eventSelected)
                context.Game.Hud?.SetInteraction(fieldEvent.Prompt,fieldEvent.Progress);
            TickSupplyInteractions(player,supply,weaponPod,terminal==null && !extractionConsumesInput && !eventSelected && !expeditionSelected,deltaTime,holdingInteract);
        }

        private void TickPacing()
        {
            int engaged=0;
            Vector3 position=context.Player.transform.position;
            foreach(EnemyController enemy in EnemyController.Active)
                if(enemy!=null && !enemy.IsDead && enemy.IsInCombat && (enemy.Position-position).sqrMagnitude<70f*70f) engaged++;
            float target=Mathf.Clamp01(engaged/(context.Faction==MissionFaction.Automatons ? 7f : 14f));
            CombatIntensity=Mathf.Lerp(CombatIntensity,target,.22f);
            if(IsRecoveryWindow) PacingText="敌方增援暂缓  ·  可趁机补给";
            else if(context.Spawner!=null && context.Spawner.HasIncomingWave) PacingText="发现增援动向  ·  留意来袭方向";
            else if(CombatIntensity>.68f) PacingText="持续交战  ·  留意侧翼与呼援";
            else if(CombatIntensity>.2f) PacingText="敌群警戒  ·  利用掩体移动";
            else PacingText=context.Events!=null && context.Events.Status.Length>0 ? context.Events.Status : "巡逻区域  ·  观察地形再推进";
        }

        private static void FindSupplyTarget(PlayerController player,out SupplyPod nearest,
            out TacticalWeaponPod nearestWeaponPod,out float nearestDistance)
        {
            nearest = null;
            nearestWeaponPod = null;
            nearestDistance = float.MaxValue;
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
        }

        private void TickSupplyInteractions(PlayerController player,SupplyPod nearest,
            TacticalWeaponPod nearestWeaponPod,bool selected,float deltaTime,bool holdingInteract)
        {
            if (nearest == null && nearestWeaponPod == null)
            {
                return;
            }

            if (nearest != null)
            {
                bool near = nearest.TickInteraction(
                    deltaTime,
                    selected && holdingInteract,
                    player);
                if (selected && near && context.Game.Hud != null)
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
                    deltaTime,
                    selected && holdingInteract,
                    player);
                if (selected && near && context.Game.Hud != null)
                {
                    context.Game.Hud.SetInteraction(
                        "按住 E 获取战术武器",
                        nearestWeaponPod.InteractionProgress);
                }
            }
        }

        public void NotifyNestDestroyed(NestObjective nest)
        {
            context.Expedition?.SourceCleared(nest);
            destroyedNests++;
            objectiveDirty=true;
            CombatAudio.Play(context.Root,"objective_complete",nest.Position,.6f,3);
            context.Spawner?.GrantRecovery(12f);
            if (context.Game != null && context.Game.Hud != null)
            {
                context.Game.Hud.ShowBanner(
                    GameContent.GetObjectiveName(context.Faction) + "已摧毁  "
                    + destroyedNests + " / " + context.Nests.Count,
                    2.8f);
            }

            if (context.Type==MissionType.Demolition && destroyedNests >= context.Nests.Count)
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

                float distance = (nest.InteractionPosition - player.transform.position).sqrMagnitude;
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
            if (Phase != MissionPhase.DestroyNests && Phase!=MissionPhase.FieldOperations)
            {
                return;
            }

            Phase = MissionPhase.ExtractionCode;
            objectiveDirty=true;
            extractionStandTimer = 0f;
            if (context.Player != null && context.Player.Stratagem != null)
            {
                context.Player.Stratagem.EnableExtractionBeacon();
            }

            if (context.Game != null && context.Game.Hud != null)
            {
                context.Game.Hud.ShowBanner(
                    "主要目标完成 | 输入随机撤离手势召唤信标",
                    6f);
            }
        }

        public bool RequestEarlyExtraction()
        {
            if (context == null || context.Game.State != GameState.Playing || context.Player == null || !context.Player.IsAlive
                || Phase == MissionPhase.ExtractionCode || Phase == MissionPhase.ExtractionReady) return false;
            EarlyExtraction = !MainObjectiveComplete; EarlyExtractionWait = EarlyExtraction ? 25f : 0f;
            Phase = MissionPhase.ExtractionCode; objectiveDirty = true; extractionStandTimer = 0f;
            context.Player.Stratagem.EnableExtractionBeacon();
            context.Game.Hud?.ShowBanner(EarlyExtraction ? "已请求提前撤离 · 输入撤离手势并投掷信标，未完成主线只能保留60%携带材料" : "输入撤离手势并投掷信标",6f);
            return true;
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
            objectiveDirty=true;
            CombatAudio.Play(context.Root,"extraction_ready",beacon.transform.position,.7f,3);
            if (context.ExtractionMarker != null)
            {
                context.ExtractionMarker.transform.position =
                    beacon.transform.position + Vector3.up * 0.05f;
                LineRenderer outline=context.ExtractionMarker.GetComponent<LineRenderer>();
                if(outline!=null)
                    for(int i=0;i<outline.positionCount;i++)
                    {
                        float angle=i*Mathf.PI*2f/outline.positionCount;
                        Vector3 point=beacon.transform.position+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*4.5f;
                        point.y=MissionBuilder.GetSurfaceHeight(context.Terrain,point.x,point.z)+.08f;
                        outline.SetPosition(i,point);
                    }
                context.ExtractionMarker.SetActive(true);
            }

            if (context.Game != null && context.Game.Hud != null)
            {
                context.Game.Hud.ShowBanner(
                    EarlyExtraction ? "提前撤离区已建立 · 35米内等待25秒后登舰" : context.Frontier!=null ? "撤离区已建立 · 守住 35 米范围等待接应" : "撤离信标已部署  |  靠近后按住 E 3 秒",
                    4f);
            }
        }

        private void TickExtraction(PlayerController player,float deltaTime,bool holdingInteract)
        {
            if (extractionBeacon == null)
            {
                extractionStandTimer = 0f;
                return;
            }

            Vector3 offset = player.transform.position - extractionBeacon.transform.position;
            offset.y = 0f;
            if (EarlyExtraction && EarlyExtractionWait > 0f)
            {
                if (offset.sqrMagnitude <= 35f*35f) EarlyExtractionWait = Mathf.Max(0f,EarlyExtractionWait-deltaTime);
                context.Game.Hud?.SetInteraction(offset.sqrMagnitude <= 35f*35f ? "提前撤离 · 等待接应 "+Mathf.CeilToInt(EarlyExtractionWait)+"秒"
                    : "返回撤离区35米内 · 接应已暂停",1f-EarlyExtractionWait/25f);
                return;
            }
            if(!EarlyExtraction && context.Frontier!=null && !context.Frontier.ExtractionArrived)
            {
                context.Frontier.TickExtraction(player,extractionBeacon.transform.position,deltaTime);
                context.Game.Hud?.SetInteraction(offset.sqrMagnitude<=35f*35f
                    ? "守住撤离区 · 接应 "+Mathf.CeilToInt(context.Frontier.ExtractionSecondsRemaining)+" 秒"
                    : "返回撤离区 35 米内 · 等待已暂停",context.Frontier.ExtractionProgress/context.Frontier.ExtractionDuration);
                return;
            }
            bool inside = offset.sqrMagnitude <= 20.25f;
            if (!inside)
            {
                extractionStandTimer = Mathf.Max(
                    0f,
                    extractionStandTimer - deltaTime * 1.8f);
                return;
            }

            if (!holdingInteract)
            {
                extractionStandTimer = Mathf.Max(
                    0f,
                    extractionStandTimer - deltaTime * 1.2f);
                if (context.Game.Hud != null)
                {
                    context.Game.Hud.SetInteraction(
                        "按住 E 请求撤离",
                        extractionStandTimer / 3f);
                }
                return;
            }

            extractionStandTimer += deltaTime;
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

            LineRenderer outline=context.ExtractionMarker.GetComponent<LineRenderer>();
            if(outline!=null)outline.widthMultiplier=.09f+Mathf.Sin(Time.time*3.5f)*.009f;
        }

        private void UpdateObjectiveText()
        {
            switch (Phase)
            {
                case MissionPhase.FieldOperations:
                    if(context.Frontier!=null){ObjectiveText=context.Frontier.StatusText;break;}
                    ObjectiveText=MissionOperation.Name(context.Type)+"  "+CompletedOperations+" / "+context.Operations.Count;
                    MissionOperation nearest=null;float best=float.MaxValue;
                    foreach(MissionOperation op in context.Operations)
                    {
                        if(op.IsComplete)continue;
                        float operationDistance=(op.InteractionPosition-context.Player.transform.position).sqrMagnitude;
                        if(operationDistance<best){nearest=op;best=operationDistance;}
                    }
                    if(nearest!=null)ObjectiveText+=" · "+nearest.StatusText;
                    break;
                case MissionPhase.ExtractionCode:
                    string extractionCode = context.Player != null
                        && context.Player.Stratagem != null
                        ? context.Player.Stratagem.ExtractionSequenceDisplay
                        : string.Empty;
                    ObjectiveText = (EarlyExtraction ? "提前撤离指令  Ctrl + " : "撤离指令  Ctrl + ") + extractionCode
                        + "  |  投掷信标";
                    break;
                case MissionPhase.ExtractionReady:
                    if (EarlyExtraction && EarlyExtractionWait > 0f) { ObjectiveText="提前撤离 · 35米内等待 "+Mathf.CeilToInt(EarlyExtractionWait)+" 秒"; break; }
                    if(context.Frontier!=null && !context.Frontier.ExtractionArrived)
                    {ObjectiveText="守住撤离区 · 接应 "+Mathf.CeilToInt(context.Frontier.ExtractionSecondsRemaining)+" 秒 · 半径 35 米";break;}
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
