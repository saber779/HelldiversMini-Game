using UnityEngine;

namespace MiniHelldivers
{
    public sealed class TimedVisual : MonoBehaviour
    {
        private float lifetime;
        private float elapsed;
        private Vector3 startScale;
        private Vector3 endScale;
        private Material material;
        private Color startColor;

        public void Initialize(
            float duration,
            Vector3 fromScale,
            Vector3 toScale,
            Material sourceMaterial,
            Color color)
        {
            lifetime = Mathf.Max(0.01f, duration);
            startScale = fromScale;
            endScale = toScale;
            material = sourceMaterial != null ? new Material(sourceMaterial) : null;
            startColor = color;

            Renderer renderer = GetComponent<Renderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / lifetime);
            transform.localScale = Vector3.Lerp(startScale, endScale, t);

            if (material != null)
            {
                Color color = Color.Lerp(startColor, new Color(startColor.r, startColor.g, startColor.b, 0f), t);
                material.color = color;
                if (material.HasProperty("_EmissionColor"))
                {
                    material.SetColor("_EmissionColor", color * (2f * (1f - t)));
                }
            }

            if (elapsed >= lifetime)
            {
                Destroy(gameObject);
            }
        }
    }

    public static class RuntimeEffects
    {
        public static void Impact(Vector3 point, Vector3 normal, Color color)
        {
            Material source = RuntimeAssets.GetMaterial("effect_impact", color, 0.1f, 0.2f, 3f);
            GameObject effect = RuntimeAssets.ScenePrimitive(
                "Impact",
                PrimitiveType.Sphere,
                null,
                point + normal * 0.025f,
                Vector3.one * 0.09f,
                source);

            Collider collider = effect.GetComponent<Collider>();
            if (collider != null)
            {
                Object.Destroy(collider);
            }

            TimedVisual timed = effect.AddComponent<TimedVisual>();
            timed.Initialize(0.12f, Vector3.one * 0.05f, Vector3.one * 0.18f, source, color);
        }

        public static void Muzzle(Vector3 point, Color color)
        {
            Material source = RuntimeAssets.GetMaterial("effect_muzzle", color, 0f, 0.1f, 5f);
            GameObject effect = RuntimeAssets.ScenePrimitive(
                "Muzzle Flash",
                PrimitiveType.Sphere,
                null,
                point,
                Vector3.one * 0.06f,
                source);

            Collider collider = effect.GetComponent<Collider>();
            if (collider != null)
            {
                Object.Destroy(collider);
            }

            Light light = effect.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 3.5f;
            light.intensity = 2.2f;
            light.color = color;

            TimedVisual timed = effect.AddComponent<TimedVisual>();
            timed.Initialize(0.055f, Vector3.one * 0.05f, Vector3.one * 0.25f, source, color);
        }

        public static void AttackTelegraph(
            Vector3 point,
            Color color,
            float radius,
            float duration)
        {
            Material source = RuntimeAssets.GetMaterial(
                "effect_telegraph_" + ColorUtility.ToHtmlStringRGB(color),
                color,
                0f,
                0.18f,
                4f);
            GameObject effect = RuntimeAssets.ScenePrimitive(
                "Attack Telegraph",
                PrimitiveType.Cylinder,
                null,
                point + Vector3.up * 0.04f,
                new Vector3(radius * 1.7f, 0.025f, radius * 1.7f),
                source);
            Collider collider = effect.GetComponent<Collider>();
            if (collider != null)
            {
                Object.Destroy(collider);
            }

            TimedVisual timed = effect.AddComponent<TimedVisual>();
            timed.Initialize(
                duration,
                new Vector3(radius * 0.18f, 0.025f, radius * 0.18f),
                new Vector3(radius * 1.9f, 0.025f, radius * 1.9f),
                source,
                color);
        }

        public static void AttackSlash(
            Vector3 point,
            Vector3 direction,
            Color color,
            float size)
        {
            Material source = RuntimeAssets.GetMaterial(
                "effect_slash_" + ColorUtility.ToHtmlStringRGB(color),
                color,
                0.05f,
                0.28f,
                4.5f);

            for (int i = 0; i < 3; i++)
            {
                GameObject slash = RuntimeAssets.ScenePrimitive(
                    "Attack Slash",
                    PrimitiveType.Cube,
                    null,
                    point + Vector3.up * (i * 0.11f),
                    new Vector3(0.075f, 0.075f, size),
                    source);
                Collider collider = slash.GetComponent<Collider>();
                if (collider != null)
                {
                    Object.Destroy(collider);
                }

                slash.transform.rotation = Quaternion.LookRotation(direction, Vector3.up)
                    * Quaternion.Euler(0f, 0f, -34f + i * 34f);
                TimedVisual timed = slash.AddComponent<TimedVisual>();
                timed.Initialize(
                    0.2f,
                    slash.transform.localScale,
                    slash.transform.localScale * 1.45f,
                    source,
                    color);
            }
        }

        public static void DashTrail(Vector3 point, Color color, float size)
        {
            Material source = RuntimeAssets.GetMaterial(
                "effect_dash_" + ColorUtility.ToHtmlStringRGB(color),
                color,
                0f,
                0.2f,
                3.5f);
            GameObject effect = RuntimeAssets.ScenePrimitive(
                "Dash Trail",
                PrimitiveType.Sphere,
                null,
                point,
                Vector3.one * size,
                source);
            Collider collider = effect.GetComponent<Collider>();
            if (collider != null)
            {
                Object.Destroy(collider);
            }

            TimedVisual timed = effect.AddComponent<TimedVisual>();
            timed.Initialize(
                0.24f,
                Vector3.one * size * 0.8f,
                Vector3.one * size * 1.65f,
                source,
                color);
        }

        public static void ProjectileTracer(
            Vector3 origin,
            Vector3 end,
            Color color)
        {
            Material source = RuntimeAssets.GetMaterial(
                "effect_tracer_" + ColorUtility.ToHtmlStringRGB(color),
                color,
                0f,
                0.5f,
                5f);
            GameObject tracer = new GameObject("Projectile Tracer");
            LineRenderer line = tracer.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.SetPosition(0, origin);
            line.SetPosition(1, end);
            line.startWidth = 0.085f;
            line.endWidth = 0.025f;
            line.startColor = new Color(color.r, color.g, color.b, 0.95f);
            line.endColor = new Color(color.r, color.g, color.b, 0.08f);
            line.sharedMaterial = source;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;

            TimedVisual timed = tracer.AddComponent<TimedVisual>();
            timed.Initialize(0.22f, Vector3.one, Vector3.one, source, color);
        }

        public static void Explosion(Vector3 point, Color color, float radius)
        {
            WaterInteraction.EmitExplosion(
                point,
                radius * 0.85f,
                Mathf.Clamp(radius * 0.014f, 0.04f, 0.16f));

            Material source = RuntimeAssets.GetMaterial("effect_explosion", color, 0f, 0.15f, 4.5f);
            GameObject effect = RuntimeAssets.ScenePrimitive(
                "Explosion",
                PrimitiveType.Sphere,
                null,
                point,
                Vector3.one * radius * 0.25f,
                source);

            Collider collider = effect.GetComponent<Collider>();
            if (collider != null)
            {
                Object.Destroy(collider);
            }

            Light light = effect.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = radius * 2.4f;
            light.intensity = 5f;
            light.color = color;

            TimedVisual timed = effect.AddComponent<TimedVisual>();
            timed.Initialize(0.42f, Vector3.one * radius * 0.25f, Vector3.one * radius * 1.8f, source, color);

            for (int i = 0; i < 7; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                direction.y = Mathf.Abs(direction.y) + 0.4f;
                GameObject fragment = RuntimeAssets.ScenePrimitive(
                    "Explosion Fragment",
                    PrimitiveType.Cube,
                    null,
                    point + direction * radius * 0.2f,
                    Vector3.one * Random.Range(0.08f, 0.18f),
                    source);

                Collider fragmentCollider = fragment.GetComponent<Collider>();
                if (fragmentCollider != null)
                {
                    Object.Destroy(fragmentCollider);
                }

                fragment.transform.rotation = Random.rotation;
                TimedVisual timedFragment = fragment.AddComponent<TimedVisual>();
                timedFragment.Initialize(
                    Random.Range(0.25f, 0.5f),
                    fragment.transform.localScale,
                    fragment.transform.localScale * 0.1f,
                    source,
                    color);
            }
        }
    }
}
