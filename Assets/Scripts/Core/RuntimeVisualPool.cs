using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    // Mission lifetime, fixed capacity. Warning slots are independent of cosmetic
    // impacts, so a burst of hit effects cannot evict an active attack warning.
    internal sealed class RuntimeVisualPool : MonoBehaviour
    {
        internal const int CosmeticLimit = 96, WarningLimit = 48, TracerLimit = 16;
        private readonly TimedVisual[] cosmetics = new TimedVisual[CosmeticLimit];
        private readonly TimedVisual[] warnings = new TimedVisual[WarningLimit];
        private readonly TimedVisual[] tracers = new TimedVisual[TracerLimit];
        private readonly Mesh[] meshes = new Mesh[3];
        private int cosmeticCursor, warningCursor, tracerCursor;
        internal int DroppedCount { get; private set; }
        internal int CreatedCount { get; private set; }
        internal int ActiveCount
        {
            get { int n = 0; foreach (var v in cosmetics) if (v.gameObject.activeSelf) n++;
                foreach (var v in warnings) if (v.gameObject.activeSelf) n++;
                foreach (var v in tracers) if (v.gameObject.activeSelf) n++; return n; }
        }

        internal static RuntimeVisualPool Get(Transform root = null)
        {
            PlayerController player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (root == null) root = player != null ? player.transform.parent : null;
            if (root == null) return null;
            return root.GetComponent<RuntimeVisualPool>() ?? root.gameObject.AddComponent<RuntimeVisualPool>();
        }

        private void Awake()
        {
            PrimitiveType[] types = { PrimitiveType.Sphere, PrimitiveType.Cylinder, PrimitiveType.Cube };
            for (int i = 0; i < types.Length; i++)
            {
                GameObject template = GameObject.CreatePrimitive(types[i]);
                template.SetActive(false); meshes[i] = template.GetComponent<MeshFilter>().sharedMesh;
                Destroy(template);
            }
            Prewarm(cosmetics, false); Prewarm(warnings, false); Prewarm(tracers, true);
        }

        private void Prewarm(TimedVisual[] slots, bool line)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                GameObject obj = new GameObject(line ? "Reusable combat trace" : "Reusable combat visual");
                obj.transform.SetParent(transform, false);
                Renderer renderer;
                if (line)
                {
                    LineRenderer trace = obj.AddComponent<LineRenderer>(); trace.useWorldSpace = true;
                    trace.positionCount = 2; renderer = trace;
                }
                else { obj.AddComponent<MeshFilter>().sharedMesh = meshes[0]; renderer = obj.AddComponent<MeshRenderer>(); }
                renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                slots[i] = obj.AddComponent<TimedVisual>(); slots[i].Pooled = true;
                obj.SetActive(false); CreatedCount++;
            }
        }

        internal TimedVisual Acquire(PrimitiveType type, Vector3 point, Quaternion rotation, bool warning = false, bool line = false)
        {
            TimedVisual[] slots = line ? tracers : warning ? warnings : cosmetics;
            int cursor = line ? tracerCursor : warning ? warningCursor : cosmeticCursor;
            for (int n = 0; n < slots.Length; n++)
            {
                int i = (cursor + n) % slots.Length;
                TimedVisual visual = slots[i];
                if (visual.gameObject.activeSelf) continue;
                if (line) tracerCursor = i + 1; else if (warning) warningCursor = i + 1; else cosmeticCursor = i + 1;
                visual.transform.SetPositionAndRotation(point, rotation);
                if (!line) visual.GetComponent<MeshFilter>().sharedMesh = meshes[type == PrimitiveType.Cylinder ? 1 : type == PrimitiveType.Cube ? 2 : 0];
                visual.gameObject.SetActive(true); return visual;
            }
            DroppedCount++; return null;
        }
    }
}
