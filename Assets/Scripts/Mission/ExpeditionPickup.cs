using UnityEngine;

namespace MiniHelldivers
{
    public sealed class ExpeditionPickup : MonoBehaviour
    {
        public FieldResources Contents { get; internal set; }
        public bool DeathBag { get; private set; }
        public bool Collected { get { return Contents.IsEmpty; } }
        public string Marker { get { return DeathBag ? "遗" : "材"; } }
        public float Progress { get; private set; }
        public Vector3 Position { get { return transform.position; } }
        internal static ExpeditionPickup Create(Transform parent, Vector3 position, FieldResources contents, bool deathBag)
        {
            var root = new GameObject(deathBag ? "Recoverable field pack" : "Battlefield salvage");
            root.transform.SetParent(parent, false); root.transform.position = position;
            var pickup = root.AddComponent<ExpeditionPickup>(); pickup.Contents = contents; pickup.DeathBag = deathBag;
            FieldEquipmentVisual.Build(root.transform, deathBag ? "SupplyCrate" : "MetalDebris", deathBag ? 1.1f : .65f);
            FieldEquipmentVisual.Lamp(root.transform, deathBag ? new Color(1f,.68f,.12f) : new Color(.2f,.85f,.75f), .6f);
            return pickup;
        }
        internal bool Tick(FieldExpedition owner, PlayerController player, float dt, bool selected)
        {
            if (Collected || player == null || !owner.CanAct || dt <= 0f) return false;
            bool near = (player.transform.position - Position).sqrMagnitude <= 3.8f * 3.8f;
            Progress = near && selected ? Mathf.Clamp01(Progress + dt / 1.1f) : Mathf.Max(0f, Progress - dt);
            if (Progress >= 1f)
            {
                var taken = owner.Collect(Contents); Contents -= taken; Progress = 0f;
                owner.Show(taken.IsEmpty ? "物资包已满 · 可去工作台改装或撤离" : "已回收 · " + taken.Summary);
                if (Collected) gameObject.SetActive(false);
            }
            return near && !Collected;
        }
    }

    internal static class FieldEquipmentVisual
    {
        internal static void Build(Transform parent, string model, float span)
        {
            Mesh mesh = BattlefieldArt.GetMesh(model, 0) ?? BattlefieldArt.GetMesh("SupplyCrate", 0);
            if (mesh == null) return;
            var child = new GameObject(model); child.transform.SetParent(parent, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            child.AddComponent<MeshRenderer>().sharedMaterial = BattlefieldArt.Surface;
            float scale = span / Mathf.Max(.01f, mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z);
            child.transform.localScale = Vector3.one * scale;
            child.transform.localPosition = Vector3.up * (-mesh.bounds.min.y * scale);
        }
        internal static void Lamp(Transform parent, Color color, float height)
        {
            var material = RuntimeAssets.GetMaterial("field_equipment_" + ColorUtility.ToHtmlStringRGB(color), color, .2f, .4f, .8f);
            RuntimeAssets.Primitive("Equipment signal", PrimitiveType.Sphere, parent, Vector3.up * height, Vector3.one * .12f, material);
        }
    }

    public sealed class FieldWorkbench : MonoBehaviour
    {
        public Vector3 Position { get { return transform.position; } }
        internal static FieldWorkbench Create(Transform parent, Vector3 point)
        {
            var root = new GameObject("Field modification bench"); root.transform.SetParent(parent, false); root.transform.position = point;
            var bench = root.AddComponent<FieldWorkbench>();
            FieldEquipmentVisual.Build(root.transform, "SupplyCrate", 1.8f);
            FieldEquipmentVisual.Lamp(root.transform, new Color(.3f,.7f,1f), 1.2f);
            var tray = new GameObject("Workbench power unit"); tray.transform.SetParent(root.transform, false); tray.transform.localPosition = new Vector3(.8f,0,.5f);
            FieldEquipmentVisual.Build(tray.transform, "Generator", .8f);
            return bench;
        }
    }
}
