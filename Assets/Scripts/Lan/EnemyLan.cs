using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class EnemyController
    {
        private bool LanReplica;
        private float nextTargetSelection;
        private PlayerController squadTarget;
        private Vector3 networkPosition;
        private float networkYaw;
        private PlayerController ResolveTarget()
        {
            var game = GameManager.Instance;
            if (!game.Lan.Hosting) return game.Player;
            if (Time.time >= nextTargetSelection || squadTarget == null || !squadTarget.IsAlive)
            {
                nextTargetSelection = Time.time + .45f;
                var next = game.Lan.NearestAlive(Position,squadTarget);
                if (next != squadTarget)
                {
                    squadTarget = next;
                    if (next != null) RebindPlayer(next);
                }
            }
            return squadTarget;
        }
        internal void ConfigureLanReplica()
        {
            LanReplica = true; controller.enabled = false;
            foreach (Collider col in GetComponentsInChildren<Collider>()) col.enabled = false;
            networkPosition = Position;
        }
        internal void CaptureLanState(ref LanEnemy state)
        {
            state.id = GetInstanceID(); state.kind = (int)Kind; state.position = Position; state.yaw = transform.eulerAngles.y;
            state.health = HealthNormalized; state.windup = rangedWindupProgress;
            state.flags = (hasTarget ? 1 : 0) | (attackTimer > 0f ? 2 : 0) | (callWindup > 0f ? 4 : 0) | (firingBurst ? 8 : 0);
        }
        internal void ApplyLanState(LanEnemy state)
        {
            networkPosition = state.position; networkYaw = state.yaw; health = state.health * maxHealth;
            hasTarget = (state.flags & 1) != 0; rangedWindupProgress = state.windup;
            if ((state.flags & 2) != 0) { if (attackTimer <= 0f) attackTimer = Mathf.Max(.28f,attackDuration); }
            else attackTimer = 0f;
            if ((state.flags & 4) != 0) { if (callWindup <= 0f) callWindup = 2.3f; } else callWindup = 0f;
            firingBurst = (state.flags & 8) != 0;
        }
        private void TickLanReplica()
        {
            if (IsDead || Time.deltaTime <= 0f) return;
            Vector3 before = transform.position;
            float weight = 1f-Mathf.Exp(-Time.deltaTime*20f);
            transform.position = Vector3.Lerp(before,networkPosition,weight);
            transform.rotation = Quaternion.Slerp(transform.rotation,Quaternion.Euler(0f,networkYaw,0f),weight);
            visualVelocity = (transform.position-before)/Time.deltaTime;
            attackTimer = Mathf.Max(0f,attackTimer-Time.deltaTime);
            callWindup = Mathf.Max(0f,callWindup-Time.deltaTime);
        }
        internal void KillLanReplica(Vector3 direction) { if (!IsDead) Die(direction); }
    }
}
