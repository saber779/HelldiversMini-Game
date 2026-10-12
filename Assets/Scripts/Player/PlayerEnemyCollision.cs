using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    // A CharacterController normally steps onto other capsules and treats their tops
    // as floor. Keep living enemies as planar obstacles without providing foot support.
    internal sealed class PlayerEnemyCollision
    {
        private readonly PlayerController player;
        private readonly CharacterController capsule;
        private readonly Dictionary<int, CharacterController> pairs = new Dictionary<int, CharacterController>();
        private readonly List<int> expired = new List<int>();
        private readonly List<CharacterController> nearby = new List<CharacterController>(24);
        private float refreshTime;

        internal PlayerEnemyCollision(PlayerController owner, CharacterController body)
        { player = owner; capsule = body; }

        private void Refresh()
        {
            // New spawns/redeployment are registered before every player move. Only
            // capsule pairs are ignored; projectile/part hitboxes and world remain solid.
            nearby.Clear();
            foreach (EnemyController enemy in EnemyController.Active)
            {
                if (enemy == null || enemy.IsDead) continue;
                Vector3 separation = enemy.transform.position - player.transform.position;
                if (separation.sqrMagnitude > 22f * 22f) continue;
                int key = enemy.GetInstanceID();
                if (!pairs.TryGetValue(key, out CharacterController body))
                {
                    body = enemy.GetComponent<CharacterController>();
                    if (body == null) continue;
                    pairs.Add(key, body);
                    Physics.IgnoreCollision(capsule, body, true);
                    // Legacy solid head boxes also must not be usable as platforms.
                    // Ignoring this pair does not alter a projectile's hit queries.
                    foreach (Collider part in enemy.GetComponentsInChildren<Collider>())
                        if (part != body && !part.isTrigger) Physics.IgnoreCollision(capsule, part, true);
                }
                if (body != null && body.enabled && body.gameObject.activeInHierarchy) nearby.Add(body);
            }
            if (Time.unscaledTime < refreshTime) return;
            refreshTime = Time.unscaledTime + 1f;
            expired.Clear();
            foreach (var pair in pairs) if (pair.Value == null) expired.Add(pair.Key);
            foreach (int key in expired) pairs.Remove(key);
        }

        internal CollisionFlags Move(Vector3 movement)
        {
            Refresh();
            Vector3 start = player.transform.position;
            Vector3 planar = new Vector3(movement.x, 0f, movement.z);
            // Three sweeps permit sliding between differently sized enemies. Clamp at
            // the first contact even for a high-speed dive; endpoint-only tests tunnel.
            for (int iteration = 0; iteration < 3; iteration++)
            {
                float first = 1f;
                Vector3 contactNormal = Vector3.zero;
                foreach (CharacterController body in nearby)
                {
                    if (!VerticalOverlap(start, movement.y, body)) continue;
                    Vector3 center = body.transform.TransformPoint(body.center);
                    Vector3 offset = start - center; offset.y = 0f;
                    float radius = Radius(body) + capsule.radius + .025f;
                    float distance = offset.magnitude;
                    if (distance < radius)
                    {
                        Vector3 normal = distance > .0001f ? offset / distance : -player.transform.forward;
                        // Correct only in the horizontal plane. Never lift the player
                        // onto an enemy, and allow movement out of existing overlap.
                        Vector3 push = normal * Mathf.Min(radius - distance, .35f);
                        capsule.Move(push); start = player.transform.position;
                        if (Vector3.Dot(planar, normal) < 0f) planar = Vector3.ProjectOnPlane(planar, normal);
                        continue;
                    }
                    float a = planar.sqrMagnitude;
                    if (a < .0000001f) continue;
                    float b = Vector3.Dot(offset, planar);
                    float c = offset.sqrMagnitude - radius * radius;
                    float discriminant = b * b - a * c;
                    if (b >= 0f || discriminant < 0f) continue;
                    float hit = (-b - Mathf.Sqrt(discriminant)) / a;
                    if (hit < 0f || hit > first) continue;
                    first = hit;
                    contactNormal = (offset + planar * hit).normalized;
                }
                if (contactNormal.sqrMagnitude < .01f) break;
                Vector3 travel = planar * Mathf.Max(0f, first - .002f);
                capsule.Move(travel); start = player.transform.position;
                planar = Vector3.ProjectOnPlane(planar * (1f - first), contactNormal);
            }
            movement.x = planar.x; movement.z = planar.z;
            return capsule.Move(movement);
        }

        private bool VerticalOverlap(Vector3 position, float verticalMove, CharacterController body)
        {
            float playerBottom = position.y + capsule.center.y - capsule.height * .5f;
            float playerTop = playerBottom + capsule.height;
            Bounds bounds = body.bounds;
            // Include the downward travel so landing on the top passes through the
            // ignored capsule and resolves against terrain, not the creature's back.
            return playerTop >= bounds.min.y + .06f
                && playerBottom + Mathf.Min(0f, verticalMove) <= bounds.max.y + .06f;
        }
        private static float Radius(CharacterController body)
        { return body.radius * Mathf.Max(Mathf.Abs(body.transform.lossyScale.x), Mathf.Abs(body.transform.lossyScale.z)); }

        internal void Dispose()
        {
            foreach (var pair in pairs) if (pair.Value != null && capsule != null) Physics.IgnoreCollision(capsule, pair.Value, false);
            pairs.Clear(); nearby.Clear();
        }
    }
}
