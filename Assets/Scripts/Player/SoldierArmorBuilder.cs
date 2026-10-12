using UnityEngine;

namespace MiniHelldivers
{
    // Armor uses the existing skeleton so weapon grips, locomotion and reload IK stay connected.
    internal static class SoldierArmorBuilder
    {
        internal static Transform Build(Transform model, Transform hips, Transform chest, Transform head,
            Transform leftArm, Transform leftElbow, Transform leftWrist,
            Transform rightArm, Transform rightElbow, Transform rightWrist,
            Transform leftThigh, Transform leftKnee, Transform rightThigh, Transform rightKnee)
        {
            if (hips == null || chest == null || head == null) return null;
            foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                renderer.enabled = false;
            Material armor = RuntimeAssets.GetMaterial("soldier_graphite_armor", new Color(0.17f, 0.2f, 0.205f), 0.58f, 0.32f);
            Material edge = RuntimeAssets.GetMaterial("soldier_worn_edges", new Color(0.36f, 0.38f, 0.36f), 0.62f, 0.3f);
            Material cloth = RuntimeAssets.GetMaterial("soldier_fabric", new Color(0.055f, 0.064f, 0.07f), 0f, 0.08f);
            Material stripe = RuntimeAssets.GetMaterial("soldier_yellow_markings", new Color(0.78f, 0.59f, 0.12f), 0.18f, 0.25f);
            Material visor = RuntimeAssets.GetMaterial("soldier_visor", new Color(0.07f, 0.115f, 0.14f), 0.82f, 0.72f);
            Quaternion facing = model.rotation;
            Vector3 forward = model.forward;
            Vector3 right = model.right;
            Vector3 up = model.up;
            Vector3 torso = Vector3.Lerp(hips.position, chest.position, 0.68f);
            Part("Flexible Undersuit Torso", chest, torso, facing, new Vector3(0.37f, 0.42f, 0.25f), cloth);
            Part("Beveled Front Breastplate", chest, torso + forward * 0.09f + up * 0.025f,
                facing * Quaternion.Euler(-7f, 0f, 0f), new Vector3(0.39f, 0.3f, 0.14f), armor);
            Part("Breastplate Yellow Stripe", chest, torso + forward * 0.17f + right * 0.11f,
                facing, new Vector3(0.045f, 0.24f, 0.013f), stripe);
            Part("Reinforced Collar", chest, chest.position + up * 0.08f, facing,
                new Vector3(0.22f, 0.07f, 0.19f), cloth);
            for (int row = 0; row < 3; row++)
                Part("Segmented Abdomen Plate", hips, hips.position + up * (0.08f + row * 0.058f)
                    + forward * 0.13f, facing, new Vector3(0.29f, 0.047f, 0.04f), armor);
            Part("Backplate", chest, torso - forward * 0.14f, facing, new Vector3(0.35f, 0.32f, 0.1f), armor);
            Part("Combat Belt", hips, hips.position, facing, new Vector3(0.36f, 0.105f, 0.25f), edge);
            for (int side = -1; side <= 1; side += 2)
            {
                Part("Belt Ammunition Pouch", hips, hips.position + right * side * 0.15f + forward * 0.12f,
                    facing, new Vector3(0.12f, 0.14f, 0.08f), cloth);
            }
            Part("Enclosed Combat Helmet", head, head.position + up * 0.04f,
                facing, new Vector3(0.28f, 0.3f, 0.29f), armor, true);
            Part("Dark Ballistic Visor", head, head.position + up * 0.065f + forward * 0.133f,
                facing, new Vector3(0.245f, 0.095f, 0.032f), visor);
            Part("Helmet Center Marking", head, head.position + up * 0.156f,
                facing, new Vector3(0.045f, 0.013f, 0.22f), stripe);
            Part("Respirator", head, head.position - up * 0.035f + forward * 0.13f,
                facing, new Vector3(0.16f, 0.08f, 0.06f), cloth);
            Part("Helmet Brow Ridge", head, head.position + up * 0.12f + forward * 0.13f,
                facing, new Vector3(0.26f, 0.035f, 0.052f), edge);
            for (int side = -1; side <= 1; side += 2)
            {
                Part("Helmet Communications Housing", head, head.position + right * side * 0.135f + up * 0.035f,
                    facing, new Vector3(0.045f, 0.09f, 0.12f), armor);
                Part("Helmet Cheek Guard", head, head.position + right * side * 0.092f - up * 0.023f + forward * 0.12f,
                    facing * Quaternion.Euler(0f, side * 15f, 0f), new Vector3(0.06f, 0.087f, 0.06f), armor);
            }
            Arm(leftArm, leftElbow, leftWrist, armor, cloth, stripe);
            Arm(rightArm, rightElbow, rightWrist, armor, cloth, stripe);
            Leg(leftThigh, leftKnee, model, "Foot_L", armor, cloth);
            Leg(rightThigh, rightKnee, model, "Foot_R", armor, cloth);
            GameObject cape = new GameObject("Soldier Cape");
            cape.transform.SetParent(chest, true);
            cape.transform.position = torso + up * 0.13f - forward * 0.19f;
            cape.transform.rotation = facing;
            cape.transform.localScale = InverseScale(chest.lossyScale);
            CapeMotion motion = cape.AddComponent<CapeMotion>();
            motion.Initialize(model.GetComponentInParent<PlayerController>(), cloth);
            return cape.transform;
        }

        private static void Arm(Transform arm, Transform elbow, Transform wrist, Material armor, Material cloth, Material stripe)
        {
            if (arm == null || elbow == null || wrist == null) return;
            Link("Upper Arm Undersuit", arm, elbow.position, 0.13f, cloth);
            Link("Forearm Armor", elbow, wrist.position, 0.125f, armor);
            Part("Segmented Shoulder Plate", arm, arm.position, arm.rotation, new Vector3(0.21f, 0.19f, 0.2f), armor, true);
            Part("Elbow Joint", elbow, elbow.position, elbow.rotation, Vector3.one * 0.115f, cloth, true);
            Part("Combat Glove", wrist, wrist.position, wrist.rotation, new Vector3(0.075f, 0.12f, 0.065f), cloth, true);
        }

        private static void Leg(Transform thigh, Transform knee, Transform model, string footName, Material armor, Material cloth)
        {
            if (thigh == null || knee == null) return;
            Transform foot = null;
            foreach (Transform bone in model.GetComponentsInChildren<Transform>())
                if (bone.name == footName || bone.name == footName.Replace("Foot", "Ankle")) { foot = bone; break; }
            Link("Thigh Armor", thigh, knee.position, 0.18f, armor);
            Vector3 end = foot != null ? foot.position : knee.position + model.up * -0.34f;
            Link("Shin Armor", knee, end, 0.14f, armor);
            Part("Flexible Knee Joint", knee, knee.position, model.rotation, Vector3.one * 0.15f, cloth, true);
            Part("Combat Boot", foot != null ? foot : knee, end + model.forward * 0.04f,
                model.rotation, new Vector3(0.16f, 0.12f, 0.26f), cloth);
        }

        private static void Link(string name, Transform start, Vector3 end, float width, Material material)
        {
            Part(name, start, Vector3.Lerp(start.position, end, 0.48f),
                Quaternion.FromToRotation(Vector3.up, end - start.position),
                new Vector3(width, Vector3.Distance(start.position, end) * 0.8f, width), material, true);
        }

        private static Vector3 InverseScale(Vector3 scale)
        {
            return new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        }

        private static void Part(string name, Transform bone, Vector3 position, Quaternion rotation,
            Vector3 size, Material material, bool rounded = false)
        {
            GameObject part = new GameObject(name);
            part.transform.SetParent(bone, false);
            part.transform.position = position;
            part.transform.rotation = rotation;
            part.transform.localScale = Vector3.Scale(size, InverseScale(bone.lossyScale));
            part.AddComponent<MeshFilter>().sharedMesh = rounded ? EnemyModelBuilder.OrganicShell : EnemyModelBuilder.ArmorPlate;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }

    internal sealed class CapeMotion : MonoBehaviour
    {
        private const int Columns = 7;
        private const int Rows = 12;
        private Mesh mesh;
        private Vector3[] vertices;
        private Vector3[] worldPoints;
        private PlayerController player;
        private Vector3 previousAnchor;

        internal void Initialize(PlayerController owner, Material material)
        {
            player = owner;
            vertices = new Vector3[Columns * Rows];
            worldPoints = new Vector3[vertices.Length];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[(Columns - 1) * (Rows - 1) * 6];
            int index = 0;
            for (int row = 0; row < Rows; row++)
                for (int column = 0; column < Columns; column++)
                {
                    int first = row * Columns + column;
                    uv[first] = new Vector2(column / (Columns - 1f), row / (Rows - 1f));
                    vertices[first] = new Vector3((uv[first].x - 0.5f) * 0.52f, -uv[first].y * 0.82f, -0.04f);
                    worldPoints[first] = transform.TransformPoint(vertices[first]);
                    if (row == Rows - 1 || column == Columns - 1) continue;
                    triangles[index++] = first;
                    triangles[index++] = first + 1;
                    triangles[index++] = first + Columns;
                    triangles[index++] = first + 1;
                    triangles[index++] = first + Columns + 1;
                    triangles[index++] = first + Columns;
                }
            mesh = new Mesh { name = "Flexible Soldier Cape" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            Material capeMaterial = new Material(material);
            capeMaterial.name = "Double Sided Cape Fabric";
            capeMaterial.SetFloat("_Cull", 0f);
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = capeMaterial;
            previousAnchor = transform.position;
        }

        private void LateUpdate()
        {
            if (player == null || mesh == null) return;
            Vector3 anchor = transform.position;
            Vector3 right = player.transform.right;
            Vector3 back = -player.transform.forward;
            float trailing = Mathf.Clamp01(player.MovementSpeed / 8f);
            Vector3 fall = Vector3.Lerp(Vector3.down, back, player.IsDiving ? 0.9f : trailing * 0.32f).normalized;
            bool teleport = Vector3.Distance(anchor, previousAnchor) > 3f;
            for (int row = 0; row < Rows; row++)
                for (int column = 0; column < Columns; column++)
                {
                    float v = row / (Rows - 1f);
                    float u = column / (Columns - 1f) - 0.5f;
                    float flutter = Mathf.Sin(Time.time * 6.5f - v * 7f + u * 3f) * v * v * (0.014f + trailing * 0.065f);
                    Vector3 target = anchor + right * u * Mathf.Lerp(0.44f, 0.58f, v)
                        + fall * v * 0.82f + back * (0.04f + v * v * 0.08f + flutter);
                    int i = row * Columns + column;
                    worldPoints[i] = row == 0 || teleport ? target : Vector3.Lerp(worldPoints[i], target,
                        1f - Mathf.Exp(-Time.deltaTime * Mathf.Lerp(24f, 12f, v)));
                    vertices[i] = transform.InverseTransformPoint(worldPoints[i]);
                }
            previousAnchor = anchor;
            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            Renderer renderer = GetComponent<Renderer>();
            if (renderer != null) Destroy(renderer.sharedMaterial);
        }
    }
}
