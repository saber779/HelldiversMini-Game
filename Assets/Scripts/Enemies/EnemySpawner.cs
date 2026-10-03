using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed class EnemySpawner : MonoBehaviour
    {
        public PlayerController Player { get { return context != null ? context.Player : null; } }
        public int AliveEnemies { get { return EnemyController.Active.Count; } }
        public int WaveCount { get; private set; }
        public MissionFaction Faction { get; private set; }
        public Transform ProjectileRoot { get; private set; }
        public Terrain Terrain
        {
            get { return context != null ? context.Terrain : null; }
        }

        private MissionContext context;
        private DifficultySpec difficulty;
        private float nextWaveTime;
        private System.Random random;

        public void Initialize(MissionContext missionContext, DifficultySpec spec)
        {
            context = missionContext;
            difficulty = spec;
            Faction = context.Faction;
            random = new System.Random(1701 + spec.Level * 97 + (int)Faction * 811);
            nextWaveTime = Time.time + 4f;

            GameObject projectileObject = new GameObject("Enemy Projectiles");
            projectileObject.transform.SetParent(context.Root, false);
            ProjectileRoot = projectileObject.transform;

            StartCoroutine(InitialSpawn());
        }

        private void Update()
        {
            if (context == null || context.Game == null || context.Game.State != GameState.Playing)
            {
                return;
            }

            if (Time.time < nextWaveTime || EnemyController.Active.Count >= difficulty.MaxAlive)
            {
                return;
            }

            WaveCount++;
            nextWaveTime = Time.time + difficulty.SpawnInterval;
            StartCoroutine(SpawnWave());
        }

        private IEnumerator InitialSpawn()
        {
            yield return new WaitForSeconds(1.2f);

            for (int i = 0; i < context.Nests.Count; i++)
            {
                NestObjective objective = context.Nests[i];
                if (Faction == MissionFaction.Terminids
                    && difficulty.Level >= 3
                    && i == 0)
                {
                    SpawnNear(objective.Position, EnemyKind.Titan, 10f, 16f);
                    yield return new WaitForSeconds(0.12f);
                }
                int count = 2 + difficulty.Level / 2;
                for (int j = 0; j < count; j++)
                {
                    EnemyKind kind = ChooseInitialKind(j, count);
                    SpawnNear(objective.Position, kind, 7f, 13f);
                    yield return new WaitForSeconds(0.08f);
                }
            }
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
                    return EnemyKind.Berserker;
                }
                return EnemyKind.Trooper;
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
            int budget = difficulty.WaveBudget + difficulty.Level * 2;
            int spawned = 0;
            while (budget > 0 && EnemyController.Active.Count < difficulty.MaxAlive)
            {
                EnemyKind kind = ChooseWaveKind(budget);
                int cost = KindCost(kind);
                if (cost > budget && spawned > 0)
                {
                    break;
                }

                budget -= cost;
                SpawnAtGroupEdge(kind);
                spawned++;
                yield return new WaitForSeconds(0.14f);
            }
        }

        private EnemyKind ChooseWaveKind(int remainingBudget)
        {
            int roll = random.Next(100);
            if (Faction == MissionFaction.Automatons)
            {
                return ChooseAutomatonKind(roll, remainingBudget);
            }

            return ChooseTerminidKind(roll, remainingBudget);
        }

        private EnemyKind ChooseTerminidKind(int roll, int remainingBudget)
        {
            if (difficulty.Level == 1)
            {
                return roll < 72 || remainingBudget < 7 ? EnemyKind.Scavenger : EnemyKind.Warrior;
            }

            if (difficulty.Level == 2)
            {
                if (roll < 55 || remainingBudget < 7) return EnemyKind.Scavenger;
                if (roll < 91 || remainingBudget < 14) return EnemyKind.Warrior;
                return EnemyKind.Hunter;
            }

            if (difficulty.Level == 3)
            {
                if (roll < 42 || remainingBudget < 7) return EnemyKind.Scavenger;
                if (roll < 72 || remainingBudget < 14) return EnemyKind.Warrior;
                if (roll < 91 || remainingBudget < 24) return EnemyKind.Hunter;
                if (roll >= 98 && remainingBudget >= 22) return EnemyKind.Titan;
                return EnemyKind.BileSpewer;
            }

            if (difficulty.Level == 4)
            {
                if (roll < 27 || remainingBudget < 7) return EnemyKind.Scavenger;
                if (roll < 55 || remainingBudget < 14) return EnemyKind.Warrior;
                if (roll < 75 || remainingBudget < 22) return EnemyKind.Hunter;
                if (roll < 91 || remainingBudget < 30) return EnemyKind.BileSpewer;
                if (roll >= 97 && remainingBudget >= 22) return EnemyKind.Titan;
                return EnemyKind.Charger;
            }

            if (roll < 16 || remainingBudget < 7) return EnemyKind.Scavenger;
            if (roll < 38 || remainingBudget < 14) return EnemyKind.Warrior;
            if (roll < 62 || remainingBudget < 22) return EnemyKind.Hunter;
            if (roll < 82 || remainingBudget < 30) return EnemyKind.BileSpewer;
            if (roll >= 96 && remainingBudget >= 22) return EnemyKind.Titan;
            return EnemyKind.Charger;
        }

        private EnemyKind ChooseAutomatonKind(int roll, int remainingBudget)
        {
            if (difficulty.Level == 1)
            {
                return roll < 83 || remainingBudget < 9 ? EnemyKind.Trooper : EnemyKind.Berserker;
            }

            if (difficulty.Level == 2)
            {
                if (roll < 67 || remainingBudget < 9) return EnemyKind.Trooper;
                if (roll < 93 || remainingBudget < 18) return EnemyKind.Berserker;
                return EnemyKind.Devastator;
            }

            if (difficulty.Level == 3)
            {
                if (roll < 50 || remainingBudget < 9) return EnemyKind.Trooper;
                if (roll < 76 || remainingBudget < 18) return EnemyKind.Berserker;
                if (roll < 94 || remainingBudget < 31) return EnemyKind.Devastator;
                return EnemyKind.ScoutStrider;
            }

            if (difficulty.Level == 4)
            {
                if (roll < 35 || remainingBudget < 9) return EnemyKind.Trooper;
                if (roll < 59 || remainingBudget < 18) return EnemyKind.Berserker;
                if (roll < 78 || remainingBudget < 31) return EnemyKind.Devastator;
                if (roll < 94 || remainingBudget < 45) return EnemyKind.ScoutStrider;
                return EnemyKind.Hulk;
            }

            if (roll < 22 || remainingBudget < 9) return EnemyKind.Trooper;
            if (roll < 43 || remainingBudget < 18) return EnemyKind.Berserker;
            if (roll < 66 || remainingBudget < 31) return EnemyKind.Devastator;
            if (roll < 86 || remainingBudget < 45) return EnemyKind.ScoutStrider;
            return EnemyKind.Hulk;
        }

        public static int KindCost(EnemyKind kind)
        {
            switch (kind)
            {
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

        private void SpawnAtGroupEdge(EnemyKind kind)
        {
            List<NestObjective> activeObjectives = new List<NestObjective>();
            for (int i = 0; i < context.Nests.Count; i++)
            {
                if (context.Nests[i] != null && !context.Nests[i].IsDestroyed)
                {
                    activeObjectives.Add(context.Nests[i]);
                }
            }

            if (activeObjectives.Count > 0 && random.NextDouble() < 0.72)
            {
                NestObjective objective = activeObjectives[random.Next(activeObjectives.Count)];
                SpawnNear(objective.Position, kind, 9f, 17f);
                return;
            }

            Vector3 playerPosition = context.Player.transform.position;
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            Vector3 desired = playerPosition + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Random.Range(25f, 34f);
            desired.x = Mathf.Clamp(desired.x, -57f, 57f);
            desired.z = Mathf.Clamp(desired.z, -57f, 57f);
            desired.y = MissionBuilder.GetSurfaceHeight(context.Terrain, desired.x, desired.z) + 0.15f;
            SpawnEnemy(desired, kind);
        }

        private void SpawnNear(Vector3 center, EnemyKind kind, float minDistance, float maxDistance)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = Mathf.Lerp(minDistance, maxDistance, (float)random.NextDouble());
            Vector3 position = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
            position.x = Mathf.Clamp(position.x, -58f, 58f);
            position.z = Mathf.Clamp(position.z, -58f, 58f);
            position.y = MissionBuilder.GetSurfaceHeight(context.Terrain, position.x, position.z) + 0.15f;
            SpawnEnemy(position, kind);
        }

        private void SpawnEnemy(Vector3 position, EnemyKind kind)
        {
            EnemyController.Spawn(
                context.Root,
                position,
                kind,
                difficulty.EnemyHealthMultiplier,
                difficulty.EnemyDamageMultiplier,
                this);
        }

        public void NotifyEnemyKilled(EnemyController enemy)
        {
            // Reserved for kill-streak or requisition systems.
        }
    }
}
