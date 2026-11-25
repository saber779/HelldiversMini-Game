using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed partial class EnemySpawner : MonoBehaviour
    {
        public PlayerController Player => context == null ? null : focusPlayer != null && focusPlayer.IsAlive ? focusPlayer
            : context.Player != null && context.Player.IsAlive ? context.Player : context.Game.Lan.NearestAlive(Vector3.zero);
        private PlayerController focusPlayer;
        private float nextSquadFocus;
        internal SquadSpawnProfile SquadProfile => SquadSpawnProfile.For(context?.Game.Lan.Count ?? 1);
        public int WindowLimit => SquadSpawnProfile.Budget(PopulationLimit(Faction,DifficultyLevel) + 24, SquadProfile.WindowLimit);
        public int AliveEnemies
        {
            get
            {
                int count = 0;
                foreach (EnemyController enemy in EnemyController.Active)
                    if (enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy) count++;
                return count;
            }
        }
        public int WaveCount { get; private set; }
        public int MaxAlive
        {
            get
            {
                return SquadSpawnProfile.Budget(PopulationLimit(Faction, DifficultyLevel), SquadProfile.ActiveLimit);
            }
        }
        public int NearbyPopulationTarget => SquadSpawnProfile.Budget(Faction == MissionFaction.Terminids
            ? 11 + DifficultyLevel * 2 : 7 + DifficultyLevel, SquadProfile.PatrolSize);
        public int NearbyEnemies { get { return Player != null ? CountNearbyEnemies(Player.transform.position, 70f) : 0; } }
        public MissionFaction Faction { get; private set; }
        public float AttackCooldownMultiplier
        {
            get
            {
                return difficulty.Level > 0
                    ? difficulty.EnemyAttackCooldownMultiplier
                    : 1f;
            }
        }
        public float RangedAccuracy
        {
            get
            {
                return difficulty.Level > 0
                    ? difficulty.RangedAccuracy
                    : 0.3f;
            }
        }
        public int DifficultyLevel
        {
            get { return difficulty.Level > 0 ? difficulty.Level : 1; }
        }
        public Transform ProjectileRoot { get; private set; }
        public Terrain Terrain
        {
            get { return context != null ? context.Terrain : null; }
        }

        private MissionContext context;
        private DifficultySpec difficulty;
        private float missionStartTime;
        private float nextWaveTime;
        private System.Random random;
        private bool waveInProgress;
        private bool initialPopulation;
        private float nextWaveAllowed, nextDirectorUpdate;
        private float recoveryUntil, nextHearingReport;
        private readonly EncounterRhythm rhythm = new EncounterRhythm();
        private float warningReady, nextThreatCue;
        private bool waveWarning;
        internal EncounterBeat EncounterBeat {get {return rhythm.Beat;}}
        internal bool HasIncomingWave {get {return waveWarning;}}
        private readonly List<EnemyController> hearingNeighbours = new List<EnemyController>(96);
        private readonly List<EnemyController> suppressionNeighbours = new List<EnemyController>(32);
        private float nextSuppressionReport;
        public bool IsRecoveryPeriod { get { return Time.time < recoveryUntil; } }
        public float RecoverySeconds { get { return Mathf.Max(0f, recoveryUntil - Time.time); } }
        internal void GrantRecovery(float seconds)
        {
            recoveryUntil=Mathf.Max(recoveryUntil,Time.time+Mathf.Clamp(seconds,0f,30f));
            waveWarning=false;
            encounterActive=false;
        }
        internal EnemyCombatCoordinator Combat { get; private set; }
        internal EnemyNavigation Navigation { get; private set; }
        private readonly Queue<float> spawnTimes = new Queue<float>();
        public const float SpawnWindowSeconds = 300f;
        public int SpawnSlotsAvailable { get { return Mathf.Max(0, MaxAlive - AliveEnemies); } }
        // Five-minute statistics do not reset occupied slots: survivors always count.
        // A death immediately releases one slot, even while its corpse is still visible.
        public int SpawnedInWindow { get { RefreshSpawnWindow(); return spawnTimes.Count; } }
        internal static int PopulationLimit(MissionFaction faction, int level)
        {
            level = Mathf.Clamp(level, 1, 5);
            return faction == MissionFaction.Terminids ? 48 + level * 24 : 30 + level * 18;
        }
        private void RefreshSpawnWindow()
        {
            while (spawnTimes.Count > 0 && Time.time - spawnTimes.Peek() >= SpawnWindowSeconds)
                spawnTimes.Dequeue();
        }
        internal bool TryBeginReinforcementWave()
        {
            // Coordinate producers only while creating a squad; living squad members
            // never block another producer from filling a vacant population slot.
            if (initialPopulation || waveInProgress || IsRecoveryPeriod || Time.time < nextWaveAllowed || SpawnSlotsAvailable == 0 || SpawnedInWindow >= WindowLimit)
                return false;
            waveInProgress = true;
            return true;
        }
        private void FinishReinforcementWave()
        {
            waveInProgress = false;
            float pressure = Mathf.InverseLerp(1f, 5f, DifficultyLevel);
            nextWaveAllowed = Time.time + RandomRange(Mathf.Lerp(16f, 8f, pressure), Mathf.Lerp(26f, 14f, pressure)) * SquadProfile.PatrolInterval;
        }

        internal bool RequestObjectiveAssault(Vector3 point)
        {
            if (context==null || context.Game==null || context.Game.Lan.Client || context.Game.State!=GameState.Playing
                || Player==null || !Player.IsAlive || NearbyEnemies>=NearbyPopulationTarget) return false;
            NestObjective nearest=null;
            float best=float.MaxValue;
            foreach(NestObjective source in context.Nests)
            {
                if(source==null || !source.CanSpawnEnemies || sourceCooldowns.TryGetValue(source,out float ready) && Time.time<ready) continue;
                float distance=(source.SpawnPosition-point).sqrMagnitude;
                if(distance<best) { best=distance; nearest=source; }
            }
            if(nearest==null || !TryBeginReinforcementWave()) return false;
            WaveCount++;
            StartCoroutine(SpawnObjectiveAssault(nearest,point));
            return true;
        }

        private IEnumerator SpawnObjectiveAssault(NestObjective source,Vector3 destination)
        {
            int count=Mathf.Min(SpawnSlotsAvailable,random.Next(3,4+Mathf.Min(3,DifficultyLevel)));
            int spawned=0;
            try
            {
                for(int member=0;member<count && SpawnSlotsAvailable>0;member++)
                {
                    if(source==null || !source.CanSpawnEnemies || IsRecoveryPeriod || Player==null || !Player.IsAlive
                        || NearbyEnemies>=NearbyPopulationTarget) break;
                    EnemyKind kind=ChoosePatrolKind(member);
                    if(context.Frontier!=null && Faction==MissionFaction.Terminids)
                    {
                        if(member==0 && context.Frontier.Stage>=FrontierStage.Upload && DifficultyLevel>=3)kind=EnemyKind.BileSpewer;
                        else if(member==0 && DifficultyLevel>=2)kind=EnemyKind.HiveGuard;
                        else if(member==count-1 && DifficultyLevel>=2)kind=EnemyKind.Hunter;
                    }
                    if(SpawnFromObjective(source,kind) && lastSpawned!=null)
                    { lastSpawned.OrderObjectiveAssault(destination); spawned++; }
                    yield return new WaitForSeconds(RandomRange(.65f,1.15f));
                }
                if(spawned>0 && source!=null) sourceCooldowns[source]=Time.time+RandomRange(44f,74f);
            }
            finally { FinishReinforcementWave(); }
        }
        private sealed class PatrolSector
        {
            internal Vector3 Center;
            internal Vector3[] Route;
            internal float NextArrival;
            internal NestObjective Source;
            internal float Traffic;
        }
        internal EnemyRoadNetwork Roads { get; private set; }
        internal int ReinforcementCalls { get; private set; }
        private float nextCallTime;
        private EnemyController reservedCaller;
        private float callReservationUntil;
        private readonly List<PatrolSector> patrolSectors = new List<PatrolSector>();
        private readonly Dictionary<NestObjective, float> sourceCooldowns = new Dictionary<NestObjective, float>();
        private float nextSectorCheck;
        private float combatPressure;
        private float lastGunfireTime = -100f;
        private Vector3 lastGunfirePosition;
        private Vector3 encounterCenter;
        private NestObjective encounterSource;
        private bool encounterActive;
        public float CombatPressure { get { return combatPressure; } }
        public int PatrolSectorCount { get { return patrolSectors.Count; } }
        internal int RandomSeed { get; private set; }
        public int ActiveSpawnSources
        {
            get
            {
                int count = 0;
                foreach (NestObjective source in context.Nests)
                    if (source != null && source.CanSpawnEnemies) count++;
                return count;
            }
        }
        private readonly Collider[] spawnObstacles = new Collider[32];
        private readonly Dictionary<Vector2Int,List<EnemyController>> enemyCells = new Dictionary<Vector2Int,List<EnemyController>>();
        private float nextSpatialUpdate;
        internal void InvalidateSpatialCache() { nextSpatialUpdate = 0f; }
        internal void GetNeighbours(Vector3 position,List<EnemyController> output, float range = 12f)
        {
            if(Time.time >= nextSpatialUpdate)
            {
                foreach(var cell in enemyCells.Values) cell.Clear();
                foreach(EnemyController enemy in EnemyController.Active)
                {
                    if(enemy==null || enemy.IsDead || !enemy.gameObject.activeInHierarchy) continue;
                    Vector2Int key=new Vector2Int(Mathf.FloorToInt(enemy.Position.x/12f),Mathf.FloorToInt(enemy.Position.z/12f));
                    if(!enemyCells.TryGetValue(key,out var members)) {members=new List<EnemyController>(8);enemyCells.Add(key,members);}
                    members.Add(enemy);
                }
                nextSpatialUpdate=Time.time + .12f;
            }
            output.Clear();int x=Mathf.FloorToInt(position.x/12f),z=Mathf.FloorToInt(position.z/12f);
            int cells = Mathf.Max(1, Mathf.CeilToInt(range / 12f));
            for(int dx=-cells;dx<=cells;dx++) for(int dz=-cells;dz<=cells;dz++)
                if(enemyCells.TryGetValue(new Vector2Int(x+dx,z+dz),out var members)) output.AddRange(members);
        }

        public void Initialize(MissionContext missionContext, DifficultySpec spec, bool deferPatrols = false)
        {
            context = missionContext;
            difficulty = spec;
            Faction = context.Faction;
            Combat = new EnemyCombatCoordinator(this);
            Navigation = new EnemyNavigation(context.Terrain);
            RandomSeed = System.Guid.NewGuid().GetHashCode();
            random = new System.Random(RandomSeed);
            if (!deferPatrols) BuildPatrolSectors();

            GameObject projectileObject = new GameObject("Enemy Projectiles");
            projectileObject.transform.SetParent(context.Root, false);
            ProjectileRoot = projectileObject.transform;
            EnemyAttackEffects.Get(ProjectileRoot).Prewarm(32);

            if (!deferPatrols) BeginPopulation();
        }

        internal void BeginPopulation()
        {
            missionStartTime = Time.time;
            nextWaveTime = Time.time + GetFirstWaveDelay();
            nextSectorCheck = Time.time + RandomRange(14f, 27f);
            foreach (NestObjective source in context.Nests)
                sourceCooldowns[source] = Time.time + RandomRange(32f, 60f);
            StartCoroutine(InitialSpawn());
        }

        private void Update()
        {
            if (context == null || context.Game == null || context.Game.State != GameState.Playing
                || context.Game.Lan.Client || Player == null || !Player.IsAlive) return;
            if (context.Game.Lan.Hosting && !waveInProgress && !waveWarning && Time.time >= nextSquadFocus)
            {
                nextSquadFocus = Time.time + RandomRange(4f,8f);
                PlayerController next = null;
                float best = float.PositiveInfinity;
                foreach (var player in context.Game.Lan.Soldiers)
                {
                    if (player == null || !player.IsAlive) continue;
                    // When the squad splits, rotate pressure toward players with fewer nearby enemies.
                    float score = CountNearbyEnemies(player.transform.position,70f) + RandomRange(0f,3f);
                    if (score < best) { best = score; next = player; }
                }
                focusPlayer = next;
            }
            Navigation?.Tick();
            if(Time.time<nextDirectorUpdate) return;
            UpdateDirector(.25f); nextDirectorUpdate=Time.time+.25f;
            if(waveWarning)
            {
                if(encounterSource==null || !encounterSource.CanSpawnEnemies || IsRecoveryPeriod
                    || NearbyEnemies>=NearbyPopulationTarget)
                {waveWarning=false;encounterActive=false;nextWaveTime=Time.time+RandomRange(10f,18f);return;}
                if(Time.time<warningReady)return;
            }
            if (ActiveSpawnSources == 0 || Time.time < nextWaveTime || waveInProgress || AliveEnemies >= MaxAlive
                || NearbyEnemies >= NearbyPopulationTarget) return;
            if(!waveWarning && !IsRecoveryPeriod && !initialPopulation && combatPressure>.18f && SelectEncounter()
                && (encounterCenter-Player.transform.position).sqrMagnitude<200f*200f)
            {
                waveWarning=true;encounterActive=true;warningReady=Time.time+RandomRange(5f,8f);
                AnnounceThreat(encounterCenter);return;
            }
            if(!TryBeginReinforcementWave()) return;
            waveWarning=false;
            WaveCount++;
            // Quiet patrol encounters and combat reinforcements have different pacing.
            float interval = GetCurrentSpawnInterval() * Mathf.Lerp(1.65f, 1f, combatPressure);
            nextWaveTime = Time.time + interval * RandomRange(0.6f, 1.5f);
            StartCoroutine(SpawnWave());
        }

        private void UpdateDirector(float deltaTime)
        {
            int engaged = 0;
            foreach (EnemyController enemy in EnemyController.Active)
                if (enemy != null && !enemy.IsDead && enemy.IsInCombat
                    && (enemy.Position - Player.transform.position).sqrMagnitude < 80f * 80f) engaged++;
            float desired = Mathf.Clamp01(engaged / 12f + (Time.time - lastGunfireTime < 6f ? 0.3f : 0f));
            combatPressure = Mathf.MoveTowards(combatPressure, desired, deltaTime * (desired > combatPressure ? 0.12f : 0.055f));
            bool extraction=context.Mission!=null && context.Mission.Phase==MissionPhase.ExtractionReady;
            float respite=rhythm.Tick(deltaTime,engaged,Time.time-lastGunfireTime<4f,
                Player.Health/Mathf.Max(1f,Player.MaxHealth),DifficultyLevel,IsRecoveryPeriod,waveWarning,extraction);
            if(respite>0f)GrantRecovery(respite);
            if (IsRecoveryPeriod) return;
            if (Time.time < nextSectorCheck || waveInProgress || AliveEnemies >= MaxAlive) return;
            nextSectorCheck = Time.time + RandomRange(5f, 14f);
            ReplenishWorldPatrol();
        }

        private static readonly string[] ThreatDirections={"北","东北","东","东南","南","西南","西","西北"};
        internal void ReportBulletPass(Vector3 from,Vector3 to,float strength)
        {
            if(strength<=0f || Time.time<nextSuppressionReport || Combat==null)return;
            Vector3 segment=to-from;float length=segment.magnitude;if(length<.02f)return;
            nextSuppressionReport=Time.time+.045f;
            GetNeighbours((from+to)*.5f,suppressionNeighbours,Mathf.Min(80f,length*.5f+2f));
            int affected=0;
            foreach(var enemy in suppressionNeighbours)
            {
                if(enemy==null || enemy.IsDead || !enemy.CanUseRangedWeapon)continue;
                Vector3 target=enemy.Position+Vector3.up*.8f;
                Vector3 closest=from+segment*Mathf.Clamp01(Vector3.Dot(target-from,segment)/(length*length));
                Vector3 gap=target-closest;
                if(gap.sqrMagnitude>1.4f*1.4f || !Combat.TrySightProbe())continue;
                if(Physics.Raycast(closest,gap.normalized,out RaycastHit hit,gap.magnitude,~0,QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<EnemyController>()!=enemy)continue;
                enemy.SuppressFromNearMiss(strength);
                if(++affected>=3)break;
            }
        }

        private void AnnounceThreat(Vector3 origin)
        {
            if(Time.time<nextThreatCue)return;
            nextThreatCue=Time.time+18f;
            Vector3 offset=origin-Player.transform.position;
            float bearing=Mathf.Repeat(Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg+22.5f,360f);
            context.Game.Hud?.ShowBanner(ThreatDirections[(int)(bearing/45f)]+"侧发现敌方增援动向 · 留意出怪口",3.5f);
            CombatAudio.Play(context.Root,Faction==MissionFaction.Terminids?"bug_call":"robot_call",origin,.5f,2);
        }

        public void ReportGunfire(Vector3 position, float damage)
        {
            lastGunfirePosition = position;
            lastGunfireTime = Time.time;
            // Automatic weapons must not wake the entire population for every bullet.
            if (Time.time < nextHearingReport && damage < 160f) return;
            nextHearingReport = Time.time + .22f;
            float hearingRange = Mathf.Lerp(40f, 85f, Mathf.InverseLerp(30f, 250f, damage));
            GetNeighbours(position, hearingNeighbours, hearingRange);
            foreach (EnemyController enemy in hearingNeighbours)
                if (enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy
                    && (enemy.Position - position).sqrMagnitude < hearingRange * hearingRange)
                    enemy.Investigate(position);
        }

        private void BuildPatrolSectors()
        {
            foreach (object step in PreparePatrols()) { }
        }

        internal IEnumerable<object> PreparePatrols()
        {
            patrolSectors.Clear();
            Roads = new EnemyRoadNetwork(Terrain, Faction, context.Nests, random, false);
            foreach (object step in Roads.BuildSteps(context.Nests)) yield return step;
            foreach (EnemyRoadNetwork.Road road in Roads.Roads)
            {
                float traffic = RandomRange(0.12f, 0.92f);
                // Several possible squad locations per road, with only a random subset occupied.
                int groups = Mathf.Max(2, Mathf.RoundToInt(road.Length / 55f));
                for (int i = 0; i < groups; i++)
                {
                    int waypoint = Mathf.Clamp(Mathf.RoundToInt((i + RandomRange(0.1f, 0.9f)) / groups * (road.Points.Length - 1)), 1, road.Points.Length - 2);
                    patrolSectors.Add(new PatrolSector { Center = road.Points[waypoint], Route = road.PatrolRoute(),
                        Source = road.Source, Traffic = traffic, NextArrival = Time.time + RandomRange(40f, 150f) });
                }
            }
            for (int i = patrolSectors.Count - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                PatrolSector swap = patrolSectors[i]; patrolSectors[i] = patrolSectors[other]; patrolSectors[other] = swap;
            }
        }

        private float RandomRange(float minimum, float maximum)
        {
            return Mathf.Lerp(minimum, maximum, (float)random.NextDouble());
        }

        private Vector3[] BuildPatrolRoute(Vector3 center)
        {
            EnemyRoadNetwork.Road road = Roads.Nearest(center);
            return road != null ? road.PatrolRoute() : null;
        }

        private int GetPatrolGroupSize()
        {
            return SquadSpawnProfile.Budget(Faction == MissionFaction.Terminids
                ? random.Next(4, 10 + DifficultyLevel / 3)
                : random.Next(3, 7 + DifficultyLevel / 3), SquadProfile.PatrolSize);
        }

        private void ReplenishWorldPatrol()
        {
            PatrolSector chosen = null;
            int eligible = 0;
            foreach (PatrolSector sector in patrolSectors)
            {
                if (sector.Source == null || !sector.Source.CanSpawnEnemies || Time.time < sector.NextArrival
                    || sourceCooldowns.TryGetValue(sector.Source, out float ready) && Time.time < ready
                    || CountNearbyEnemies(sector.Source.SpawnPosition, 32f) >= 8) continue;
                if (random.Next(++eligible) == 0) chosen = sector;
            }
            if (chosen == null) return;
            if(!TryBeginReinforcementWave()) return;
            chosen.NextArrival = Time.time + RandomRange(80f, 180f) * SquadProfile.PatrolInterval;
            sourceCooldowns[chosen.Source] = Time.time + RandomRange(42f, 85f);
            int count = GetPatrolGroupSize();
            for (int member = 0; member < count; member++)
                if (SpawnFromObjective(chosen.Source, ChoosePatrolKind(member)) && lastSpawned != null)
                    lastSpawned.AssignPatrol(chosen.Route, member);
            FinishReinforcementWave();
        }

        private bool SpawnPatrolMember(PatrolSector sector, int member, bool hidden)
        {
            EnemyKind kind = ChoosePatrolKind(member);
            if (!SpawnNear(sector.Center, kind, 0.5f, 4f, hidden)) return false;
            if (lastSpawned != null) lastSpawned.AssignPatrol(sector.Route, member);
            return true;
        }

        private float MissionProgress
        {
            get
            {
                return Mathf.Clamp01(
                    (Time.time - missionStartTime) / 300f);
            }
        }

        private float GetFirstWaveDelay()
        {
            return Mathf.Lerp(
                45f,
                32f,
                Mathf.InverseLerp(1f, 5f, difficulty.Level)) * RandomRange(0.75f, 1.35f);
        }

        private float GetCurrentSpawnInterval()
        {
            float earlyMultiplier = 1.35f;
            float lateMultiplier = 0.95f;
            return difficulty.SpawnInterval * SquadProfile.PatrolInterval
                * Mathf.Lerp(
                    earlyMultiplier,
                    lateMultiplier,
                    MissionProgress);
        }

        private int GetCurrentWaveBudget()
        {
            float earlyBudget = difficulty.WaveBudget * (Faction == MissionFaction.Terminids ? 0.9f : 0.55f);
            float lateBudget = difficulty.WaveBudget * (Faction == MissionFaction.Terminids ? 1.45f : 1.1f);
            return Mathf.Max(
                1,
                Mathf.RoundToInt(
                    Mathf.Lerp(
                        earlyBudget,
                        lateBudget,
                        MissionProgress) * SquadProfile.Reinforcement * RandomRange(0.65f, 1.4f)));
        }

        private IEnumerator InitialSpawn()
        {
            initialPopulation=true;
            while (context.Game.State != GameState.Playing) yield return null;
            yield return new WaitForSeconds(1.2f);

            int nearbyCount = SquadSpawnProfile.Budget(Faction == MissionFaction.Terminids ? random.Next(7, 12) : random.Next(5, 8), SquadProfile.PatrolSize);
            for (int i = 0; i < nearbyCount; i++)
            {
                for (int attempt = 0; attempt < 4; attempt++)
                    if (SpawnPatrolNearPlayer(ChoosePatrolKind(i))) break;
                yield return new WaitForSeconds(0.12f);
            }
            for (int i = 0; i < context.Nests.Count; i++)
            {
                NestObjective objective = context.Nests[i];
                if (objective == null || !objective.CanSpawnEnemies) continue;
                if (Faction == MissionFaction.Terminids)
                    SpawnNear(objective.Position, EnemyKind.PheromoneCaller, 12f, 25f);
                if (Faction == MissionFaction.Terminids
                    && difficulty.Level >= 3
                    && i == 0)
                {
                    SpawnNear(objective.Position, EnemyKind.Titan, 10f, 16f);
                    yield return new WaitForSeconds(0.12f);
                }
                int count = (Faction == MissionFaction.Terminids ? 3 + difficulty.Level : 3 + difficulty.Level / 2)
                    + random.Next(-1, 3);
                for (int j = 0; j < count; j++)
                {
                    if (AliveEnemies >= MaxAlive) {initialPopulation=false;yield break;}
                    if (objective == null || !objective.CanSpawnEnemies) break;
                    EnemyKind kind = ChooseInitialKind(j, count);
                    SpawnNear(objective.SpawnPosition, kind, 7f, 19f);
                    yield return new WaitForSeconds(0.08f);
                }
            }
            int initialLimit = MaxAlive - NearbyPopulationTarget;
            foreach (PatrolSector sector in patrolSectors)
            {
                // Regional traffic varies widely: nearby roads can be busy while others remain empty.
                float traffic = sector.Traffic * Mathf.Lerp(0.65f, 1.25f,
                    Mathf.PerlinNoise(sector.Center.x * 0.014f + (RandomSeed & 255), sector.Center.z * 0.014f));
                if (random.NextDouble() > traffic) continue;
                int groupSize = GetPatrolGroupSize();
                for (int member = 0; member < groupSize; member++)
                {
                    if (AliveEnemies >= initialLimit) {initialPopulation=false;yield break;}
                    for (int attempt = 0; attempt < 3; attempt++)
                        if (SpawnPatrolMember(sector, member, false)) break;
                    yield return new WaitForSeconds(RandomRange(0.015f, 0.055f));
                }
            }
            initialPopulation=false;
        }

        private EnemyKind ChoosePatrolKind(int member)
        {
            if (Faction == MissionFaction.Automatons)
            {
                if (member >= 1 && difficulty.Level >= 3 && random.NextDouble() < 0.2) return EnemyKind.ScoutStrider;
                if (difficulty.Level >= 2 && random.NextDouble() < 0.09) return EnemyKind.RocketTrooper;
                return random.NextDouble() < GetRangedRatio() ? EnemyKind.Trooper : EnemyKind.Berserker;
            }
            if (member >= 2 && difficulty.Level >= 4 && random.NextDouble() < 0.14) return EnemyKind.BroodCommander;
            if (member >= 1 && difficulty.Level >= 2 && random.NextDouble() < 0.14) return EnemyKind.HiveGuard;
            if (member >= 2 && difficulty.Level >= 3) return EnemyKind.Hunter;
            if (member >= 1 && difficulty.Level >= 2) return EnemyKind.Warrior;
            return EnemyKind.Scavenger;
        }

        private EnemyKind ChooseInitialKind(int index, int count)
        {
            if (Faction == MissionFaction.Automatons)
            {
                if (difficulty.Level >= 5 && index == count - 1)
                {
                    return EnemyKind.Hulk;
                }
                if (difficulty.Level >= 4 && index == count - 1)
                {
                    return EnemyKind.ScoutStrider;
                }
                if (difficulty.Level >= 3 && index == count - 1)
                {
                    return EnemyKind.Devastator;
                }
                if (difficulty.Level >= 2 && index == count - 2)
                {
                    return random.NextDouble() < 0.35
                        ? EnemyKind.Trooper
                        : EnemyKind.Berserker;
                }
                return random.NextDouble() < GetRangedRatio()
                    ? EnemyKind.Trooper
                    : EnemyKind.Berserker;
            }

            if (difficulty.Level >= 5 && index == count - 1)
            {
                return EnemyKind.Charger;
            }
            if (difficulty.Level >= 4 && index == count - 1)
            {
                return EnemyKind.BileSpewer;
            }
            if (difficulty.Level >= 3 && index == count - 1)
            {
                return EnemyKind.Hunter;
            }
            if (difficulty.Level >= 2 && index == count - 2)
            {
                return EnemyKind.Warrior;
            }
            return EnemyKind.Scavenger;
        }

        private IEnumerator SpawnWave()
        {
            if(!encounterActive || encounterSource==null || !encounterSource.CanSpawnEnemies)encounterActive = SelectEncounter();
            if (!encounterActive) { FinishReinforcementWave(); yield break; }
            int budget = Mathf.RoundToInt(GetCurrentWaveBudget() * Mathf.Lerp(0.65f, 1f, combatPressure));
            int spawned = 0;
            int attempts = 0;
            while (budget > 0 && SpawnSlotsAvailable > 0 && NearbyEnemies < NearbyPopulationTarget && attempts++ < 60)
            {
                if(IsRecoveryPeriod || Player==null || !Player.IsAlive)break;
                EnemyKind kind = ChooseWaveKind(budget);
                int cost = KindCost(kind);
                if (cost > budget && spawned > 0)
                {
                    break;
                }

                if (SpawnAtGroupEdge(kind))
                {
                    budget -= cost;
                    spawned++;
                }
                yield return new WaitForSeconds(0.55f + (float)random.NextDouble() * 0.6f);
            }
            if (spawned > 0 && encounterSource != null)
                sourceCooldowns[encounterSource] = Time.time + 42f + (float)random.NextDouble() * 22f;
            encounterActive = false;
            FinishReinforcementWave();
        }

        private EnemyKind ChooseWaveKind(int remainingBudget)
        {
            EnemyKind[] candidates = Faction == MissionFaction.Automatons
                ? new[] { EnemyKind.Berserker, EnemyKind.Trooper, EnemyKind.Devastator, EnemyKind.ScoutStrider,
                    EnemyKind.Hulk, EnemyKind.RocketTrooper, EnemyKind.RocketDevastator, EnemyKind.AnnihilatorTank, EnemyKind.Gunship }
                : new[] { EnemyKind.Scavenger, EnemyKind.Warrior, EnemyKind.Hunter, EnemyKind.BileSpewer,
                    EnemyKind.Charger, EnemyKind.Titan, EnemyKind.HiveGuard, EnemyKind.BroodCommander, EnemyKind.Stalker, EnemyKind.Shrieker };
            int rangedAlive = 0;
            int heavyAlive = 0;
            foreach (EnemyController enemy in EnemyController.Active)
            {
                if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy
                    || (enemy.Position - Player.transform.position).sqrMagnitude > 75f * 75f) continue;
                if (enemy.Faction == MissionFaction.Automatons && enemy.Kind != EnemyKind.Berserker) rangedAlive++;
                if (enemy.ArmorTier == ArmorClass.Heavy) heavyAlive++;
            }
            for (int attempt = 0; attempt < 35; attempt++)
            {
                EnemyKind kind = candidates[random.Next(candidates.Length)];
                int minimumLevel = kind == EnemyKind.Titan || kind == EnemyKind.AnnihilatorTank
                    || kind == EnemyKind.Gunship || kind == EnemyKind.Stalker ? 4
                    : KindCost(kind) >= 7 ? 3 : kind == EnemyKind.HiveGuard || kind == EnemyKind.RocketTrooper ? 2 : 1;
                if (difficulty.Level < minimumLevel || KindCost(kind) > remainingBudget) continue;
                if (KindCost(kind) >= 12 && heavyAlive >= 2) continue;
                if (Faction == MissionFaction.Automatons && kind != EnemyKind.Berserker
                    && (rangedAlive >= 2 + difficulty.Level || random.NextDouble() > GetRangedRatio())) continue;
                return kind;
            }
            return Faction == MissionFaction.Automatons && remainingBudget >= 4 ? EnemyKind.Berserker
                : Faction == MissionFaction.Automatons ? EnemyKind.Trooper : EnemyKind.Scavenger;
        }

        private float GetRangedRatio()
        {
            switch (difficulty.Level)
            {
                case 1:
                    return 0.15f;
                case 2:
                    return 0.2f;
                case 3:
                    return 0.27f;
                case 4:
                    return 0.33f;
                default:
                    return 0.4f;
            }
        }

        public static int KindCost(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.HiveGuard: return 5;
                case EnemyKind.PheromoneCaller: return 4;
                case EnemyKind.BroodCommander: return 7;
                case EnemyKind.Stalker: return 6;
                case EnemyKind.Shrieker: return 3;
                case EnemyKind.RocketTrooper: return 4;
                case EnemyKind.RocketDevastator: return 9;
                case EnemyKind.AnnihilatorTank: return 16;
                case EnemyKind.Gunship: return 10;
                case EnemyKind.Charger:
                case EnemyKind.Devastator:
                    return 8;
                case EnemyKind.BileSpewer:
                case EnemyKind.ScoutStrider:
                    return 7;
                case EnemyKind.Hulk:
                    return 14;
                case EnemyKind.Titan:
                    return 22;
                case EnemyKind.Berserker:
                    return 4;
                case EnemyKind.Hunter:
                    return 3;
                case EnemyKind.Warrior:
                    return 3;
                case EnemyKind.Trooper:
                    return 2;
                default:
                    return 1;
            }
        }

        private bool SelectEncounter()
        {
            encounterSource = null;
            float totalWeight = 0f;
            foreach (NestObjective source in context.Nests)
            {
                if (source == null || !source.CanSpawnEnemies
                    || sourceCooldowns.TryGetValue(source, out float ready) && Time.time < ready) continue;
                float distance = (source.SpawnPosition - Player.transform.position).sqrMagnitude;
                if (distance > 12f * 12f)
                {
                    float weight = 1f / Mathf.Max(24f, Mathf.Sqrt(distance));
                    totalWeight += weight;
                    if (random.NextDouble() * totalWeight < weight) encounterSource = source;
                }
            }
            if (encounterSource != null)
            {
                encounterCenter = encounterSource.SpawnPosition;
                return true;
            }
            return false;
        }

        private bool SpawnAtGroupEdge(EnemyKind kind)
        {
            if (!encounterActive) encounterActive = SelectEncounter();
            if (!encounterActive || encounterSource == null || !encounterSource.CanSpawnEnemies) return false;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                if (!SpawnFromObjective(encounterSource, kind)) continue;
                if (lastSpawned != null)
                {
                    Vector3 destination = Time.time - lastGunfireTime < 12f
                        ? lastGunfirePosition : Player.transform.position;
                    if (combatPressure > 0.25f && (destination - encounterCenter).sqrMagnitude < 180f * 180f)
                        lastSpawned.Investigate(destination);
                }
                return true;
            }
            return false;
        }

        internal bool SpawnFromObjective(NestObjective objective, EnemyKind kind)
        {
            if (objective == null || !objective.CanSpawnEnemies) return false;
            for (int attempt = 0; attempt < 6; attempt++)
                if (SpawnNear(objective.SpawnPosition, kind, 2f, Faction == MissionFaction.Terminids ? 7f : 4f))
                {
                    EnemyRoadNetwork.Road road = Roads.From(objective);
                    if (road != null) lastSpawned.AssignPatrol(road.PatrolRoute(road.Destination == objective), random.Next(6));
                    return true;
                }
            return false;
        }

        internal bool ReserveReinforcementCall(EnemyController caller)
        {
            if (caller != null && DefenceDisrupted(caller.Position)) return false;
            if (caller == null || caller.IsDead || caller.Faction != Faction || AliveEnemies >= MaxAlive
                || initialPopulation || waveInProgress || IsRecoveryPeriod || Time.time < nextWaveAllowed
                || Time.time < nextCallTime || ActiveSpawnSources == 0
                || reservedCaller != null && !reservedCaller.IsDead && Time.time < callReservationUntil) return false;
            reservedCaller = caller;
            callReservationUntil = Time.time + 4f;
            return true;
        }

        internal void CancelReinforcementCall(EnemyController caller)
        {
            if (reservedCaller == caller) reservedCaller = null;
        }

        internal bool CompleteReinforcementCall(EnemyController caller)
        {
            if (reservedCaller != caller || caller == null || caller.IsDead || caller.IsStunned
                || Time.time > callReservationUntil || ActiveSpawnSources == 0) return false;
            if(DefenceDisrupted(caller.Position)){reservedCaller=null;return false;}
            if(!TryBeginReinforcementWave()) {reservedCaller=null;return false;}
            reservedCaller = null;
            nextCallTime = Time.time + RandomRange(65f, 100f);
            ReinforcementCalls++;
            Vector3 destination = caller.Position;
            if (Faction == MissionFaction.Terminids)
            {
                RuntimeEffects.PheromoneSmoke(destination + Vector3.up * 1.1f, 6f);
                StartCoroutine(SpawnCalledBreach(destination));
            }
            else
            {
                RuntimeEffects.SignalFlare(destination + Vector3.up * 1.8f);
                StartCoroutine(SpawnCalledFactorySquad(destination));
            }
            return true;
        }

        internal bool RequestExtractionAssault(Vector3 destination)
        {
            if(context==null || context.Frontier==null || context.Game.State!=GameState.Playing || Player==null || !Player.IsAlive
                || ActiveSpawnSources==0 || NearbyEnemies>=NearbyPopulationTarget || !TryBeginReinforcementWave())return false;
            WaveCount++;
            if(Faction==MissionFaction.Terminids)StartCoroutine(SpawnBreach(destination,true));
            else StartCoroutine(SpawnCalledFactorySquad(destination));
            return true;
        }

        private IEnumerator SpawnCalledBreach(Vector3 destination) {return SpawnBreach(destination,false);}

        private IEnumerator SpawnBreach(Vector3 destination,bool extraction)
        {
            Vector2 offset = UnityEngine.Random.insideUnitCircle.normalized * RandomRange(17f, 26f);
            Vector3 breach = destination + new Vector3(offset.x, 0f, offset.y);
            breach = FindValidSpawnPosition(breach, EnemyKind.Scavenger);
            if (float.IsNaN(breach.x)) {FinishReinforcementWave();yield break;}
            RuntimeEffects.PheromoneSmoke(breach, 8f, true);
            yield return new WaitForSeconds(2f);
            int count = SquadSpawnProfile.Budget(extraction ? random.Next(4,7) : random.Next(5, 9 + DifficultyLevel),SquadProfile.Reinforcement);
            for (int i = 0; i < count && AliveEnemies < MaxAlive; i++)
            {
                Vector2 scatter = UnityEngine.Random.insideUnitCircle * 4f;
                EnemyKind kind=extraction && i==0 && DifficultyLevel>=3 ? EnemyKind.BileSpewer
                    : extraction && i==count-1 && DifficultyLevel>=2 ? EnemyKind.Hunter : ChoosePatrolKind(i);
                if (SpawnEnemy(breach + new Vector3(scatter.x, 0f, scatter.y), kind, false, true))
                    lastSpawned.Investigate(destination);
                yield return new WaitForSeconds(RandomRange(0.35f, 0.8f));
            }
            FinishReinforcementWave();
        }

        private IEnumerator SpawnCalledFactorySquad(Vector3 destination)
        {
            yield return new WaitForSeconds(2.5f);
            NestObjective nearest = null; float best = float.MaxValue;
            foreach (NestObjective source in context.Nests)
                if (source != null && source.CanSpawnEnemies && (source.SpawnPosition - destination).sqrMagnitude < best)
                { best = (source.SpawnPosition - destination).sqrMagnitude; nearest = source; }
            if (nearest == null) {FinishReinforcementWave();yield break;}
            int count = SquadSpawnProfile.Budget(random.Next(3, 6 + DifficultyLevel / 2),SquadProfile.Reinforcement);
            for (int i = 0; i < count && AliveEnemies < MaxAlive; i++)
            {
                if (nearest == null || !nearest.CanSpawnEnemies) {FinishReinforcementWave();yield break;}
                if (SpawnFromObjective(nearest, ChoosePatrolKind(i))) lastSpawned.Investigate(destination);
                yield return new WaitForSeconds(RandomRange(0.7f, 1.2f));
            }
            sourceCooldowns[nearest] = Time.time + RandomRange(50f, 90f);
            FinishReinforcementWave();
        }

        private bool SpawnPatrolNearPlayer(EnemyKind kind)
        {

            if (Player == null) return false;
            Vector3 playerPosition = Player.transform.position;
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = Mathf.Lerp(35f, 48f, (float)random.NextDouble());
            Vector3 desired = playerPosition + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
            float edge = MissionBuilder.MapHalfExtent - 7f;
            desired.x = Mathf.Clamp(desired.x, -edge, edge);
            desired.z = Mathf.Clamp(desired.z, -edge, edge);
            desired.y = MissionBuilder.GetSurfaceHeight(context.Terrain, desired.x, desired.z) + 0.15f;
            return SpawnEnemy(desired, kind);
        }

        private bool SpawnNear(Vector3 center, EnemyKind kind, float minDistance, float maxDistance, bool hidden = false)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = Mathf.Lerp(minDistance, maxDistance, (float)random.NextDouble());
            Vector3 position = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
            float edge = MissionBuilder.MapHalfExtent - 7f;
            position.x = Mathf.Clamp(position.x, -edge, edge);
            position.z = Mathf.Clamp(position.z, -edge, edge);
            position.y = MissionBuilder.GetSurfaceHeight(context.Terrain, position.x, position.z) + 0.15f;
            return SpawnEnemy(position, kind, hidden);
        }

        private EnemyController lastSpawned;
        private bool SpawnEnemy(Vector3 position, EnemyKind kind, bool hidden = false, bool called = false)
        {
            if (AliveEnemies >= MaxAlive || SpawnedInWindow >= WindowLimit) return false;
            if (!initialPopulation && ActiveSpawnSources == 0) return false;
            position = FindValidSpawnPosition(position, kind);
            if (float.IsNaN(position.x)) return false;
            float safeRange = called ? 14f : 24f;
            if (context.Game.Lan.Hosting)
            {
                foreach (var player in context.Game.Lan.Soldiers)
                    if (player != null && player.IsAlive && (position - player.transform.position).sqrMagnitude < safeRange * safeRange) return false;
            }
            else if (Player != null && (position - Player.transform.position).sqrMagnitude < safeRange * safeRange) return false;
            if (hidden && IsSpawnVisible(position)) return false;
            EnemyController enemy = EnemyController.Spawn(
                context.Root,
                position,
                kind,
                difficulty.EnemyHealthMultiplier,
                difficulty.EnemyDamageMultiplier,
                this);
            lastSpawned = enemy;
            RefreshSpawnWindow();
            spawnTimes.Enqueue(Time.time);
            enemy.AssignPatrol(BuildPatrolRoute(position), random.Next(6));
            if (Faction == MissionFaction.Terminids) enemy.BeginEmergence();
            return true;
        }

        internal bool IsSpawnVisible(Vector3 point)
        {
            if (!context.Game.Lan.Hosting) return SeenBy(Player, point);
            foreach (var player in context.Game.Lan.Soldiers) if (SeenBy(player,point)) return true;
            return false;
        }
        private static bool SeenBy(PlayerController player, Vector3 point)
        {
            if (player == null || !player.IsAlive || player.Camera == null) return false;
            Vector3 viewport = player.Camera.WorldToViewportPoint(point + Vector3.up);
            if (viewport.z <= 0f || viewport.x < -0.1f || viewport.x > 1.1f || viewport.y < -0.1f || viewport.y > 1.1f)
                return false;
            RaycastHit hit;
            return !Physics.Linecast(player.Camera.transform.position, point + Vector3.up, out hit,
                ~0, QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(player.transform);
        }

        private Vector3 FindValidSpawnPosition(
            Vector3 desired,
            EnemyKind kind)
        {
            float clearance = kind == EnemyKind.Titan
                ? 4.2f
                : kind == EnemyKind.Hulk
                    ? 3.4f
                    : kind == EnemyKind.Charger
                        ? 2.8f
                        : 2.1f;
            for (int attempt = 0; attempt < 48; attempt++)
            {
                Vector3 candidate = desired;
                if (attempt > 0)
                {
                    float angle = (float)random.NextDouble()
                        * Mathf.PI * 2f;
                    float radius = Mathf.Lerp(
                        clearance,
                        clearance * (attempt < 24 ? 2.4f : 6f),
                        (float)random.NextDouble());
                    candidate += new Vector3(
                        Mathf.Sin(angle) * radius,
                        0f,
                        Mathf.Cos(angle) * radius);
                }

                float edge = MissionBuilder.MapHalfExtent - 7f;
                candidate.x = Mathf.Clamp(candidate.x, -edge, edge);
                candidate.z = Mathf.Clamp(candidate.z, -edge, edge);
                float surfaceHeight = MissionBuilder.GetSurfaceHeight(
                    context.Terrain,
                    candidate.x,
                    candidate.z);
                candidate.y = surfaceHeight + 0.18f;
                if (!IsValidLandSpawn(candidate, clearance))
                {
                    continue;
                }

                return candidate;
            }

            // Skip an obstructed reinforcement instead of embedding it in a building or the river bed.
            return new Vector3(float.NaN, 0f, 0f);
        }

        private bool IsValidLandSpawn(Vector3 position, float clearance)
        {
            if (MissionBuilder.GetWaterDepth(position) > 0.25f)
            {
                return false;
            }
            float radius = Mathf.Min(clearance * 0.5f, 1.8f);
            int count = Physics.OverlapCapsuleNonAlloc(position + Vector3.up * (radius + 0.05f),
                position + Vector3.up * (radius + 1.5f), radius, spawnObstacles, ~0,
                QueryTriggerInteraction.Ignore);
            if (count == spawnObstacles.Length) return false;
            for (int i = 0; i < count; i++)
                if (!(spawnObstacles[i] is TerrainCollider)) return false;

            float centerHeight = MissionBuilder.GetSurfaceHeight(
                context.Terrain,
                position.x,
                position.z);
            float maximumDifference = 0f;
            for (int side = 0; side < 4; side++)
            {
                float angle = side * Mathf.PI * 0.5f;
                float sampleX = position.x + Mathf.Sin(angle) * clearance;
                float sampleZ = position.z + Mathf.Cos(angle) * clearance;
                float sampleHeight = MissionBuilder.GetSurfaceHeight(
                    context.Terrain,
                    sampleX,
                    sampleZ);
                maximumDifference = Mathf.Max(
                    maximumDifference,
                    Mathf.Abs(sampleHeight - centerHeight));
            }

            return maximumDifference < 1.65f;
        }

        private int CountNearbyEnemies(Vector3 position, float range)
        {
            int count = 0;
            float squaredRange = range * range;
            foreach (EnemyController enemy in EnemyController.Active)
                if (enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy && enemy.Faction == Faction
                    && (enemy.Position - position).sqrMagnitude <= squaredRange) count++;
            return count;
        }

        public void NotifyEnemyKilled(EnemyController enemy)
        {
            context?.Expedition?.EnemyCleared(enemy);
            if (Combat != null) Combat.ReleaseFire(enemy);
            InvalidateSpatialCache();
        }
        internal bool DefenceDisrupted(Vector3 point)
        { return context != null && context.Expedition != null && context.Expedition.DefenceDisrupted(point); }
    }
}
