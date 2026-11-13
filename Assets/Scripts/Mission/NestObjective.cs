using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed class NestObjective : MonoBehaviour
    {
        public static readonly List<NestObjective> Active =
            new List<NestObjective>();

        public int Ordinal { get; private set; }
        public bool IsDestroyed { get; private set; }
        public bool SpawnDisabled { get; private set; }
        public bool CanSpawnEnemies { get { return !IsDestroyed && !SpawnDisabled; } }
        internal void DisableSpawn()
        {
            if(SpawnDisabled)return;
            SpawnDisabled=true;
            foreach(var light in GetComponentsInChildren<Light>())light.enabled=false;
            foreach(var smoke in GetComponentsInChildren<ParticleSystem>())smoke.Stop(true,ParticleSystemStopBehavior.StopEmitting);
            if(glowCore!=null)
            {
                var renderer=glowCore.GetComponent<Renderer>();
                if(renderer!=null)renderer.sharedMaterial=RuntimeAssets.GetMaterial("disabled_source_core",new Color(.06f,.08f,.07f),0,.2f);
            }
        }
        public Vector3 Position { get { return transform.position; } }
        public MissionFaction Faction { get; private set; }
        public Vector3 InteractionPosition { get { return Faction == MissionFaction.Automatons
            ? transform.TransformPoint(new Vector3(0f, 1f, 6.4f)) : Position; } }
        public Vector3 SpawnPosition { get { return Faction == MissionFaction.Automatons
            ? transform.TransformPoint(new Vector3(0f, 0f, 8.5f)) : Position; } }
        public Color AccentColor
        {
            get
            {
                return Faction == MissionFaction.Automatons
                    ? new Color(1f, 0.3f, 0.04f)
                    : new Color(0.85f, 0.45f, 0.08f);
            }
        }

        private MissionContext context;
        private float pulse;
        private Light coreLight;
        private Transform glowCore;
        private Transform rotatingPart;
        private Vector3 coreRestScale;
        private Collider factoryHull;

        public static NestObjective Create(
            Transform parent,
            Vector3 position,
            int ordinal,
            MissionFaction faction)
        {
            string prefix = faction == MissionFaction.Automatons
                ? "Automaton Fabricator "
                : "Terminid Nest ";
            GameObject root = new GameObject(prefix + (ordinal + 1));
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            NestObjective objective = root.AddComponent<NestObjective>();
            objective.Ordinal = ordinal;
            objective.Faction = faction;
            if (faction == MissionFaction.Automatons)
            {
                objective.BuildFabricatorVisual(ordinal);
            }
            else
            {
                objective.BuildNestVisual(ordinal);
            }
            if (objective.glowCore != null) objective.coreRestScale = objective.glowCore.localScale;
            return objective;
        }

        private void Awake()
        {
            Active.Add(this);
        }

        private void OnDestroy()
        {
            Active.Remove(this);
        }

        public void Initialize(MissionContext missionContext)
        {
            context = missionContext;
        }

        private void Update()
        {
            if (IsDestroyed || SpawnDisabled)
            {
                return;
            }

            pulse += Time.deltaTime * 2.6f;
            float scale = 1f + Mathf.Sin(pulse) * 0.1f;
            if (glowCore != null)
            {
                glowCore.localScale = coreRestScale * scale;
            }
            if (coreLight != null)
            {
                coreLight.intensity = (Faction == MissionFaction.Automatons ? 2.3f : 1.8f)
                    + Mathf.Sin(pulse) * 0.55f;
            }
            if (rotatingPart != null)
            {
                rotatingPart.Rotate(0f, Time.deltaTime * 42f, 0f, Space.Self);
            }
        }

        public bool IsNear(Vector3 playerPosition)
        {
            Vector3 offset = playerPosition - InteractionPosition;
            offset.y = 0f;
            return offset.sqrMagnitude <= 16f;
        }

        public bool TryDestroyByExplosion(
            Vector3 explosionPoint,
            float destructionRadius,
            float explosiveDamage)
        {
            if (IsDestroyed || explosiveDamage < 180f)
            {
                return false;
            }

            Vector3 target = factoryHull != null ? factoryHull.ClosestPoint(explosionPoint)
                : transform.position + Vector3.up * 0.85f;
            Vector3 offset = explosionPoint - target;
            offset.y *= 0.55f;
            if (offset.sqrMagnitude > destructionRadius * destructionRadius)
            {
                return false;
            }

            DestroyObjective();
            return true;
        }

        private void DestroyObjective()
        {
            if (IsDestroyed)
            {
                return;
            }

            IsDestroyed = true;
            Vector3 explosionPoint = transform.position + Vector3.up * 1.2f;
            RuntimeEffects.Explosion(explosionPoint, AccentColor, 3.4f);
            RuntimeEffects.Explosion(
                explosionPoint + Vector3.up * 1.5f,
                Faction == MissionFaction.Automatons
                    ? new Color(1f, 0.08f, 0.01f)
                    : new Color(0.72f, 0.85f, 0.12f),
                2.2f);

            if (context != null && context.Mission != null)
            {
                context.Mission.NotifyNestDestroyed(this);
            }

            foreach (Collider collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
            foreach (ParticleSystem smoke in GetComponentsInChildren<ParticleSystem>()) smoke.Stop();
            foreach (Light light in GetComponentsInChildren<Light>()) light.enabled = false;
            Destroy(gameObject, 1.2f);
        }

        private void BuildNestVisual(int ordinal)
        {
            if (ObjectiveLandmarkArt.Build(transform, "TerminidNest"))
            {
                Material organicGlow = RuntimeAssets.GetMaterial("nest_glow", new Color(.95f, .55f, .08f), 0f, .5f, 4f);
                GameObject opening = RuntimeAssets.Primitive("Nest Core", PrimitiveType.Sphere, transform,
                    new Vector3(0f, .30f, 0f), new Vector3(1.12f, .06f, 1.12f), organicGlow);
                glowCore = opening.transform;
                coreLight = opening.AddComponent<Light>();
                coreLight.type = LightType.Point;
                coreLight.color = new Color(1f, .42f, .04f);
                coreLight.range = 7f;
                coreLight.intensity = 1.8f;
                return;
            }
            Material mound = RuntimeAssets.GetMaterial("nest_mound", new Color(0.25f, 0.18f, 0.1f), 0f, 0.16f);
            Material shell = RuntimeAssets.GetMaterial("nest_shell", new Color(0.34f, 0.31f, 0.14f), 0.06f, 0.28f);
            Material membrane = RuntimeAssets.GetMaterial("nest_membrane", new Color(0.48f, 0.17f, 0.07f), 0.05f, 0.4f);
            Material glow = RuntimeAssets.GetMaterial("nest_glow", new Color(0.95f, 0.55f, 0.08f), 0f, 0.5f, 4f);

            RuntimeAssets.Primitive("Main Mound", PrimitiveType.Sphere, transform, new Vector3(0f, 0.7f, 0f), new Vector3(3.4f, 1.1f, 3.2f), mound);
            RuntimeAssets.Primitive("Outer Rim", PrimitiveType.Cylinder, transform, new Vector3(0f, 0.18f, 0f), new Vector3(3.7f, 0.2f, 3.7f), shell);

            for (int i = 0; i < 9; i++)
            {
                float angle = i * Mathf.PI * 2f / 9f + ordinal * 0.4f;
                Vector3 position = new Vector3(Mathf.Sin(angle) * 2.45f, 0.65f, Mathf.Cos(angle) * 2.45f);
                GameObject sac = RuntimeAssets.Primitive(
                    "Egg Sac",
                    PrimitiveType.Sphere,
                    transform,
                    position,
                    new Vector3(0.72f, 0.95f, 0.72f),
                    i % 2 == 0 ? membrane : shell);
                sac.transform.rotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 18f);
            }

            GameObject mouth = RuntimeAssets.Primitive(
                "Nest Mouth",
                PrimitiveType.Cylinder,
                transform,
                new Vector3(0f, 1.35f, 0f),
                new Vector3(1.15f, 0.22f, 1.15f),
                glow);
            mouth.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            GameObject core = RuntimeAssets.Primitive(
                "Nest Core",
                PrimitiveType.Sphere,
                transform,
                new Vector3(0f, 1.55f, 0f),
                Vector3.one * 0.28f,
                glow);
            glowCore = core.transform;
            coreLight = core.AddComponent<Light>();
            coreLight.type = LightType.Point;
            coreLight.color = new Color(1f, 0.42f, 0.04f);
            coreLight.range = 8f;
            coreLight.intensity = 1.8f;
        }

        private void BuildFabricatorVisual(int ordinal)
        {
            Transform factory = IndustrialFactoryBuilder.Build(transform, transform.position, ordinal * 37f, ordinal % 5);
            Transform hall = factory.Find("Factory Main Hall");
            factoryHull = hall != null ? hall.GetComponent<Collider>() : null;
            Transform reactor = factory.Find("Furnace Glow");
            glowCore = reactor;
            if (reactor != null)
            {
                coreLight = reactor.gameObject.AddComponent<Light>();
                coreLight.color = new Color(1f, 0.15f, 0.02f);
                coreLight.range = 9f;
                coreLight.intensity = 2.3f;
            }
            // The assembly exit, marker, explosion target and spawn point share the same facing.
            transform.rotation = Quaternion.Euler(0f, ordinal * 37f, 0f);
            factory.localRotation = Quaternion.identity;
        }
    }
}
