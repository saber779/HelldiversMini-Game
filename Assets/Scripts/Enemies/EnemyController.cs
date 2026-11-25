using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed partial class EnemyController : MonoBehaviour
    {
        public static readonly List<EnemyController> Active = new List<EnemyController>();
        internal const float CorpseLifetime = 9f;
        private static readonly ProfilerMarker BrainMarker = new ProfilerMarker("MiniHelldivers.EnemyBrain");
        private static readonly ProfilerMarker AnimationMarker = new ProfilerMarker("MiniHelldivers.EnemyAnimation");
        private static readonly List<EnemyController> corpses = new List<EnemyController>(32);
        internal const int CorpseLimit = 24;
        internal static int CorpseCount { get { return corpses.Count; } }
        private static int corpseBakeFrame = -1, corpseBakes;
        internal int RangedShotCount { get; private set; }
        internal float LastRangedShotTime { get; private set; }

        public EnemyKind Kind { get; private set; }
        public ArmorClass ArmorTier { get; private set; }
        public bool IsDead { get; private set; }
        public bool IsStunned { get { return stunTimer > 0f; } }
        public bool IsInCombat { get { return hasTarget; } }
        public bool IsPatrolling { get { return !IsDead && !hasTarget && Kind != EnemyKind.PheromoneCaller && patrolRoute != null; } }
        internal float CallingProgress { get { return callWindup > 0f ? 1f - callWindup / 2.3f : -1f; } }
        private float callWindup;
        private float nextCallAttempt;
        public Vector3 PatrolDestination { get { return wanderTarget; } }
        internal bool HasPatrolRoute { get { return patrolRoute != null && patrolRoute.Length > 1; } }
        public float HealthNormalized
        {
            get { return maxHealth > 0f ? Mathf.Clamp01(health / maxHealth) : 0f; }
        }
        public float HeadWorldOffset
        {
            get { return controller != null ? controller.height + 0.42f : 1.2f; }
        }
        public Vector3 HeadHitboxWorldPosition
        {
            get { return headHitbox != null ? headHitbox.position : visualRoot != null
                ? visualRoot.TransformPoint(GetHeadHitboxLocalPosition())
                : transform.TransformPoint(GetHeadHitboxLocalPosition()); }
        }
        public Vector3 Position { get { return transform.position; } }
        public MissionFaction Faction
        {
            get
            {
                return GameContent.GetEnemyFaction(Kind);
            }
        }

        private CharacterController controller;
        private EnemySpawner spawner;
        private Transform target;
        private Transform visualRoot;
        private Transform headHitbox;
        private Transform[] firingSockets;
        private int firingSocketIndex;
        internal Transform[] FiringSockets { get { return firingSockets; } }
        internal EnemyAnimationRig AnimationRig { get; private set; }
        private Vector3 visualVelocity;
        private float attackDuration;
        private float patrolPauseTimer;
        private float health;
        private float maxHealth;
        private float speed;
        private float attackDamage;
        private float attackRange;
        private float attackCooldown;
        private float attackCooldownDuration;
        private float armor;
        private float verticalVelocity;
        private float attackTimer;
        private float specialTimer;
        private float animationAccumulator;
        private float stunTimer;
        private float dashTrailTimer;
        private float gasTimer;
        private float fireTimer;
        private float statusTickTimer;
        private float stuckTimer;
        private Vector3 lastStuckPosition;
        private Vector3 navigationGoal;
        private float navigationGoalUntil;
        internal float NavigationRadius { get { return controller != null ? controller.radius : .5f; } }
        internal float NavigationHeight { get { return controller != null ? controller.height : 2f; } }
        private Vector3 movementIntent;
        private Vector3 detourDirection;
        private float detourTimer;
        private float emergenceRemaining;
        private readonly RaycastHit[] navigationHits = new RaycastHit[24];
        private Vector3 knockbackVelocity;
        private Vector3 baseVisualLocalPosition;
        private float separationRadius;
        private float projectileSpeed;
        private float preferredMinRange;
        private float preferredMaxRange;
        private float targetAcquireRange;
        internal float ReconDetectionRange { get { return targetAcquireRange; } }
        private float nextDefenceCheck, defenceAwareness = 1f;
        internal float DefenceAwarenessMultiplier
        {
            get
            {
                if (Time.time >= nextDefenceCheck)
                { nextDefenceCheck=Time.time+.5f;defenceAwareness=spawner!=null && spawner.DefenceDisrupted(Position) ? .65f : 1f; }
                return defenceAwareness;
            }
        }
        private float targetLoseRange;
        private float nextWaterRippleTime;
        private Vector3 lastWaterRipplePosition;
        private float wanderTimer;
        private Vector3[] patrolRoute;
        private int patrolWaypoint;
        private Vector3 patrolOffset;
        private float investigationTimer;
        private Vector3 investigationPoint;
        private Vector3 searchCenter;
        private float nextSearchDecision;
        private bool searchingContact;
        private readonly EnemyAwareness awareness=new EnemyAwareness();
        private Vector3 observedPlayerPosition;
        internal float AlertProgress {get {return awareness.Progress;} }
        internal EnemyAwarenessState AwarenessState {get {return hasTarget?EnemyAwarenessState.Engaged:
            searchingContact&&investigationTimer>0?EnemyAwarenessState.Searching:investigationTimer>0?EnemyAwarenessState.Investigating:
            awareness.Progress>.04f?EnemyAwarenessState.Suspicious:EnemyAwarenessState.Patrol;} }
        private float nextPatrolNavigation;
        private Vector3 patrolDirection;
        private float lostSightTimer;
        private Vector3 wanderCenter;
        private Vector3 wanderTarget;
        private bool attackApplied;
        private bool ranged;
        private bool heavyCharger;
        private bool hasTarget;
        private int specialState;
        private Vector3 chargeDirection;
        private bool chargeHit;
        private Vector3 committedAttackDirection, committedAimPoint;
        private bool hasCommittedAim;
        private bool firingBurst;
        private bool flying;
        private float suppressionTimer;
        private float rangedWindupProgress = -1f;
        internal float RangedWindupProgress { get { return rangedWindupProgress; } }
        private Color projectileColor;
        private Coroutine flashRoutine;
        private float flashUntil;
        private readonly List<Renderer> renderers = new List<Renderer>();
        private readonly List<Material[]> originalMaterials = new List<Material[]>();
        private readonly List<Material[]> flashMaterials = new List<Material[]>();
        private readonly List<Mesh> modelMeshes = new List<Mesh>();
        private readonly List<EnemyController> neighbours = new List<EnemyController>(24);
        private Vector3 cachedSeparation;
        private float nextSeparationTime, nextSightTime, nextShadowTime;
        private bool cachedSight;
        private int flankRole;
        private float flankPhase, nextContactReport;
        private float nextCombatNavigation;
        private Vector3 cachedNavigationDirection, cachedNavigationIntent;
        private float nextCoverSearch, nextManeuverChange, coverExpires;
        private Vector3 coverPosition, peekPosition, maneuverGoal;
        private bool hasTacticalCover, tacticalPeek;
        private Collider tacticalCoverObstacle;
        internal bool HasTacticalCover { get { return hasTacticalCover; } }
        internal bool IsSuppressed { get { return suppressionTimer>0f; } }
        internal Vector3 TacticalCoverPosition { get { return coverPosition; } }
        internal int FlankRole { get { return flankRole; } }
        public EnemyPartDamage PartDamage { get; private set; }
        internal float MaximumHealth { get { return maxHealth; } }
        internal bool CanUseRangedWeapon { get { return PartDamage == null || PartDamage.HasRangedWeapon; } }
        private bool flankCommitted, flankCompleted;
        private Vector3 flankWaypoint, flankTargetSnapshot;
        private float flankDeadline;
        private float nextPatrolDecision, nextVisibilityCheck;
        private bool visualVisible = true;
        internal int PatrolDecisionCount { get; private set; }

        public static EnemyController Spawn(
            Transform parent,
            Vector3 position,
            EnemyKind kind,
            float healthMultiplier,
            float damageMultiplier,
            EnemySpawner owner)
        {
            GameObject root = new GameObject(kind.ToString());
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            CharacterController characterController = root.AddComponent<CharacterController>();
            EnemyController enemy = root.AddComponent<EnemyController>();
            enemy.controller = characterController;
            enemy.spawner = owner;
            enemy.Kind = kind;
            enemy.target = owner.Player.transform;
            enemy.wanderCenter = position;
            enemy.wanderTarget = position;
            enemy.ConfigureStats(healthMultiplier, damageMultiplier);
            enemy.flankRole = enemy.Faction == MissionFaction.Terminids && Random.value < .70f
                ? 0 : Random.value < .5f ? -1 : 1;
            enemy.flankPhase = Random.Range(0f, Mathf.PI * 2f);
            enemy.nextCoverSearch = Time.time + Random.Range(.2f, 1.2f);
            enemy.nextSightTime = Time.time + Random.Range(0f, .18f);
            enemy.nextPatrolDecision = Time.time + Random.Range(0f, .18f);
            enemy.animationAccumulator = Random.Range(0f, .25f);
            enemy.nextVisibilityCheck = Time.time + Random.Range(0f, .3f);
            enemy.BuildVisual();
            Active.Add(enemy);
            owner.InvalidateSpatialCache();
            return enemy;
        }

        private void ConfigureStats(float healthMultiplier, float damageMultiplier)
        {
            ranged = false;
            heavyCharger = false;
            separationRadius = 1.35f;
            preferredMinRange = 0f;
            preferredMaxRange = 0f;
            projectileSpeed = 30f;
            projectileColor = new Color(1f, 0.12f, 0.03f);

            switch (Kind)
            {
                case EnemyKind.PheromoneCaller:
                    ArmorTier = ArmorClass.Light;
                    SetStats(150f * healthMultiplier, 0f, 0f, 0f, 3f, 1f, 1.5f, 0.7f);
                    break;
                case EnemyKind.HiveGuard:
                    ArmorTier = ArmorClass.Heavy;
                    SetStats(280f * healthMultiplier, 2.3f, 21f * damageMultiplier, 2.3f, 1.95f, 14f, 1.5f, 0.64f);
                    break;
                case EnemyKind.BroodCommander:
                    ArmorTier = ArmorClass.Medium;
                    SetStats(400f * healthMultiplier, 3.4f, 28f * damageMultiplier, 2.6f, 2f, 10f, 1.8f, 0.73f);
                    break;
                case EnemyKind.Stalker:
                    ArmorTier = ArmorClass.Medium;
                    SetStats(300f * healthMultiplier, 5.2f, 23f * damageMultiplier, 2.2f, 2.3f, 6f, 1.3f, 0.58f);
                    break;
                case EnemyKind.Shrieker:
                    ArmorTier = ArmorClass.Light;
                    SetStats(80f * healthMultiplier, 4.9f, 12f * damageMultiplier, 2f, 2.8f, 0f, 0.85f, 0.5f);
                    flying = true;
                    break;
                case EnemyKind.RocketTrooper:
                case EnemyKind.RocketDevastator:
                    bool rocketHeavy = Kind == EnemyKind.RocketDevastator;
                    ArmorTier = rocketHeavy ? ArmorClass.Medium : ArmorClass.Light;
                    SetStats((rocketHeavy ? 380f : 85f) * healthMultiplier, rocketHeavy ? 2f : 2.8f,
                        30f * damageMultiplier, 2f, 3.8f, rocketHeavy ? 12f : 2f, rocketHeavy ? 2.05f : 1.65f, rocketHeavy ? 0.64f : 0.43f);
                    ranged = true;
                    preferredMinRange = 12f;
                    preferredMaxRange = 28f;
                    projectileSpeed = 20f;
                    break;
                case EnemyKind.AnnihilatorTank:
                    ArmorTier = ArmorClass.Heavy;
                    SetStats(1500f * healthMultiplier, 1.2f, 42f * damageMultiplier, 2.5f, 5.2f, 32f, 1.5f, 1.5f);
                    ranged = true;
                    preferredMinRange = 14f;
                    preferredMaxRange = 35f;
                    projectileSpeed = 25f;
                    separationRadius = 3.2f;
                    break;
                case EnemyKind.Gunship:
                    ArmorTier = ArmorClass.Medium;
                    SetStats(340f * healthMultiplier, 3.6f, 16f * damageMultiplier, 2f, 3.8f, 9f, 0.9f, 0.7f);
                    flying = true;
                    ranged = true;
                    preferredMinRange = 13f;
                    preferredMaxRange = 26f;
                    projectileSpeed = 27f;
                    break;
                case EnemyKind.Warrior:
                    ArmorTier = ArmorClass.Medium;
                    SetStats(145f * healthMultiplier, 3.05f, 20f * damageMultiplier, 2.15f, 1.55f, 6f, 1.55f, 0.55f);
                    break;

                case EnemyKind.Charger:
                    ArmorTier = ArmorClass.Heavy;
                    SetStats(500f * healthMultiplier, 2.25f, 38f * damageMultiplier, 2.75f, 2.85f, 18f, 2.1f, 0.92f);
                    heavyCharger = true;
                    separationRadius = 2.1f;
                    break;

                case EnemyKind.Hunter:
                    ArmorTier = ArmorClass.Light;
                    SetStats(110f * healthMultiplier, 4.95f, 16f * damageMultiplier, 1.8f, 1.35f, 2f, 1.15f, 0.43f);
                    break;

                case EnemyKind.BileSpewer:
                    ArmorTier = ArmorClass.Medium;
                    SetStats(260f * healthMultiplier, 2.35f, 25f * damageMultiplier, 2.2f, 3.5f, 7f, 1.55f, 0.62f);
                    ranged = true;
                    preferredMinRange = 8f;
                    preferredMaxRange = 16f;
                    projectileSpeed = 20f;
                    projectileColor = new Color(0.6f, 0.95f, 0.08f);
                    separationRadius = 1.8f;
                    break;

                case EnemyKind.Titan:
                    ArmorTier = ArmorClass.Heavy;
                    SetStats(2200f * healthMultiplier, 1.72f, 70f * damageMultiplier, 4.2f, 3.8f, 38f, 4.8f, 1.5f);
                    heavyCharger = true;
                    separationRadius = 3.8f;
                    break;

                case EnemyKind.Trooper:
                    ArmorTier = ArmorClass.Light;
                    SetStats(75f * healthMultiplier, 3.25f, 14f * damageMultiplier, 1.8f, 1.65f, 2f, 1.65f, 0.43f);
                    ranged = true;
                    preferredMinRange = 7f;
                    preferredMaxRange = 18f;
                    projectileSpeed = 35f;
                    break;

                case EnemyKind.Berserker:
                    ArmorTier = ArmorClass.Light;
                    SetStats(190f * healthMultiplier, 4.25f, 24f * damageMultiplier, 2f, 1.25f, 5f, 1.78f, 0.48f);
                    separationRadius = 1.55f;
                    break;

                case EnemyKind.Devastator:
                    ArmorTier = ArmorClass.Medium;
                    SetStats(380f * healthMultiplier, 2.4f, 22f * damageMultiplier, 2.1f, 2.05f, 12f, 2.05f, 0.64f);
                    ranged = true;
                    preferredMinRange = 10f;
                    preferredMaxRange = 25f;
                    projectileSpeed = 38f;
                    separationRadius = 2f;
                    break;

                case EnemyKind.ScoutStrider:
                    ArmorTier = ArmorClass.Medium;
                    SetStats(260f * healthMultiplier, 3.85f, 18f * damageMultiplier, 2f, 2.2f, 8f, 2.45f, 0.7f);
                    ranged = true;
                    preferredMinRange = 8f;
                    preferredMaxRange = 22f;
                    projectileSpeed = 40f;
                    separationRadius = 1.9f;
                    break;

                case EnemyKind.Hulk:
                    ArmorTier = ArmorClass.Heavy;
                    SetStats(900f * healthMultiplier, 1.9f, 55f * damageMultiplier, 3.2f, 3.25f, 30f, 3f, 1.08f);
                    heavyCharger = true;
                    separationRadius = 2.7f;
                    projectileSpeed = 31f;
                    break;

                default:
                    ArmorTier = ArmorClass.Light;
                    SetStats(55f * healthMultiplier, 4.2f, 9f * damageMultiplier, 1.65f, 1.15f, 0f, 0.85f, 0.42f);
                    break;
            }

            controller.skinWidth = 0.035f;
            controller.stepOffset = Mathf.Min(GroundTraversal.StepHeight, controller.height * 0.44f);
            controller.slopeLimit = GroundTraversal.SlopeLimit;
            if (spawner != null)
            {
                attackCooldownDuration *= spawner.AttackCooldownMultiplier;
            }
            attackCooldown = Random.Range(0.8f, 2.8f);
            targetAcquireRange = ranged || Kind == EnemyKind.PheromoneCaller ? 58f : controller.height >= 2f ? 47f : 41f;
            targetLoseRange = targetAcquireRange + 15f;
        }

        private void SetStats(
            float hp,
            float moveSpeed,
            float damage,
            float range,
            float cooldown,
            float armorValue,
            float height,
            float radius)
        {
            maxHealth = hp;
            health = hp;
            speed = moveSpeed;
            if(Faction==MissionFaction.Terminids) speed*=.78f;
            attackDamage = damage;
            attackRange = range;
            attackCooldownDuration = cooldown;
            armor = armorValue;
            controller.height = height;
            controller.radius = radius;
            controller.center = new Vector3(0f, height * 0.5f, 0f);
        }

        private void Update()
        {
            using (BrainMarker.Auto()) UpdateBrain();
        }

        private void UpdateBrain()
        {
            AnimationRig?.SetGuarding(false);
            if (LanReplica) { TickLanReplica(); return; }
            if (IsDead || GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
            {
                return;
            }

            UpdateStatusEffects();
            if (IsDead)
            {
                return;
            }
            PlayerController player = ResolveTarget();
            if (player == null || !player.IsAlive) return;
            visualVelocity = Vector3.zero;
            attackCooldown = Mathf.Max(0f, attackCooldown - Time.deltaTime);
            suppressionTimer = Mathf.Max(0f, suppressionTimer - Time.deltaTime);
            if (callWindup > 0f && (stunTimer > 0f || suppressionTimer>0f || !player.IsAlive)) CancelCall();
            // Distant squads still patrol continuously; only navigation scans run less often.
            if (!hasTarget && callWindup <= 0f && !firingBurst && stunTimer <= 0f && knockbackVelocity.sqrMagnitude < 0.01f
                && (player.transform.position - transform.position).sqrMagnitude > 110f * 110f)
            {
                emergenceRemaining = Mathf.Max(0f, emergenceRemaining - Time.deltaTime);
                if (emergenceRemaining <= 0f) UpdatePatrol(Time.deltaTime, true);
                return;
            }
            UpdateWaterInteraction();
            UpdateStuckRecovery();
            if (emergenceRemaining > 0f)
            {
                emergenceRemaining = Mathf.Max(0f, emergenceRemaining - Time.deltaTime);
                Move(Vector3.zero);
                return;
            }

            if (stunTimer > 0f)
            {
                stunTimer -= Time.deltaTime;
                attackTimer = 0f;
                if (spawner.Combat != null) spawner.Combat.ReleaseMelee(this);
                specialState = 0;
                attackCooldown = Mathf.Max(attackCooldown, .45f);
                Move(Vector3.zero);
                return;
            }

            Vector3 toTarget = player.transform.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            // Far patrols and enemies outside their acquisition radius need no sight rays.
            if (distance > targetLoseRange + 3f) cachedSight = false;
            else if (Time.time >= nextSightTime && (spawner.Combat == null || spawner.Combat.TrySightProbe(this)))
            {
                cachedSight = HasClearShot(player);
                if(cachedSight)observedPlayerPosition=player.transform.position;
                nextSightTime = Time.time + (hasTarget ? Random.Range(.18f, .28f) : Random.Range(.30f, .45f));
            }
            if (hasTarget)
            {
                if(cachedSight)awareness.Remember(observedPlayerPosition);
                lostSightTimer = cachedSight ? 0f : lostSightTimer + Time.deltaTime;
            }
            bool confirmed=hasTarget || awareness.Observe(cachedSight&&distance<=targetAcquireRange,distance,
                Vector3.Dot(transform.forward,toTarget.normalized),(player.IsProne?.3f:player.IsCrouching?.55f:player.IsRunning?1.25f:1f)*DefenceAwarenessMultiplier,
                investigationTimer>0,Faction==MissionFaction.Terminids,observedPlayerPosition,Time.deltaTime);
            if (hasTarget && (distance > targetLoseRange || lostSightTimer > 1.6f))
            {
                CancelCall();
                hasTarget = false;
                attackTimer = 0f;
                specialState = 0;
                hasTacticalCover = false;
                flankCommitted = flankCompleted = false;
                if (spawner.Combat != null) { spawner.Combat.ReleaseFire(this); spawner.Combat.ReleaseMelee(this); }
                if (spawner.Combat != null) spawner.Combat.ReleaseManeuvers(this);
                awareness.Reset(.2f);
                if(awareness.HasLastSeen)Investigate(awareness.LastSeen);
                else PickWanderTarget();
            }
            else if (!hasTarget && distance <= targetAcquireRange && confirmed)
            {
                hasTarget = true;
                lostSightTimer = 0f;
                nextContactReport = 0f;
                flankCommitted = flankCompleted = false;
                searchingContact=false;
            }

            if (!hasTarget)
            {
                if(awareness.Progress>.08f && cachedSight && distance<=targetAcquireRange)
                {
                    FaceDirection(toTarget.normalized,2.5f);
                    AnimationRig?.SetAlertProgress(awareness.Progress);
                    Move(Vector3.zero);return;
                }
                AnimationRig?.SetAlertProgress(investigationTimer>0?.35f:0f);
                if (Kind == EnemyKind.PheromoneCaller && investigationTimer > 0f)
                {
                    // A rear caller reacts to an ally's last-known contact while
                    // staying at its post; the alert never grants direct sight.
                    investigationTimer = Mathf.Max(0f, investigationTimer - Time.deltaTime);
                    Vector3 contact = investigationPoint - Position; contact.y = 0f;
                    UpdateReinforcementCall(contact.normalized, contact.magnitude);
                    Move(Vector3.zero);
                    return;
                }
                UpdateWander();
                return;
            }

            Vector3 direction = distance > 0.01f ? toTarget / distance : transform.forward;
            AnimationRig?.SetAlertProgress(1f);
            if (cachedSight && Time.time >= nextContactReport && spawner.Combat != null)
            {
                spawner.Combat.ReportContact(this, player.transform.position);
                nextContactReport = Time.time + Random.Range(2.5f, 4f);
            }

            if (UpdateReinforcementCall(direction, distance))
            {
                Move(Vector3.zero);
                return;
            }

            if (Kind == EnemyKind.Shrieker)
            {
                FaceDirection(direction, 6f);
                Move(direction * speed + GetSeparation());
                if (distance < 2.4f && Mathf.Abs(transform.position.y - player.transform.position.y) < 1.8f
                    && attackCooldown <= 0f)
                {
                    DamagePlayer(player, direction);
                    attackCooldown = attackCooldownDuration;
                }
            }
            else if (ranged && !CanUseRangedWeapon && flying)
            {
                FaceDirection(-direction, 3f);
                Move(-direction * speed * .5f + GetSeparation());
            }
            else if (ranged && CanUseRangedWeapon)
            {
                UpdateRanged(player, direction, distance);
            }
            else if (Kind == EnemyKind.Hunter || Kind == EnemyKind.Stalker)
            {
                UpdateHunter(player, direction, distance);
            }
            else if (heavyCharger)
            {
                UpdateHeavyCharge(player, direction, distance);
            }
            else
            {
                UpdateMelee(player, direction, distance);
            }

        }

        private void UpdateStuckRecovery()
        {
            if (flying) return;
            Vector3 traveled = transform.position - lastStuckPosition;
            traveled.y = 0f;
            lastStuckPosition = transform.position;
            detourTimer = Mathf.Max(0f, detourTimer - Time.deltaTime);
            if (movementIntent.sqrMagnitude < 0.1f || stunTimer > 0f)
            {
                stuckTimer = 0f;
                return;
            }
            stuckTimer = traveled.magnitude < 0.02f ? stuckTimer + Time.deltaTime : 0f;
            if (stuckTimer < 0.8f) return;
            stuckTimer = 0f;
            detourDirection = ChooseWalkDirection(movementIntent.normalized, true);
            detourTimer = 1.8f;
        }

        private bool UpdateReinforcementCall(Vector3 direction, float distance)
        {
            bool stationary = Kind == EnemyKind.PheromoneCaller;
            bool signalTrooper = Kind == EnemyKind.Trooper || Kind == EnemyKind.RocketTrooper;
            if (!stationary && !signalTrooper) return false;
            if (callWindup <= 0f && Time.time >= nextCallAttempt && distance < (stationary ? 48f : 40f)
                && distance > 8f && !firingBurst && suppressionTimer<=0f && spawner.ReserveReinforcementCall(this))
            {
                callWindup = 2.3f;
                CombatAudio.Play(transform.parent, stationary ? "bug_call" : "robot_call", Position, .68f, 2);
                nextCallAttempt = Time.time + 35f;
                RuntimeEffects.AttackTelegraph(Position, stationary ? new Color(0.95f, 0.63f, 0.1f)
                    : new Color(1f, 0.1f, 0.06f), 1.2f, 2.3f);
            }
            if (callWindup > 0f)
            {
                FaceDirection(direction, 2f);
                callWindup -= Time.deltaTime;
                if (callWindup <= 0f) spawner.CompleteReinforcementCall(this);
                return true;
            }
            return stationary;
        }

        private void CancelCall()
        {
            if (spawner != null) spawner.CancelReinforcementCall(this);
            callWindup = 0f;
            nextCallAttempt = Mathf.Max(nextCallAttempt, Time.time + 12f);
        }

        private bool CanWalkDirection(Vector3 direction)
        {
            float lookAhead = Mathf.Max(1.6f, controller.radius * 1.65f);
            Vector3 candidate = transform.position + direction * lookAhead;
            float edge = MissionBuilder.MapHalfExtent - controller.radius - 1f;
            if (Mathf.Abs(candidate.x) > edge || Mathf.Abs(candidate.z) > edge) return false;
            float ground = MissionBuilder.GetSurfaceHeight(spawner.Terrain, transform.position.x, transform.position.z);
            float nextGround = MissionBuilder.GetSurfaceHeight(spawner.Terrain, candidate.x, candidate.z);
            if (!GroundTraversal.CanRise(nextGround - ground, lookAhead)
                || MissionBuilder.GetWaterDepth(candidate) > 1.05f) return false;
            // Terrain/water checks always run. If this frame's obstacle lookahead
            // budget is exhausted, capsule collision still prevents entering cover.
            if (spawner.Combat != null && !spawner.Combat.TryNavigationProbe()) return true;
            Vector3 origin = transform.position + Vector3.up * (controller.radius + controller.stepOffset + 0.05f);
            Vector3 slopeDirection = (direction * lookAhead + Vector3.up * (nextGround - ground)).normalized;
            int count = Physics.SphereCastNonAlloc(origin, controller.radius * 0.65f, slopeDirection,
                navigationHits, lookAhead, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider obstacle = navigationHits[i].collider;
                if (obstacle.transform.IsChildOf(transform)
                    || obstacle.GetComponentInParent<EnemyController>() != null
                    || obstacle.GetComponentInParent<PlayerController>() != null) continue;
                RaycastHit hit = navigationHits[i];
                if (GroundTraversal.IsWalkableNormal(hit.normal)
                    && GroundTraversal.CanRise(hit.point.y - transform.position.y, hit.distance)) continue;
                return false;
            }
            return true;
        }

        private Vector3 ChooseWalkDirection(Vector3 wanted, bool escape)
        {
            if (spawner == null || spawner.Terrain == null || flying) return wanted;
            Vector3 goal=navigationGoalUntil>Time.time ? navigationGoal : Position+wanted*36f;
            if(navigationGoalUntil<=Time.time && hasTarget && target!=null)
            {Vector3 approach=target.position-Position;approach.y=0;if(Vector3.Dot(approach.normalized,wanted)>.85f)goal=target.position;}
            // Retain a computed corridor until its corner is reached. Direct
            // lookahead alone cannot escape a U-shaped wall or find a dry ford.
            if(spawner.Navigation!=null && spawner.Navigation.SteerExisting(this,goal,out Vector3 routed))return routed;
            if (!escape && CanWalkDirection(wanted)) return wanted;
            if(spawner.Navigation!=null && spawner.Navigation.Steer(this,goal,out routed))return routed;
            Vector3 best = Vector3.zero;
            float bestScore = float.MinValue;
            float sideBias = (GetInstanceID() & 1) == 0 ? 1f : -1f;
            for (int step = 1; step <= 6; step++)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 direction = Quaternion.Euler(0f, step * 30f * side, 0f) * wanted;
                    if (!CanWalkDirection(direction)) continue;
                    float score = Vector3.Dot(direction, wanted) + side * sideBias * 0.05f;
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = direction;
                }
            return best;
        }

        internal void BeginEmergence()
        {
            emergenceRemaining = 0.85f;
            RuntimeEffects.Impact(transform.position + Vector3.up * 0.04f, Vector3.up,
                new Color(0.4f, 0.32f, 0.18f));
        }

        private void UpdateWaterInteraction()
        {
            if (Time.time < nextWaterRippleTime)
            {
                return;
            }

            float waterDepth = MissionBuilder.GetWaterDepth(transform.position);
            if (waterDepth < 0.06f)
            {
                return;
            }

            float movement = Vector3.Distance(
                transform.position,
                lastWaterRipplePosition);
            if (movement < 0.08f
                && controller.velocity.sqrMagnitude < 0.05f)
            {
                return;
            }

            float size = Mathf.Clamp01(
                controller.radius / 2.5f
                + waterDepth / 2.5f);
            WaterInteraction.EmitFootstep(transform.position, size);
            nextWaterRippleTime = Time.time + Mathf.Lerp(0.42f, 0.20f, size);
            lastWaterRipplePosition = transform.position;
        }

        private void UpdateStatusEffects()
        {
            bool active = gasTimer > 0f || fireTimer > 0f;
            if (!active)
            {
                statusTickTimer = 0f;
                return;
            }

            gasTimer = Mathf.Max(0f, gasTimer - Time.deltaTime);
            fireTimer = Mathf.Max(0f, fireTimer - Time.deltaTime);
            statusTickTimer -= Time.deltaTime;
            if (statusTickTimer > 0f)
            {
                return;
            }

            statusTickTimer = 0.5f;
            float damage = (gasTimer > 0f ? 5f : 0f) + (fireTimer > 0f ? 13f : 0f);
            if (damage <= 0f)
            {
                return;
            }

            health -= damage;
            RuntimeEffects.Impact(
                transform.position + Vector3.up * (controller.height * 0.58f),
                Vector3.up,
                fireTimer > 0f
                    ? new Color(1f, 0.38f, 0.03f)
                    : new Color(0.42f, 0.95f, 0.12f));
            if (health <= 0f)
            {
                Die(transform.forward);
            }
        }

        public void RebindPlayer(PlayerController player)
        {
            awareness.Reset();searchingContact=false;
            CancelCall();
            target = player.transform;
            hasTarget = false;
            flankCommitted = flankCompleted = false;
            lostSightTimer = 0f;
            attackTimer = 0f;
            specialState = 0;
            firingBurst = false;
            hasCommittedAim = false;
            hasTacticalCover = false;
            cachedSight = false;
            nextSightTime = 0f;
            nextCombatNavigation = 0f;
            nextManeuverChange = 0f;
            nextCoverSearch = Time.time + Random.Range(.2f, 1.2f);
            if (spawner.Combat != null) { spawner.Combat.ReleaseFire(this); spawner.Combat.ReleaseMelee(this); }
            if (spawner.Combat != null) spawner.Combat.ReleaseManeuvers(this);
            StopAllCoroutines();
            flashRoutine = null;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null) renderers[i].sharedMaterials = originalMaterials[i];
            investigationTimer = 0f;
            PickWanderTarget();
        }

        internal void AssignPatrol(Vector3[] route, int member)
        {
            if (route == null || route.Length < 2) return;
            patrolRoute = route;
            patrolWaypoint = 0;
            float best = float.MaxValue;
            for (int i = 0; i < route.Length / 2 + 1; i++)
                if ((route[i] - Position).sqrMagnitude < best) { best = (route[i] - Position).sqrMagnitude; patrolWaypoint = i; }
            Vector2 offset = Random.insideUnitCircle * 1.4f;
            patrolOffset = new Vector3(offset.x, 0f, offset.y);
            wanderTimer = Random.Range(16f, 34f);
            wanderTarget = route[patrolWaypoint] + patrolOffset;
        }

        internal void Investigate(Vector3 point)
        {
            if (IsDead || hasTarget) return;
            if(investigationTimer<=0f || (point-searchCenter).sqrMagnitude>5f*5f)
            {searchCenter=point;searchingContact=false;nextSearchDecision=0f;}
            investigationPoint = point;
            investigationTimer = 12f;
            nextPatrolNavigation = 0f;
            nextPatrolDecision = 0f;
        }

        internal void OrderObjectiveAssault(Vector3 point)
        {
            if (IsDead || Kind == EnemyKind.PheromoneCaller) return;
            searchCenter=point;searchingContact=false;nextSearchDecision=0f;
            investigationPoint=point;
            investigationTimer=Mathf.Clamp(Vector3.Distance(Position,point)/Mathf.Max(.5f,speed*.6f)+10f,12f,150f);
            wanderTimer=investigationTimer+1f;
            patrolPauseTimer=0f;
            nextPatrolNavigation=0f;
            nextPatrolDecision=0f;
        }

        private void UpdateWander()
        {
            UpdatePatrol(Time.deltaTime, false);
        }

        internal void UpdatePatrol(float deltaTime, bool distant)
        {
            if (Kind == EnemyKind.PheromoneCaller) { MovePatrolStep(Vector3.zero, false, deltaTime); return; }
            investigationTimer = Mathf.Max(0f, investigationTimer - deltaTime);
            if (investigationTimer > 0f) patrolPauseTimer = 0f;
            if (patrolPauseTimer > 0f)
            {
                patrolPauseTimer = Mathf.Max(0f, patrolPauseTimer - deltaTime);
                MovePatrolStep(Vector3.zero, false, deltaTime);
                return;
            }
            wanderTimer -= deltaTime;
            // Movement/collision remain continuous. Only road choice and steering are
            // scheduled; a distant patrol is never removed or moved in large jumps.
            if (Time.time < nextPatrolDecision)
            {
                FaceDirection(patrolDirection, 3.2f);
                Vector3 cachedVelocity = patrolDirection * speed * (investigationTimer > 0f ? .6f : .38f);
                if (!distant) cachedVelocity += GetSeparation() * .45f;
                MovePatrolStep(cachedVelocity, false, deltaTime);
                return;
            }
            nextPatrolDecision = Time.time + (distant ? Random.Range(.5f, .7f) : Random.Range(.12f, .18f));
            PatrolDecisionCount++;
            Vector3 destination = investigationTimer > 0f ? investigationPoint : wanderTarget;
            Vector3 offset = destination - Position;
            offset.y = 0f;
            if (offset.sqrMagnitude < 3f || wanderTimer <= 0f)
            {
                if(investigationTimer>0f && Time.time>=nextSearchDecision && (Position-searchCenter).sqrMagnitude<12f*12f)
                {
                    searchingContact=true;nextSearchDecision=Time.time+Random.Range(1.7f,3f);
                    Vector2 scan=Random.insideUnitCircle*5f;
                    investigationPoint=searchCenter+new Vector3(scan.x,0,scan.y);
                }
                if (offset.sqrMagnitude < 3f && investigationTimer <= 0f && Random.value < 0.025f)
                    patrolPauseTimer = Random.Range(0.6f, 2.3f);
                if (investigationTimer <= 0f) PickWanderTarget();
                destination = investigationTimer > 0f ? investigationPoint : wanderTarget;
                offset = destination - Position;
                offset.y = 0f;
            }
            if (offset.sqrMagnitude < 0.5f) { patrolDirection = Vector3.zero; MovePatrolStep(Vector3.zero, false, deltaTime); return; }
            if (Time.time >= nextPatrolNavigation)
            {
                navigationGoal=destination;navigationGoalUntil=Time.time+1f;
                nextPatrolNavigation = Time.time + (distant ? .45f : .15f);
                patrolDirection = flying ? offset.normalized : ChooseWalkDirection(offset.normalized, false);
            }
            FaceDirection(patrolDirection, 3.2f);
            Vector3 velocity = patrolDirection * speed * (investigationTimer > 0f ? 0.6f : 0.38f);
            if (!distant) velocity += GetSeparation() * 0.45f;
            MovePatrolStep(velocity, false, deltaTime);
        }

        private void PickWanderTarget()
        {
            if (patrolRoute != null && patrolRoute.Length > 1)
            {
                patrolWaypoint = (patrolWaypoint + 1) % patrolRoute.Length;
                wanderTarget = patrolRoute[patrolWaypoint] + patrolOffset;
                wanderTimer = Random.Range(18f, 38f);
                return;
            }
            Vector2 circle = Random.insideUnitCircle * 18f;
            wanderTarget = wanderCenter + new Vector3(circle.x, 0f, circle.y);
            wanderTimer = Random.Range(10f, 18f);
        }

        private void UpdateMelee(PlayerController player, Vector3 direction, float distance)
        {
            if (attackTimer > 0f)
            {
                Move(Vector3.zero);
                attackTimer = Mathf.Max(0f, attackTimer - Time.deltaTime);
                FaceDirection(committedAttackDirection, 10f);
                if (!attackApplied && attackTimer <= attackDuration * (1f - EnemyAttackGeometry.MeleeImpactProgress))
                {
                    attackApplied = true;
                    if (CanLandAttack(player, Position, Position, committedAttackDirection, attackRange + .35f, .2f))
                    {
                        DamagePlayer(player, committedAttackDirection);
                    }
                }
                if (attackTimer <= 0f && spawner.Combat != null) spawner.Combat.ReleaseMelee(this);
                return;
            }

            if (distance <= attackRange && attackCooldown <= 0f)
            {
                float duration = heavyCharger ? .94f : Kind == EnemyKind.Berserker ? .82f
                    : Kind == EnemyKind.Warrior || Kind == EnemyKind.BroodCommander ? .68f : .52f;
                if (spawner.Combat != null && !spawner.Combat.TryReserveMelee(this, duration))
                {
                    attackCooldown = Random.Range(.12f, .24f);
                    FaceDirection(direction, 4f); Move(GetSeparation() * .35f); return;
                }
                attackTimer = duration;
                committedAttackDirection = direction;
                attackDuration = attackTimer;
                attackApplied = false;
                attackCooldown = attackCooldownDuration + attackTimer;
                RuntimeEffects.AttackTelegraph(
                    transform.position,
                    AttackColor,
                    attackRange + 0.35f,
                    attackTimer * EnemyAttackGeometry.MeleeImpactProgress);
                return;
            }

            FaceDirection(direction, 7f);
            if(cachedSight && spawner.Combat!=null && spawner.Combat.TrySupportPosition(this,player.transform.position,out Vector3 support))
            {
                AnimationRig?.SetGuarding(true);
                Vector3 offset=support-Position;offset.y=0f;
                Move((offset.magnitude>1.1f?offset.normalized*speed*.7f:Vector3.zero)+GetSeparation()*.35f);return;
            }
            Vector3 approach = PlanInsectApproach(player.transform.position, direction, distance);
            Vector3 separation = GetSeparation() * (distance < 6f ? .32f : 1f);
            Move(approach * speed + separation);
        }

        // A flank is a short, fixed approach segment. Repeatedly rotating the current
        // player radial vector makes every insect orbit clockwise/counterclockwise.
        internal Vector3 PlanInsectApproach(Vector3 playerPosition, Vector3 direction, float distance)
        {
            if (Faction != MissionFaction.Terminids || flankRole == 0 || flankCompleted) return direction;
            if (distance <= Mathf.Max(5f, attackRange + 1.4f))
            { flankCompleted = true; if (spawner.Combat != null) spawner.Combat.ReleaseManeuvers(this); return direction; }
            if (!flankCommitted)
            {
                float duration = Mathf.Clamp(distance / Mathf.Max(.5f, speed) * .7f, 2f, 6f);
                if (spawner.Combat != null && !spawner.Combat.TryReserveFlank(this, duration))
                { flankCompleted = true; return direction; }
                flankWaypoint = EnemyCombatCoordinator.FlankWaypoint(Position, playerPosition, flankRole, flankPhase);
                flankTargetSnapshot = playerPosition;
                flankDeadline = Time.time + duration;
                flankCommitted = true;
            }
            Vector3 offset = flankWaypoint - Position; offset.y = 0f;
            Vector3 targetTravel = playerPosition - flankTargetSnapshot; targetTravel.y = 0f;
            if (offset.sqrMagnitude < 1.5f * 1.5f || Time.time >= flankDeadline || targetTravel.sqrMagnitude > 7f * 7f
                || Vector3.Dot(offset.normalized, direction) < .4f)
            { flankCompleted = true; if (spawner.Combat != null) spawner.Combat.ReleaseManeuvers(this); return direction; }
            navigationGoal=flankWaypoint;navigationGoalUntil=Time.time+.5f;
            return offset.normalized;
        }

        private void UpdateRanged(PlayerController player, Vector3 direction, float distance)
        {
            Vector3 movement = Vector3.zero;
            if(cachedSight && !firingBurst && spawner.Combat!=null
                && spawner.Combat.TrySupportPosition(this,player.transform.position,out Vector3 support))
            {
                AnimationRig?.SetGuarding(true);
                Vector3 offset=support-Position;offset.y=0f;
                movement=offset.magnitude>1.1f?offset.normalized*speed*.65f:Vector3.zero;
            }
            else if (Faction == MissionFaction.Automatons && !flying && Kind != EnemyKind.AnnihilatorTank)
            {
                movement = PlanRobotMovement(player, direction, distance);
            }
            else if (distance < preferredMinRange)
            {
                movement -= direction * speed;
            }
            else if (distance > preferredMaxRange)
            {
                movement += direction * speed;
            }
            else
            {
                Vector3 strafe = Vector3.Cross(Vector3.up, direction).normalized;
                float sign = Mathf.Sin(Time.time * 0.9f + GetInstanceID() * 0.01f);
                movement += strafe * speed * 0.55f * sign;
            }

            Vector3 facing = firingBurst && hasCommittedAim ? committedAimPoint - Position : direction;
            facing.y = 0f;
            FaceDirection(facing, 8f);
            Move(firingBurst ? Vector3.zero : movement + GetSeparation());

            if (!firingBurst
                && attackCooldown <= 0f
                && suppressionTimer <= 0f
                && distance <= preferredMaxRange + 5f
                && (!hasTacticalCover || tacticalPeek)
                && cachedSight
                && PrepareSafeShot(player))
            {
                float warning = Kind == EnemyKind.AnnihilatorTank ? 1.1f
                    : Kind == EnemyKind.BileSpewer ? .72f : .65f;
                RuntimeEffects.AttackTelegraph(
                    transform.position,
                    projectileColor,
                    controller.radius * 2.4f,
                    warning);
                StartCoroutine(FireAutomatonBurst(player));
            }
        }

        private bool PrepareSafeShot(PlayerController player)
        {
            bool coordinated = spawner.Combat != null;
            if (coordinated && !spawner.Combat.TryReserveFire(this, 4f)) return false;
            if (HasClearShot(player)) return true;
            if (coordinated) spawner.Combat.ReleaseFire(this);
            cachedSight = false;
            nextSightTime = 0f;
            return false;
        }

        private IEnumerator FireAutomatonBurst(PlayerController player)
        {
            firingBurst = true;
            rangedWindupProgress = 0f;
            hasCommittedAim = true;
            committedAimPoint = player.CombatTargetPosition;
            int shotCount = Faction == MissionFaction.Terminids || Kind == EnemyKind.AnnihilatorTank || Kind == EnemyKind.RocketTrooper
                || Kind == EnemyKind.RocketDevastator ? 1 : Random.Range(2, 4);
            attackCooldown = attackCooldownDuration
                + shotCount * 0.5f;
            float windupDuration = Kind == EnemyKind.AnnihilatorTank ? 1.1f
                : Kind == EnemyKind.BileSpewer ? .72f : .65f;
            float windupStarted = Time.time;
            float nextRound = windupStarted + windupDuration;
            float expires = Time.time + 3.7f;

            for (int shot = 0; shot < shotCount; shot++)
            {
                // Keep the windup/shot cadence through pause, and cancel promptly if
                // suppression, a lost target or a destroyed weapon interrupts it.
                while (true)
                {
                    if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
                    { yield return null; continue; }
                    if (IsDead || player == null || !player.IsAlive || !hasTarget || IsStunned
                        || !CanUseRangedWeapon || suppressionTimer > 0f || Time.time >= expires
                        || GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                        break;
                    if (shot == 0 && Time.time < nextRound - .24f)
                        committedAimPoint = Vector3.MoveTowards(committedAimPoint, player.CombatTargetPosition, Time.deltaTime * 3.2f);
                    if (shot == 0) rangedWindupProgress = Mathf.Clamp01((Time.time - windupStarted) / windupDuration);
                    if (Time.time >= nextRound && (spawner.Combat == null || spawner.Combat.TryReleaseShot(this))) break;
                    yield return null;
                }
                if (IsDead
                    || player == null
                    || !player.IsAlive
                    || !hasTarget || IsStunned || !CanUseRangedWeapon || suppressionTimer > 0f || Time.time >= expires
                    || (player.transform.position - Position).sqrMagnitude > (preferredMaxRange + 7f) * (preferredMaxRange + 7f)
                    || !HasClearShot(player)
                    || GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                {
                    break;
                }

                RuntimeEffects.AttackTelegraph(
                    transform.position,
                    projectileColor,
                    controller.radius * 1.8f,
                    0.1f);
                ShootPlayer(player);
                rangedWindupProgress = -1f;
                nextRound = Time.time + .5f;
            }

            firingBurst = false;
            rangedWindupProgress = -1f;
            hasCommittedAim = false;
            if (spawner != null && spawner.Combat != null) spawner.Combat.ReleaseFire(this);
            if (hasTacticalCover)
            {
                tacticalPeek = false;
                nextManeuverChange = Time.time + Random.Range(1.0f, 2.0f);
            }
            attackCooldown = attackCooldownDuration * Random.Range(1.25f, 1.65f);
        }

        private Vector3 PlanRobotMovement(PlayerController player, Vector3 direction, float distance)
        {
            if(hasTacticalCover && (tacticalCoverObstacle==null || !tacticalCoverObstacle.enabled
                || !tacticalCoverObstacle.gameObject.activeInHierarchy))InvalidateCover();
            // Firing is planted. After a burst a robot walks back behind actual cover;
            // neither the attack nor the cover state ever changes transform.position.
            if (firingBurst) return Vector3.zero;
            if (distance < preferredMinRange - 1f)
            {
                hasTacticalCover = false;
                return -direction * speed;
            }
            // Cover behind the unit naturally adds a few meters. Keep the chosen
            // maneuver until the player really leaves the position's usable range;
            // otherwise the approach cancels halfway through and oscillates forward.
            if (distance > preferredMaxRange + (hasTacticalCover ? 7f : 3f))
            {
                hasTacticalCover = false;
                return direction * speed;
            }
            if (hasTacticalCover && (Time.time > coverExpires || stuckTimer > .65f)) hasTacticalCover = false;
            if (!hasTacticalCover && Time.time >= nextCoverSearch)
            {
                nextCoverSearch = Time.time + Random.Range(3.5f, 5.5f);
                if (FindTacticalCover(player, direction))
                {
                    hasTacticalCover = true;
                    tacticalPeek = false;
                    coverExpires = Time.time + Random.Range(10f, 16f);
                    nextManeuverChange = Time.time + Random.Range(1.1f, 2f);
                }
            }
            if (hasTacticalCover)
            {
                if (suppressionTimer > 0f)
                {
                    tacticalPeek = false;
                    spawner.Combat?.EndCoverPeek(this);
                    nextManeuverChange = Time.time + 1f;
                }
                else if(tacticalPeek && spawner.Combat!=null && !spawner.Combat.HasCoverPeek(this))
                {tacticalPeek=false;nextManeuverChange=Time.time+Random.Range(.5f,.9f);}
                else if (Time.time >= nextManeuverChange)
                {
                    if(tacticalPeek)
                    {tacticalPeek=false;spawner.Combat?.EndCoverPeek(this);nextManeuverChange=Time.time+Random.Range(1.2f,2f);}
                    else
                    {
                        float duration=Random.Range(1.6f,2.4f);
                        tacticalPeek=spawner.Combat==null || spawner.Combat.TryBeginCoverPeek(this,coverPosition,duration);
                        nextManeuverChange=Time.time+(tacticalPeek?duration:Random.Range(.35f,.65f));
                    }
                }
                return MoveTowardTacticalGoal(tacticalPeek ? peekPosition : coverPosition);
            }
            if (Time.time >= nextManeuverChange)
            {
                float side = flankRole < 0 ? -1f : 1f;
                Vector3 strafe = Vector3.Cross(Vector3.up, direction) * side;
                maneuverGoal = Position + strafe * Random.Range(2.5f, 5f)
                    - direction * (suppressionTimer > 0f ? 2f : Random.Range(-.5f, .8f));
                nextManeuverChange = Time.time + Random.Range(2.0f, 4.5f);
            }
            return MoveTowardTacticalGoal(maneuverGoal) * .65f;
        }

        private Vector3 MoveTowardTacticalGoal(Vector3 goal)
        {
            navigationGoal=goal;navigationGoalUntil=Time.time+.5f;
            Vector3 offset = goal - Position;
            offset.y = 0f;
            float distance = offset.magnitude;
            return distance <= .45f ? Vector3.zero : offset / distance * speed * Mathf.Clamp01(distance / .9f);
        }

        private bool FindTacticalCover(PlayerController player, Vector3 direction)
        {
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            float bias = flankRole < 0 ? -1f : 1f;
            for (int sample = 0; sample < 4; sample++)
            {
                float sign = sample % 2 == 0 ? bias : -bias;
                Vector3 candidate = Position + side * sign * (sample < 2 ? 3f : 5f) - direction * 1.2f;
                candidate.y = MissionBuilder.GetSurfaceHeight(spawner.Terrain, candidate.x, candidate.z) + .12f;
                Vector3 toPlayer = player.transform.position - candidate; toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > (preferredMaxRange + 4.5f) * (preferredMaxRange + 4.5f)
                    || toPlayer.sqrMagnitude < (preferredMinRange - 1f) * (preferredMinRange - 1f)) continue;
                if (!CanReachTacticalPoint(Position, candidate)) continue;
                if (spawner.Combat != null && !spawner.Combat.TryCoverProbe()) return false;
                RaycastHit coverHit;
                Vector3 playerChest = player.CombatTargetPosition;
                if (!Physics.Linecast(candidate + Vector3.up * controller.height * .72f,
                    playerChest, out coverHit, ~0, QueryTriggerInteraction.Ignore)
                    || coverHit.distance > 4.5f
                    || coverHit.collider.GetComponentInParent<EnemyController>() != null
                    || coverHit.collider.GetComponentInParent<PlayerController>() != null) continue;
                Vector3 peek = candidate + side * sign * Mathf.Max(1.7f, controller.radius * 3f);
                peek.y = MissionBuilder.GetSurfaceHeight(spawner.Terrain, peek.x, peek.z) + .12f;
                if (!CanReachTacticalPoint(candidate, peek)) continue;
                if (spawner.Combat != null && !spawner.Combat.TryCoverProbe()) return false;
                RaycastHit peekHit;
                bool visible = !Physics.Linecast(peek + Vector3.up * controller.height * .72f,
                    playerChest, out peekHit, ~0, QueryTriggerInteraction.Ignore)
                    || peekHit.collider.GetComponentInParent<PlayerController>() == player;
                if (!visible) continue;
                if (spawner.Combat != null && !spawner.Combat.TryReserveCover(this, candidate)) continue;
                coverPosition = candidate;
                peekPosition = peek;
                tacticalCoverObstacle = coverHit.collider;
                return true;
            }
            return false;
        }

        private void InvalidateCover()
        {
            hasTacticalCover=false;tacticalPeek=false;tacticalCoverObstacle=null;
            nextCoverSearch=Time.time+Random.Range(.15f,.5f);
            nextManeuverChange=0f;
            spawner?.Combat?.ReleaseManeuvers(this);
        }
        internal void OnCoverDestroyed(Collider obstacle,Bounds bounds)
        {
            spawner?.Navigation?.Invalidate(bounds);
            if(tacticalCoverObstacle==obstacle)InvalidateCover();
            // A recently chosen detour must not remain after the blocking geometry is gone.
            if(bounds.SqrDistance(Position)<12f*12f)
            {
                nextCombatNavigation=nextPatrolNavigation=nextSightTime=0f;
                detourTimer=0f;stuckTimer=0f;cachedSight=false;
            }
        }

        private bool CanReachTacticalPoint(Vector3 from, Vector3 destination)
        {
            Vector3 horizontal = destination - from;
            horizontal.y = 0f;
            float run = horizontal.magnitude;
            float edge = MissionBuilder.MapHalfExtent - controller.radius - 1f;
            if (run < .1f || Mathf.Abs(destination.x) > edge || Mathf.Abs(destination.z) > edge
                || MissionBuilder.GetWaterDepth(destination) > .75f
                || !GroundTraversal.CanRise(Mathf.Abs(destination.y - from.y), run)) return false;
            Vector3 midpoint = Vector3.Lerp(from, destination, .5f);
            if (MissionBuilder.GetWaterDepth(midpoint) > .75f) return false;
            if (spawner.Combat != null && !spawner.Combat.TryCoverProbe()) return false;
            Vector3 offset = destination - from;
            Vector3 origin = from + Vector3.up * (controller.radius + controller.stepOffset + .08f);
            int count = Physics.SphereCastNonAlloc(origin, controller.radius * .7f, offset.normalized,
                navigationHits, offset.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider obstacle = navigationHits[i].collider;
                if (obstacle.transform.IsChildOf(transform)
                    || obstacle.GetComponentInParent<EnemyController>() != null
                    || obstacle.GetComponentInParent<PlayerController>() != null) continue;
                if (GroundTraversal.IsWalkableNormal(navigationHits[i].normal)) continue;
                return false;
            }
            return count < navigationHits.Length;
        }

        private bool HasClearShot(PlayerController player)
        {
            Vector3 origin = transform.position + Vector3.up * (controller.height * 0.72f)
                + transform.forward * (controller.radius + 0.55f);
            Vector3 targetPoint = player.CombatTargetPosition;
            Vector3 delta = targetPoint - origin;
            if (delta.sqrMagnitude < .001f) return true;
            int count = Physics.RaycastNonAlloc(origin, delta.normalized, navigationHits, delta.magnitude,
                ~0, QueryTriggerInteraction.Ignore);
            if (count == navigationHits.Length) return false;
            Collider closest = null; float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = navigationHits[i];
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest) continue;
                nearest = hit.distance; closest = hit.collider;
            }
            return closest == null || closest.GetComponentInParent<PlayerController>() == player;
        }

        private void UpdateHunter(PlayerController player, Vector3 direction, float distance)
        {
            switch (specialState)
            {
                case 1:
                    Move(Vector3.zero);
                    FaceDirection(chargeDirection, 8f);
                    specialTimer -= Time.deltaTime;
                    if (specialTimer <= 0f)
                    {
                        specialState = 2;
                        specialTimer = 0.72f;
                        chargeHit = false;
                    }
                    break;

                case 2:
                    FaceDirection(chargeDirection, 18f);
                    Vector3 leapStart = Position;
                    bool leapBlocked = !MoveRush(chargeDirection * 8.8f);
                    EmitDashTrail(0.72f);
                    specialTimer -= Time.deltaTime;
                    if (!chargeHit && CanLandAttack(player, leapStart, Position, chargeDirection, 1.65f, -.05f))
                    {
                        chargeHit = true;
                        DamagePlayer(player, chargeDirection);
                    }
                    if (specialTimer <= 0f || leapBlocked)
                    {
                        specialState = 3;
                        specialTimer = 0.34f;
                    }
                    break;

                case 3:
                    Move(Vector3.zero);
                    specialTimer -= Time.deltaTime;
                    if (specialTimer <= 0f)
                    {
                        specialState = 0;
                        attackCooldown = attackCooldownDuration;
                    }
                    break;

                default:
                    if (distance <= 11f && distance >= 4.2f && attackCooldown <= 0f)
                    {
                        specialState = 1;
                        specialTimer = .62f;
                        chargeDirection = direction;
                        RuntimeEffects.AttackLane(Position, chargeDirection, 5f, AttackColor, specialTimer, spawner.Terrain);
                        RuntimeEffects.AttackTelegraph(
                            transform.position,
                            AttackColor,
                            2.1f,
                            specialTimer);
                        return;
                    }
                    UpdateMelee(player, direction, distance);
                    break;
            }
        }

        private void UpdateHeavyCharge(PlayerController player, Vector3 direction, float distance)
        {
            bool isHulk = Kind == EnemyKind.Hulk;
            bool isTitan = Kind == EnemyKind.Titan;
            float chargeSpeed = isTitan ? 7.6f : isHulk ? 8.5f : 9.4f;
            if(!isHulk) chargeSpeed*=.78f;
            float chargeDuration = isTitan ? 2.25f : isHulk ? 1.9f : 1.65f;
            float windup = isTitan ? 1.5f : isHulk ? 1.22f : 0.95f;
            float hitDistance = isTitan ? 4.1f : isHulk ? 2.9f : 2.35f;

            switch (specialState)
            {
                case 1:
                    Move(Vector3.zero);
                    FaceDirection(chargeDirection, 6f);
                    specialTimer -= Time.deltaTime;
                    if (specialTimer <= 0f)
                    {
                        specialState = 2;
                        specialTimer = chargeDuration;
                        chargeHit = false;
                    }
                    break;

                case 2:
                    FaceDirection(chargeDirection, 18f);
                    Vector3 chargeStart = Position;
                    bool chargeBlocked = !MoveRush(chargeDirection * chargeSpeed);
                    EmitDashTrail(isTitan ? 2.25f : isHulk ? 1.45f : 1.05f);
                    specialTimer -= Time.deltaTime;
                    if (!chargeHit && CanLandAttack(player, chargeStart, Position, chargeDirection, hitDistance, -.05f))
                    {
                        chargeHit = true;
                        DamagePlayer(player, chargeDirection);
                    }
                    if (specialTimer <= 0f || chargeBlocked)
                    {
                        specialState = 3;
                        specialTimer = isHulk ? 1.35f : 1f;
                    }
                    break;

                case 3:
                    Move(Vector3.zero);
                    specialTimer -= Time.deltaTime;
                    if (specialTimer <= 0f)
                    {
                        specialState = 0;
                        attackCooldown = attackCooldownDuration;
                    }
                    break;

                default:
                    if (distance <= (isTitan ? 27f : isHulk ? 21f : 17f) && distance > 6.5f && attackCooldown <= 0f)
                    {
                        specialState = 1;
                        specialTimer = windup;
                        chargeDirection = direction;
                        RuntimeEffects.AttackLane(Position, chargeDirection, isTitan ? 9f : 7f, AttackColor, windup, spawner.Terrain);
                        RuntimeEffects.AttackTelegraph(
                            transform.position,
                            AttackColor,
                            isTitan ? 5.2f : isHulk ? 3.4f : 2.8f,
                            windup);
                        return;
                    }

                    if (attackTimer > 0f || distance <= attackRange)
                    {
                        UpdateMelee(player, direction, distance);
                        return;
                    }

                    FaceDirection(direction, 6f);
                    Move(direction * speed + GetSeparation() * 0.7f);
                    break;
            }
        }

        private void ShootPlayer(PlayerController player)
        {
            if (!CanUseRangedWeapon) return;
            if (AnimationRig != null) AnimationRig.NotifyShot();
            Transform muzzle = null;
            if (firingSockets != null && firingSockets.Length > 0)
                for (int attempt=0;attempt<firingSockets.Length;attempt++)
                {
                    int socket=firingSocketIndex++ % firingSockets.Length;
                    if (PartDamage == null || PartDamage.IsSocketFunctional(socket)) { muzzle=firingSockets[socket]; break; }
                }
            Vector3 origin = muzzle != null ? muzzle.position : transform.position
                + Vector3.up * (controller.height * 0.72f)
                + transform.forward * (controller.radius + 0.55f);
            Vector3 targetPoint = hasCommittedAim ? committedAimPoint : player.CombatTargetPosition;
            float distanceFactor = Mathf.Clamp01(Vector3.Distance(origin, targetPoint) / 30f);
            float accuracy = spawner != null
                ? spawner.RangedAccuracy
                : 0.3f;
            if (Kind == EnemyKind.BileSpewer)
            {
                accuracy *= 0.9f;
            }
            else if (Kind == EnemyKind.ScoutStrider)
            {
                accuracy *= 1.08f;
            }
            else if (Kind == EnemyKind.Devastator)
            {
                accuracy *= 0.95f;
            }
            if (player.IsRunning || player.IsDiving) accuracy *= 0.5f;
            accuracy = Mathf.Clamp(accuracy, 0.03f, 0.3f);

            bool predictedHit = Random.value < accuracy;
            Vector3 ideal = (targetPoint - origin).normalized;
            Vector3 right = Vector3.Cross(ideal, Vector3.up).normalized;
            Vector3 up = Vector3.Cross(right, ideal).normalized;
            Vector2 error = predictedHit ? Random.insideUnitCircle * (0.18f + distanceFactor * 0.25f)
                : Random.insideUnitCircle.normalized * Random.Range(1.15f + distanceFactor, 2.3f + distanceFactor * 2f);
            Vector3 aimError = right * error.x + up * error.y;
            Vector3 direction = (targetPoint + aimError - origin).normalized;

            EnemyProjectile projectile = EnemyProjectile.Spawn(
                spawner != null ? spawner.ProjectileRoot : transform.parent,
                origin,
                direction,
                attackDamage * (PartDamage != null ? PartDamage.AttackMultiplier : 1f),
                projectileSpeed,
                Kind == EnemyKind.AnnihilatorTank ? 0.22f : Kind == EnemyKind.RocketTrooper
                    || Kind == EnemyKind.RocketDevastator ? 0.15f : 0.075f,
                projectileColor,
                transform,
                Kind);
            if (projectile == null) return;
            RangedShotCount++;
            LastRangedShotTime = Time.time;
            EnemyAttackEffects.Get(spawner != null ? spawner.ProjectileRoot : transform.parent)
                .Muzzle(origin, direction, EnemyAttackEffects.StyleFor(Kind));
        }

        private bool CanLandAttack(PlayerController player, Vector3 start, Vector3 end,
            Vector3 heading, float reach, float minimumDot)
        {
            if (!EnemyAttackGeometry.Contains(start, end, heading, player.transform.position,
                reach, Mathf.Max(1.35f, controller.height * .7f), minimumDot)) return false;
            Vector3 origin = Position + Vector3.up * Mathf.Min(controller.height * .6f, 1.4f);
            Vector3 delta = player.CombatTargetPosition - origin;
            int count = Physics.RaycastNonAlloc(origin, delta.normalized, navigationHits, delta.magnitude,
                ~0, QueryTriggerInteraction.Ignore);
            if (count == navigationHits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                Collider obstacle = navigationHits[i].collider;
                if (obstacle.transform.IsChildOf(transform)
                    || obstacle.GetComponentInParent<PlayerController>() == player) continue;
                return false;
            }
            return true;
        }

        private void DamagePlayer(PlayerController player, Vector3 direction, float multiplier = 1f)
        {
            player.TakeDamage(attackDamage * multiplier * (PartDamage != null ? PartDamage.AttackMultiplier : 1f));
            CombatAudio.Play(transform.parent, "melee", Position, .6f, 2);
            RuntimeEffects.AttackSlash(
                player.CombatTargetPosition,
                direction,
                AttackColor,
                Kind == EnemyKind.Titan
                    ? 3.6f
                    : Kind == EnemyKind.Hulk || Kind == EnemyKind.Charger
                        ? 2.2f
                        : 1.45f);
            RuntimeEffects.Impact(
                player.CombatTargetPosition,
                -direction,
                Faction == MissionFaction.Automatons
                    ? new Color(1f, 0.35f, 0.05f)
                    : new Color(0.72f, 0.05f, 0.02f));
        }

        private void EmitDashTrail(float size)
        {
            dashTrailTimer -= Time.deltaTime;
            if (dashTrailTimer > 0f)
            {
                return;
            }

            dashTrailTimer = 0.085f;
            RuntimeEffects.DashTrail(
                transform.position + Vector3.up * (controller.height * 0.42f),
                AttackColor,
                size);
        }

        private Color AttackColor
        {
            get
            {
                if (Faction == MissionFaction.Automatons)
                {
                    return Kind == EnemyKind.Berserker
                        ? new Color(1f, 0.34f, 0.05f)
                        : new Color(1f, 0.08f, 0.018f);
                }

                return Kind == EnemyKind.BileSpewer
                    ? new Color(0.62f, 1f, 0.08f)
                    : new Color(1f, 0.22f, 0.025f);
            }
        }

        private void Move(Vector3 horizontalVelocity)
        {
            MovePatrolStep(horizontalVelocity, true, Time.deltaTime);
        }

        private bool MoveRush(Vector3 velocity)
        {
            Vector3 before = Position;
            // A committed rush collides with cover instead of using patrol detours.
            MovePatrolStep(velocity, false, Time.deltaTime);
            Vector3 travelled = Position - before; travelled.y = 0f;
            float requested = velocity.magnitude * Mathf.Min(Time.deltaTime, .05f)
                * (PartDamage != null ? PartDamage.MovementMultiplier : 1f);
            return requested < .025f || Vector3.Dot(travelled, velocity.normalized) >= requested * .22f;
        }

        private void MovePatrolStep(Vector3 horizontalVelocity, bool navigate, float deltaTime)
        {
            // Includes rushes and patrols: losing a leg cannot be bypassed by a
            // hard-coded leap/charge velocity in a different AI state.
            if (PartDamage != null) horizontalVelocity *= PartDamage.MovementMultiplier;
            movementIntent = horizontalVelocity;
            if (navigate && !flying && horizontalVelocity.sqrMagnitude > 0.01f && spawner != null)
            {
                Vector3 wanted = horizontalVelocity.normalized;
                if (Time.time >= nextCombatNavigation || Vector3.Dot(wanted, cachedNavigationIntent) < .8f)
                {
                    cachedNavigationDirection = ChooseWalkDirection(wanted, false);
                    cachedNavigationIntent = wanted;
                    nextCombatNavigation = Time.time + Random.Range(.14f, .22f);
                }
                Vector3 direction = detourTimer > 0f && detourDirection.sqrMagnitude > 0.01f
                    ? detourDirection : cachedNavigationDirection;
                horizontalVelocity = direction * horizontalVelocity.magnitude;
            }
            Vector3 combinedVelocity = horizontalVelocity + knockbackVelocity;
            knockbackVelocity = Vector3.MoveTowards(
                knockbackVelocity,
                Vector3.zero,
                10.5f * deltaTime);

            if (flying)
            {
                float ground = spawner != null && spawner.Terrain != null
                    ? MissionBuilder.GetSurfaceHeight(spawner.Terrain, transform.position.x, transform.position.z)
                    : transform.position.y;
                float height = Kind == EnemyKind.Gunship ? 5.2f : hasTarget && target != null
                    && Vector3.Distance(transform.position, target.position) < 8f ? 0.75f : 3.3f;
                verticalVelocity = Mathf.Clamp((ground + height - transform.position.y) * 2f, -4f, 4f);
            }
            else if (controller.isGrounded)
            {
                verticalVelocity = -2f;
                // A small capsule needs an uphill component as well as gravity. This is a
                // continuous controller move, using the same climb limit as the player.
                if (spawner != null && horizontalVelocity.sqrMagnitude > 0.01f)
                {
                    Vector3 next = transform.position + horizontalVelocity.normalized * Mathf.Max(0.3f, controller.radius);
                    float rise = MissionBuilder.GetSurfaceHeight(spawner.Terrain, next.x, next.z)
                        - MissionBuilder.GetSurfaceHeight(spawner.Terrain, transform.position.x, transform.position.z);
                    float run = Vector2.Distance(new Vector2(next.x, next.z), new Vector2(transform.position.x, transform.position.z));
                    if (rise > 0f && GroundTraversal.CanRise(rise, run))
                        verticalVelocity = rise / run * horizontalVelocity.magnitude;
                }
            }
            else
            {
                verticalVelocity += Physics.gravity.y * deltaTime;
            }

            Vector3 velocity = combinedVelocity;
            velocity.y = verticalVelocity;
            Vector3 before = transform.position;
            controller.Move(velocity * Mathf.Min(deltaTime, 0.05f));
            visualVelocity = (transform.position - before) / Mathf.Max(0.001f, deltaTime);
        }

        private Vector3 GetSeparation()
        {
            if(Time.time<nextSeparationTime) return cachedSeparation;
            nextSeparationTime=Time.time+Random.Range(.08f,.14f);
            if(spawner!=null) spawner.GetNeighbours(Position,neighbours);
            else {neighbours.Clear();neighbours.AddRange(Active);}
            Vector3 separation = Vector3.zero;
            for (int i = 0; i < neighbours.Count; i++)
            {
                EnemyController other = neighbours[i];
                if (other == this || other == null || other.IsDead || !other.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Vector3 offset = transform.position - other.transform.position;
                offset.y = 0f;
                float distance = offset.magnitude;
                if (distance > 0.05f && distance < separationRadius + other.separationRadius)
                {
                    separation += offset.normalized
                        * (separationRadius + other.separationRadius - distance);
                }
            }

            cachedSeparation=Vector3.ClampMagnitude(separation * 1.7f, speed);
            return cachedSeparation;
        }

        private void FaceDirection(Vector3 direction, float turnSpeed)
        {
            if (direction.sqrMagnitude < 0.01f)
            {
                return;
            }

            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                Quaternion.LookRotation(direction, Vector3.up),
                Mathf.Clamp01(Time.deltaTime * turnSpeed));
        }

        public void TakeDamage(
            float rawDamage,
            Vector3 hitPoint,
            Vector3 hitDirection,
            ArmorClass penetration)
        {
            TakeDamageInternal(rawDamage, hitPoint, hitDirection, penetration, ArmorTier, 1f);
        }

        internal CombatHitFeedback LastHitFeedback { get; private set; }
        internal float SuppressionSeconds {get {return suppressionTimer;}}
        internal void SuppressFromNearMiss(float seconds)
        {
            if(IsDead || Kind==EnemyKind.AnnihilatorTank || Kind==EnemyKind.Titan)return;
            suppressionTimer=Mathf.Max(suppressionTimer,Mathf.Min(.8f,seconds)*(Kind==EnemyKind.Hulk?.5f:1f));
        }
        public void TakeHit(float rawDamage, RaycastHit hit, Vector3 hitDirection, ArmorClass penetration)
        {
            if (IsDead) return;
            EnemyPartHitbox part = PartDamage != null ? PartDamage.ResolveHit(hit, hitDirection) : null;
            ArmorClass hitArmor = ArmorTier;
            float damageMultiplier = 1f;
            int brokenBefore = PartDamage != null ? PartDamage.DestroyedPartCount : 0;
            if (part != null && part.Owner == PartDamage)
                PartDamage.ApplyHit(part.PartIndex, rawDamage, penetration, hit.point, hitDirection,
                    out hitArmor, out damageMultiplier);
            TakeDamageInternal(rawDamage, hit.point, hitDirection, penetration, hitArmor, damageMultiplier,
                PartDamage != null && PartDamage.DestroyedPartCount > brokenBefore);
        }

        internal void NotifyPartDestroyed(EnemyPartKind part)
        {
            if (part == EnemyPartKind.Head) health = 0f;
            else if (part == EnemyPartKind.Armor && PartDamage.RemainingArmorCount==0)
            {
                armor *= .4f;
                ArmorTier = ArmorTier == ArmorClass.Heavy ? ArmorClass.Medium : ArmorClass.Light;
            }
            if (PartDamage != null && PartDamage.MovementMultiplier < .7f)
            { specialState = 0; attackCooldown = Mathf.Max(attackCooldown, 1f); }
            if (flying && part == EnemyPartKind.Leg && !PartDamage.HasFlightSupport) health = 0f;
            if (!CanUseRangedWeapon && spawner != null && spawner.Combat != null) spawner.Combat.ReleaseFire(this);
        }

        private void TakeDamageInternal(float rawDamage, Vector3 hitPoint, Vector3 hitDirection,
            ArmorClass penetration, ArmorClass hitArmor, float damageMultiplier, bool partBroken = false)
        {
            if (IsDead)
            {
                return;
            }
            suppressionTimer = Mathf.Max(suppressionTimer, 0.55f);

            float penetrationMultiplier = GameContent.GetArmorDamageMultiplier(
                penetration,
                hitArmor);
            float damage = Mathf.Max(
                0.65f,
                rawDamage * penetrationMultiplier * damageMultiplier - (hitArmor==ArmorClass.Light ? 0f : armor * 0.16f));
            health -= damage;
            LastHitFeedback = health <= 0f ? CombatHitFeedback.Kill : partBroken ? CombatHitFeedback.ArmorBreak
                : penetration < hitArmor ? CombatHitFeedback.ArmorResisted : CombatHitFeedback.Hit;
            if (AnimationRig != null) AnimationRig.NotifyHit(hitDirection, damage);
            ApplyKnockback(hitDirection, rawDamage, penetrationMultiplier);
            FlashHit();
            ShootingEffects shotEffects = GetComponentInParent<ShootingEffects>();
            if (shotEffects != null) shotEffects.EnemyHit(hitPoint,-hitDirection,
                Faction == MissionFaction.Automatons,LastHitFeedback);
            else RuntimeEffects.Impact(hitPoint,-hitDirection,Faction == MissionFaction.Automatons
                ? new Color(1f,.55f,.08f) : new Color(.64f,.86f,.14f));

            if (health <= 0f)
            {
                Die(hitDirection);
            }
        }

        public void ApplyStun(float duration)
        {
            if (IsDead || duration <= 0f)
            {
                return;
            }

            stunTimer = Mathf.Max(stunTimer, duration);
            RuntimeEffects.Impact(
                transform.position + Vector3.up * (controller.height * 0.65f),
                Vector3.up,
                new Color(0.18f, 0.75f, 1f));
        }

        public void ApplyGas(float duration)
        {
            if (!IsDead)
            {
                gasTimer = Mathf.Max(gasTimer, duration);
            }
        }

        public void ApplyFire(float duration)
        {
            if (!IsDead)
            {
                fireTimer = Mathf.Max(fireTimer, duration);
            }
        }

        private void FlashHit()
        {
            flashUntil = Time.time + .065f;
            if (flashRoutine != null) return;
            flashRoutine = StartCoroutine(FlashRoutine());
        }

        private void ApplyKnockback(
            Vector3 hitDirection,
            float rawDamage,
            float penetrationMultiplier)
        {
            float armorResistance = ArmorTier == ArmorClass.Heavy
                ? 0.18f
                : ArmorTier == ArmorClass.Medium
                    ? 0.38f
                    : 0.72f;
            float impulse = Mathf.Clamp(
                rawDamage * penetrationMultiplier * 0.055f,
                0.16f,
                3.2f) * armorResistance;
            Vector3 direction = hitDirection;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f)
            {
                return;
            }

            knockbackVelocity = Vector3.ClampMagnitude(
                knockbackVelocity + direction.normalized * impulse,
                4.5f);
        }

        private IEnumerator FlashRoutine()
        {
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].sharedMaterials = flashMaterials[i];
                }
            }

            while (Time.time < flashUntil) yield return null;

            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] != null && i < originalMaterials.Count)
                {
                    renderers[i].sharedMaterials = originalMaterials[i];
                }
            }
            flashRoutine = null;
        }

        private void Die(Vector3 hitDirection)
        {
            CancelCall();
            CombatAudio.Play(transform.parent, Faction == MissionFaction.Automatons
                ? "enemy_death_metal" : "enemy_death_bug", Position, .65f, 2);
            IsDead = true;
            if (!LanReplica) GameManager.Instance?.Lan.BroadcastEffect(3,GetInstanceID(),Position,hitDirection);
            Active.Remove(this);
            if (spawner != null && spawner.Combat != null)
            { spawner.Combat.ReleaseFire(this); spawner.Combat.ReleaseMelee(this); spawner.Combat.ReleaseManeuvers(this); }
            corpses.RemoveAll(corpse => corpse == null);
            if (corpses.Count >= CorpseLimit)
            {
                EnemyController oldest = corpses[0]; corpses.RemoveAt(0);
                if (oldest != null) Destroy(oldest.gameObject);
            }
            corpses.Add(this);
            if (AnimationRig != null) AnimationRig.Dispose();
            StopAllCoroutines();
            flashRoutine = null;
            firingBurst = false;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null) renderers[i].sharedMaterials = originalMaterials[i];
            controller.enabled = false;
            foreach (Collider hitbox in GetComponentsInChildren<Collider>()) hitbox.enabled = false;
            // Cleanup must survive an interrupted death animation or a disabled behaviour.
            Destroy(gameObject, CorpseLifetime);
            if (spawner != null)
            {
                if (!LanReplica) spawner.NotifyEnemyKilled(this);
            }

            bool heavy = Kind == EnemyKind.Charger
                || Kind == EnemyKind.Titan
                || Kind == EnemyKind.Hulk
                || Kind == EnemyKind.Devastator;
            ShootingEffects deathEffects = GetComponentInParent<ShootingEffects>();
            if (deathEffects != null) deathEffects.EnemyDeath(
                transform.position + Vector3.up * (controller.height * 0.48f),
                Faction == MissionFaction.Automatons, heavy);
            StartCoroutine(DeathRoutine(hitDirection));
        }

        private IEnumerator DeathRoutine(Vector3 hitDirection)
        {
            const float duration = 0.75f;
            float elapsed = 0f;
            Quaternion start = transform.rotation;
            Quaternion fallen = start * Quaternion.Euler(0f, 0f, Faction == MissionFaction.Automatons ? 82f : 35f);
            Vector3 originalPosition = transform.position;
            SkinnedMeshRenderer corpseSkin = null;
            if (target != null && (target.position-Position).sqrMagnitude < 50f*50f)
                foreach (Renderer renderer in renderers)
                    if (renderer is SkinnedMeshRenderer candidate && candidate.name.EndsWith("LOD0")) { corpseSkin=candidate; break; }
            Mesh corpseSnapshot = corpseSkin != null ? new Mesh { name="Corpse contact snapshot" } : null;
            if (corpseSnapshot != null) modelMeshes.Add(corpseSnapshot);
            float nextContactSample = 0f, contactMinimum = 0f, actualHeight = controller.height;
            var contactVertices = new List<Vector3>();
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                transform.rotation = Quaternion.Slerp(start, fallen, t);
                if (AnimationRig != null) AnimationRig.PoseDeath(t);
                if (spawner != null && spawner.Terrain != null)
                {
                    if (corpseBakeFrame != Time.frameCount) { corpseBakeFrame = Time.frameCount; corpseBakes = 0; }
                    if (corpseSkin != null && elapsed >= nextContactSample && corpseBakes < 2)
                    {
                        corpseBakes++;
                        nextContactSample=elapsed+.18f;
                        corpseSkin.BakeMesh(corpseSnapshot,false);
                        corpseSnapshot.GetVertices(contactVertices);
                        float low=float.MaxValue, high=float.MinValue;
                        foreach(Vector3 vertex in contactVertices)
                        {
                            float y=corpseSkin.transform.TransformPoint(vertex).y-transform.position.y;
                            low=Mathf.Min(low,y); high=Mathf.Max(high,y);
                        }
                        if (low<float.MaxValue) { contactMinimum=low; actualHeight=high-low; }
                    }
                    float ground = MissionBuilder.GetSurfaceHeight(spawner.Terrain, originalPosition.x, originalPosition.z);
                    // Culling bounds are deliberately expanded for stride / IK and do
                    // not describe visible corpse contact. Using them lifted corpses.
                    transform.position = new Vector3(originalPosition.x,
                        Mathf.Lerp(originalPosition.y,ground+.035f-contactMinimum,t),originalPosition.z);
                }
                yield return null;
            }
            if (corpseSnapshot != null) { modelMeshes.Remove(corpseSnapshot); Destroy(corpseSnapshot); }
            const float sinkDuration = 1.5f;
            yield return new WaitForSeconds(CorpseLifetime - duration - sinkDuration);
            Vector3 settledPosition = transform.position;
            float sinkDepth = Mathf.Max(.5f,actualHeight)+.2f;
            elapsed = 0f;
            while (elapsed < sinkDuration)
            {
                elapsed += Time.deltaTime;
                transform.position = settledPosition - Vector3.up * sinkDepth * Mathf.SmoothStep(0f, 1f, elapsed / sinkDuration);
                yield return null;
            }
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            Active.Remove(this);
            corpses.Remove(this);
            if (spawner != null)
            {
                if (spawner.Combat != null) { spawner.Combat.ReleaseFire(this); spawner.Combat.ReleaseMelee(this); }
                if (spawner.Combat != null) spawner.Combat.ReleaseManeuvers(this);
                spawner.InvalidateSpatialCache();
                spawner.Navigation?.Release(this);
            }
            if (AnimationRig != null) AnimationRig.Dispose();
            foreach (Mesh mesh in modelMeshes)
            {
                if (mesh != null) Destroy(mesh);
            }
        }

        private void LateUpdate()
        {
            if (IsDead || visualRoot == null)
            {
                return;
            }
            // Clip sampling and contact IK must be the final pose after Unity's
            // animation pass, including frames that exit early during AI updates.
            if (!AnimateVisual()) return;
            if (spawner == null || spawner.Terrain == null) return;

            float surface = MissionBuilder.GetSurfaceHeight(
                spawner.Terrain,
                transform.position.x,
                transform.position.z);
            float lift = Mathf.Clamp(surface + 0.015f - transform.position.y, 0f, 0.3f);
            float emergence = -controller.height * Mathf.SmoothStep(0f, 1f, emergenceRemaining / 0.85f);
            visualRoot.localPosition = baseVisualLocalPosition + Vector3.up * (lift + emergence)
                + (AnimationRig != null ? AnimationRig.BodyOffset : Vector3.zero);
        }

        private bool AnimateVisual()
        {
            using (AnimationMarker.Auto()) return SampleVisual();
        }

        private bool SampleVisual()
        {
            if (visualRoot == null)
            {
                return false;
            }

            if (AnimationRig != null)
            {
                float distanceSquared=target!=null ? (target.position-Position).sqrMagnitude : 0f;
                if (Time.time >= nextVisibilityCheck)
                {
                    nextVisibilityCheck = Time.time + .3f;
                    visualVisible = false;
                    foreach (Renderer mesh in renderers)
                        if (mesh != null && mesh.isVisible) { visualVisible = true; break; }
                }
                bool performing = firingBurst || attackTimer > 0f || callWindup > 0f || specialState != 0;
                float interval = distanceSquared < 35f * 35f ? 0f : distanceSquared < 70f * 70f ? .05f
                    : distanceSquared < 140f * 140f ? .125f : .3f;
                if (!visualVisible && distanceSquared > 18f * 18f && !performing)
                    interval = Mathf.Max(interval, hasTarget ? .08f : .25f);
                animationAccumulator += Time.deltaTime;
                if (Time.deltaTime <= 0f || animationAccumulator < interval) return false;
                if(Time.time>=nextShadowTime)
                {
                    nextShadowTime=Time.time+Random.Range(.4f,.7f);
                    foreach(Renderer mesh in renderers) if(mesh!=null) mesh.shadowCastingMode=distanceSquared<65f*65f
                        ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                float progress = attackTimer > 0f ? 1f - attackTimer / Mathf.Max(0.01f, attackDuration) : -1f;
                if (progress >= 0f)
                {
                    float impact = EnemyAttackGeometry.MeleeImpactProgress;
                    progress = progress < impact ? progress / Mathf.Max(0.01f, impact) * 0.64f
                        : 0.64f + (progress - impact) / Mathf.Max(0.01f, 1f - impact) * 0.36f;
                }
                bool near = distanceSquared < 35f * 35f;
                AnimationRig.SetCallProgress(callWindup > 0f ? 1f-callWindup/2.3f : -1f);
                AnimationRig.SetCombatFeedback(rangedWindupProgress, suppressionTimer > 0f);
                if(EliteEnemyAssets.Special(Kind) && specialState>0)
                {
                    float windup=Kind==EnemyKind.Titan?1.5f:Kind==EnemyKind.Hulk?1.22f:.95f;
                    float rush=Kind==EnemyKind.Titan?2.25f:Kind==EnemyKind.Hulk?1.9f:1.65f;
                    float recover=Kind==EnemyKind.Hulk?1.35f:1f;
                    AnimationRig.SetSpecialProgress(specialState==1?.32f*Mathf.Clamp01(1-specialTimer/windup)
                        :specialState==2?.32f+.36f*Mathf.Clamp01(1-specialTimer/rush):.68f+.32f*Mathf.Clamp01(1-specialTimer/recover));
                }
                else AnimationRig.SetSpecialProgress(-1f);
                AnimationRig.Tick(transform.InverseTransformDirection(visualVelocity), animationAccumulator,
                    hasTarget, firingBurst, progress, specialState, IsStunned,
                    spawner != null ? spawner.Terrain : null, near && controller.isGrounded);
                if (callWindup > 0f && !AnimationRig.UsesAuthoredAnimations) AnimationRig.PoseCalling(1f - callWindup / 2.3f);
                animationAccumulator = 0f;
            }
            return true;
        }

        private void BuildVisual()
        {
            visualRoot = new GameObject("Body").transform;
            visualRoot.SetParent(transform, false);
            AnimationRig = new EnemyAnimationRig();
            AnimationRig.Initialize(visualRoot, Kind);

            modelMeshes.AddRange(EnemyModelBuilder.Build(visualRoot, Kind));
            CreateHeadHitbox(visualRoot);

            Renderer[] found = visualRoot.GetComponentsInChildren<Renderer>();
            Material flash = RuntimeAssets.GetMaterial("enemy_hit_flash", new Color(.95f, 1f, .75f), 0f, .2f, 3f);
            for (int i = 0; i < found.Length; i++)
            {
                renderers.Add(found[i]);
                originalMaterials.Add(found[i].sharedMaterials);
                Material[] hitMaterials = new Material[originalMaterials[i].Length];
                for (int part = 0; part < hitMaterials.Length; part++) hitMaterials[part] = flash;
                flashMaterials.Add(hitMaterials);
            }

            // Authored feet are already on the ground. Expanded skin culling bounds are
            // intentionally larger than the geometry and must not lift the insect into the air.
            if (found.Length > 0 && !AnimationRig.UsesImportedSkin)
            {
                Bounds bounds = found[0].bounds;
                for (int i = 1; i < found.Length; i++)
                {
                    bounds.Encapsulate(found[i].bounds);
                }
                float minimumVisualY = transform.position.y + 0.015f;
                if (bounds.min.y < minimumVisualY)
                {
                    visualRoot.position += Vector3.up * (minimumVisualY - bounds.min.y);
                }
            }
            baseVisualLocalPosition = visualRoot.localPosition;
            firingSockets = EnemyFiringSockets.Bind(visualRoot, Kind);
            PartDamage = gameObject.AddComponent<EnemyPartDamage>();
            PartDamage.Initialize(this, visualRoot, headHitbox);
        }

        private void CreateHeadHitbox(Transform root)
        {
            GameObject hitbox = new GameObject("Head Hitbox");
            Transform joint = AnimationRig.HeadTransform;
            hitbox.transform.SetParent(joint != null ? joint : root, false);
            hitbox.transform.localPosition = joint != null ? Vector3.zero : GetHeadHitboxLocalPosition();
            headHitbox = hitbox.transform;
            BoxCollider collider = hitbox.AddComponent<BoxCollider>();
            collider.size = EnemyModelBuilder.HeadHitboxSize(Kind);
            collider.isTrigger = true;
        }

        private Vector3 GetHeadHitboxLocalPosition()
        {
            return EnemyModelBuilder.HeadPosition(Kind);
        }
    }
}
