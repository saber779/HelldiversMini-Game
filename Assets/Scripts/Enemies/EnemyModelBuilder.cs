using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    internal static class EnemyModelBuilder
    {
        internal static Mesh ArmorPlate { get { return Plate(); } }
        internal static Mesh OrganicShell { get { return Shell(); } }
        private static Mesh shellMesh;
        private static Mesh plateMesh;
        private static Mesh spikeMesh;
        private static Mesh tubeMesh;
        private static Texture2D chitinTexture;
        private static Texture2D metalTexture;
        private static Texture2D chitinNormal;
        private static Texture2D metalNormal;
        private sealed class DistantModel
        {
            internal Mesh Mesh;
            internal Material[] Materials;
        }
        private static readonly Dictionary<EnemyKind, DistantModel> distantModels = new Dictionary<EnemyKind, DistantModel>();

        internal static List<Mesh> Build(Transform root, EnemyKind kind)
        {
            if (kind == EnemyKind.Scavenger
                && ScavengerModel.TryBuild(root, root.GetComponentInParent<EnemyController>().AnimationRig))
                return new List<Mesh>(); // Imported meshes are shared assets, never owned/destroyed by a corpse.
            if (kind != EnemyKind.Scavenger
                && EnemyModelAsset.TryBuild(root, kind, root.GetComponentInParent<EnemyController>().AnimationRig))
                return new List<Mesh>();
            List<Transform> limbs = new List<Transform>();
            EnemyKind modelKind = GameContent.GetEnemyModelKind(kind);
            if (kind == EnemyKind.AnnihilatorTank || kind == EnemyKind.Gunship)
            {
                BuildVehicle(root, kind, limbs);
            }
            else if (GameContent.GetEnemyFaction(kind) == MissionFaction.Terminids)
            {
                BuildInsect(root, modelKind, limbs);
            }
            else
            {
                BuildMachine(root, modelKind, limbs);
            }
            BuildVariantDetails(root, kind, limbs);
            List<Mesh> meshes = new List<Mesh>();
            HashSet<Transform> joints = new HashSet<Transform>(limbs);
            foreach (Transform limb in limbs)
            {
                HashSet<Transform> descendants = new HashSet<Transform>();
                foreach (Transform other in joints)
                    if (other != limb && other.IsChildOf(limb)) descendants.Add(other);
                CombineParts(limb, descendants, meshes);
            }
            CombineParts(root, new HashSet<Transform>(limbs), meshes);
            BuildDistanceLod(root, kind);
            return meshes;
        }

        private static void BuildDistanceLod(Transform root, EnemyKind kind)
        {
            List<Renderer> detailed = new List<Renderer>();
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
                if (renderer.gameObject.activeInHierarchy) detailed.Add(renderer);
            if (!distantModels.TryGetValue(kind, out DistantModel cached))
            {
                Dictionary<Material, List<CombineInstance>> groups = new Dictionary<Material, List<CombineInstance>>();
                foreach (Renderer renderer in detailed)
                {
                    MeshFilter filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) continue;
                    Material[] materials = renderer.sharedMaterials;
                    for (int part = 0; part < materials.Length; part++)
                    {
                        if (!groups.ContainsKey(materials[part])) groups[materials[part]] = new List<CombineInstance>();
                        groups[materials[part]].Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = part,
                            transform = root.worldToLocalMatrix * filter.transform.localToWorldMatrix });
                    }
                }
                List<CombineInstance> combined = new List<CombineInstance>();
                List<Material> materialsList = new List<Material>();
                List<Mesh> temporary = new List<Mesh>();
                foreach (var group in groups)
                {
                    Mesh mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                    mesh.CombineMeshes(group.Value.ToArray(), true, true);
                    temporary.Add(mesh);
                    combined.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.identity });
                    materialsList.Add(group.Key);
                }
                Mesh distantMesh = new Mesh { name = "Shared Distant " + kind, indexFormat = IndexFormat.UInt32 };
                distantMesh.CombineMeshes(combined.ToArray(), false, false);
                cached = new DistantModel { Mesh = distantMesh, Materials = materialsList.ToArray() };
                distantModels[kind] = cached;
                foreach (Mesh mesh in temporary) Object.DestroyImmediate(mesh);
            }
            GameObject far = Part("Distant Combined Model", cached.Mesh, root, Vector3.zero, Vector3.one, cached.Materials[0]);
            Renderer farRenderer = far.GetComponent<Renderer>();
            farRenderer.sharedMaterials = cached.Materials;
            LODGroup lod = root.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.024f, detailed.ToArray()), new LOD(0f, new[] { farRenderer }) });
            lod.RecalculateBounds();
        }

        internal static Vector3 HeadPosition(EnemyKind kind)
        {
            if (kind == EnemyKind.AnnihilatorTank) return new Vector3(0f, 1.22f, 0.1f);
            if (kind == EnemyKind.Gunship) return new Vector3(0f, 0.25f, 0.56f);
            kind = GameContent.GetEnemyModelKind(kind);
            switch (kind)
            {
                case EnemyKind.Warrior: return new Vector3(0f, 1.03f, 0.82f);
                case EnemyKind.Charger: return new Vector3(0f, 1.12f, 1.25f);
                case EnemyKind.Hunter: return new Vector3(0f, 0.68f, 0.73f);
                case EnemyKind.BileSpewer: return new Vector3(0f, 0.9f, 1.12f);
                case EnemyKind.Titan: return new Vector3(0f, 3.6f, 1.85f);
                case EnemyKind.Trooper: return new Vector3(0f, 1.62f, 0.08f);
                case EnemyKind.Berserker: return new Vector3(0f, 1.72f, 0.08f);
                case EnemyKind.Devastator: return new Vector3(0f, 1.82f, 0.06f);
                case EnemyKind.ScoutStrider: return new Vector3(0f, 2.12f, 0.31f);
                case EnemyKind.Hulk: return new Vector3(0f, 2.3f, 0.14f);
                default: return new Vector3(0f, 0.48f, 0.66f);
            }
        }

        internal static Vector3 HeadHitboxSize(EnemyKind kind)
        {
            if (kind == EnemyKind.AnnihilatorTank) return new Vector3(0.68f, 0.38f, 0.56f);
            if (kind == EnemyKind.Gunship) return new Vector3(0.56f, 0.4f, 0.5f);
            kind = GameContent.GetEnemyModelKind(kind);
            float size = kind == EnemyKind.Titan ? 0.96f : kind == EnemyKind.Charger ? 0.88f
                : kind == EnemyKind.Hulk ? 0.56f : kind == EnemyKind.Warrior ? 0.57f
                : kind == EnemyKind.ScoutStrider ? 0.48f
                : kind < EnemyKind.Trooper ? 0.43f : 0.35f;
            return new Vector3(size, size * (kind < EnemyKind.Trooper ? 0.6f : 0.83f), size);
        }

        private static void BuildVariantDetails(Transform root, EnemyKind kind, List<Transform> limbs)
        {
            Material plate = Surface("variant_armor", new Color(0.32f, 0.36f, 0.3f), true);
            Material chitin = Surface("commander_chitin", new Color(0.35f, 0.23f, 0.12f), false);
            Material weak = Surface("variant_soft_tissue", new Color(0.65f, 0.3f, 0.11f), false);
            if (kind == EnemyKind.HiveGuard || kind == EnemyKind.BroodCommander)
            {
                root.localScale = Vector3.one * (kind == EnemyKind.BroodCommander ? 1.32f : 1.1f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Part("Frontal Guard Carapace", Shell(), root, new Vector3(side * 0.44f, 1.1f, 0.75f),
                        new Vector3(0.48f, 0.46f, 0.85f), chitin, new Vector3(18f, side * 18f, side * 12f));
                    Spike(root, new Vector3(side * 0.32f, 1.3f, 0.44f), new Vector3(side * 0.16f, 0.4f, 0.24f), 0.18f, chitin);
                }
                Part("Commander Abdomen", Shell(), root, new Vector3(0f, 0.82f, -0.74f), new Vector3(0.8f, 0.58f, 0.6f), weak);
            }
            if (kind == EnemyKind.Stalker || kind == EnemyKind.Shrieker)
            {
                root.localScale = Vector3.one * (kind == EnemyKind.Stalker ? 1.4f : 0.95f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 wing = new Vector3(side * 0.48f, 0.83f, -0.3f);
                    Transform wingJoint = Joint(root, limbs, "Wing Joint", wing, EnemyJointRole.Wing, side);
                    Part("Swept Wing Membrane", Shell(), wingJoint, new Vector3(side * 0.56f, 0.1f, -0.18f),
                        new Vector3(kind == EnemyKind.Shrieker ? 1.75f : 0.9f, 0.08f, 0.92f), chitin,
                        new Vector3(-12f, side * -20f, side * 8f));
                    Spike(wingJoint, Vector3.zero, new Vector3(side * 1.15f, 0.04f, 0.1f), 0.09f, weak);
                }
            }
            if (kind == EnemyKind.RocketTrooper || kind == EnemyKind.RocketDevastator)
            {
                float y = kind == EnemyKind.RocketTrooper ? 1.3f : 1.86f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Part("Shoulder Rocket Rack", Plate(), root, new Vector3(side * 0.58f, y, -0.08f),
                        new Vector3(0.36f, 0.35f, 0.52f), plate);
                    for (int tube = 0; tube < 3; tube++)
                        Bone("Rocket Launch Tube", root, new Vector3(side * 0.58f + (tube - 1) * 0.09f, y, -0.25f),
                            new Vector3(side * 0.58f + (tube - 1) * 0.09f, y, 0.48f), 0.075f, plate);
                }
            }
        }

        private static void BuildVehicle(Transform root, EnemyKind kind, List<Transform> limbs)
        {
            Material armor = Surface("vehicle_hull", new Color(0.29f, 0.33f, 0.32f), true);
            Material frame = Surface("vehicle_tracks", new Color(0.07f, 0.08f, 0.085f), true);
            Material eye = RuntimeAssets.GetMaterial("vehicle_optics", new Color(0.92f, 0.065f, 0.01f), 0.2f, 0.5f, 1.3f);
            bool tank = kind == EnemyKind.AnnihilatorTank;
            Part("Vehicle Armored Hull", Plate(), root, new Vector3(0f, tank ? 0.58f : 0.15f, 0f),
                tank ? new Vector3(2.7f, 0.7f, 3.6f) : new Vector3(1.65f, 0.5f, 1.8f), armor);
            Vector3 turretPosition = HeadPosition(kind);
            Transform turret = Joint(root, limbs, "Turret Joint", turretPosition, EnemyJointRole.Turret, 0);
            Part("Turret Sensor Housing", Plate(), turret, Vector3.zero,
                tank ? new Vector3(1.55f, 0.55f, 1.6f) : new Vector3(0.68f, 0.4f, 0.65f), armor);
            Part("Front Optical Strip", Plate(), turret, Vector3.forward * (tank ? 0.84f : 0.37f),
                new Vector3(0.4f, 0.065f, 0.035f), eye);
            if (tank)
            {
                Bone("Long Cannon", turret, new Vector3(0f, 1.25f, 0.72f) - turretPosition, new Vector3(0f, 1.25f, 3.1f) - turretPosition, 0.22f, frame);
                for (int ring = 0; ring < 5; ring++)
                    Part("Cannon Reinforcement Sleeve", Shell(), turret, new Vector3(0f, 0.03f, 0.8f + ring * 0.35f),
                        new Vector3(0.28f, 0.28f, 0.075f), armor);
                for (int side = -1; side <= 1; side += 2)
                {
                    Part("Track Housing", Shell(), root, new Vector3(side * 1.35f, 0.34f, 0f), new Vector3(0.64f, 0.58f, 3.6f), frame);
                    for (int pad = 0; pad < 12; pad++)
                        Part("Track Tread", Plate(), root, new Vector3(side * 1.35f, 0.08f, -1.6f + pad * 0.29f),
                            new Vector3(0.69f, 0.12f, 0.14f), armor);
                }
            }
            else
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Part("Engine Nacelle", Shell(), root, new Vector3(side * 1.02f, 0.15f, -0.04f), new Vector3(0.58f, 0.46f, 1.4f), frame);
                    Part("Wing Spar", Plate(), root, new Vector3(side * 0.81f, 0.2f, 0f), new Vector3(0.9f, 0.11f, 0.48f), armor);
                    Part("Engine Exhaust", Shell(), root, new Vector3(side * 1.02f, 0.15f, -0.72f), new Vector3(0.34f, 0.28f, 0.07f), eye);
                    Bone("Underwing Cannon", root, new Vector3(side * 0.5f, -0.13f, 0.12f), new Vector3(side * 0.5f, -0.13f, 1.12f), 0.095f, frame);
                }
            }
        }

        private static void BuildInsect(Transform root, EnemyKind kind, List<Transform> limbs)
        {
            bool titan = kind == EnemyKind.Titan;
            bool charger = kind == EnemyKind.Charger;
            bool spewer = kind == EnemyKind.BileSpewer;
            bool hunter = kind == EnemyKind.Hunter;
            bool warrior = kind == EnemyKind.Warrior;
            Color shellColor = titan ? new Color(0.23f, 0.3f, 0.13f)
                : charger ? new Color(0.22f, 0.24f, 0.2f)
                : hunter ? new Color(0.66f, 0.64f, 0.45f)
                : warrior ? new Color(0.39f, 0.43f, 0.19f)
                : spewer ? new Color(0.32f, 0.38f, 0.11f)
                : new Color(0.59f, 0.34f, 0.13f);
            Material shell = Surface("chitin_" + kind, shellColor, false);
            Material ridge = Surface("chitin_ridge_" + kind, shellColor * 0.67f, false);
            Material flesh = Surface("insect_joint", new Color(0.18f, 0.135f, 0.085f), false);
            Material claw = Surface("insect_claw", new Color(0.14f, 0.15f, 0.1f), false);
            Material sac = Surface(spewer || titan ? "bile_sac" : "exposed_abdomen",
                spewer || titan ? new Color(0.58f, 0.68f, 0.14f) : new Color(0.59f, 0.25f, 0.09f), false);
            Vector3 size = titan ? new Vector3(1.8f, 1.15f, 3.7f)
                : charger ? new Vector3(2.3f, 1.35f, 2.7f)
                : spewer ? new Vector3(1.85f, 1.55f, 2.25f)
                : warrior ? new Vector3(1.12f, 0.84f, 1.55f)
                : hunter ? new Vector3(0.88f, 0.46f, 1.42f)
                : new Vector3(0.84f, 0.5f, 1.1f);
            Vector3 body = new Vector3(0f, titan ? 3.5f : charger ? 1.13f
                : spewer ? 1.05f : warrior ? 0.83f : hunter ? 0.63f : 0.4f,
                spewer ? -0.5f : titan ? -0.45f : -0.15f);
            Part("Segmented Abdomen", Shell(), root, body, size, spewer ? sac : flesh);
            for (int side = -1; side <= 1; side += 2)
                for (int rib = 0; rib < 5; rib++)
                {
                    float along = Mathf.Lerp(-size.z * 0.34f, size.z * 0.28f, rib / 4f);
                    Part("Lateral Chitin Scute", Shell(), root,
                        body + new Vector3(side * size.x * 0.34f, size.y * 0.04f, along),
                        new Vector3(size.x * 0.3f, size.y * 0.27f, size.z * 0.2f), rib % 2 == 0 ? shell : ridge,
                        new Vector3(-12f, side * -16f, side * -22f));
                }
            int plates = charger ? 5 : titan ? 7 : 4;
            for (int plate = 0; plate < plates; plate++)
            {
                float ratio = plate / (plates - 1f);
                float width = Mathf.Lerp(0.64f, 0.95f, Mathf.Sin(ratio * Mathf.PI));
                Vector3 position = body + new Vector3(0f, size.y * 0.2f,
                    Mathf.Lerp(-size.z * 0.4f, size.z * 0.36f, ratio));
                Part("Overlapping Carapace", Shell(), root, position,
                    new Vector3(size.x * width, size.y * (spewer ? 0.23f : 0.55f),
                        size.z / plates * 1.45f), plate % 2 == 0 ? shell : ridge,
                    new Vector3(-10f + ratio * 20f, 0f, 0f));
                if (!charger && !spewer)
                {
                    Spike(root, position + Vector3.up * size.y * 0.22f,
                        new Vector3(0f, titan ? 0.45f : 0.15f, -0.12f),
                        titan ? 0.13f : 0.07f, ridge);
                }
            }
            Vector3 head = HeadPosition(kind);
            float headScale = titan ? 0.96f : charger ? 0.88f : warrior ? 0.57f : 0.43f;
            Transform headJoint = Joint(root, limbs, "Head Joint", head, EnemyJointRole.Head, 0);
            Part("Wedge Skull", Shell(), headJoint, Vector3.zero,
                new Vector3(headScale, headScale * 0.55f, headScale * 1.17f), shell,
                new Vector3(charger ? -9f : 12f, 0f, 0f));
            Part("Forehead Crest", Plate(), headJoint, Vector3.up * headScale * 0.21f,
                new Vector3(headScale * 0.68f, headScale * 0.18f, headScale * 0.86f), ridge,
                new Vector3(17f, 0f, 0f));
            Material eyes = Surface("insect_eyes", new Color(0.07f, 0.035f, 0.013f), false);
            for (int side = -1; side <= 1; side += 2)
            {
                Part("Recessed Compound Eye", Shell(), headJoint,
                    new Vector3(side * headScale * 0.35f, 0.03f, headScale * 0.3f),
                    new Vector3(headScale * 0.16f, headScale * 0.11f, headScale * 0.27f), eyes);
                Vector3 jaw = new Vector3(side * headScale * 0.25f,
                    -headScale * 0.13f, headScale * 0.32f);
                Transform jawJoint = Joint(headJoint, limbs, "Mandible Joint", jaw, EnemyJointRole.Jaw, side);
                Vector3 tip = new Vector3(side * headScale * 0.1f,
                    -headScale * 0.24f, headScale * 0.65f);
                Bone("Mandible", jawJoint, Vector3.zero, tip, headScale * 0.14f, ridge);
                Spike(jawJoint, tip, new Vector3(-side * headScale * 0.26f,
                    headScale * 0.07f, headScale * 0.23f), headScale * 0.13f, claw);
                for (int tooth = 0; tooth < 3; tooth++)
                    Spike(jawJoint, tip * (0.3f + tooth * 0.18f), new Vector3(-side * headScale * 0.12f, 0f, headScale * 0.08f),
                        headScale * 0.06f, claw);
            }
            int pairs = titan || charger ? 2 : 3;
            for (int pair = 0; pair < pairs; pair++)
            {
                float ratio = pair / (pairs - 1f);
                float along = Mathf.Lerp(-size.z * 0.34f, size.z * 0.32f, ratio);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 hip = body + new Vector3(side * size.x * 0.35f, -size.y * 0.2f, along);
                    Vector3 knee = new Vector3(side * size.x * (titan ? 1.1f : charger ? 0.58f : 0.73f),
                        titan ? 2.5f : body.y * 0.48f, body.z + along * (titan ? 1.5f : 1.12f));
                    Vector3 foot = new Vector3(side * size.x * (titan ? 1.55f : charger ? 0.62f : 0.85f),
                        0.055f, body.z + along * (titan ? 2.1f : 1.35f));
                    float thickness = titan ? 0.24f : charger ? 0.3f : spewer ? 0.16f : 0.085f;
                    ArticulatedLeg(root, limbs, hip, knee, foot, thickness, shell, claw,
                        pair * Mathf.PI * 0.85f + (side < 0f ? 0f : Mathf.PI));
                }
            }
            if (warrior)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 shoulder = new Vector3(side * 0.45f, 0.95f, 0.45f);
                    Vector3 elbow = new Vector3(side * 0.95f, 0.65f, 1.05f);
                    Transform arm = Joint(root, limbs, "Raptorial Arm Joint", shoulder, EnemyJointRole.Arm, side);
                    Bone("Raptorial Forearm", arm, Vector3.zero, elbow - shoulder, 0.15f, shell);
                    Transform lower = Joint(arm, limbs, "Raptorial Claw Joint", elbow - shoulder, EnemyJointRole.Forearm, side);
                    Spike(lower, Vector3.zero, new Vector3(-side * 0.2f, 0.43f, 0.52f), 0.18f, claw);
                }
            }
            if (hunter)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Part("Raised Wing Carapace", Shell(), root,
                        new Vector3(side * 0.47f, 0.83f, -0.25f),
                        new Vector3(0.13f, 0.55f, 0.85f), shell,
                        new Vector3(-20f, side * 18f, side * -37f));
                }
            }
            if (charger || spewer || titan)
            {
                Vector3 sacPosition = titan ? new Vector3(0f, 3.02f, -0.46f)
                    : charger ? new Vector3(0f, 0.9f, -1.13f) : new Vector3(0f, 1.02f, -0.75f);
                Part("Exposed Organic Weakpoint", Shell(), root, sacPosition,
                    titan ? new Vector3(1.25f, 0.57f, 1.9f)
                        : charger ? new Vector3(1.15f, 0.8f, 0.78f)
                        : new Vector3(1.5f, 1.31f, 1.6f), sac);
            }
            if (spewer || titan)
            {
                Bone("Acid Mouth", headJoint, new Vector3(0f, -0.12f, 0.12f),
                    new Vector3(0f, -0.27f, headScale * 0.8f), headScale * 0.28f, flesh);
            }
        }

        private static void BuildMachine(Transform root, EnemyKind kind, List<Transform> limbs)
        {
            bool hulk = kind == EnemyKind.Hulk;
            bool strider = kind == EnemyKind.ScoutStrider;
            bool heavy = hulk || kind == EnemyKind.Devastator;
            bool berserker = kind == EnemyKind.Berserker;
            Material armor = Surface("machine_armor_" + kind,
                heavy ? new Color(0.3f, 0.33f, 0.3f) : new Color(0.42f, 0.44f, 0.41f), true);
            Material dark = Surface("machine_frame", new Color(0.09f, 0.105f, 0.105f), true);
            Material steel = Surface("machine_edge", new Color(0.48f, 0.5f, 0.47f), true);
            Material red = RuntimeAssets.GetMaterial("machine_optics",
                new Color(0.86f, 0.035f, 0.012f), 0.1f, 0.5f, 1.6f);
            Material reactor = RuntimeAssets.GetMaterial("machine_reactor",
                new Color(0.95f, 0.22f, 0.015f), 0.1f, 0.4f, 1.1f);
            float width = hulk ? 1.75f : strider ? 1.08f : heavy ? 1.02f : berserker ? 0.58f : 0.64f;
            float torsoHeight = hulk ? 1.3f : strider ? 0.86f : heavy ? 0.89f : 0.66f;
            Vector3 torso = new Vector3(0f, hulk ? 1.67f : strider ? 1.94f : heavy ? 1.34f : 1.19f, 0f);
            float depth = hulk ? 1.07f : strider ? 0.9f : heavy ? 0.56f : 0.35f;
            Part("Armored Torso", Plate(), root, torso,
                new Vector3(width, torsoHeight, depth), dark);
            Part("Angled Chest Plate", Plate(), root, torso + new Vector3(0f, 0.045f, depth * 0.42f),
                new Vector3(width * 0.85f, torsoHeight * 0.77f, depth * 0.3f), armor,
                new Vector3(strider ? -14f : -8f, 0f, 0f));
            Vector3 head = HeadPosition(kind);
            float headSize = hulk ? 0.56f : strider ? 0.48f : 0.35f;
            Transform headJoint = Joint(root, limbs, "Head Joint", head, EnemyJointRole.Head, 0);
            Part("Recessed Skull Housing", Plate(), headJoint, Vector3.zero,
                new Vector3(headSize, headSize * 0.83f, headSize * 0.8f), steel,
                new Vector3(5f, 0f, 0f));
            Part("Optics Recess", Plate(), headJoint, Vector3.forward * headSize * 0.42f,
                new Vector3(headSize * 0.83f, headSize * 0.33f, 0.04f), dark);
            for (int side = -1; side <= 1; side += 2)
            {
                Part("Red Eye", Plate(), headJoint,
                    new Vector3(side * headSize * 0.21f, 0.02f, headSize * 0.47f),
                    new Vector3(headSize * 0.2f, 0.04f, 0.025f), red);
                Vector3 hip = new Vector3(side * width * (strider ? 0.41f : 0.28f),
                    strider ? 1.61f : hulk ? 1.06f : 0.87f, -0.03f);
                Vector3 knee = new Vector3(side * width * 0.39f,
                    strider ? 0.88f : hulk ? 0.56f : 0.43f, strider ? -0.34f : 0.05f);
                Vector3 foot = new Vector3(side * width * 0.42f, 0.11f, strider ? 0.22f : 0.16f);
                ArticulatedLeg(root, limbs, hip, knee, foot,
                    hulk ? 0.35f : strider ? 0.2f : 0.15f, armor, dark, side < 0f ? 0f : Mathf.PI, true);
                if (!strider)
                {
                    Vector3 shoulder = torso + new Vector3(side * width * 0.68f, torsoHeight * 0.3f, 0f);
                    Vector3 elbow = shoulder + new Vector3(side * 0.09f, -torsoHeight * 0.5f, 0.2f);
                    Transform arm = Joint(root, limbs, "Shoulder Joint", shoulder, EnemyJointRole.Arm, side);
                    Bone("Arm Piston", arm, Vector3.zero, elbow - shoulder, heavy ? 0.24f : 0.13f, dark);
                    Bone("Exposed Arm Actuator", arm, Vector3.forward * 0.055f,
                        elbow - shoulder + Vector3.forward * 0.055f, heavy ? 0.075f : 0.04f, steel);
                    Part("Shoulder Armor", Plate(), arm, Vector3.zero,
                        new Vector3(width * 0.35f, torsoHeight * 0.33f, depth * 0.95f), armor,
                        new Vector3(0f, 0f, side * -14f));
                    Transform lower = Joint(arm, limbs, "Elbow Joint", elbow - shoulder, EnemyJointRole.Forearm, side);
                    Part("Rotating Elbow Bearing", Shell(), lower, Vector3.zero,
                        Vector3.one * (heavy ? 0.26f : 0.16f), steel);
                    if (berserker || (hulk && side < 0f))
                    {
                        BuildChainBlade(lower, Vector3.zero, hulk ? 1.15f : 0.84f, armor, steel, dark);
                    }
                    else if (heavy && side > 0f)
                    {
                        BuildBarrelCluster(lower, Vector3.zero, hulk ? 0.28f : 0.2f, dark, steel, hulk ? 3 : 6);
                    }
                    else
                    {
                        Bone("Forearm", lower, Vector3.zero, new Vector3(0f, -0.12f, 0.38f),
                            0.12f, armor);
                        if (kind == EnemyKind.Trooper && side > 0)
                        {
                            Vector3 weapon = new Vector3(0.39f, 1.01f, 0.52f) - elbow;
                            Part("Rifle Receiver", Plate(), lower, weapon, new Vector3(0.12f, 0.16f, 0.45f), dark);
                            Bone("Rifle Barrel", lower, weapon + Vector3.forward * 0.1f,
                                weapon + Vector3.forward * 0.61f, 0.065f, steel);
                            Part("Rifle Magazine", Plate(), lower, weapon + new Vector3(0f, -0.15f, -0.05f),
                                new Vector3(0.1f, 0.22f, 0.15f), armor, new Vector3(12f, 0f, 0f));
                        }
                    }
                }
            }
            for (int side = -1; side <= 1; side += 2)
                for (int fastener = 0; fastener < 3; fastener++)
                    Part("Recessed Armor Fastener", Shell(), root,
                        torso + new Vector3(side * width * 0.31f, torsoHeight * (-0.23f + fastener * 0.23f), depth * 0.59f),
                        new Vector3(0.033f, 0.033f, 0.015f) * (hulk ? 1.6f : 1f), steel);
            Part("Pelvic Power Coupling", Plate(), root, new Vector3(0f, strider ? 1.56f : hulk ? 1.02f : 0.83f, 0f),
                new Vector3(width * 0.5f, 0.18f, depth * 0.6f), dark);
            for (int conduit = 0; conduit < 3; conduit++)
                Bone("Rear Power Conduit", root, torso + new Vector3((conduit - 1) * width * 0.13f, -0.25f, -depth * 0.55f),
                    torso + new Vector3((conduit - 1) * width * 0.13f, 0.25f, -depth * 0.55f), 0.035f, steel);
            if (kind == EnemyKind.Devastator)
            {
                Part("Ballistic Shield", Plate(), root, new Vector3(-0.84f, 1.12f, 0.51f),
                    new Vector3(0.69f, 1.36f, 0.17f), armor, new Vector3(-8f, -12f, -7f));
                Part("Shield Spine", Plate(), root, new Vector3(-0.82f, 1.11f, 0.62f),
                    new Vector3(0.15f, 1.15f, 0.06f), steel);
                Part("Ammunition Pack", Plate(), root, torso + new Vector3(0f, 0.02f, -0.47f),
                    new Vector3(0.7f, 0.67f, 0.32f), dark);
            }
            if (strider)
            {
                Part("Sloped Walker Shield", Plate(), root, new Vector3(0f, 2.01f, 0.51f),
                    new Vector3(1.28f, 0.85f, 0.16f), armor, new Vector3(-15f, 0f, 0f));
                for (int side = -1; side <= 1; side += 2)
                {
                    Bone("Walker Cannon", root, new Vector3(side * 0.22f, 1.49f, 0.35f),
                        new Vector3(side * 0.22f, 1.49f, 1.08f), 0.13f, dark);
                }
            }
            Part("Back Reactor Housing", Plate(), root,
                torso + new Vector3(0f, 0f, -depth * 0.62f),
                new Vector3(width * 0.6f, torsoHeight * 0.75f, depth * 0.38f), armor);
            for (int row = 0; row < 4; row++)
            {
                Part("Cooling Vent", Plate(), root,
                    torso + new Vector3(0f, -0.2f + row * 0.13f, -depth * 0.84f),
                    new Vector3(width * 0.42f, 0.045f, 0.03f), hulk ? reactor : dark);
            }
            if (berserker)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Spike(root, torso + new Vector3(side * 0.38f, 0.36f, 0f),
                        new Vector3(side * 0.13f, 0.29f, -0.08f), 0.11f, steel);
                }
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Bone("Exhaust Stack", root, torso + new Vector3(side * width * 0.29f, 0.26f, -depth * 0.57f),
                    torso + new Vector3(side * width * 0.29f, 0.64f, -depth * 0.66f), heavy ? 0.13f : 0.065f, dark);
            }
        }

        private static void ArticulatedLeg(Transform root, List<Transform> limbs,
            Vector3 hip, Vector3 knee, Vector3 foot, float width,
            Material armor, Material joint, float phase, bool mechanical = false)
        {
            GameObject pivot = new GameObject("Articulated Limb");
            pivot.transform.SetParent(root, false);
            pivot.transform.localPosition = hip;
            limbs.Add(pivot.transform);
            Vector3 localKnee = knee - hip;
            Bone("Femur", pivot.transform, Vector3.zero, localKnee, width, armor);
            Transform lower = new GameObject("Knee Joint").transform;
            lower.SetParent(pivot.transform, false);
            lower.localPosition = localKnee;
            limbs.Add(lower);
            Transform ankle = new GameObject("Foot Contact").transform;
            ankle.SetParent(lower, false);
            ankle.localPosition = foot - knee;
            EnemyController owner = root.GetComponentInParent<EnemyController>();
            if (owner != null) owner.AnimationRig.AddLeg(pivot.transform, lower, ankle, phase, mechanical);
            Part("Articulated Knee", Shell(), lower, Vector3.zero,
                Vector3.one * width * 1.7f, joint);
            Bone("Tibia", lower, Vector3.zero, foot - knee, width * 0.7f, armor);
            if (mechanical)
            {
                Bone("Hydraulic Piston", pivot.transform, Vector3.up * -0.05f + Vector3.forward * 0.08f,
                    localKnee + Vector3.forward * 0.08f, width * 0.28f, joint);
                Part("Grounded Foot", Plate(), lower,
                    foot - knee + new Vector3(0f, -0.045f, 0.08f),
                    new Vector3(width * 1.75f, 0.13f, width * 2.5f), armor);
            }
            else
            {
                Spike(lower, foot - knee, new Vector3(0f, -0.025f, width * 1.7f),
                    width * 0.72f, joint);
            }
        }

        private static Transform Joint(Transform parent, List<Transform> limbs, string name,
            Vector3 position, EnemyJointRole role, int side)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = position;
            limbs.Add(pivot);
            EnemyController owner = parent.GetComponentInParent<EnemyController>();
            if (owner != null) owner.AnimationRig.AddJoint(pivot, role, side);
            return pivot;
        }

        private static void BuildChainBlade(Transform root, Vector3 elbow, float length,
            Material armor, Material edge, Material dark)
        {
            Part("Chainsaw Motor", Plate(), root, elbow,
                new Vector3(0.25f, 0.28f, 0.33f), armor);
            Part("Serrated Blade", Plate(), root, elbow + new Vector3(0f, -0.12f, length * 0.51f),
                new Vector3(0.11f, 0.18f, length), dark, new Vector3(8f, 0f, 0f));
            for (int tooth = 0; tooth < 9; tooth++)
            {
                Vector3 position = elbow + new Vector3(0f, -0.23f, 0.06f + tooth * length / 9f);
                Spike(root, position, new Vector3(0f, -0.08f, 0.04f), 0.07f, edge);
            }
        }

        private static void BuildBarrelCluster(Transform root, Vector3 elbow, float radius,
            Material dark, Material steel, int count)
        {
            Part("Gun Housing", Plate(), root, elbow + Vector3.forward * 0.15f,
                new Vector3(radius * 2.6f, radius * 2.5f, 0.54f), dark);
            for (int barrel = 0; barrel < count; barrel++)
            {
                float angle = barrel * Mathf.PI * 2f / count;
                Vector3 offset = new Vector3(Mathf.Sin(angle) * radius * 0.62f,
                    Mathf.Cos(angle) * radius * 0.62f, 0f);
                Bone("Weapon Barrel", root, elbow + offset + Vector3.forward * 0.18f,
                    elbow + offset + Vector3.forward * 0.95f, radius * 0.34f, steel);
            }
        }

        private static Material Surface(string key, Color color, bool metal)
        {
            Material material = RuntimeAssets.GetMaterial("enemy_model_" + key, color,
                metal ? 0.72f : 0.06f, metal ? 0.34f : 0.24f);
            if (chitinTexture == null)
            {
                chitinTexture = CreateSurfaceTexture(false);
                metalTexture = CreateSurfaceTexture(true);
                chitinNormal = CreateNormalTexture(false);
                metalNormal = CreateNormalTexture(true);
            }
            if (material.mainTexture == null)
            {
                material.mainTexture = metal ? metalTexture : chitinTexture;
                if (material.HasProperty("_BumpMap"))
                {
                    material.SetTexture("_BumpMap", metal ? metalNormal : chitinNormal);
                    material.SetFloat("_BumpScale", metal ? 0.24f : 0.38f);
                    material.EnableKeyword("_NORMALMAP");
                }
            }
            return material;
        }

        private static Texture2D CreateSurfaceTexture(bool metal)
        {
            const int size = 256;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGB24, true);
            texture.name = metal ? "Worn Machine Metal" : "Striated Chitin";
            texture.wrapMode = TextureWrapMode.Repeat;
            Color[] pixels = new Color[size * size];
            for (int row = 0; row < size; row++)
            {
                for (int column = 0; column < size; column++)
                {
                    float noise = Mathf.PerlinNoise(column * 0.12f + 31f, row * 0.12f + 83f);
                    float grain = Mathf.PerlinNoise(column * 0.8f, row * 0.8f);
                    float stripe = Mathf.Sin(row * 0.51f + noise * 4f);
                    float value = metal ? 0.77f + noise * 0.14f + grain * 0.09f
                        : 0.72f + noise * 0.16f + grain * 0.06f + stripe * 0.06f;
                    pixels[row * size + column] = new Color(value, value, value);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static Texture2D CreateNormalTexture(bool metal)
        {
            const int size = 256;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            texture.name = metal ? "Machined Metal Normal" : "Chitin Ridge Normal";
            texture.wrapMode = TextureWrapMode.Repeat;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * Mathf.PI * 2f, v = y / (float)size * Mathf.PI * 2f;
                    float dx = metal ? Mathf.Cos(u * 25f + v * 3f) * 0.12f : Mathf.Cos(u * 9f + Mathf.Sin(v * 4f)) * 0.2f;
                    float dy = metal ? Mathf.Cos(v * 31f) * 0.06f : Mathf.Cos(v * 18f + Mathf.Sin(u * 3f)) * 0.22f;
                    Vector3 normal = new Vector3(dx, dy, 1f).normalized;
                    pixels[y * size + x] = new Color(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f, 1f);
                }
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static GameObject Part(string name, Mesh mesh, Transform parent,
            Vector3 position, Vector3 scale, Material material, Vector3 rotation = default(Vector3))
        {
            GameObject part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = Quaternion.Euler(rotation);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        private static void Bone(string name, Transform root, Vector3 start, Vector3 end,
            float width, Material material)
        {
            GameObject bone = Part(name, Tube(), root, (start + end) * 0.5f,
                new Vector3(width, Vector3.Distance(start, end), width), material);
            bone.transform.localRotation = Quaternion.FromToRotation(Vector3.up, end - start);
        }

        private static void Spike(Transform root, Vector3 start, Vector3 direction,
            float width, Material material)
        {
            GameObject spike = Part("Tapered Spine", SpikeMesh(), root, start + direction * 0.5f,
                new Vector3(width, direction.magnitude, width), material);
            spike.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction);
        }

        private static Mesh Shell()
        {
            if (shellMesh != null) return shellMesh;
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            const int rings = 14;
            const int sides = 24;
            for (int ring = 0; ring <= rings; ring++)
            {
                float ratio = ring / (float)rings;
                float radius = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(ratio * Mathf.PI)), 0.7f) * 0.5f;
                for (int side = 0; side <= sides; side++)
                {
                    float angle = side * Mathf.PI * 2f / sides;
                    float crest = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle)), 8f) * 0.065f;
                    vertices.Add(new Vector3(Mathf.Sin(angle) * radius,
                        Mathf.Cos(angle) * radius + crest * Mathf.Sin(ratio * Mathf.PI), ratio - 0.5f));
                    if (ring < rings && side < sides)
                    {
                        int first = ring * (sides + 1) + side;
                        int second = first + sides + 1;
                        triangles.AddRange(new[] { first, second, first + 1, first + 1, second, second + 1 });
                    }
                }
            }
            shellMesh = MakeMesh("Ridged Chitin Shell", vertices, triangles, false);
            return shellMesh;
        }

        private static Mesh Plate()
        {
            if (plateMesh != null) return plateMesh;
            Vector2[] outline =
            {
                new Vector2(-0.38f, -0.5f), new Vector2(0.38f, -0.5f),
                new Vector2(0.5f, -0.38f), new Vector2(0.5f, 0.38f),
                new Vector2(0.38f, 0.5f), new Vector2(-0.38f, 0.5f),
                new Vector2(-0.5f, 0.38f), new Vector2(-0.5f, -0.38f)
            };
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            float[] heights = { -0.5f, -0.39f, 0.39f, 0.5f };
            for (int ring = 0; ring < 4; ring++)
            {
                float scale = ring == 0 || ring == 3 ? 0.82f : 1f;
                foreach (Vector2 corner in outline)
                {
                    vertices.Add(new Vector3(corner.x * scale, heights[ring], corner.y * scale));
                }
                if (ring < 3)
                {
                    for (int side = 0; side < 8; side++)
                    {
                        int first = ring * 8 + side;
                        int next = ring * 8 + (side + 1) % 8;
                        triangles.AddRange(new[] { first, first + 8, next, next, first + 8, next + 8 });
                    }
                }
            }
            for (int side = 1; side < 7; side++)
            {
                triangles.AddRange(new[] { 0, side, side + 1, 24, 24 + side + 1, 24 + side });
            }
            plateMesh = MakeMesh("Beveled Armor Plate", vertices, triangles, true);
            return plateMesh;
        }

        private static Mesh Tube()
        {
            if (tubeMesh == null) tubeMesh = MakeTube("Jointed Limb Segment", 0.34f);
            return tubeMesh;
        }

        private static Mesh SpikeMesh()
        {
            if (spikeMesh == null) spikeMesh = MakeTube("Sharp Chitin Spine", 0.015f);
            return spikeMesh;
        }

        private static Mesh MakeTube(string name, float tipRadius)
        {
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            for (int ring = 0; ring < 2; ring++)
            {
                for (int side = 0; side < 8; side++)
                {
                    float angle = side * Mathf.PI * 2f / 8f;
                    float radius = ring == 0 ? 0.5f : tipRadius;
                    vertices.Add(new Vector3(Mathf.Sin(angle) * radius, ring - 0.5f, Mathf.Cos(angle) * radius));
                    if (ring == 0)
                    {
                        int next = (side + 1) % 8;
                        triangles.AddRange(new[] { side, next, side + 8, next, next + 8, side + 8 });
                    }
                }
            }
            for (int side = 1; side < 7; side++)
            {
                triangles.AddRange(new[] { 0, side + 1, side, 8, 8 + side, 8 + side + 1 });
            }
            return MakeMesh(name, vertices, triangles, false);
        }

        private static Mesh MakeMesh(string name, List<Vector3> vertices, List<int> triangles, bool flat)
        {
            if (flat)
            {
                List<Vector3> expanded = new List<Vector3>();
                foreach (int index in triangles) expanded.Add(vertices[index]);
                vertices = expanded;
                triangles = new List<int>();
                for (int index = 0; index < vertices.Count; index++) triangles.Add(index);
            }
            Mesh mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            Vector2[] uv = new Vector2[vertices.Count];
            for (int index = 0; index < vertices.Count; index++)
            {
                Vector3 point = vertices[index];
                uv[index] = new Vector2(Mathf.Atan2(point.x, point.y) / (Mathf.PI * 2f) + 0.5f, point.z + 0.5f);
            }
            mesh.uv = uv;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void CombineParts(Transform root, HashSet<Transform> excluded, List<Mesh> meshes)
        {
            Dictionary<Material, List<MeshFilter>> groups = new Dictionary<Material, List<MeshFilter>>();
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                bool skip = false;
                if (excluded != null)
                {
                    foreach (Transform limb in excluded)
                    {
                        if (filter.transform.IsChildOf(limb)) { skip = true; break; }
                    }
                }
                if (skip) continue;
                Material material = filter.GetComponent<MeshRenderer>().sharedMaterial;
                if (!groups.ContainsKey(material)) groups[material] = new List<MeshFilter>();
                groups[material].Add(filter);
            }
            List<Mesh> submeshes = new List<Mesh>();
            List<Material> materials = new List<Material>();
            foreach (KeyValuePair<Material, List<MeshFilter>> group in groups)
            {
                CombineInstance[] instances = new CombineInstance[group.Value.Count];
                for (int index = 0; index < instances.Length; index++)
                {
                    MeshFilter filter = group.Value[index];
                    instances[index].mesh = filter.sharedMesh;
                    instances[index].transform = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                }
                Mesh mesh = new Mesh { name = "Enemy Model " + group.Key.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(instances, true, true);
                submeshes.Add(mesh);
                materials.Add(group.Key);
                foreach (MeshFilter filter in group.Value)
                {
                    filter.gameObject.SetActive(false);
                    if (Application.isPlaying) Object.Destroy(filter.gameObject);
                    else Object.DestroyImmediate(filter.gameObject);
                }
            }
            if (submeshes.Count == 0) return;
            CombineInstance[] combined = new CombineInstance[submeshes.Count];
            for (int i = 0; i < combined.Length; i++) combined[i] = new CombineInstance { mesh = submeshes[i], transform = Matrix4x4.identity };
            Mesh result = new Mesh { name = "Articulated Enemy " + root.name, indexFormat = IndexFormat.UInt32 };
            result.CombineMeshes(combined, false, false);
            result.RecalculateBounds();
            meshes.Add(result);
            GameObject merged = Part("Combined " + root.name, result, root, Vector3.zero, Vector3.one, materials[0]);
            merged.GetComponent<MeshRenderer>().sharedMaterials = materials.ToArray();
            foreach (Mesh intermediate in submeshes) Object.DestroyImmediate(intermediate);
        }
    }
}
