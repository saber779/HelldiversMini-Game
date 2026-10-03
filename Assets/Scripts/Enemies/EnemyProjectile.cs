using UnityEngine;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed class EnemyProjectile : MonoBehaviour
    {
        private Vector3 velocity;
        private float damage;
        private float radius;
        private float lifetime;
        private Color color;
        private Transform sourceRoot;

        public static void Spawn(
            Transform parent,
            Vector3 origin,
            Vector3 direction,
            float damage,
            float speed,
            float size,
            Color color,
            Transform sourceRoot)
        {
            Material material = RuntimeAssets.GetMaterial(
                "enemy_projectile_" + ColorUtility.ToHtmlStringRGB(color),
                color,
                0.1f,
                0.45f,
                4.5f);
            GameObject projectile = RuntimeAssets.ScenePrimitive(
                "Enemy Projectile",
                PrimitiveType.Sphere,
                parent,
                origin,
                Vector3.one * size,
                material);
            Collider collider = projectile.GetComponent<Collider>();
            if (collider != null)
            {
                Object.Destroy(collider);
            }

            Light light = projectile.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = size * 13f;
            light.intensity = 2.8f;
            light.color = color;

            TrailRenderer trail = projectile.AddComponent<TrailRenderer>();
            trail.time = 0.42f;
            trail.startWidth = size * 2.35f;
            trail.endWidth = 0.02f;
            trail.minVertexDistance = 0.035f;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.numCapVertices = 4;
            trail.material = RuntimeAssets.GetMaterial(
                "enemy_projectile_trail_" + ColorUtility.ToHtmlStringRGB(color),
                color,
                0f,
                0.5f,
                4f);
            trail.startColor = new Color(color.r, color.g, color.b, 0.95f);
            trail.endColor = new Color(color.r, color.g, color.b, 0f);

            EnemyProjectile component = projectile.AddComponent<EnemyProjectile>();
            component.velocity = direction.normalized * speed;
            component.damage = damage;
            component.radius = Mathf.Max(0.05f, size * 0.42f);
            component.lifetime = 6f;
            component.color = color;
            component.sourceRoot = sourceRoot;
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
            {
                Destroy(gameObject);
                return;
            }

            lifetime -= Time.deltaTime;
            if (lifetime <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 previous = transform.position;
            Vector3 next = previous + velocity * Time.deltaTime;
            Vector3 segment = next - previous;
            float distance = segment.magnitude;

            PlayerController player = GameManager.Instance.Player;
            if (player != null && player.IsAlive)
            {
                Vector3 playerCenter = player.transform.position + Vector3.up * 1.0f;
                if (DistanceToSegment(playerCenter, previous, next) <= 0.52f + radius)
                {
                    player.TakeDamage(damage);
                    RuntimeEffects.Impact(transform.position, -velocity.normalized, color);
                    Destroy(gameObject);
                    return;
                }
            }

            RaycastHit hit;
            if (distance > 0.001f
                && Physics.SphereCast(
                    previous,
                    radius,
                    segment / distance,
                    out hit,
                    distance,
                    ~0,
                    QueryTriggerInteraction.Ignore))
            {
                if (sourceRoot == null || !hit.collider.transform.IsChildOf(sourceRoot))
                {
                    RuntimeEffects.Impact(hit.point, hit.normal, color);
                    Destroy(gameObject);
                    return;
                }
            }

            transform.position = next;
        }

        private static float DistanceToSegment(Vector3 point, Vector3 start, Vector3 end)
        {
            Vector3 segment = end - start;
            float lengthSquared = segment.sqrMagnitude;
            if (lengthSquared < 0.0001f)
            {
                return Vector3.Distance(point, start);
            }

            float t = Mathf.Clamp01(Vector3.Dot(point - start, segment) / lengthSquared);
            return Vector3.Distance(point, start + segment * t);
        }
    }
}
