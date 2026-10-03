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
        public Vector3 Position { get { return transform.position; } }
        public MissionFaction Faction { get; private set; }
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
            if (IsDestroyed)
            {
                return;
            }

            pulse += Time.deltaTime * 2.6f;
            float scale = 1f + Mathf.Sin(pulse) * 0.1f;
            if (glowCore != null)
            {
                glowCore.localScale = Vector3.one * (1.2f * scale);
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
            Vector3 offset = playerPosition - transform.position;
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

            Vector3 offset = explosionPoint
                - (transform.position + Vector3.up * 0.85f);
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

            transform.localScale = new Vector3(1.2f, 0.15f, 1.2f);
            Destroy(gameObject, 0.5f);
        }

        private void BuildNestVisual(int ordinal)
        {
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
            Material concrete = RuntimeAssets.GetMaterial("fabricator_concrete", new Color(0.21f, 0.23f, 0.24f), 0.45f, 0.34f);
            Material metal = RuntimeAssets.GetMaterial("fabricator_metal", new Color(0.1f, 0.115f, 0.125f), 0.78f, 0.48f);
            Material panel = RuntimeAssets.GetMaterial("fabricator_panel", new Color(0.29f, 0.3f, 0.28f), 0.68f, 0.44f);
            Material glow = RuntimeAssets.GetMaterial("fabricator_glow", new Color(1f, 0.08f, 0.015f), 0f, 0.58f, 5f);

            RuntimeAssets.Primitive("Concrete Base", PrimitiveType.Cylinder, transform, new Vector3(0f, 0.28f, 0f), new Vector3(3.7f, 0.28f, 3.7f), concrete);
            RuntimeAssets.Primitive("Fabricator Core", PrimitiveType.Cube, transform, new Vector3(0f, 1.45f, 0f), new Vector3(2.7f, 2.35f, 2.5f), metal);
            RuntimeAssets.Primitive("Front Panel", PrimitiveType.Cube, transform, new Vector3(0f, 1.45f, 1.31f), new Vector3(2.1f, 1.75f, 0.18f), panel);
            RuntimeAssets.Primitive("Exit Chute", PrimitiveType.Cube, transform, new Vector3(0f, 0.55f, 1.72f), new Vector3(1.5f, 0.7f, 1.15f), metal);
            RuntimeAssets.Primitive("Left Tower", PrimitiveType.Cube, transform, new Vector3(-1.65f, 2.05f, 0f), new Vector3(0.55f, 3.6f, 0.72f), metal);
            RuntimeAssets.Primitive("Right Tower", PrimitiveType.Cube, transform, new Vector3(1.65f, 2.05f, 0f), new Vector3(0.55f, 3.6f, 0.72f), metal);
            RuntimeAssets.Primitive("Top Beam", PrimitiveType.Cube, transform, new Vector3(0f, 3.72f, 0f), new Vector3(3.9f, 0.5f, 0.85f), panel);

            GameObject rotor = new GameObject("Fabricator Rotor");
            rotor.transform.SetParent(transform, false);
            rotor.transform.localPosition = new Vector3(0f, 2.3f, 0.35f);
            rotatingPart = rotor.transform;
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * 0.5f;
                RuntimeAssets.Primitive(
                    "Rotor Arm",
                    PrimitiveType.Cube,
                    rotor.transform,
                    new Vector3(Mathf.Sin(angle) * 0.6f, 0f, Mathf.Cos(angle) * 0.6f),
                    new Vector3(0.18f, 0.18f, 1.25f),
                    panel).transform.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
            }

            GameObject core = RuntimeAssets.Primitive(
                "Fabricator Reactor",
                PrimitiveType.Sphere,
                transform,
                new Vector3(0f, 2.15f, 1.38f),
                Vector3.one * 0.34f,
                glow);
            glowCore = core.transform;
            coreLight = core.AddComponent<Light>();
            coreLight.type = LightType.Point;
            coreLight.color = new Color(1f, 0.04f, 0.01f);
            coreLight.range = 10f;
            coreLight.intensity = 2.3f;

            if (ordinal % 2 == 0)
            {
                Light towerLight = RuntimeAssets.Primitive(
                    "Fabricator Beacon",
                    PrimitiveType.Sphere,
                    transform,
                    new Vector3(0f, 4.25f, 0f),
                    Vector3.one * 0.2f,
                    glow).AddComponent<Light>();
                towerLight.type = LightType.Point;
                towerLight.color = new Color(1f, 0.04f, 0.01f);
                towerLight.range = 14f;
                towerLight.intensity = 1.7f;
            }
        }
    }
}
