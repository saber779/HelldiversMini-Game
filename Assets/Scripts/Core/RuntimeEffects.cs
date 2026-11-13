using UnityEngine;
using System.Collections.Generic;

namespace MiniHelldivers
{
    public sealed class TimedVisual : MonoBehaviour
    {
        internal bool Pooled;
        private float lifetime;
        private float elapsed;
        private Vector3 startScale;
        private Vector3 endScale;
        private Material material;
        private Renderer effectRenderer;
        private MaterialPropertyBlock properties;
        private Color startColor;

        public void Initialize(
            float duration,
            Vector3 fromScale,
            Vector3 toScale,
            Material sourceMaterial,
            Color color)
        {
            lifetime = Mathf.Max(0.01f, duration);
            elapsed = 0f;
            startScale = fromScale;
            endScale = toScale;
            material = sourceMaterial;
            if (properties == null) properties = new MaterialPropertyBlock();
            startColor = color;

            Renderer renderer = GetComponent<Renderer>();
            effectRenderer=renderer;
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }
            transform.localScale = fromScale;
            ApplyColor(0f);
        }

        private void ApplyColor(float t)
        {
            if (material == null || effectRenderer == null) return;
            Color color = Color.Lerp(startColor, new Color(startColor.r, startColor.g, startColor.b, 0f), t);
            properties.SetColor("_BaseColor", color); properties.SetColor("_Color", color);
            if (material.HasProperty("_EmissionColor")) properties.SetColor("_EmissionColor", color * (2f * (1f - t)));
            effectRenderer.SetPropertyBlock(properties);
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused) return;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / lifetime);
            transform.localScale = Vector3.Lerp(startScale, endScale, t);

            ApplyColor(t);

            if (elapsed >= lifetime)
            {
                if (Pooled) gameObject.SetActive(false); else Destroy(gameObject);
            }
        }
    }

    public static class RuntimeEffects
    {
        private static Material callSmokeMaterial;
        private static readonly List<GameObject> callClouds = new List<GameObject>(8);
        private static readonly List<GameObject> signalFlares = new List<GameObject>(8);
        private static void TrackCallEffect(GameObject effect, List<GameObject> active)
        {
            active.RemoveAll(obj => obj == null);
            if (active.Count >= 8) { Object.Destroy(active[0]); active.RemoveAt(0); }
            active.Add(effect);
            if (GameManager.Instance != null && GameManager.Instance.Player != null)
                effect.transform.SetParent(GameManager.Instance.Player.transform.parent, true);
        }
        public static void PheromoneSmoke(Vector3 point, float duration, bool dust = false)
        {
            if (callSmokeMaterial == null) callSmokeMaterial = new Material(Shader.Find("MiniHelldivers/IndustrialSmoke"));
            GameObject cloud = new GameObject(dust ? "Breach Soil Dust" : "Pheromone Smoke");
            TrackCallEffect(cloud, callClouds);
            cloud.transform.position = point;
            cloud.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem particles = cloud.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.duration = duration; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(dust ? 0.8f : 0.5f, dust ? 1.6f : 1.1f);
            main.startColor = dust ? new Color(0.38f, 0.29f, 0.16f, 0.5f) : new Color(0.92f, 0.57f, 0.12f, 0.55f);
            main.maxParticles = 100; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission; emission.rateOverTime = dust ? 14f : 10f;
            var shape = particles.shape; shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = dust ? 2.4f : 0.18f; shape.angle = dust ? 38f : 14f;
            var size = particles.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 3f));
            var color = particles.colorOverLifetime; color.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = callSmokeMaterial;
            particles.Play(); Object.Destroy(cloud, duration + 4f);
        }

        public static void SignalFlare(Vector3 point)
        {
            GameObject flare = new GameObject("Robot Signal Flare");
            TrackCallEffect(flare, signalFlares);
            flare.transform.position = point;
            ParticleSystem particles = flare.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main; main.loop = false; main.duration = 0.1f;
            main.startLifetime = 3f; main.startSpeed = 0f; main.startSize = 0.8f;
            main.maxParticles = 1;
            main.startColor = new Color(1f, 0.12f, 0.025f); main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.32f;
            var emission = particles.emission; emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var velocity = particles.velocityOverLifetime; velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World; velocity.y = 18f;
            var trail = particles.trails; trail.enabled = true; trail.lifetime = 0.4f;
            Material red = RuntimeAssets.GetMaterial("signal_flare", new Color(1f, 0.08f, 0.02f), 0f, 0f, 6f);
            ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = red; renderer.trailMaterial = red;
            particles.Play(); Object.Destroy(flare, 4f);
        }

        private static TimedVisual Visual(PrimitiveType type, Vector3 point, Quaternion rotation,
            Color color, float duration, Vector3 from, Vector3 to, bool warning = false)
        {
            RuntimeVisualPool pool = RuntimeVisualPool.Get();
            if (pool == null) return null;
            TimedVisual effect = pool.Acquire(type, point, rotation, warning);
            if (effect == null) return null;
            Material source = RuntimeAssets.GetMaterial(warning ? "effect_warning_shared" : "effect_cosmetic_shared",
                Color.white, 0f, .2f, warning ? 4f : 3.5f);
            effect.Initialize(duration, from, to, source, color);
            return effect;
        }

        public static void Impact(Vector3 point, Vector3 normal, Color color)
        {
            Visual(PrimitiveType.Sphere, point + normal * .025f, Quaternion.identity, color, .12f,
                Vector3.one * .05f, Vector3.one * .18f);
        }

        public static void Muzzle(Vector3 point, Color color)
        {
            Visual(PrimitiveType.Sphere, point, Quaternion.identity, color, .055f,
                Vector3.one * .05f, Vector3.one * .25f);
        }

        public static void AttackTelegraph(Vector3 point, Color color, float radius, float duration)
        {
            Visual(PrimitiveType.Cylinder, point + Vector3.up * .04f, Quaternion.identity, color, duration,
                new Vector3(radius * .18f, .025f, radius * .18f),
                new Vector3(radius * 1.9f, .025f, radius * 1.9f), true);
        }

        internal static void AttackLane(Vector3 point, Vector3 direction, float reach,
            Color color, float duration, Terrain terrain)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < .01f) return;
            direction.Normalize();
            for (int i = 0; i < 3; i++)
            {
                Vector3 mark = point + direction * (1f + i * reach / 3f);
                Vector3 normal = Vector3.up;
                if (terrain != null)
                {
                    mark.y = MissionBuilder.GetSurfaceHeight(terrain, mark.x, mark.z);
                    Vector3 local = mark - terrain.transform.position;
                    normal = terrain.terrainData.GetInterpolatedNormal(local.x / terrain.terrainData.size.x,
                        local.z / terrain.terrainData.size.z);
                }
                Vector3 along = Vector3.ProjectOnPlane(direction, normal).normalized;
                Vector3 size = new Vector3(.22f, .025f, Mathf.Min(1.5f, reach / 4f));
                Visual(PrimitiveType.Cube, mark + normal * .04f, Quaternion.LookRotation(along, normal),
                    color, duration, size * .7f, size, true);
            }
        }

        public static void AttackSlash(Vector3 point, Vector3 direction, Color color, float size)
        {
            if (direction.sqrMagnitude < .001f) direction = Vector3.forward;
            for (int i = 0; i < 3; i++)
            {
                Vector3 scale = new Vector3(.075f, .075f, size);
                Visual(PrimitiveType.Cube, point + Vector3.up * (i * .11f),
                    Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(0f, 0f, -34f + i * 34f),
                    color, .2f, scale, scale * 1.45f);
            }
        }

        public static void DashTrail(Vector3 point, Color color, float size)
        {
            Visual(PrimitiveType.Sphere, point, Quaternion.identity, color, .24f,
                Vector3.one * size * .8f, Vector3.one * size * 1.65f);
        }

        public static void ProjectileTracer(Vector3 origin, Vector3 end, Color color)
        {
            RuntimeVisualPool pool = RuntimeVisualPool.Get();
            if (pool == null) return;
            TimedVisual effect = pool.Acquire(PrimitiveType.Cube, origin, Quaternion.identity, line: true);
            if (effect == null) return;
            LineRenderer line = effect.GetComponent<LineRenderer>();
            line.SetPosition(0, origin); line.SetPosition(1, end);
            line.startWidth = .085f; line.endWidth = .025f;
            line.startColor = new Color(color.r, color.g, color.b, .95f);
            line.endColor = new Color(color.r, color.g, color.b, .08f);
            Material source = RuntimeAssets.GetMaterial("effect_trace_shared", Color.white, 0f, .5f, 5f);
            effect.Initialize(.22f, Vector3.one, Vector3.one, source, color);
        }

        public static void Explosion(Vector3 point, Color color, float radius)
        {
            WaterInteraction.EmitExplosion(
                point,
                radius * 0.85f,
                Mathf.Clamp(radius * 0.014f, 0.04f, 0.16f));

            Transform root = GameManager.Instance != null && GameManager.Instance.Player != null
                ? GameManager.Instance.Player.transform.parent : null;
            CombatExplosionEffects effects = CombatExplosionEffects.Get(root);
            if (effects != null) effects.Burst(point, color, radius);
        }
    }
}
