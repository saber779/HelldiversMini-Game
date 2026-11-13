using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    // One coordinator per battlefield. Perception is budgeted across the whole crowd;
    // only admitted ranged units perform a final shot safety check.
    internal sealed partial class EnemyCombatCoordinator
    {
        internal const int SightProbesPerFrame = 16;
        internal const int CoverProbesPerFrame = 8;
        internal const int NavigationProbesPerFrame = 32;
        private readonly EnemySpawner owner;
        private readonly Dictionary<EnemyController, float> firingSlots = new Dictionary<EnemyController, float>();
        private readonly Dictionary<EnemyController, float> meleeSlots = new Dictionary<EnemyController, float>();
        private readonly Dictionary<EnemyController, float> flankSlots = new Dictionary<EnemyController, float>();
        private readonly Dictionary<EnemyController, Vector3> coverSlots = new Dictionary<EnemyController, Vector3>();
        private readonly List<EnemyController> expiredSlots = new List<EnemyController>(4);
        private readonly List<EnemyController> alertNeighbours = new List<EnemyController>(32);
        private readonly Queue<EnemyController> sightQueue = new Queue<EnemyController>(192);
        private readonly Dictionary<EnemyController, float> sightRequests = new Dictionary<EnemyController, float>();
        private int budgetFrame = -1, sightProbes, coverProbes, navigationProbes;
        private float nextContactBroadcast;
        private float nextShotTime;
        internal int FlankSlotLimit { get { return 2 + owner.DifficultyLevel / 2; } }
        internal int ActiveFlankSlots { get { PurgeFlanks(); return flankSlots.Count; } }
        internal float ShotSpacing { get { return Mathf.Lerp(.24f, .16f, (owner.DifficultyLevel - 1) / 4f); } }
        internal int FiringSlotLimit { get { return 1 + owner.DifficultyLevel / 2; } }
        internal int MeleeSlotLimit { get { return 2 + owner.DifficultyLevel / 2; } }
        internal int ActiveMeleeSlots { get { PurgeMelee(); return meleeSlots.Count; } }
        internal int ActiveFiringSlots { get { PurgeSlots(); return firingSlots.Count; } }
        internal int SightProbesThisFrame { get { ResetBudget(); return sightProbes; } }
        internal int CoverProbesThisFrame { get { ResetBudget(); return coverProbes; } }
        internal int NavigationProbesThisFrame { get { ResetBudget(); return navigationProbes; } }

        internal EnemyCombatCoordinator(EnemySpawner spawner) { owner = spawner; }

        private void ResetBudget()
        {
            if (budgetFrame == Time.frameCount) return;
            budgetFrame = Time.frameCount;
            sightProbes = coverProbes = navigationProbes = 0;
        }

        internal bool TrySightProbe(EnemyController requester = null)
        {
            ResetBudget();
            if (!ReferenceEquals(requester, null))
            {
                if (!sightRequests.ContainsKey(requester)) sightQueue.Enqueue(requester);
                sightRequests[requester] = Time.time;
                while (sightQueue.Count > 0)
                {
                    EnemyController queued = sightQueue.Peek();
                    float requestedAt;
                    bool obsolete = queued == null || queued.IsDead || !queued.gameObject.activeInHierarchy
                        || !sightRequests.TryGetValue(queued, out requestedAt) || Time.time - requestedAt > .4f;
                    if (!obsolete) break;
                    sightQueue.Dequeue();
                    sightRequests.Remove(queued);
                }
                // FIFO avoids low-frame-rate starvation of later enemies in Update order.
                if (sightQueue.Count == 0 || sightQueue.Peek() != requester) return false;
            }
            if (sightProbes >= SightProbesPerFrame) return false;
            sightProbes++;
            if (!ReferenceEquals(requester, null))
            {
                sightQueue.Dequeue();
                sightRequests.Remove(requester);
            }
            return true;
        }

        internal bool TryCoverProbe()
        {
            ResetBudget();
            if (coverProbes >= CoverProbesPerFrame) return false;
            coverProbes++;
            return true;
        }

        internal bool TryNavigationProbe()
        {
            ResetBudget();
            if (navigationProbes >= NavigationProbesPerFrame) return false;
            navigationProbes++;
            return true;
        }

        private void PurgeSlots()
        {
            expiredSlots.Clear();
            foreach (var entry in firingSlots)
                if (entry.Key == null || entry.Key.IsDead || !entry.Key.gameObject.activeInHierarchy
                    || entry.Value <= Time.time) expiredSlots.Add(entry.Key);
            foreach (EnemyController enemy in expiredSlots) firingSlots.Remove(enemy);
        }

        internal bool TryReserveFire(EnemyController enemy, float duration)
        {
            PurgeSlots();
            if (enemy == null || enemy.IsDead || !enemy.CanUseRangedWeapon) return false;
            if (firingSlots.ContainsKey(enemy)) return true;
            if (firingSlots.Count >= FiringSlotLimit) return false;
            firingSlots.Add(enemy, Time.time + Mathf.Max(0.2f, duration));
            return true;
        }

        internal void ReleaseFire(EnemyController enemy)
        {
            if (!ReferenceEquals(enemy, null)) firingSlots.Remove(enemy);
        }

        private void PurgeMelee()
        {
            expiredSlots.Clear();
            foreach (var entry in meleeSlots)
                if (entry.Key == null || entry.Key.IsDead || !entry.Key.gameObject.activeInHierarchy
                    || entry.Value <= Time.time) expiredSlots.Add(entry.Key);
            foreach (EnemyController enemy in expiredSlots) meleeSlots.Remove(enemy);
        }

        internal bool TryReserveMelee(EnemyController enemy, float duration)
        {
            PurgeMelee();
            if (enemy == null || enemy.IsDead) return false;
            if (meleeSlots.ContainsKey(enemy)) return true;
            if (meleeSlots.Count >= MeleeSlotLimit) return false;
            meleeSlots.Add(enemy, Time.time + duration + .1f);
            return true;
        }

        internal void ReleaseMelee(EnemyController enemy)
        { if (!ReferenceEquals(enemy, null)) meleeSlots.Remove(enemy); }

        // Reservations limit aimers; the release gate also staggers individual rounds.
        internal bool TryReleaseShot(EnemyController enemy)
        {
            PurgeSlots();
            if (!firingSlots.ContainsKey(enemy) || Time.time < nextShotTime) return false;
            nextShotTime = Time.time + ShotSpacing;
            return true;
        }

        private void PurgeFlanks()
        {
            expiredSlots.Clear();
            foreach (var entry in flankSlots)
                if (entry.Key == null || entry.Key.IsDead || !entry.Key.gameObject.activeInHierarchy
                    || entry.Value <= Time.time) expiredSlots.Add(entry.Key);
            foreach (EnemyController enemy in expiredSlots) flankSlots.Remove(enemy);
        }

        internal bool TryReserveFlank(EnemyController enemy, float duration)
        {
            PurgeFlanks();
            if (flankSlots.ContainsKey(enemy)) return true;
            if (flankSlots.Count >= FlankSlotLimit) return false;
            flankSlots.Add(enemy, Time.time + duration);
            return true;
        }

        internal bool TryReserveCover(EnemyController enemy, Vector3 position)
        {
            foreach (var entry in coverSlots)
                if (entry.Key != null && !entry.Key.IsDead && entry.Key.gameObject.activeInHierarchy
                    && entry.Key != enemy && entry.Key.HasTacticalCover
                    && (entry.Value - position).sqrMagnitude < 2.2f * 2.2f) return false;
            coverSlots[enemy] = position;
            return true;
        }

        internal void ReleaseManeuvers(EnemyController enemy)
        {
            if (ReferenceEquals(enemy, null)) return;
            flankSlots.Remove(enemy);
            coverSlots.Remove(enemy);
            supportSlots.Remove(enemy);
            EndCoverPeek(enemy);
        }

        internal void ReportCoverDestroyed(Collider obstacle,Bounds bounds)
        {
            owner.GetNeighbours(bounds.center,alertNeighbours,35f);
            foreach(EnemyController enemy in alertNeighbours)
                if(enemy!=null && !enemy.IsDead)enemy.OnCoverDestroyed(obstacle,bounds);
        }

        internal void ReportContact(EnemyController source, Vector3 lastSeenPlayer)
        {
            if (Time.time < nextContactBroadcast || source == null || source.IsDead) return;
            nextContactBroadcast = Time.time + 0.6f;
            float range = source.Faction == MissionFaction.Terminids ? 27f : 34f;
            owner.GetNeighbours(source.Position, alertNeighbours, range);
            foreach (EnemyController enemy in alertNeighbours)
                if (enemy != null && enemy != source && !enemy.IsDead && enemy.Faction == source.Faction
                    && (enemy.Position - source.Position).sqrMagnitude <= range * range)
                    // An alert supplies a last-known location, not sight through buildings.
                    enemy.Investigate(lastSeenPlayer);
        }

        internal static Vector3 FlankWaypoint(Vector3 source, Vector3 player, int role, float phase)
        {
            Vector3 approach = player-source; approach.y = 0f;
            float distance = approach.magnitude;
            if (distance < 5f || role == 0) return player;
            approach /= distance;
            float side = role < 0 ? -1f : 1f;
            float lateral = Mathf.Clamp(distance*.23f, 2f, 6f) * (.9f+.1f*Mathf.Sin(phase));
            Vector3 right = Vector3.Cross(Vector3.up, approach);
            return player - approach*Mathf.Clamp(distance*.25f, 3f, 7f) + right*side*lateral;
        }
    }
}
