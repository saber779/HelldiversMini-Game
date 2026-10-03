using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed class EnemyController : MonoBehaviour
    {
        public static readonly List<EnemyController> Active = new List<EnemyController>();

        public EnemyKind Kind { get; private set; }
        public ArmorClass ArmorTier { get; private set; }
        public bool IsDead { get; private set; }
        public bool IsStunned { get { return stunTimer > 0f; } }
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
            get { return transform.TransformPoint(GetHeadHitboxLocalPosition()); }
        }
        public Vector3 Position { get { return transform.position; } }
        public MissionFaction Faction
        {
            get
            {
                return Kind >= EnemyKind.Trooper
                    ? MissionFaction.Automatons
                    : MissionFaction.Terminids;
            }
        }

        private CharacterController controller;
        private EnemySpawner spawner;
        private Transform target;
        private Transform visualRoot;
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
        private float walkPhase;
        private float stunTimer;
        private float dashTrailTimer;
        private float gasTimer;
        private float fireTimer;
        private float statusTickTimer;
        private Vector3 knockbackVelocity;
        private Vector3 baseVisualLocalPosition;
        private float separationRadius;
        private float projectileSpeed;
        private float preferredMinRange;
        private float preferredMaxRange;
        private float targetAcquireRange;
        private float targetLoseRange;
        private float nextWaterRippleTime;
        private Vector3 lastWaterRipplePosition;
        private float wanderTimer;
        private Vector3 wanderCenter;
        private Vector3 wanderTarget;
        private bool attackApplied;
        private bool ranged;
        private bool heavyCharger;
        private bool hasTarget;
        private int specialState;
        private Vector3 chargeDirection;
        private bool chargeHit;
        private Color projectileColor;
        private Coroutine flashRoutine;
        private readonly List<Renderer> renderers = new List<Renderer>();
        private readonly List<Material> originalMaterials = new List<Material>();
        private readonly List<Transform> animatedLegs = new List<Transform>();
        private readonly List<Vector3> legBaseRotations = new List<Vector3>();
        private readonly List<float> legPhases = new List<float>();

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
            enemy.BuildVisual();
            Active.Add(enemy);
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
            controller.stepOffset = 0.35f;
            targetAcquireRange = ranged ? 48f : controller.height >= 2f ? 39f : 34f;
            targetLoseRange = targetAcquireRange + 12f;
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
            if (IsDead || target == null || GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
            {
                return;
            }

            UpdateStatusEffects();
            if (IsDead)
            {
                return;
            }
            UpdateWaterInteraction();

            if (stunTimer > 0f)
            {
                stunTimer -= Time.deltaTime;
                if (knockbackVelocity.sqrMagnitude > 0.001f)
                {
                    Move(Vector3.zero);
                }
                AnimateVisual();
                return;
            }

            PlayerController player = GameManager.Instance.Player;
            if (player == null || !player.IsAlive)
            {
                return;
            }

            attackCooldown = Mathf.Max(0f, attackCooldown - Time.deltaTime);
            Vector3 toTarget = player.transform.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (hasTarget && distance > targetLoseRange)
            {
                hasTarget = false;
                attackTimer = 0f;
                specialState = 0;
                wanderCenter = transform.position;
                PickWanderTarget();
            }
            else if (!hasTarget && distance <= targetAcquireRange)
            {
                hasTarget = true;
            }

            if (!hasTarget)
            {
                UpdateWander();
                AnimateVisual();
                return;
            }

            Vector3 direction = distance > 0.01f ? toTarget / distance : transform.forward;

            if (ranged)
            {
                UpdateRanged(player, direction, distance);
            }
            else if (Kind == EnemyKind.Hunter)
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

            AnimateVisual();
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

        private void UpdateWander()
        {
            wanderTimer -= Time.deltaTime;
            Vector3 offset = wanderTarget - transform.position;
            offset.y = 0f;
            if (wanderTimer <= 0f || offset.sqrMagnitude < 1f)
            {
                PickWanderTarget();
                offset = wanderTarget - transform.position;
                offset.y = 0f;
            }

            if (offset.sqrMagnitude < 0.01f)
            {
                return;
            }

            Vector3 direction = offset.normalized;
            FaceDirection(direction, 3.2f);
            Move(direction * (speed * 0.34f) + GetSeparation() * 0.45f);
        }

        private void PickWanderTarget()
        {
            Vector2 randomCircle = Random.insideUnitCircle * 9f;
            wanderTarget = wanderCenter + new Vector3(randomCircle.x, 0f, randomCircle.y);
            wanderTimer = Random.Range(2.4f, 5.2f);
        }

        private void UpdateMelee(PlayerController player, Vector3 direction, float distance)
        {
            if (attackTimer > 0f)
            {
                attackTimer -= Time.deltaTime;
                FaceDirection(direction, 14f);
                if (!attackApplied && attackTimer <= 0.20f)
                {
                    attackApplied = true;
                    if (distance <= attackRange + 0.55f)
                    {
                        DamagePlayer(player, direction);
                    }
                }
                return;
            }

            if (distance <= attackRange && attackCooldown <= 0f)
            {
                attackTimer = Kind == EnemyKind.Berserker ? 0.68f
                    : Kind == EnemyKind.Warrior ? 0.52f
                    : 0.34f;
                attackApplied = false;
                attackCooldown = attackCooldownDuration;
                RuntimeEffects.AttackTelegraph(
                    transform.position,
                    AttackColor,
                    attackRange + 0.65f,
                    0.3f);
                return;
            }

            FaceDirection(direction, 7f);
            Move(direction * speed + GetSeparation());
        }

        private void UpdateRanged(PlayerController player, Vector3 direction, float distance)
        {
            Vector3 movement = Vector3.zero;
            if (distance < preferredMinRange)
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

            FaceDirection(direction, 8f);
            Move(movement + GetSeparation());

            if (attackCooldown <= 0f && distance <= preferredMaxRange + 5f)
            {
                RuntimeEffects.AttackTelegraph(
                    transform.position,
                    projectileColor,
                    controller.radius * 2.4f,
                    0.22f);
                ShootPlayer(player);
                attackCooldown = attackCooldownDuration;
            }
        }

        private void UpdateHunter(PlayerController player, Vector3 direction, float distance)
        {
            switch (specialState)
            {
                case 1:
                    FaceDirection(direction, 12f);
                    specialTimer -= Time.deltaTime;
                    if (specialTimer <= 0f)
                    {
                        specialState = 2;
                        specialTimer = 0.72f;
                        chargeDirection = direction;
                        chargeHit = false;
                    }
                    break;

                case 2:
                    FaceDirection(chargeDirection, 18f);
                    Move(chargeDirection * 11.8f);
                    EmitDashTrail(0.72f);
                    specialTimer -= Time.deltaTime;
                    if (!chargeHit && distance <= 2.15f)
                    {
                        chargeHit = true;
                        DamagePlayer(player, chargeDirection);
                    }
                    if (specialTimer <= 0f)
                    {
                        specialState = 3;
                        specialTimer = 0.34f;
                    }
                    break;

                case 3:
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
                        specialTimer = 0.48f;
                        RuntimeEffects.AttackTelegraph(
                            transform.position,
                            AttackColor,
                            2.1f,
                            0.34f);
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
            float chargeDuration = isTitan ? 2.25f : isHulk ? 1.9f : 1.65f;
            float windup = isTitan ? 1.5f : isHulk ? 1.22f : 0.95f;
            float hitDistance = isTitan ? 4.1f : isHulk ? 2.9f : 2.35f;

            switch (specialState)
            {
                case 1:
                    FaceDirection(direction, 9f);
                    specialTimer -= Time.deltaTime;
                    if (specialTimer <= 0f)
                    {
                        specialState = 2;
                        specialTimer = chargeDuration;
                        chargeDirection = direction;
                        chargeHit = false;
                    }
                    break;

                case 2:
                    FaceDirection(chargeDirection, 18f);
                    Move(chargeDirection * chargeSpeed);
                    EmitDashTrail(isTitan ? 2.25f : isHulk ? 1.45f : 1.05f);
                    specialTimer -= Time.deltaTime;
                    if (!chargeHit && distance <= hitDistance)
                    {
                        chargeHit = true;
                        DamagePlayer(player, chargeDirection);
                    }
                    if (specialTimer <= 0f)
                    {
                        specialState = 3;
                        specialTimer = isHulk ? 1.35f : 1f;
                    }
                    break;

                case 3:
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
                        RuntimeEffects.AttackTelegraph(
                            transform.position,
                            AttackColor,
                            isTitan ? 5.2f : isHulk ? 3.4f : 2.8f,
                            0.48f);
                        return;
                    }

                    if (distance <= attackRange && attackCooldown <= 0f)
                    {
                        DamagePlayer(player, direction, 0.72f);
                        attackCooldown = attackCooldownDuration;
                        return;
                    }

                    FaceDirection(direction, 6f);
                    Move(direction * speed + GetSeparation() * 0.7f);
                    break;
            }
        }

        private void ShootPlayer(PlayerController player)
        {
            Vector3 origin = transform.position
                + Vector3.up * (controller.height * 0.72f)
                + transform.forward * (controller.radius + 0.55f);
            Vector3 targetPoint = player.transform.position + Vector3.up * 1.05f;
            float distanceFactor = Mathf.Clamp01(Vector3.Distance(origin, targetPoint) / 30f);
            Vector3 aimError = new Vector3(
                Random.Range(-1f, 1f),
                Random.Range(-0.45f, 0.45f),
                Random.Range(-1f, 1f)) * (0.08f + distanceFactor * 0.32f);
            Vector3 direction = (targetPoint + aimError - origin).normalized;

            EnemyProjectile.Spawn(
                spawner != null ? spawner.ProjectileRoot : transform.parent,
                origin,
                direction,
                attackDamage,
                projectileSpeed,
                Kind == EnemyKind.Hulk ? 0.18f : 0.095f,
                projectileColor,
                transform);
            float tracerDistance = Mathf.Min(30f, Vector3.Distance(origin, targetPoint));
            RuntimeEffects.ProjectileTracer(
                origin,
                origin + direction * tracerDistance,
                projectileColor);
            RuntimeEffects.Muzzle(origin, projectileColor);
        }

        private void DamagePlayer(PlayerController player, Vector3 direction, float multiplier = 1f)
        {
            player.TakeDamage(attackDamage * multiplier);
            RuntimeEffects.AttackSlash(
                player.transform.position + Vector3.up * 1.05f,
                direction,
                AttackColor,
                Kind == EnemyKind.Titan
                    ? 3.6f
                    : Kind == EnemyKind.Hulk || Kind == EnemyKind.Charger
                        ? 2.2f
                        : 1.45f);
            RuntimeEffects.Impact(
                player.transform.position + Vector3.up * 1.1f,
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
            Vector3 combinedVelocity = horizontalVelocity + knockbackVelocity;
            knockbackVelocity = Vector3.MoveTowards(
                knockbackVelocity,
                Vector3.zero,
                10.5f * Time.deltaTime);

            if (controller.isGrounded)
            {
                verticalVelocity = -2f;
            }
            else
            {
                verticalVelocity += Physics.gravity.y * Time.deltaTime;
            }

            Vector3 velocity = combinedVelocity;
            velocity.y = verticalVelocity;
            controller.Move(velocity * Time.deltaTime);
        }

        private Vector3 GetSeparation()
        {
            Vector3 separation = Vector3.zero;
            for (int i = 0; i < Active.Count; i++)
            {
                EnemyController other = Active[i];
                if (other == this || other == null || other.IsDead)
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

            return Vector3.ClampMagnitude(separation * 1.7f, speed);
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
            if (IsDead)
            {
                return;
            }

            float penetrationMultiplier = GameContent.GetArmorDamageMultiplier(
                penetration,
                ArmorTier);
            float damage = Mathf.Max(
                0.65f,
                rawDamage * penetrationMultiplier - armor * 0.16f);
            health -= damage;
            ApplyKnockback(hitDirection, rawDamage, penetrationMultiplier);
            FlashHit();
            RuntimeEffects.Impact(
                hitPoint,
                -hitDirection,
                Faction == MissionFaction.Automatons
                    ? new Color(1f, 0.55f, 0.08f)
                    : new Color(0.64f, 0.86f, 0.14f));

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
            if (flashRoutine != null)
            {
                StopCoroutine(flashRoutine);
            }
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
            Vector3 direction = -hitDirection;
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
            Material flash = RuntimeAssets.GetMaterial("enemy_hit_flash", new Color(0.95f, 1f, 0.75f), 0f, 0.2f, 3f);
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].sharedMaterial = flash;
                }
            }

            yield return new WaitForSeconds(0.065f);

            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] != null && i < originalMaterials.Count)
                {
                    renderers[i].sharedMaterial = originalMaterials[i];
                }
            }
            flashRoutine = null;
        }

        private void Die(Vector3 hitDirection)
        {
            IsDead = true;
            Active.Remove(this);
            controller.enabled = false;
            if (spawner != null)
            {
                spawner.NotifyEnemyKilled(this);
            }

            bool heavy = Kind == EnemyKind.Charger
                || Kind == EnemyKind.Titan
                || Kind == EnemyKind.Hulk
                || Kind == EnemyKind.Devastator;
            RuntimeEffects.Explosion(
                transform.position + Vector3.up * (controller.height * 0.48f),
                Faction == MissionFaction.Automatons
                    ? new Color(1f, 0.32f, 0.05f)
                    : new Color(0.55f, 0.78f, 0.12f),
                heavy ? 1.25f : 0.58f);
            StartCoroutine(DeathRoutine(hitDirection));
        }

        private IEnumerator DeathRoutine(Vector3 hitDirection)
        {
            float duration = 0.38f;
            float elapsed = 0f;
            Vector3 startScale = transform.localScale;
            Quaternion startRotation = transform.rotation;
            Quaternion endRotation = startRotation * Quaternion.Euler(0f, 0f, 74f);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                transform.position += Vector3.up * Time.deltaTime * 0.65f * (1f - t);
                transform.rotation = Quaternion.Slerp(startRotation, endRotation, t);
                transform.localScale = Vector3.Lerp(startScale, new Vector3(startScale.x, 0.08f, startScale.z), t);
                yield return null;
            }

            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            Active.Remove(this);
        }

        private void LateUpdate()
        {
            if (IsDead || visualRoot == null || spawner == null || spawner.Terrain == null)
            {
                return;
            }

            float surface = MissionBuilder.GetSurfaceHeight(
                spawner.Terrain,
                transform.position.x,
                transform.position.z);
            float lift = Mathf.Max(0f, surface + 0.015f - transform.position.y);
            visualRoot.localPosition = baseVisualLocalPosition + Vector3.up * lift;
        }

        private void AnimateVisual()
        {
            if (visualRoot == null)
            {
                return;
            }

            walkPhase += Time.deltaTime * (3.2f + speed * 0.75f);
            for (int i = 0; i < animatedLegs.Count; i++)
            {
                if (animatedLegs[i] == null)
                {
                    continue;
                }

                float angle = Mathf.Sin(walkPhase + legPhases[i]) * (ranged ? 4.5f : 8f);
                animatedLegs[i].localRotation = Quaternion.Euler(
                    legBaseRotations[i] + new Vector3(angle, 0f, angle * 0.22f));
            }

            visualRoot.localPosition = new Vector3(
                0f,
                Mathf.Abs(Mathf.Sin(walkPhase * 2f)) * 0.018f,
                0f);
        }

        private void AddAnimatedLeg(GameObject leg, float phase)
        {
            animatedLegs.Add(leg.transform);
            legBaseRotations.Add(leg.transform.localEulerAngles);
            legPhases.Add(phase);
        }

        private void BuildVisual()
        {
            visualRoot = new GameObject("Body").transform;
            visualRoot.SetParent(transform, false);

            switch (Kind)
            {
                case EnemyKind.Warrior:
                    BuildWarriorVisual(visualRoot);
                    break;
                case EnemyKind.Charger:
                    BuildChargerVisual(visualRoot);
                    break;
                case EnemyKind.Hunter:
                    BuildHunterVisual(visualRoot);
                    break;
                case EnemyKind.BileSpewer:
                    BuildBileSpewerVisual(visualRoot);
                    break;
                case EnemyKind.Titan:
                    BuildTitanVisual(visualRoot);
                    break;
                case EnemyKind.Trooper:
                    BuildTrooperVisual(visualRoot);
                    break;
                case EnemyKind.Berserker:
                    BuildBerserkerVisual(visualRoot);
                    break;
                case EnemyKind.Devastator:
                    BuildDevastatorVisual(visualRoot);
                    break;
                case EnemyKind.ScoutStrider:
                    BuildScoutStriderVisual(visualRoot);
                    break;
                case EnemyKind.Hulk:
                    BuildHulkVisual(visualRoot);
                    break;
                default:
                    BuildScavengerVisual(visualRoot);
                    break;
            }

            AddFactionDetails(visualRoot);
            CreateHeadHitbox(visualRoot);

            Renderer[] found = visualRoot.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < found.Length; i++)
            {
                renderers.Add(found[i]);
                originalMaterials.Add(found[i].sharedMaterial);
            }

            if (found.Length > 0)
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
        }

        private void CreateHeadHitbox(Transform root)
        {
            GameObject hitbox = new GameObject("Head Hitbox");
            hitbox.transform.SetParent(root, false);
            hitbox.transform.localPosition = GetHeadHitboxLocalPosition();
            BoxCollider collider = hitbox.AddComponent<BoxCollider>();
            float size = Mathf.Max(0.22f, controller.radius * 1.45f);
            collider.size = new Vector3(
                size,
                Mathf.Max(0.22f, controller.height * 0.25f),
                size);
            collider.isTrigger = true;
        }

        private Vector3 GetHeadHitboxLocalPosition()
        {
            float forwardOffset = Faction == MissionFaction.Terminids
                ? controller.radius * (Kind == EnemyKind.Titan ? 1.35f : 0.72f)
                : 0f;
            return new Vector3(
                0f,
                controller.height * 0.86f,
                forwardOffset);
        }

        private void AddFactionDetails(Transform root)
        {
            if (Faction == MissionFaction.Automatons)
            {
                AddAutomatonDetails(root);
            }
            else
            {
                AddTerminidDetails(root);
            }
        }

        private void AddTerminidDetails(Transform root)
        {
            bool heavy = Kind == EnemyKind.Charger
                || Kind == EnemyKind.BileSpewer
                || Kind == EnemyKind.Titan;
            Material carapace = RuntimeAssets.GetMaterial(
                heavy ? "detail_bug_heavy_carapace" : "detail_bug_carapace",
                heavy ? new Color(0.29f, 0.25f, 0.1f) : new Color(0.4f, 0.34f, 0.11f),
                0.08f,
                0.34f);
            Material glow = RuntimeAssets.GetMaterial(
                "detail_bug_glow",
                Kind == EnemyKind.BileSpewer
                    ? new Color(0.7f, 1f, 0.08f)
                    : new Color(1f, 0.3f, 0.035f),
                0f,
                0.58f,
                3.6f);

            int spineCount = Kind == EnemyKind.Titan ? 10 : heavy ? 7 : 5;
            float height = controller.height;
            float length = Kind == EnemyKind.Titan ? 3.1f : heavy ? 1.45f : 0.86f;
            for (int i = 0; i < spineCount; i++)
            {
                float t = spineCount == 1 ? 0.5f : i / (spineCount - 1f);
                float z = Mathf.Lerp(-length * 0.56f, length * 0.48f, t);
                float y = height * (0.62f + Mathf.Sin(t * Mathf.PI) * 0.18f);
                GameObject spike = RuntimeAssets.Primitive(
                    "Dorsal Spine",
                    PrimitiveType.Capsule,
                    root,
                    new Vector3(0f, y, z),
                    new Vector3(heavy ? 0.12f : 0.075f, heavy ? 0.42f : 0.27f, heavy ? 0.12f : 0.075f),
                    carapace);
                spike.transform.localRotation = Quaternion.Euler(-28f + t * 34f, 0f, 0f);
            }

            GameObject weakGlow = RuntimeAssets.Primitive(
                "Exposed Nerve",
                PrimitiveType.Sphere,
                root,
                new Vector3(0f, height * 0.53f, heavy ? -0.62f : -0.38f),
                Vector3.one * (heavy ? 0.19f : 0.12f),
                glow);
            weakGlow.transform.localScale = new Vector3(
                weakGlow.transform.localScale.x * 1.4f,
                weakGlow.transform.localScale.y,
                weakGlow.transform.localScale.z);

            float sideX = controller.radius + (heavy ? 0.2f : 0.1f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject armor = RuntimeAssets.Primitive(
                    "Side Carapace",
                    PrimitiveType.Cube,
                    root,
                    new Vector3(side * sideX, height * 0.58f, -0.05f),
                    new Vector3(0.1f, height * 0.32f, heavy ? 1.05f : 0.62f),
                    carapace);
                armor.transform.localRotation = Quaternion.Euler(-8f, 0f, side * -19f);

                GameObject joint = RuntimeAssets.Primitive(
                    "Leg Joint",
                    PrimitiveType.Sphere,
                    root,
                    new Vector3(side * sideX, height * 0.3f, 0.22f),
                    Vector3.one * (heavy ? 0.18f : 0.105f),
                    carapace);
                joint.transform.localScale = new Vector3(
                    joint.transform.localScale.x,
                    joint.transform.localScale.y * 0.72f,
                    joint.transform.localScale.z * 1.3f);
            }

            float headForward = Kind == EnemyKind.Titan
                ? 2.2f
                : controller.radius * 0.92f;
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject mandible = RuntimeAssets.Primitive(
                    "Mandible",
                    PrimitiveType.Capsule,
                    root,
                    new Vector3(
                        side * controller.radius * 0.32f,
                        height * 0.54f,
                        headForward + controller.radius * 0.28f),
                    new Vector3(
                        heavy ? 0.085f : 0.05f,
                        heavy ? 0.48f : 0.28f,
                        heavy ? 0.085f : 0.05f),
                    carapace);
                mandible.transform.localRotation = Quaternion.Euler(
                    72f,
                    side * 18f,
                    side * -24f);

                GameObject legClaw = RuntimeAssets.Primitive(
                    "Leg Claw",
                    PrimitiveType.Capsule,
                    root,
                    new Vector3(
                        side * (controller.radius + 0.08f),
                        0.13f,
                        0.38f),
                    new Vector3(
                        heavy ? 0.11f : 0.065f,
                        heavy ? 0.58f : 0.38f,
                        heavy ? 0.11f : 0.065f),
                    carapace);
                legClaw.transform.localRotation = Quaternion.Euler(
                    82f,
                    0f,
                    side * 24f);
            }

            int plateCount = heavy ? 5 : 4;
            for (int i = 0; i < plateCount; i++)
            {
                float t = plateCount == 1 ? 0.5f : i / (plateCount - 1f);
                GameObject bellyPlate = RuntimeAssets.Primitive(
                    "Underbelly Plate",
                    PrimitiveType.Sphere,
                    root,
                    new Vector3(
                        0f,
                        height * 0.40f,
                        Mathf.Lerp(-length * 0.42f, length * 0.32f, t)),
                    new Vector3(
                        controller.radius * (heavy ? 0.88f : 0.72f),
                        height * 0.09f,
                        length * (heavy ? 0.2f : 0.16f)),
                    i == plateCount - 1 ? glow : carapace);
                bellyPlate.transform.localRotation = Quaternion.Euler(
                    -8f + t * 16f,
                    0f,
                    0f);
            }
        }

        private void AddAutomatonDetails(Transform root)
        {
            bool heavy = Kind == EnemyKind.Devastator
                || Kind == EnemyKind.ScoutStrider
                || Kind == EnemyKind.Hulk;
            Material armor = RuntimeAssets.GetMaterial(
                heavy ? "detail_robot_heavy_armor" : "detail_robot_armor",
                heavy ? new Color(0.27f, 0.29f, 0.28f) : new Color(0.39f, 0.41f, 0.39f),
                0.72f,
                0.46f);
            Material dark = RuntimeAssets.GetMaterial(
                "detail_robot_dark",
                new Color(0.085f, 0.095f, 0.09f),
                0.76f,
                0.4f);
            Material core = RuntimeAssets.GetMaterial(
                "detail_robot_core",
                new Color(1f, 0.1f, 0.02f),
                0f,
                0.62f,
                5f);

            float height = controller.height;
            RuntimeAssets.Primitive(
                "Chest Core",
                PrimitiveType.Sphere,
                root,
                new Vector3(0f, height * 0.62f, controller.radius * 0.72f),
                Vector3.one * (heavy ? 0.18f : 0.105f),
                core);

            float shoulderX = controller.radius + (heavy ? 0.25f : 0.14f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject shoulder = RuntimeAssets.Primitive(
                    "Armored Shoulder",
                    PrimitiveType.Cube,
                    root,
                    new Vector3(side * shoulderX, height * 0.72f, -0.02f),
                    new Vector3(heavy ? 0.32f : 0.2f, heavy ? 0.25f : 0.16f, 0.42f),
                    armor);
                shoulder.transform.localRotation = Quaternion.Euler(0f, 0f, side * -11f);

                RuntimeAssets.Primitive(
                    "Shoulder Bolt",
                    PrimitiveType.Cylinder,
                    root,
                    new Vector3(side * shoulderX, height * 0.72f, -0.25f),
                    new Vector3(0.065f, 0.035f, 0.065f),
                    dark).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            GameObject antenna = RuntimeAssets.Primitive(
                "Communications Antenna",
                PrimitiveType.Capsule,
                root,
                new Vector3(heavy ? -0.28f : -0.16f, height * 0.94f, -0.12f),
                new Vector3(0.035f, heavy ? 0.38f : 0.25f, 0.035f),
                dark);
            antenna.transform.localRotation = Quaternion.Euler(-12f, 0f, -18f);
            RuntimeAssets.Primitive(
                "Antenna Tip",
                PrimitiveType.Sphere,
                root,
                new Vector3(heavy ? -0.45f : -0.25f, height * 1.12f, -0.12f),
                Vector3.one * 0.065f,
                core);

            float torsoZ = controller.radius * 0.48f;
            for (int side = -1; side <= 1; side += 2)
            {
                RuntimeAssets.Primitive(
                    "Chest Vent",
                    PrimitiveType.Cube,
                    root,
                    new Vector3(
                        side * controller.radius * 0.3f,
                        height * 0.63f,
                        torsoZ),
                    new Vector3(
                        heavy ? 0.2f : 0.13f,
                        heavy ? 0.26f : 0.17f,
                        0.055f),
                    dark);

                GameObject hipPlate = RuntimeAssets.Primitive(
                    "Hip Armor",
                    PrimitiveType.Sphere,
                    root,
                    new Vector3(
                        side * (controller.radius + 0.08f),
                        height * 0.41f,
                        -0.05f),
                    new Vector3(
                        heavy ? 0.24f : 0.15f,
                        heavy ? 0.22f : 0.14f,
                        heavy ? 0.34f : 0.22f),
                    armor);
                hipPlate.transform.localRotation = Quaternion.Euler(
                    0f,
                    0f,
                    side * -12f);
            }

            RuntimeAssets.Primitive(
                "Backpack",
                PrimitiveType.Cube,
                root,
                new Vector3(0f, height * 0.66f, -controller.radius * 0.7f),
                new Vector3(
                    heavy ? 0.58f : 0.36f,
                    heavy ? 0.52f : 0.34f,
                    heavy ? 0.28f : 0.18f),
                dark);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject exhaust = RuntimeAssets.Primitive(
                    "Exhaust Pipe",
                    PrimitiveType.Cylinder,
                    root,
                    new Vector3(
                        side * (heavy ? 0.24f : 0.15f),
                        height * 0.96f,
                        -controller.radius * 0.7f),
                    new Vector3(
                        0.055f,
                        heavy ? 0.26f : 0.18f,
                        0.055f),
                    armor);
                exhaust.transform.localRotation = Quaternion.Euler(
                    -12f,
                    0f,
                    side * 7f);
            }
        }

        private static Material MaterialFor(string key, Color color, float metallic, float smoothness, float emission = 0f)
        {
            return RuntimeAssets.GetMaterial(key, color, metallic, smoothness, emission);
        }

        private static void BuildScavengerVisual(Transform root)
        {
            Material carapace = MaterialFor("scavenger_carapace", new Color(0.53f, 0.42f, 0.16f), 0.05f, 0.22f);
            Material flesh = MaterialFor("scavenger_flesh", new Color(0.31f, 0.2f, 0.11f), 0f, 0.18f);
            Material eye = MaterialFor("bug_eye", new Color(0.9f, 0.65f, 0.08f), 0f, 0.6f, 3f);

            RuntimeAssets.Primitive("Thorax", PrimitiveType.Sphere, root, new Vector3(0f, 0.48f, -0.06f), new Vector3(0.7f, 0.48f, 0.86f), carapace);
            RuntimeAssets.Primitive("Head", PrimitiveType.Sphere, root, new Vector3(0f, 0.57f, 0.54f), new Vector3(0.5f, 0.4f, 0.52f), flesh);
            RuntimeAssets.Primitive("Eye L", PrimitiveType.Sphere, root, new Vector3(-0.19f, 0.64f, 0.75f), Vector3.one * 0.10f, eye);
            RuntimeAssets.Primitive("Eye R", PrimitiveType.Sphere, root, new Vector3(0.19f, 0.64f, 0.75f), Vector3.one * 0.10f, eye);
            RuntimeAssets.Primitive("Spine", PrimitiveType.Cube, root, new Vector3(0f, 0.82f, -0.08f), new Vector3(0.12f, 0.35f, 0.72f), carapace).transform.localRotation = Quaternion.Euler(-9f, 0f, 0f);
            AddSimpleLegSet(root, carapace, 0.36f, 0.22f, 0.055f);
        }

        private static void BuildWarriorVisual(Transform root)
        {
            Material carapace = MaterialFor("warrior_carapace", new Color(0.33f, 0.42f, 0.15f), 0.08f, 0.32f);
            Material flesh = MaterialFor("warrior_flesh", new Color(0.22f, 0.25f, 0.1f), 0f, 0.2f);
            Material claw = MaterialFor("warrior_claw", new Color(0.12f, 0.13f, 0.08f), 0.2f, 0.38f);

            RuntimeAssets.Primitive("Abdomen", PrimitiveType.Sphere, root, new Vector3(0f, 0.72f, -0.28f), new Vector3(0.9f, 0.75f, 1.05f), carapace);
            RuntimeAssets.Primitive("Thorax", PrimitiveType.Sphere, root, new Vector3(0f, 0.85f, 0.38f), new Vector3(0.72f, 0.72f, 0.78f), carapace);
            RuntimeAssets.Primitive("Head", PrimitiveType.Sphere, root, new Vector3(0f, 0.98f, 0.88f), new Vector3(0.48f, 0.5f, 0.55f), flesh);
            RuntimeAssets.Primitive("Crest", PrimitiveType.Cube, root, new Vector3(0f, 1.28f, 0.65f), new Vector3(0.16f, 0.62f, 0.48f), carapace).transform.localRotation = Quaternion.Euler(34f, 0f, 0f);
            RuntimeAssets.Primitive("Back Plate L", PrimitiveType.Cube, root, new Vector3(-0.38f, 1.05f, -0.24f), new Vector3(0.12f, 0.55f, 0.9f), carapace).transform.localRotation = Quaternion.Euler(-10f, 0f, -18f);
            RuntimeAssets.Primitive("Back Plate R", PrimitiveType.Cube, root, new Vector3(0.38f, 1.05f, -0.24f), new Vector3(0.12f, 0.55f, 0.9f), carapace).transform.localRotation = Quaternion.Euler(-10f, 0f, 18f);
            BuildClawArm(root, -1f, carapace, claw);
            BuildClawArm(root, 1f, carapace, claw);
            AddSimpleLegSet(root, carapace, 0.49f, 0.29f, 0.075f);
        }

        private static void BuildChargerVisual(Transform root)
        {
            Material armor = MaterialFor("charger_armor", new Color(0.28f, 0.31f, 0.14f), 0.25f, 0.4f);
            Material flesh = MaterialFor("charger_flesh", new Color(0.22f, 0.2f, 0.08f), 0f, 0.22f);
            Material horn = MaterialFor("charger_horn", new Color(0.52f, 0.45f, 0.25f), 0.15f, 0.5f);

            RuntimeAssets.Primitive("Armored Back", PrimitiveType.Sphere, root, new Vector3(0f, 1.05f, -0.12f), new Vector3(1.25f, 0.88f, 1.62f), armor);
            RuntimeAssets.Primitive("Armor Plate", PrimitiveType.Cube, root, new Vector3(0f, 1.72f, -0.22f), new Vector3(1.55f, 0.24f, 1.75f), armor);
            RuntimeAssets.Primitive("Head", PrimitiveType.Sphere, root, new Vector3(0f, 1.03f, 1.14f), new Vector3(0.78f, 0.72f, 0.86f), flesh);
            RuntimeAssets.Primitive("Horn", PrimitiveType.Capsule, root, new Vector3(0f, 1.48f, 1.54f), new Vector3(0.16f, 0.64f, 0.16f), horn).transform.localRotation = Quaternion.Euler(64f, 0f, 0f);
            AddHeavyLegs(root, armor);
        }

        private static void BuildHunterVisual(Transform root)
        {
            Material carapace = MaterialFor("hunter_carapace", new Color(0.42f, 0.31f, 0.12f), 0.1f, 0.28f);
            Material flesh = MaterialFor("hunter_flesh", new Color(0.28f, 0.12f, 0.07f), 0f, 0.18f);
            Material eye = MaterialFor("hunter_eye", new Color(0.95f, 0.22f, 0.04f), 0f, 0.55f, 4f);

            RuntimeAssets.Primitive("Low Body", PrimitiveType.Sphere, root, new Vector3(0f, 0.48f, -0.12f), new Vector3(0.72f, 0.42f, 1f), carapace);
            RuntimeAssets.Primitive("Hunter Head", PrimitiveType.Sphere, root, new Vector3(0f, 0.52f, 0.64f), new Vector3(0.45f, 0.34f, 0.5f), flesh);
            RuntimeAssets.Primitive("Eye", PrimitiveType.Cube, root, new Vector3(0f, 0.58f, 0.86f), new Vector3(0.24f, 0.08f, 0.05f), eye);
            RuntimeAssets.Primitive("Tail", PrimitiveType.Capsule, root, new Vector3(0f, 0.43f, -0.92f), new Vector3(0.11f, 0.55f, 0.11f), carapace).transform.localRotation = Quaternion.Euler(78f, 0f, 0f);
            AddSimpleLegSet(root, carapace, 0.42f, 0.31f, 0.065f);
            GameObject bladeL = RuntimeAssets.Primitive("Leap Blade L", PrimitiveType.Cube, root, new Vector3(-0.45f, 0.42f, 0.82f), new Vector3(0.07f, 0.09f, 0.48f), carapace);
            bladeL.transform.localRotation = Quaternion.Euler(-18f, 0f, -16f);
            GameObject bladeR = RuntimeAssets.Primitive("Leap Blade R", PrimitiveType.Cube, root, new Vector3(0.45f, 0.42f, 0.82f), new Vector3(0.07f, 0.09f, 0.48f), carapace);
            bladeR.transform.localRotation = Quaternion.Euler(-18f, 0f, 16f);
        }

        private static void BuildBileSpewerVisual(Transform root)
        {
            Material sac = MaterialFor("bile_sac", new Color(0.4f, 0.58f, 0.08f), 0.04f, 0.42f);
            Material carapace = MaterialFor("bile_carapace", new Color(0.3f, 0.3f, 0.1f), 0.08f, 0.28f);
            Material glow = MaterialFor("bile_glow", new Color(0.7f, 1f, 0.08f), 0f, 0.55f, 3.4f);

            RuntimeAssets.Primitive("Acid Sack", PrimitiveType.Sphere, root, new Vector3(0f, 0.95f, -0.28f), new Vector3(1.1f, 1.1f, 1.3f), sac);
            RuntimeAssets.Primitive("Body", PrimitiveType.Sphere, root, new Vector3(0f, 0.72f, 0.42f), new Vector3(0.8f, 0.7f, 0.85f), carapace);
            RuntimeAssets.Primitive("Spitter Head", PrimitiveType.Sphere, root, new Vector3(0f, 0.92f, 1.02f), new Vector3(0.5f, 0.42f, 0.58f), carapace);
            RuntimeAssets.Primitive("Nozzle", PrimitiveType.Cylinder, root, new Vector3(0f, 0.93f, 1.42f), new Vector3(0.15f, 0.25f, 0.15f), glow).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            RuntimeAssets.Primitive("Sac Glow", PrimitiveType.Sphere, root, new Vector3(0f, 1.12f, -0.08f), Vector3.one * 0.22f, glow);
            AddSimpleLegSet(root, carapace, 0.56f, 0.42f, 0.09f);
        }

        private static void BuildTitanVisual(Transform root)
        {
            Material armor = MaterialFor(
                "titan_armor",
                new Color(0.34f, 0.33f, 0.12f),
                0.2f,
                0.42f);
            Material darkArmor = MaterialFor(
                "titan_dark_armor",
                new Color(0.19f, 0.2f, 0.08f),
                0.28f,
                0.38f);
            Material flesh = MaterialFor(
                "titan_flesh",
                new Color(0.28f, 0.15f, 0.06f),
                0f,
                0.24f);
            Material glow = MaterialFor(
                "titan_glow",
                new Color(1f, 0.28f, 0.02f),
                0f,
                0.58f,
                4.5f);

            RuntimeAssets.Primitive(
                "Titan Abdomen",
                PrimitiveType.Sphere,
                root,
                new Vector3(0f, 2.2f, -1.4f),
                new Vector3(2.5f, 2.05f, 3.4f),
                armor);
            RuntimeAssets.Primitive(
                "Titan Thorax",
                PrimitiveType.Sphere,
                root,
                new Vector3(0f, 2.5f, 0.75f),
                new Vector3(2.05f, 2.0f, 2.2f),
                armor);
            RuntimeAssets.Primitive(
                "Titan Head",
                PrimitiveType.Sphere,
                root,
                new Vector3(0f, 2.85f, 2.25f),
                new Vector3(1.55f, 1.4f, 1.55f),
                flesh);
            RuntimeAssets.Primitive(
                "Titan Skull",
                PrimitiveType.Cube,
                root,
                new Vector3(0f, 3.18f, 2.18f),
                new Vector3(1.75f, 0.48f, 1.8f),
                darkArmor);
            RuntimeAssets.Primitive(
                "Titan Horn L",
                PrimitiveType.Capsule,
                root,
                new Vector3(-0.7f, 3.55f, 2.55f),
                new Vector3(0.18f, 1.05f, 0.18f),
                darkArmor).transform.localRotation = Quaternion.Euler(58f, 0f, -18f);
            RuntimeAssets.Primitive(
                "Titan Horn R",
                PrimitiveType.Capsule,
                root,
                new Vector3(0.7f, 3.55f, 2.55f),
                new Vector3(0.18f, 1.05f, 0.18f),
                darkArmor).transform.localRotation = Quaternion.Euler(58f, 0f, 18f);
            RuntimeAssets.Primitive(
                "Titan Core",
                PrimitiveType.Sphere,
                root,
                new Vector3(0f, 2.72f, 2.25f),
                Vector3.one * 0.42f,
                glow);
            RuntimeAssets.Primitive(
                "Titan Back Plate",
                PrimitiveType.Cube,
                root,
                new Vector3(0f, 4.05f, -0.65f),
                new Vector3(2.65f, 0.42f, 3.45f),
                darkArmor);

            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    float z = -1.9f + i * 1.15f;
                    GameObject leg = RuntimeAssets.Primitive(
                        "Titan Leg",
                        PrimitiveType.Capsule,
                        root,
                        new Vector3(side * 1.65f, 1.35f, z),
                        new Vector3(0.38f, 1.65f, 0.38f),
                        armor);
                    leg.transform.localRotation = Quaternion.Euler(
                        i < 2 ? -19f : 18f,
                        0f,
                        side * (i < 2 ? -18f : 18f));
                    RuntimeAssets.Primitive(
                        "Titan Knee",
                        PrimitiveType.Sphere,
                        root,
                        new Vector3(side * 1.72f, 1.12f, z),
                        Vector3.one * 0.42f,
                        darkArmor);
                    AddAnimatedLegStatic(root, leg, i * Mathf.PI * 0.5f);
                }

                RuntimeAssets.Primitive(
                    "Titan Claw Arm",
                    PrimitiveType.Capsule,
                    root,
                    new Vector3(side * 1.85f, 1.8f, 1.55f),
                    new Vector3(0.36f, 1.45f, 0.36f),
                    flesh).transform.localRotation = Quaternion.Euler(66f, 0f, side * -18f);
                RuntimeAssets.Primitive(
                    "Titan Claw",
                    PrimitiveType.Cube,
                    root,
                    new Vector3(side * 2.28f, 1.2f, 2.48f),
                    new Vector3(0.16f, 0.24f, 1.15f),
                    darkArmor).transform.localRotation = Quaternion.Euler(-14f, side * 9f, 0f);
            }
        }

        private static void BuildTrooperVisual(Transform root)
        {
            Material armor = MaterialFor("trooper_armor", new Color(0.37f, 0.4f, 0.39f), 0.65f, 0.42f);
            Material dark = MaterialFor("automaton_dark", new Color(0.105f, 0.115f, 0.11f), 0.72f, 0.38f);
            Material eye = MaterialFor("automaton_eye", new Color(1f, 0.14f, 0.025f), 0f, 0.6f, 5f);

            RuntimeAssets.Primitive("Torso", PrimitiveType.Cube, root, new Vector3(0f, 1.15f, 0f), new Vector3(0.62f, 0.62f, 0.34f), armor);
            RuntimeAssets.Primitive("Chest", PrimitiveType.Cube, root, new Vector3(0f, 1.17f, 0.21f), new Vector3(0.5f, 0.42f, 0.1f), dark);
            RuntimeAssets.Primitive("Head", PrimitiveType.Cube, root, new Vector3(0f, 1.62f, 0.03f), new Vector3(0.4f, 0.34f, 0.38f), dark);
            RuntimeAssets.Primitive("Eye", PrimitiveType.Cube, root, new Vector3(0f, 1.64f, 0.23f), new Vector3(0.27f, 0.055f, 0.045f), eye);
            BuildRobotLegs(root, armor, dark);
            BuildRobotArm(root, -1f, armor, dark);
            BuildRobotArm(root, 1f, armor, dark);
            RuntimeAssets.Primitive("Rifle", PrimitiveType.Cube, root, new Vector3(0.45f, 0.95f, 0.52f), new Vector3(0.1f, 0.1f, 0.72f), dark);
        }

        private static void BuildBerserkerVisual(Transform root)
        {
            Material armor = MaterialFor("berserker_armor", new Color(0.32f, 0.34f, 0.33f), 0.72f, 0.4f);
            Material dark = MaterialFor("automaton_dark", new Color(0.105f, 0.115f, 0.11f), 0.72f, 0.38f);
            Material eye = MaterialFor("automaton_eye", new Color(1f, 0.14f, 0.025f), 0f, 0.6f, 5f);
            Material blade = MaterialFor("berserker_blade", new Color(0.62f, 0.64f, 0.59f), 0.8f, 0.62f);

            RuntimeAssets.Primitive("Slim Torso", PrimitiveType.Cube, root, new Vector3(0f, 1.22f, 0f), new Vector3(0.52f, 0.68f, 0.3f), armor);
            RuntimeAssets.Primitive("Head", PrimitiveType.Cube, root, new Vector3(0f, 1.72f, 0.03f), new Vector3(0.35f, 0.3f, 0.34f), dark);
            RuntimeAssets.Primitive("Eye", PrimitiveType.Cube, root, new Vector3(0f, 1.73f, 0.21f), new Vector3(0.23f, 0.05f, 0.04f), eye);
            BuildRobotLegs(root, armor, dark);
            BuildBladeArm(root, -1f, armor, blade);
            BuildBladeArm(root, 1f, armor, blade);
        }

        private static void BuildDevastatorVisual(Transform root)
        {
            Material armor = MaterialFor("devastator_armor", new Color(0.25f, 0.28f, 0.27f), 0.72f, 0.46f);
            Material dark = MaterialFor("automaton_dark", new Color(0.105f, 0.115f, 0.11f), 0.72f, 0.38f);
            Material eye = MaterialFor("automaton_eye", new Color(1f, 0.14f, 0.025f), 0f, 0.6f, 5f);

            RuntimeAssets.Primitive("Heavy Torso", PrimitiveType.Cube, root, new Vector3(0f, 1.25f, 0f), new Vector3(0.86f, 0.82f, 0.48f), armor);
            RuntimeAssets.Primitive("Shoulder Plate", PrimitiveType.Cube, root, new Vector3(0f, 1.66f, -0.02f), new Vector3(1.18f, 0.18f, 0.58f), armor);
            RuntimeAssets.Primitive("Head", PrimitiveType.Cube, root, new Vector3(0f, 1.82f, 0.02f), new Vector3(0.42f, 0.34f, 0.38f), dark);
            RuntimeAssets.Primitive("Eye", PrimitiveType.Cube, root, new Vector3(0f, 1.84f, 0.23f), new Vector3(0.28f, 0.06f, 0.05f), eye);
            RuntimeAssets.Primitive("Shield", PrimitiveType.Cube, root, new Vector3(-0.72f, 1.25f, 0.34f), new Vector3(0.18f, 1.05f, 0.74f), dark);
            BuildRobotLegs(root, armor, dark);
            BuildMinigunArm(root, armor, dark);
        }

        private static void BuildScoutStriderVisual(Transform root)
        {
            Material armor = MaterialFor("strider_armor", new Color(0.37f, 0.39f, 0.36f), 0.68f, 0.45f);
            Material dark = MaterialFor("automaton_dark", new Color(0.105f, 0.115f, 0.11f), 0.72f, 0.38f);
            Material eye = MaterialFor("automaton_eye", new Color(1f, 0.14f, 0.025f), 0f, 0.6f, 5f);

            RuntimeAssets.Primitive("Cabin", PrimitiveType.Cube, root, new Vector3(0f, 1.78f, 0f), new Vector3(0.88f, 0.72f, 0.9f), armor);
            RuntimeAssets.Primitive("Cockpit", PrimitiveType.Cube, root, new Vector3(0f, 1.77f, 0.48f), new Vector3(0.62f, 0.46f, 0.12f), dark);
            RuntimeAssets.Primitive("Eye", PrimitiveType.Cube, root, new Vector3(0f, 1.79f, 0.56f), new Vector3(0.38f, 0.055f, 0.04f), eye);
            RuntimeAssets.Primitive("Underslung Gun", PrimitiveType.Cylinder, root, new Vector3(0f, 1.3f, 0.55f), new Vector3(0.12f, 0.36f, 0.12f), dark).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            GameObject legL = RuntimeAssets.Primitive("Strider Leg L", PrimitiveType.Capsule, root, new Vector3(-0.55f, 0.88f, 0f), new Vector3(0.12f, 1.08f, 0.12f), armor);
            legL.transform.localRotation = Quaternion.Euler(-13f, 0f, -20f);
            GameObject legR = RuntimeAssets.Primitive("Strider Leg R", PrimitiveType.Capsule, root, new Vector3(0.55f, 0.88f, 0f), new Vector3(0.12f, 1.08f, 0.12f), armor);
            legR.transform.localRotation = Quaternion.Euler(-13f, 0f, 20f);
            AddAnimatedLegStatic(root, legL, 0f);
            AddAnimatedLegStatic(root, legR, Mathf.PI);
        }

        private static void BuildHulkVisual(Transform root)
        {
            Material armor = MaterialFor("hulk_armor", new Color(0.23f, 0.25f, 0.23f), 0.78f, 0.5f);
            Material dark = MaterialFor("automaton_dark", new Color(0.105f, 0.115f, 0.11f), 0.72f, 0.38f);
            Material eye = MaterialFor("automaton_eye", new Color(1f, 0.14f, 0.025f), 0f, 0.6f, 5f);

            RuntimeAssets.Primitive("Hulk Core", PrimitiveType.Cube, root, new Vector3(0f, 1.62f, 0f), new Vector3(1.55f, 1.35f, 0.92f), armor);
            RuntimeAssets.Primitive("Reactor", PrimitiveType.Cylinder, root, new Vector3(0f, 1.68f, -0.54f), new Vector3(0.34f, 0.22f, 0.34f), eye).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            RuntimeAssets.Primitive("Hulk Head", PrimitiveType.Cube, root, new Vector3(0f, 2.42f, 0.04f), new Vector3(0.62f, 0.44f, 0.52f), dark);
            RuntimeAssets.Primitive("Hulk Eye", PrimitiveType.Cube, root, new Vector3(0f, 2.44f, 0.31f), new Vector3(0.38f, 0.07f, 0.05f), eye);
            RuntimeAssets.Primitive("Shoulder L", PrimitiveType.Sphere, root, new Vector3(-0.93f, 2.0f, 0f), new Vector3(0.45f, 0.42f, 0.58f), armor);
            RuntimeAssets.Primitive("Shoulder R", PrimitiveType.Sphere, root, new Vector3(0.93f, 2.0f, 0f), new Vector3(0.45f, 0.42f, 0.58f), armor);
            BuildHeavyRobotLeg(root, -0.58f, armor);
            BuildHeavyRobotLeg(root, 0.58f, armor);
            RuntimeAssets.Primitive("Flame Arm L", PrimitiveType.Capsule, root, new Vector3(-1.13f, 1.43f, 0.42f), new Vector3(0.28f, 0.82f, 0.28f), dark).transform.localRotation = Quaternion.Euler(68f, 0f, -8f);
            RuntimeAssets.Primitive("Flame Arm R", PrimitiveType.Capsule, root, new Vector3(1.13f, 1.43f, 0.42f), new Vector3(0.28f, 0.82f, 0.28f), dark).transform.localRotation = Quaternion.Euler(68f, 0f, 8f);
        }

        private static void AddSimpleLegSet(Transform root, Material material, float x, float height, float width)
        {
            GameObject legA = RuntimeAssets.Primitive("Insect Leg FL", PrimitiveType.Capsule, root, new Vector3(-x, height * 0.55f, 0.18f), new Vector3(width, height, width), material);
            legA.transform.localRotation = Quaternion.Euler(-22f, 0f, -28f);
            GameObject legB = RuntimeAssets.Primitive("Insect Leg FR", PrimitiveType.Capsule, root, new Vector3(x, height * 0.55f, 0.18f), new Vector3(width, height, width), material);
            legB.transform.localRotation = Quaternion.Euler(-22f, 0f, 28f);
            GameObject legC = RuntimeAssets.Primitive("Insect Leg BL", PrimitiveType.Capsule, root, new Vector3(-x, height * 0.55f, -0.34f), new Vector3(width, height, width), material);
            legC.transform.localRotation = Quaternion.Euler(18f, 0f, -30f);
            GameObject legD = RuntimeAssets.Primitive("Insect Leg BR", PrimitiveType.Capsule, root, new Vector3(x, height * 0.55f, -0.34f), new Vector3(width, height, width), material);
            legD.transform.localRotation = Quaternion.Euler(18f, 0f, 30f);
            AddAnimatedLegStatic(root, legA, 0f);
            AddAnimatedLegStatic(root, legB, Mathf.PI);
            AddAnimatedLegStatic(root, legC, Mathf.PI * 0.5f);
            AddAnimatedLegStatic(root, legD, Mathf.PI * 1.5f);
        }

        private static void AddHeavyLegs(Transform root, Material material)
        {
            Vector3[] positions =
            {
                new Vector3(-0.92f, 0.62f, 0.55f),
                new Vector3(0.92f, 0.62f, 0.55f),
                new Vector3(-0.95f, 0.62f, -0.65f),
                new Vector3(0.95f, 0.62f, -0.65f)
            };
            float[] rotations = { -30f, 30f, 24f, -24f };

            for (int i = 0; i < positions.Length; i++)
            {
                GameObject leg = RuntimeAssets.Primitive("Charger Leg", PrimitiveType.Capsule, root, positions[i], new Vector3(0.18f, 0.9f, 0.18f), material);
                leg.transform.localRotation = Quaternion.Euler(0f, 0f, rotations[i]);
                AddAnimatedLegStatic(root, leg, i * Mathf.PI * 0.5f);
            }
        }

        private static void BuildClawArm(Transform root, float side, Material material, Material claw)
        {
            GameObject arm = RuntimeAssets.Primitive("Claw Arm", PrimitiveType.Capsule, root, new Vector3(side * 0.7f, 0.75f, 0.65f), new Vector3(0.11f, 0.65f, 0.11f), material);
            arm.transform.localRotation = Quaternion.Euler(52f, 0f, side * -24f);
            GameObject blade = RuntimeAssets.Primitive("Claw", PrimitiveType.Cube, root, new Vector3(side * 0.98f, 0.58f, 1.08f), new Vector3(0.08f, 0.12f, 0.52f), claw);
            blade.transform.localRotation = Quaternion.Euler(-18f, side * 10f, 0f);
        }

        private static void BuildRobotLegs(Transform root, Material armor, Material dark)
        {
            GameObject legL = RuntimeAssets.Primitive("Robot Leg L", PrimitiveType.Capsule, root, new Vector3(-0.25f, 0.56f, 0f), new Vector3(0.16f, 0.58f, 0.16f), dark);
            legL.transform.localRotation = Quaternion.Euler(0f, 0f, 3f);
            GameObject legR = RuntimeAssets.Primitive("Robot Leg R", PrimitiveType.Capsule, root, new Vector3(0.25f, 0.56f, 0f), new Vector3(0.16f, 0.58f, 0.16f), dark);
            legR.transform.localRotation = Quaternion.Euler(0f, 0f, -3f);
            RuntimeAssets.Primitive("Foot L", PrimitiveType.Cube, root, new Vector3(-0.25f, 0.08f, 0.1f), new Vector3(0.28f, 0.12f, 0.42f), armor);
            RuntimeAssets.Primitive("Foot R", PrimitiveType.Cube, root, new Vector3(0.25f, 0.08f, 0.1f), new Vector3(0.28f, 0.12f, 0.42f), armor);
            AddAnimatedLegStatic(root, legL, 0f);
            AddAnimatedLegStatic(root, legR, Mathf.PI);
        }

        private static void BuildRobotArm(Transform root, float side, Material armor, Material dark)
        {
            GameObject arm = RuntimeAssets.Primitive("Robot Arm", PrimitiveType.Capsule, root, new Vector3(side * 0.48f, 1.15f, 0.05f), new Vector3(0.12f, 0.48f, 0.12f), dark);
            arm.transform.localRotation = Quaternion.Euler(52f, 0f, side * -9f);
            RuntimeAssets.Primitive("Shoulder", PrimitiveType.Sphere, root, new Vector3(side * 0.44f, 1.4f, 0f), new Vector3(0.23f, 0.19f, 0.27f), armor);
        }

        private static void BuildBladeArm(Transform root, float side, Material armor, Material blade)
        {
            GameObject arm = RuntimeAssets.Primitive("Berserker Arm", PrimitiveType.Capsule, root, new Vector3(side * 0.58f, 1.1f, 0.28f), new Vector3(0.12f, 0.72f, 0.12f), armor);
            arm.transform.localRotation = Quaternion.Euler(72f, 0f, side * -8f);
            GameObject knife = RuntimeAssets.Primitive("Chain Blade", PrimitiveType.Cube, root, new Vector3(side * 0.68f, 0.95f, 0.92f), new Vector3(0.08f, 0.13f, 0.72f), blade);
            knife.transform.localRotation = Quaternion.Euler(-10f, side * 8f, 0f);
        }

        private static void BuildMinigunArm(Transform root, Material armor, Material dark)
        {
            RuntimeAssets.Primitive("Minigun Body", PrimitiveType.Cylinder, root, new Vector3(0.75f, 1.18f, 0.58f), new Vector3(0.22f, 0.45f, 0.22f), dark).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            RuntimeAssets.Primitive("Minigun Barrel 1", PrimitiveType.Cylinder, root, new Vector3(0.68f, 1.18f, 1.02f), new Vector3(0.035f, 0.38f, 0.035f), armor).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            RuntimeAssets.Primitive("Minigun Barrel 2", PrimitiveType.Cylinder, root, new Vector3(0.82f, 1.18f, 1.02f), new Vector3(0.035f, 0.38f, 0.035f), armor).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        private static void BuildHeavyRobotLeg(Transform root, float x, Material armor)
        {
            GameObject upper = RuntimeAssets.Primitive("Heavy Leg", PrimitiveType.Capsule, root, new Vector3(x, 0.92f, 0f), new Vector3(0.25f, 0.92f, 0.25f), armor);
            upper.transform.localRotation = Quaternion.Euler(0f, 0f, x < 0f ? -6f : 6f);
            RuntimeAssets.Primitive("Heavy Foot", PrimitiveType.Cube, root, new Vector3(x, 0.12f, 0.16f), new Vector3(0.46f, 0.2f, 0.72f), armor);
            AddAnimatedLegStatic(root, upper, x < 0f ? 0f : Mathf.PI);
        }

        private static void AddAnimatedLegStatic(Transform root, GameObject leg, float phase)
        {
            EnemyController owner = root.GetComponentInParent<EnemyController>();
            if (owner != null)
            {
                owner.AddAnimatedLeg(leg, phase);
            }
        }
    }
}
