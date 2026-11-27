using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace MiniHelldivers
{
    public static class MissionBuilder
    {
        private const int TerrainResolution = 513;
        public const float TerrainSize = 780f;
        private const float TerrainHeight = 40f;
        private const float TerrainBottom = -10f;
        public const float MapHalfExtent = TerrainSize * 0.5f - 2f;

        private static readonly Vector2[] ObjectiveCoordinates =
        {
            new Vector2(184.8f, 159.6f),
            new Vector2(-207.2f, 145.6f),
            new Vector2(176.4f, -187.6f),
            new Vector2(-201.6f, -179.2f),
            new Vector2(72.8f, 254.8f),
            new Vector2(-98.0f, -274.4f),
            new Vector2(288.4f, 81.2f)
        };

        private static readonly Vector4[] LandscapeLakes =
        {
            new Vector4(-300f, 225f, 36f, 27f), new Vector4(290f, 255f, 42f, 31f),
            new Vector4(-275f, -260f, 45f, 32f), new Vector4(280f, -265f, 38f, 28f),
            new Vector4(185f, 35f, 30f, 22f), new Vector4(-195f, -25f, 31f, 24f)
        };
        private static readonly Vector4[] LandscapeHills =
        {
            new Vector4(-240f, 110f, 55f, 9f), new Vector4(270f, 95f, 65f, 12f),
            new Vector4(-200f, -145f, 48f, 10f), new Vector4(245f, -170f, 53f, 11f),
            new Vector4(80f, 285f, 58f, 9f), new Vector4(-80f, -300f, 68f, 12f),
            new Vector4(325f, -50f, 49f, 10f), new Vector4(-335f, 5f, 54f, 11f)
        };

        private static readonly Color TerminidGround = new Color(0.2f, 0.205f, 0.15f);
        private static readonly Color AutomatonGround = new Color(0.18f, 0.2f, 0.21f);
        private static readonly Color RockColor = new Color(0.185f, 0.18f, 0.145f);
        private static Material cachedWaterMaterial;
        private static Material cachedRiverWaterMaterial;
        private static Texture2D cachedWaterNormalA;
        private static Texture2D cachedWaterNormalB;
        private static readonly Vector4[] PoolBasins =
        {
            new Vector4(-44f, -9f, 6.5f, 1.1f),
            new Vector4(44f, 43f, 7f, 1.6f),
            new Vector4(40f, -50f, 6f, 0.85f),
            new Vector4(-49f, -47f, 7.5f, 1.35f),
            new Vector4(-18f, 54f, 5.5f, 0.65f)
        };
        private static readonly Dictionary<int, Mesh> RockMeshes =
            new Dictionary<int, Mesh>();
        private static Material cachedRockMaterial;
        private static Material cachedTerminidSky;
        private static Material cachedAutomatonSky;
        private static readonly Dictionary<string, Material> GroundMaterials = new Dictionary<string, Material>();
        private static MissionFaction activeTerrainFaction;
        internal static Vector2[] GetObjectiveCoordinates() { return ObjectiveCoordinates; }

        public static void BuildMenuScene(Transform root)
        {
            ConfigureEnvironment(MissionFaction.Terminids);

            GameObject ground = RuntimeAssets.ScenePrimitive(
                "Menu Ground",
                PrimitiveType.Plane,
                root,
                Vector3.zero,
                new Vector3(4.2f, 1f, 4.2f),
                RuntimeAssets.GetMaterial("menu_ground", TerminidGround, 0f, 0.12f));
            ground.transform.position = new Vector3(0f, -0.25f, 0f);

            BuildDropPod(root, Vector3.zero, true);

            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI * 2f / 12f;
                Vector3 position = new Vector3(Mathf.Sin(angle) * 8f, 0.25f, Mathf.Cos(angle) * 8f);
                BuildRock(root, position, 0.8f + (i % 3) * 0.3f, null);
            }

            GameObject cameraObject = new GameObject("Menu Camera");
            cameraObject.transform.SetParent(root, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 55f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = new Color(0.025f, 0.036f, 0.042f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 180f;
            UniversalAdditionalCameraData cameraData =
                cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing =
                AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraObject.AddComponent<AudioListener>();
            MenuCameraOrbit orbit = cameraObject.AddComponent<MenuCameraOrbit>();
            orbit.Initialize(new Vector3(0f, 0.6f, 0f), 15f, 0.09f);
        }

        public static MissionContext BuildMission(
            Transform root,
            DifficultySpec difficulty,
            WeaponLoadout loadout,
            MissionFaction faction,
            GameManager game,
            Vector2? landingPoint = null)
        {
            MissionContext context = new MissionContext();
            foreach (object step in BuildMissionSteps(root, difficulty, loadout, faction, game, landingPoint, context)) { }
            return context;
        }

        internal static IEnumerable<object> BuildMissionSteps(
            Transform root, DifficultySpec difficulty, WeaponLoadout loadout, MissionFaction faction,
            GameManager game, Vector2? landingPoint, MissionContext context, Action<float, string> progress = null, Vector2? sharedLanding = null)
        {
            context.Root = root; context.Game = game; context.Faction = faction;context.Type=game.SelectedMissionType;
            ConfigureEnvironment(faction);
            yield return null;
            foreach (object step in BuildTerrainSteps(root, faction, context, progress)) yield return step;
            Terrain terrain = context.Terrain;
            context.ExtractionPoint = GetSurfacePoint(terrain, 14f, -5f, 0.08f);
            progress?.Invoke(.86f, "设置任务目标");

            BuildDropPod(root, context.ExtractionPoint, false);

            for (int i = 0; i < difficulty.ObjectiveCount; i++)
            {
                Vector3 position = GetSurfacePoint(
                    terrain,
                    ObjectiveCoordinates[i].x,
                    ObjectiveCoordinates[i].y,
                    0.05f);
                NestObjective objective = NestObjective.Create(root, position, i, faction);
                context.Nests.Add(objective);
                yield return null;
            }

            context.ExtractionMarker = BuildExtractionMarker(root, context.ExtractionPoint);
            foreach(object step in ObjectiveCompound.BuildSteps(context))yield return step;
            MissionOperation.Build(context,difficulty);

            progress?.Invoke(.865f, "布置战场遗迹与阵营生态");
            foreach (object step in BattlefieldArt.BuildSteps(context, sharedLanding ?? landingPoint)) yield return step;

            foreach (object step in BattlefieldRouteArt.BuildSteps(context)) yield return step;
            foreach (object step in IndustrialGroundArt.BuildFactoryApproaches(context)) yield return step;

            Physics.SyncTransforms();
            Vector3 playerSpawn = landingPoint.HasValue
                ? FindSelectedLandingSpawn(
                    terrain,
                    context,
                    difficulty.Level,
                    landingPoint.Value)
                : FindValidPlayerSpawn(
                    terrain,
                    context,
                    difficulty.Level);
            playerSpawn = ResolveSpawnWithTerrain(
                terrain,
                context,
                difficulty.Level,
                playerSpawn);
            Debug.Log(
                "DEPLOY_SPAWN"
                + " selected=" + landingPoint.HasValue
                + " requestedX="
                + (landingPoint.HasValue
                    ? landingPoint.Value.x.ToString("F2")
                    : "none")
                + " requestedZ="
                + (landingPoint.HasValue
                    ? landingPoint.Value.y.ToString("F2")
                    : "none")
                + " x=" + playerSpawn.x.ToString("F2")
                + " z=" + playerSpawn.z.ToString("F2")
                + " waterDepth="
                + GetWaterDepthAtGround(
                    playerSpawn - Vector3.up * 0.35f).ToString("F2"));
            progress?.Invoke(.9f, "部署潜兵");
            yield return null;
            foreach(object step in CreatePlayerSteps(context,loadout,playerSpawn)) yield return step;
            if (game.State == GameState.Deploying)
            {
                context.Player.Camera.cullingMask = 0;
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            }
            yield return null;

            EnemySpawner spawner = root.gameObject.AddComponent<EnemySpawner>();
            MissionManager mission = root.gameObject.AddComponent<MissionManager>();
            context.Spawner = spawner;
            context.Mission = mission;
            mission.Initialize(context, difficulty);
            Vector3? expeditionAnchor = sharedLanding.HasValue
                ? GetSurfacePoint(terrain,sharedLanding.Value.x,sharedLanding.Value.y,.45f) : (Vector3?)null;
            foreach (object step in context.Expedition.PrepareSteps(expeditionAnchor)) yield return step;
            spawner.Initialize(context, difficulty, true);
            progress?.Invoke(.94f, "准备巡逻与敌方据点");
            if (!game.Lan.Client)
                foreach (object step in spawner.PreparePatrols()) yield return step;

            for (int i = 0; i < context.Nests.Count; i++)
            {
                context.Nests[i].Initialize(context);
            }

            // InitialSpawn waits until gameplay begins so loading time cannot
            // advance reinforcements or expose a half-built mission to AI.
            if (!game.Lan.Client) spawner.BeginPopulation();
            progress?.Invoke(.99f, "部署就绪");
            yield return null;
        }

        public static Vector3 FindRedeploymentSpawn(MissionContext context, int difficultyLevel, Vector2 landing)
        {
            return FindSelectedLandingSpawn(context.Terrain, context, difficultyLevel, landing);
        }

        public static PlayerController CreatePlayer(MissionContext context, WeaponLoadout loadout, Vector3 spawn)
        {
            foreach(object step in CreatePlayerSteps(context,loadout,spawn)) { }
            return context.Player;
        }
        internal static PlayerController CreateSquadPlayer(MissionContext context, WeaponLoadout loadout, Vector3 spawn)
        {
            PlayerController result = null;
            foreach (object step in CreatePlayerSteps(context, loadout, spawn, true, player => result = player)) { }
            return result;
        }
        internal static IEnumerable<object> CreatePlayerSteps(MissionContext context, WeaponLoadout loadout, Vector3 spawn,
            bool squadmate = false, Action<PlayerController> created = null, IEnumerable<StratagemType> supports = null, bool startInactive = false)
        {
            ShootingEffects.Get(context.Root);
            yield return null;
            GameObject playerObject = new GameObject("Helldiver");
            playerObject.transform.SetParent(context.Root, false);
            CharacterController controller = playerObject.AddComponent<CharacterController>();
            PlayerController player = playerObject.AddComponent<PlayerController>();
            WeaponSystem weapon = playerObject.AddComponent<WeaponSystem>();
            player.Initialize(context.Game, controller, weapon, spawn, loadout, squadmate);
            if (startInactive) playerObject.SetActive(false);
            if(context.Game.State==GameState.Deploying)
            {
                player.Camera.cullingMask=0;
                Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            }
            yield return null;
            foreach(object step in weapon.InitializeSteps(player)) yield return step;
            StratagemSystem stratagem = playerObject.AddComponent<StratagemSystem>();
            player.AttachStratagem(stratagem);
            stratagem.Initialize(player, context.Root, context.Terrain, supports);
            if (!squadmate) context.Player = player;
            created?.Invoke(player);
        }

        private static Vector3 FindValidPlayerSpawn(
            Terrain terrain,
            MissionContext context,
            int difficultyLevel)
        {
            System.Random random = new System.Random(
                System.Environment.TickCount
                + difficultyLevel * 311
                + (int)context.Faction * 977);
            for (int attempt = 0; attempt < 140; attempt++)
            {
                float angle = (float)random.NextDouble()
                    * Mathf.PI * 2f;
                float radius = Mathf.Lerp(
                    12f,
                    47f,
                    (float)random.NextDouble());
                float x = Mathf.Sin(angle) * radius;
                float z = Mathf.Cos(angle) * radius;
                Vector3 candidate = GetSurfacePoint(terrain, x, z, 0.45f);
                if (!IsDrySpawnArea(x, z, 1.4f))
                {
                    continue;
                }

                float centerHeight = GetSurfaceHeight(terrain, x, z);
                float maximumSlope = 0f;
                for (int side = 0; side < 4; side++)
                {
                    float sampleAngle = side * Mathf.PI * 0.5f;
                    float sampleX = x + Mathf.Sin(sampleAngle) * 2.3f;
                    float sampleZ = z + Mathf.Cos(sampleAngle) * 2.3f;
                    maximumSlope = Mathf.Max(
                        maximumSlope,
                        Mathf.Abs(
                            GetSurfaceHeight(
                                terrain,
                                sampleX,
                                sampleZ)
                            - centerHeight));
                }
                if (maximumSlope > 1.25f)
                {
                    continue;
                }

                bool tooCloseToObjective = false;
                for (int i = 0; i < context.Nests.Count; i++)
                {
                    Vector3 offset = context.Nests[i].Position - candidate;
                    offset.y = 0f;
                    if (offset.sqrMagnitude < 144f)
                    {
                        tooCloseToObjective = true;
                        break;
                    }
                }
                if (tooCloseToObjective)
                {
                    continue;
                }

                return candidate;
            }

            for (int attempt = 0; attempt < 80; attempt++)
            {
                float angle = (float)random.NextDouble()
                    * Mathf.PI * 2f;
                float radius = (float)random.NextDouble() * 12f;
                float x = context.ExtractionPoint.x
                    + Mathf.Sin(angle) * radius;
                float z = context.ExtractionPoint.z
                    + Mathf.Cos(angle) * radius;
                if (IsDrySpawnArea(x, z, 1.4f))
                {
                    return GetSurfacePoint(terrain, x, z, 0.45f);
                }
            }

            Vector3 highestDryPoint = context.ExtractionPoint;
            float highestGround = float.MinValue;
            for (float x = -54f; x <= 54f; x += 4f)
            {
                for (float z = -54f; z <= 54f; z += 4f)
                {
                    if (!IsDrySpawnArea(x, z, 1.2f))
                    {
                        continue;
                    }

                    float groundHeight = GetSurfaceHeight(terrain, x, z);
                    if (groundHeight > highestGround)
                    {
                        highestGround = groundHeight;
                        highestDryPoint = new Vector3(
                            x,
                            groundHeight + 0.45f,
                            z);
                    }
                }
            }
            return highestDryPoint;
        }

        private static Vector3 FindSelectedLandingSpawn(
            Terrain terrain,
            MissionContext context,
            int difficultyLevel,
            Vector2 requestedPoint)
        {
            int objectiveCount = GameContent.GetDifficulty(
                difficultyLevel).ObjectiveCount;
            if (IsValidLandingPoint(
                requestedPoint,
                context.Faction,
                objectiveCount))
            {
                return GetSurfacePoint(
                    terrain,
                    requestedPoint.x,
                    requestedPoint.y,
                    0.45f);
            }

            System.Random random = new System.Random(
                48151
                + difficultyLevel * 193
                + (int)context.Faction * 733);
            for (int attempt = 0; attempt < 100; attempt++)
            {
                float angle = (float)random.NextDouble()
                    * Mathf.PI * 2f;
                float radius = Mathf.Lerp(
                    1.5f,
                    12f,
                    (float)random.NextDouble());
                Vector2 candidate = requestedPoint
                    + new Vector2(
                        Mathf.Sin(angle),
                        Mathf.Cos(angle)) * radius;
                if (!IsValidLandingPoint(
                    candidate,
                    context.Faction,
                    objectiveCount))
                {
                    continue;
                }

                return GetSurfacePoint(
                    terrain,
                    candidate.x,
                    candidate.y,
                    0.45f);
            }

            return FindValidPlayerSpawn(
                terrain,
                context,
                difficultyLevel);
        }

        private static Vector3 ResolveSpawnWithTerrain(
            Terrain terrain,
            MissionContext context,
            int difficultyLevel,
            Vector3 preferredSpawn)
        {
            int objectiveCount = GameContent.GetDifficulty(
                difficultyLevel).ObjectiveCount;
            Vector3 resolved;
            if (TryBuildSafeTerrainSpawn(
                terrain,
                new Vector2(preferredSpawn.x, preferredSpawn.z),
                context.Faction,
                objectiveCount,
                true,
                out resolved))
            {
                return resolved;
            }

            System.Random random = new System.Random(
                System.Environment.TickCount
                + difficultyLevel * 251
                + (int)context.Faction * 487);
            for (int attempt = 0; attempt < 160; attempt++)
            {
                float angle = (float)random.NextDouble()
                    * Mathf.PI * 2f;
                float radius = Mathf.Lerp(
                    1.5f,
                    attempt < 80 ? 14f : 58f,
                    (float)random.NextDouble());
                Vector2 candidate = new Vector2(
                    preferredSpawn.x,
                    preferredSpawn.z)
                    + new Vector2(
                        Mathf.Sin(angle),
                        Mathf.Cos(angle)) * radius;
                candidate.x = Mathf.Clamp(
                    candidate.x,
                    -MapHalfExtent + 5f,
                    MapHalfExtent - 5f);
                candidate.y = Mathf.Clamp(
                    candidate.y,
                    -MapHalfExtent + 5f,
                    MapHalfExtent - 5f);
                if (TryBuildSafeTerrainSpawn(
                    terrain,
                    candidate,
                    context.Faction,
                    objectiveCount,
                    true,
                    out resolved))
                {
                    return resolved;
                }
            }

            for (float x = -54f; x <= 54f; x += 4f)
            {
                for (float z = -54f; z <= 54f; z += 4f)
                {
                    if (TryBuildSafeTerrainSpawn(
                        terrain,
                        new Vector2(x, z),
                        context.Faction,
                        objectiveCount,
                        true,
                        out resolved))
                    {
                        return resolved;
                    }
                }
            }

            throw new System.InvalidOperationException(
                "No safe player spawn exists on the generated terrain.");
        }

        private static bool TryBuildSafeTerrainSpawn(
            Terrain terrain,
            Vector2 worldPoint,
            MissionFaction faction,
            int objectiveCount,
            bool requireClearNeighborhood,
            out Vector3 spawnPoint)
        {
            spawnPoint = Vector3.zero;
            if (Mathf.Abs(worldPoint.x) > MapHalfExtent - 5f
                || Mathf.Abs(worldPoint.y) > MapHalfExtent - 5f)
            {
                return false;
            }
            Vector3 groundPoint;
            if (!TryGetTerrainPoint(
                terrain,
                worldPoint.x,
                worldPoint.y,
                out groundPoint))
            {
                return false;
            }

            MissionFaction previousFaction = activeTerrainFaction;
            activeTerrainFaction = faction;
            bool valid = GetWaterDepthAtGround(groundPoint) <= 0.05f;
            float maximumDifference = 0f;
            for (int side = 0;
                side < 8 && valid && requireClearNeighborhood;
                side++)
            {
                float angle = side * Mathf.PI * 0.25f;
                Vector3 sampleGround;
                if (!TryGetTerrainPoint(
                    terrain,
                    worldPoint.x + Mathf.Sin(angle) * 1.5f,
                    worldPoint.y + Mathf.Cos(angle) * 1.5f,
                    out sampleGround)
                    || GetWaterDepthAtGround(sampleGround) > 0.08f)
                {
                    valid = false;
                    break;
                }
                maximumDifference = Mathf.Max(
                    maximumDifference,
                    Mathf.Abs(sampleGround.y - groundPoint.y));
            }

            if (valid && maximumDifference > 1.2f)
            {
                valid = false;
            }

            if (valid)
            {
                int count = Mathf.Clamp(
                    objectiveCount,
                    0,
                    ObjectiveCoordinates.Length);
                for (int i = 0; i < count; i++)
                {
                    if (Vector2.Distance(
                        worldPoint,
                        ObjectiveCoordinates[i]) < 10f)
                    {
                        valid = false;
                        break;
                    }
                }
            }

            activeTerrainFaction = previousFaction;
            if (!valid)
            {
                return false;
            }

            spawnPoint = groundPoint + Vector3.up * 0.35f;
            Collider[] obstacles = Physics.OverlapCapsule(
                spawnPoint + Vector3.up * 0.41f,
                spawnPoint + Vector3.up * 1.41f,
                0.41f,
                ~0,
                QueryTriggerInteraction.Ignore);
            foreach (Collider obstacle in obstacles)
            {
                if (obstacle != terrain.GetComponent<TerrainCollider>())
                {
                    return false;
                }
            }
            return true;
        }

        private static bool TryGetTerrainPoint(
            Terrain terrain,
            float x,
            float z,
            out Vector3 point)
        {
            point = Vector3.zero;
            if (terrain == null)
            {
                return false;
            }

            TerrainCollider collider = terrain.GetComponent<TerrainCollider>();
            if (collider == null)
            {
                return false;
            }

            Ray ray = new Ray(
                new Vector3(x, TerrainHeight + 20f, z),
                Vector3.down);
            RaycastHit hit;
            if (!collider.Raycast(ray, out hit, TerrainHeight + 60f))
            {
                return false;
            }

            point = hit.point;
            return true;
        }

        public static bool IsValidLandingPoint(
            Vector2 worldPoint,
            MissionFaction faction,
            int objectiveCount)
        {
            if (Mathf.Abs(worldPoint.x) > MapHalfExtent - 5f
                || Mathf.Abs(worldPoint.y) > MapHalfExtent - 5f)
            {
                return false;
            }

            MissionFaction previousFaction = activeTerrainFaction;
            activeTerrainFaction = faction;
            bool valid = IsDrySpawnArea(
                worldPoint.x,
                worldPoint.y,
                1.6f);
            if (valid)
            {
                float centerHeight = SampleDesignedHeight(
                    worldPoint.x,
                    worldPoint.y);
                float maximumSlope = 0f;
                for (int side = 0; side < 8; side++)
                {
                    float angle = side * Mathf.PI * 0.25f;
                    float sampleX = worldPoint.x
                        + Mathf.Sin(angle) * 2.2f;
                    float sampleZ = worldPoint.y
                        + Mathf.Cos(angle) * 2.2f;
                    maximumSlope = Mathf.Max(
                        maximumSlope,
                        Mathf.Abs(
                            SampleDesignedHeight(sampleX, sampleZ)
                            - centerHeight));
                }
                valid = maximumSlope <= 1.35f;
            }

            if (valid)
            {
                int count = Mathf.Clamp(
                    objectiveCount,
                    0,
                    ObjectiveCoordinates.Length);
                for (int i = 0; i < count; i++)
                {
                    if (Vector2.Distance(
                        worldPoint,
                        ObjectiveCoordinates[i]) < 10f)
                    {
                        valid = false;
                        break;
                    }
                }
            }

            activeTerrainFaction = previousFaction;
            return valid;
        }

        public static Vector2 GetObjectiveCoordinate(int index)
        {
            return ObjectiveCoordinates[
                Mathf.Clamp(index, 0, ObjectiveCoordinates.Length - 1)];
        }

        public static int ObjectiveCoordinateCount
        {
            get { return ObjectiveCoordinates.Length; }
        }

        public static float GetPreviewRiverCenter(
            float z,
            MissionFaction faction)
        {
            MissionFaction previousFaction = activeTerrainFaction;
            activeTerrainFaction = faction;
            float result = RiverCenter(z);
            activeTerrainFaction = previousFaction;
            return result;
        }

        public static Vector2 GetRandomValidLandingPoint(
            MissionFaction faction,
            int objectiveCount,
            int seed)
        {
            System.Random random = new System.Random(seed);
            for (int attempt = 0; attempt < 180; attempt++)
            {
                float angle = (float)random.NextDouble()
                    * Mathf.PI * 2f;
                float radius = Mathf.Lerp(
                    12f,
                    MapHalfExtent - 10f,
                    (float)random.NextDouble());
                Vector2 point = new Vector2(
                    Mathf.Sin(angle) * radius,
                    Mathf.Cos(angle) * radius);
                if (IsValidLandingPoint(
                    point,
                    faction,
                    objectiveCount))
                {
                    return point;
                }
            }
            for (float worldX = -54f; worldX <= 54f; worldX += 4f)
            {
                for (float worldZ = -54f; worldZ <= 54f; worldZ += 4f)
                {
                    Vector2 point = new Vector2(worldX, worldZ);
                    if (IsValidLandingPoint(point, faction, objectiveCount))
                    {
                        return point;
                    }
                }
            }
            throw new System.InvalidOperationException(
                "No valid landing point exists on the deployment map.");
        }

        public static float GetPreviewWaterDepth(Vector2 worldPoint, MissionFaction faction)
        {
            MissionFaction previousFaction = activeTerrainFaction;
            activeTerrainFaction = faction;
            float depth = GetWaterDepth(new Vector3(worldPoint.x, 0f, worldPoint.y));
            activeTerrainFaction = previousFaction;
            return depth;
        }

        public static float GetPreviewSurfaceHeight(Vector2 worldPoint, MissionFaction faction)
        {
            MissionFaction previousFaction = activeTerrainFaction;
            activeTerrainFaction = faction;
            float height = SampleDesignedHeight(worldPoint.x, worldPoint.y);
            activeTerrainFaction = previousFaction;
            return height;
        }

        private static bool IsDrySpawnArea(float x, float z, float radius)
        {
            if (GetWaterDepth(new Vector3(x, 0f, z)) > 0.05f)
            {
                return false;
            }

            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 2f / 8f;
                float sampleX = x + Mathf.Sin(angle) * radius;
                float sampleZ = z + Mathf.Cos(angle) * radius;
                if (GetWaterDepth(new Vector3(sampleX, 0f, sampleZ)) > 0.08f)
                {
                    return false;
                }
            }
            return true;
        }

        public static float GetSurfaceHeight(Terrain terrain, float worldX, float worldZ)
        {
            if (terrain == null)
            {
                return 0f;
            }

            return terrain.SampleHeight(new Vector3(worldX, 0f, worldZ))
                + terrain.transform.position.y;
        }

        public static Vector3 GetSurfacePoint(
            Terrain terrain,
            float worldX,
            float worldZ,
            float offset)
        {
            return new Vector3(
                worldX,
                GetSurfaceHeight(terrain, worldX, worldZ) + offset,
                worldZ);
        }

        public static float GetWaterDepth(Vector3 worldPosition)
        {
            return CalculateWaterDepth(
                worldPosition.x,
                worldPosition.z,
                SampleDesignedHeight(worldPosition.x, worldPosition.z));
        }

        public static float GetWaterSurfaceHeight(Vector3 worldPosition)
        {
            float bed = SampleDesignedHeight(worldPosition.x, worldPosition.z);
            return bed + CalculateWaterDepth(worldPosition.x, worldPosition.z, bed);
        }

        public static float GetWaterDepthAtGround(Vector3 worldPosition)
        {
            return CalculateWaterDepth(
                worldPosition.x,
                worldPosition.z,
                worldPosition.y);
        }

        private static float CalculateWaterDepth(
            float x,
            float z,
            float ground)
        {
            float depth = 0f;

            float riverX = RiverCenter(z);
            float riverDistance = Mathf.Abs(x - riverX);
            float riverSurface = GetRiverWaterLevel(z);
            float riverDepth = riverSurface - ground;
            if (riverDepth > 0f && riverDistance <= GetRiverHalfWidth(z))
            {
                depth = Mathf.Max(depth, riverDepth);
            }

            float dx = (x + 43f) / 19.1f;
            float dz = (z - 38f) / 14f;
            if (dx * dx + dz * dz <= 1f)
            {
                float lakeSurface = GetLakeWaterLevel();
                float lakeDepth = lakeSurface - ground;
                if (lakeDepth > 0f)
                {
                    depth = Mathf.Max(depth, lakeDepth);
                }
            }

            foreach (Vector4 lake in LandscapeLakes)
            {
                float radius = LakeRadius(x, z, lake);
                if (radius < 1f) depth = Mathf.Max(depth, LandscapeLakeLevel(lake) - ground);
            }
            foreach (Vector4 basin in PoolBasins)
            {
                if (GetPoolShape(x, z, basin) > 0.24f)
                {
                    depth = Mathf.Max(depth, GetPoolWaterLevel(basin) - ground);
                }
            }

            return Mathf.Max(0f, depth);
        }

        private static float GetRiverWaterLevel(float z)
        {
            // A continuous longitudinal profile; banks and bed are shaped around it.
            // Sampling each row's minimum bank produced terraces and dry gaps.
            float level = -3.8f + z * 0.008f + Mathf.Sin(z * 0.018f) * 0.12f;
            float lakeRadius = Mathf.Sqrt(Mathf.Pow((RiverCenter(z) + 43f) / 19.1f, 2f)
                + Mathf.Pow((z - 38f) / 14f, 2f));
            float join = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 1.55f, lakeRadius));
            return Mathf.Lerp(level, GetLakeWaterLevel(), join);
        }

        private static float GetRiverHalfWidth(float z)
        {
            return 6.2f + Mathf.Sin(z * 0.042f) * 0.9f
                + Mathf.Sin(z * 0.095f + 1.2f) * 0.35f;
        }

        private static float GetLakeWaterLevel()
        {
            return -3.8f + 38f * 0.008f + Mathf.Sin(38f * 0.018f) * 0.12f;
        }

        public static Terrain BuildTerrainPreview(Transform root, MissionFaction faction)
        {
            ConfigureEnvironment(faction);
            return BuildTerrain(root, faction);
        }

        private static void ConfigureEnvironment(MissionFaction faction)
        {
            bool robots = faction == MissionFaction.Automatons;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = robots
                ? new Color(0.22f, 0.25f, 0.29f)
                : new Color(0.34f, 0.35f, 0.24f);
            RenderSettings.fogDensity = robots ? 0.0045f : 0.0038f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = robots
                ? new Color(0.46f, 0.51f, 0.58f)
                : new Color(0.54f, 0.57f, 0.47f);
            RenderSettings.ambientEquatorColor = robots
                ? new Color(0.25f, 0.28f, 0.32f)
                : new Color(0.29f, 0.32f, 0.24f);
            RenderSettings.ambientGroundColor = robots
                ? new Color(0.075f, 0.08f, 0.09f)
                : new Color(0.075f, 0.08f, 0.055f);

            Light[] oldLights = Object.FindObjectsOfType<Light>();
            for (int i = 0; i < oldLights.Length; i++)
            {
                if (oldLights[i].gameObject.name == "Mission Sun")
                {
                    oldLights[i].gameObject.SetActive(false);
                    Object.Destroy(oldLights[i].gameObject);
                }
            }

            GameObject sunObject = new GameObject("Mission Sun");
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = robots
                ? new Color(0.72f, 0.82f, 0.95f)
                : new Color(0.94f, 0.84f, 0.64f);
            sun.intensity = robots ? 1.18f : 1.4f;
            sun.shadows = LightShadows.Soft;
            sun.shadowBias=.45f;sun.shadowNormalBias=.65f;
            sunObject.transform.rotation = robots
                ? Quaternion.Euler(54f, 148f, 0f)
                : Quaternion.Euler(48f, -34f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.skybox = GetProceduralSky(robots);
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_SunDirection"))
                RenderSettings.skybox.SetVector("_SunDirection", -sun.transform.forward);
            BuildPostProcessingVolume(sunObject.transform,robots);
        }

        private static void BuildPostProcessingVolume(Transform parent,bool robots)
        {
            GameObject volumeObject = new GameObject("Mission Post Processing");
            volumeObject.transform.SetParent(parent, false);
            volumeObject.AddComponent<MissionAtmosphere>().Initialize(robots);
        }

        private static Material GetProceduralSky(bool robots)
        {
            Material cached = robots ? cachedAutomatonSky : cachedTerminidSky;
            if (cached != null)
            {
                return cached;
            }

            Shader shader = Shader.Find("MiniHelldivers/BattlefieldSky");
            if (shader == null)
            {
                return null;
            }

            Material sky = new Material(shader);
            sky.name = robots ? "Automaton Sky" : "Terminid Sky";
            sky.SetColor("_Zenith", robots ? new Color(.16f,.23f,.31f) : new Color(.26f,.34f,.29f));
            sky.SetColor("_Horizon", robots ? new Color(.34f,.29f,.29f) : new Color(.52f,.49f,.31f));
            sky.SetColor("_Ground", RenderSettings.fogColor);
            sky.SetColor("_CloudLight", robots ? new Color(.43f,.46f,.5f) : new Color(.67f,.64f,.43f));
            sky.SetColor("_CloudShadow", robots ? new Color(.13f,.17f,.23f) : new Color(.24f,.29f,.24f));
            sky.SetColor("_SunColor", robots ? new Color(.95f,.45f,.29f) : new Color(1f,.88f,.59f));
            sky.SetFloat("_Coverage", robots ? .84f : .67f);
            sky.SetVector("_Wind", robots ? new Vector4(.005f,-.002f,0,0) : new Vector4(.003f,.0013f,0,0));
            sky.SetFloat("_Exposure", robots ? .93f : 1.05f);

            if (robots)
            {
                cachedAutomatonSky = sky;
            }
            else
            {
                cachedTerminidSky = sky;
            }
            return sky;
        }

        private static Terrain BuildTerrain(Transform root, MissionFaction faction)
        {
            var context = new MissionContext();
            foreach (object step in BuildTerrainSteps(root, faction, context)) { }
            return context.Terrain;
        }

        private static IEnumerable<object> BuildTerrainSteps(Transform root, MissionFaction faction,
            MissionContext context, Action<float, string> progress = null)
        {
            activeTerrainFaction = faction;
            foreach (object step in BattlefieldRegions.PrepareSteps(faction)) yield return step;
            progress?.Invoke(.16f, "生成地形");
            bool robots = faction == MissionFaction.Automatons;
            Color groundColor = robots ? AutomatonGround : TerminidGround;
            Material groundMaterial = CreateGroundMaterial(
                robots ? "automaton_ground_surface" : "terminid_ground_surface",
                robots ? new Color(0.23f, 0.25f, 0.27f) : new Color(0.25f, 0.26f, 0.19f),
                robots ? 0.08f : 0f,
                robots ? 0.2f : 0.12f);

            TerrainData terrainData = new TerrainData();
            EnvironmentMeshOwner owner = root.gameObject.GetComponent<EnvironmentMeshOwner>()
                ?? root.gameObject.AddComponent<EnvironmentMeshOwner>();
            owner.Own(terrainData);
            terrainData.heightmapResolution = TerrainResolution;
            terrainData.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);
            float[,] heights = new float[TerrainResolution, TerrainResolution];

            for (int z = 0; z < TerrainResolution; z++)
            {
                if (z % 8 == 0)
                {
                    progress?.Invoke(.16f + .16f * z / TerrainResolution, "生成地形");
                    yield return null;
                }
                float worldZ = Mathf.Lerp(-TerrainSize * 0.5f, TerrainSize * 0.5f, z / (TerrainResolution - 1f));
                for (int x = 0; x < TerrainResolution; x++)
                {
                    float worldX = Mathf.Lerp(-TerrainSize * 0.5f, TerrainSize * 0.5f, x / (TerrainResolution - 1f));
                    float desiredHeight = SampleDesignedHeight(worldX, worldZ);
                    heights[z, x] = Mathf.Clamp01((desiredHeight - TerrainBottom) / TerrainHeight);
                }
            }

            yield return null;
            terrainData.SetHeights(0, 0, heights);
            yield return null;

            GameObject terrainObject = Terrain.CreateTerrainGameObject(terrainData);
            terrainObject.name = robots ? "Automaton Highlands" : "Terminid Basin";
            terrainObject.transform.SetParent(root, false);
            terrainObject.transform.position = new Vector3(
                -TerrainSize * 0.5f,
                TerrainBottom,
                -TerrainSize * 0.5f);
            Terrain terrain = terrainObject.GetComponent<Terrain>();
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 4f;
            terrain.basemapDistance = 95f;
            terrain.drawHeightmap = false;
            terrain.drawTreesAndFoliage = false;
            context.Terrain = terrain;
            progress?.Invoke(.33f, "构建地表");
            foreach (object step in BuildVisibleTerrainMeshSteps(root, groundMaterial, robots, heights, owner)) yield return step;
            yield return null;

            Material barrierMaterial = RuntimeAssets.GetMaterial(
                robots ? "automaton_barrier" : "organic_barrier",
                robots ? new Color(0.18f, 0.2f, 0.21f) : new Color(0.13f, 0.145f, 0.118f),
                robots ? 0.55f : 0.05f,
                robots ? 0.36f : 0.2f);
            AddBoundaryWalls(root, terrain, barrierMaterial);
            EnvironmentArt.BuildBoundaryCliffs(root, terrain);
            BuildOuterGround(root, groundMaterial);
            BuildDistantBackdrop(root, barrierMaterial);
            progress?.Invoke(.43f, "生成河流与湖泊");
            foreach (object step in BuildWaterBodiesSteps(root, terrain)) yield return step;
            yield return null;
            progress?.Invoke(.67f, "布置地形与障碍物");

            if (robots)
            {
                foreach (object step in BuildAutomatonTerrainSteps(root, terrain)) yield return step;
            }
            else
            {
                foreach (object step in BuildTerminidTerrainSteps(root, terrain)) yield return step;
            }

            progress?.Invoke(.76f, "种植树林");
            foreach (object step in EnvironmentArt.BuildWoodlandsSteps(root, terrain, robots)) yield return step;
            foreach (object step in ForestFloorDetails.BuildSteps(root,terrain,robots)) yield return step;
            yield return null;
        }

        private static IEnumerable<object> BuildVisibleTerrainMeshSteps(
            Transform root,
            Material material,
            bool robots, float[,] heights, EnvironmentMeshOwner owner)
        {
            const int resolution = TerrainResolution;
            Vector3[] vertices = new Vector3[resolution * resolution];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[(resolution - 1) * (resolution - 1) * 6];

            for (int z = 0; z < resolution; z++)
            {
                if (z % 16 == 0) yield return null;
                float v = z / (resolution - 1f);
                float worldZ = Mathf.Lerp(-TerrainSize * 0.5f, TerrainSize * 0.5f, v);
                for (int x = 0; x < resolution; x++)
                {
                    float u = x / (resolution - 1f);
                    float worldX = Mathf.Lerp(-TerrainSize * 0.5f, TerrainSize * 0.5f, u);
                    int index = z * resolution + x;
                    vertices[index] = new Vector3(
                        worldX,
                        heights[z, x] * TerrainHeight + TerrainBottom,
                        worldZ);
                    uv[index] = new Vector2(worldX / 7.5f, worldZ / 7.5f);
                }
            }

            int triangleIndex = 0;
            for (int z = 0; z < resolution - 1; z++)
            {
                for (int x = 0; x < resolution - 1; x++)
                {
                    int i = z * resolution + x;
                    triangles[triangleIndex++] = i;
                    triangles[triangleIndex++] = i + resolution;
                    triangles[triangleIndex++] = i + 1;
                    triangles[triangleIndex++] = i + 1;
                    triangles[triangleIndex++] = i + resolution;
                    triangles[triangleIndex++] = i + resolution + 1;
                }
            }

            yield return null;
#if UNITY_EDITOR
            Mesh mesh = new Mesh();
            owner.Own(mesh);
            mesh.name = robots ? "Automaton Terrain Mesh" : "Terminid Terrain Mesh";
            mesh.indexFormat = vertices.Length > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
#endif
            yield return null;
            // The shared heightfield has planar X/Z UVs. Accumulate its triangle
            // normals in small batches instead of a long native tangent rebuild.
            Vector3[] normals = new Vector3[vertices.Length];
            Vector4[] tangents = new Vector4[vertices.Length];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                if (i % 12288 == 0) yield return null;
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                Vector3 normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                normals[a] += normal; normals[b] += normal; normals[c] += normal;
            }
            for (int i = 0; i < normals.Length; i++)
            {
                if (i % 4096 == 0) yield return null;
                normals[i].Normalize();
                Vector3 tangent = new Vector3(normals[i].y, -normals[i].x, 0f).normalized;
                tangents[i] = new Vector4(tangent.x, tangent.y, tangent.z, -1f);
            }
#if UNITY_EDITOR
            mesh.normals = normals; mesh.tangents = tangents;
#endif

            Color[] groundColors = new Color[vertices.Length];
            var regionalSurface = new List<Vector4>(vertices.Length);
            for (int i = 0; i < vertices.Length; i++)
            {
                if (i % 4096 == 0) yield return null;
                Vector3 point = vertices[i];
                float distanceToBank = Mathf.Abs(point.x - RiverCenter(point.z)) - GetRiverHalfWidth(point.z);
                float wet = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.3f, 5.8f, distanceToBank));
                float lakeRadius = Mathf.Sqrt(Mathf.Pow((point.x + 43f) / 19.1f, 2f)
                    + Mathf.Pow((point.z - 38f) / 14f, 2f));
                wet = Mathf.Max(wet, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.98f, 1.12f, lakeRadius)));
                wet = Mathf.Max(wet, ShoreMoisture(point.x, point.z));
                if (CalculateWaterDepth(point.x, point.z, point.y) > 0f) wet = 1f;
                BattlefieldRegions.SurfaceSample region = BattlefieldRegions.Sample(
                    robots ? MissionFaction.Automatons : MissionFaction.Terminids, point.x, point.z);
                groundColors[i] = new Color(Mathf.Max(EnvironmentArt.WoodlandCover(point.x, point.z), region.Woodland), wet,
                    Mathf.PerlinNoise(point.x * 0.19f + 57f, point.z * 0.19f + 13f),
                    BattlefieldRouteArt.Disturbance(point.x, point.z, robots));
                regionalSurface.Add(new Vector4(region.Tint.r, region.Tint.g, region.Tint.b, region.Rock));
            }
#if UNITY_EDITOR
            mesh.colors = groundColors;
            mesh.SetUVs(1, regionalSurface);
#endif

            GameObject surface = new GameObject(
                robots ? "Automaton Ground Surface" : "Terminid Ground Surface");
            surface.transform.SetParent(root, false);
#if UNITY_EDITOR
            MeshFilter filter = surface.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            // Keep the readable source mesh for terrain-ground alignment and
            // existing validators. Only small independent bounds now render.
            renderer.enabled = false;
#endif
            surface.isStatic = true;
            foreach (object step in GroundSurfacePartition.BuildSteps(surface.transform, material, owner,
                resolution, vertices, normals, tangents, uv, groundColors, regionalSurface)) yield return step;
        }

        private static Material CreateGroundMaterial(
            string name,
            Color baseColor,
            float metallic,
            float smoothness)
        {
            Material authored = name.Contains("ground_surface") ? EnvironmentArt.Surface(name.StartsWith("automaton") ? "TerrainAutomaton" : "TerrainTerminid")
                : name.Contains("rock_surface") ? EnvironmentArt.Surface("Rock") : null;
            if (authored != null) return authored;
            if (GroundMaterials.TryGetValue(name, out Material cached) && cached != null) return cached;
            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            texture.name = name + " Texture";
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 4;
            int textureSeed = name.GetHashCode();
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float macro = TileableValueNoise(
                        x,
                        y,
                        size,
                        4,
                        textureSeed);
                    float meso = TileableValueNoise(
                        x,
                        y,
                        size,
                        9,
                        textureSeed + 73);
                    float micro = TileableValueNoise(
                        x,
                        y,
                        size,
                        24,
                        textureSeed + 151);
                    float grain = NoiseHash(x, y, textureSeed + 307);
                    float variation = 0.68f
                        + macro * 0.24f
                        + meso * 0.16f
                        + micro * 0.08f
                        + grain * 0.07f;
                    float warmShift = (macro - 0.5f) * 0.06f;
                    Color pixel = new Color(
                        baseColor.r * (variation + warmShift),
                        baseColor.g * variation,
                        baseColor.b * (variation - warmShift * 0.5f),
                        1f);
                    pixels[y * size + x] = pixel;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            Texture2D normalTexture = CreateGroundNormalTexture(
                name + " Normal",
                textureSeed + 419);

            Shader shader = Shader.Find(name.Contains("ground_surface")
                ? "MiniHelldivers/NaturalGround" : "Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            }
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            Material material = new Material(shader);
            material.name = name;
            material.mainTexture = texture;
            material.mainTextureScale = new Vector2(1f, 1f);
            material.color = Color.white;
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", new Color(1.02f, 1.02f, 0.98f));
            }
            if (material.HasProperty("_RockColor"))
            {
                material.SetColor("_RockColor", new Color(0.86f, 0.88f, 0.87f));
                material.SetColor("_WetColor", new Color(0.55f, 0.65f, 0.57f));
            }
            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", texture);
                material.SetTextureScale("_BaseMap", new Vector2(1f, 1f));
            }
            if (material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", normalTexture);
                material.SetFloat("_BumpScale", 0.62f);
            }
            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", metallic);
            }
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", smoothness);
            }
            else if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", smoothness);
            }
            GroundMaterials[name] = material;
            return material;
        }

        private static Texture2D CreateGroundNormalTexture(
            string textureName,
            int seed)
        {
            const int size = 128;
            Texture2D texture = new Texture2D(
                size,
                size,
                TextureFormat.RGBA32,
                true,
                true);
            texture.name = textureName;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 4;
            texture.mipMapBias = 0.12f;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float height = SurfaceDetailHeight(x, y, size, seed);
                    float heightX = SurfaceDetailHeight(
                        (x + 1) % size,
                        y,
                        size,
                        seed);
                    float heightY = SurfaceDetailHeight(
                        x,
                        (y + 1) % size,
                        size,
                        seed);
                    Vector3 normal = new Vector3(
                        -(heightX - height) * 10f,
                        -(heightY - height) * 10f,
                        1f).normalized;
                    pixels[y * size + x] = new Color(
                            normal.x * 0.5f + 0.5f,
                            normal.y * 0.5f + 0.5f,
                            normal.z * 0.5f + 0.5f,
                            1f);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return texture;
        }

        private static float SurfaceDetailHeight(
            int x,
            int y,
            int size,
            int seed)
        {
            float height = 0f;
            float amplitude = 0.72f;
            int period = 6;
            for (int octave = 0; octave < 4; octave++)
            {
                height += TileableValueNoise(
                    x,
                    y,
                    size,
                    period,
                    seed + octave * 53) * amplitude;
                amplitude *= 0.5f;
                period *= 2;
            }
            return height;
        }

        private static float SampleDesignedHeight(float x, float z)
        {
            float height = SampleBaseHeight(x, z) + LandscapeHillRise(x, z);
            float riverDistance = Mathf.Abs(x - RiverCenter(z));
            float width = GetRiverHalfWidth(z);
            float radius = riverDistance / width;
            float ford = GetFordRise(RiverCenter(z), z);
            float centerDepth = Mathf.Lerp(2.45f, 0.48f, Mathf.Clamp01(ford / 1.02f));
            centerDepth += (Mathf.PerlinNoise(z * 0.055f + 71f, 29f) - 0.5f) * 0.22f
                * (1f - Mathf.Clamp01(ford));
            float bed = GetRiverWaterLevel(z)
                - centerDepth * (1f - Mathf.Min(radius * radius, 1f))
                + Mathf.Max(0f, riverDistance - width) * 0.24f;
            float riverBlend = 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(width + 3f, width + 11f, riverDistance));
            height = Mathf.Lerp(height, bed, riverBlend);

            float lakeX = (x + 43f) / 19.1f;
            float lakeZ = (z - 38f) / 14f;
            float lakeRadius = Mathf.Sqrt(lakeX * lakeX + lakeZ * lakeZ);
            float lakeBlend = 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(1.04f, 1.38f, lakeRadius));
            float lakeBed = GetLakeWaterLevel() - 2.7f * Mathf.Max(0f, 1f - lakeRadius * lakeRadius)
                + Mathf.Max(0f, lakeRadius - 1f) * 4f;
            float lakeHeight = Mathf.Lerp(height, lakeBed, lakeBlend);
            height = riverDistance <= width + 1f ? Mathf.Min(height, lakeHeight) : lakeHeight;

            foreach (Vector4 lake in LandscapeLakes)
            {
                float lakeNormalizedRadius = LakeRadius(x, z, lake);
                if (lakeNormalizedRadius > 1.4f) continue;
                float blend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.02f, 1.4f, lakeNormalizedRadius));
                float lakeBottom = LandscapeLakeLevel(lake) - 3.4f * Mathf.Max(0f, 1f - lakeNormalizedRadius * lakeNormalizedRadius)
                    + Mathf.Max(0f, lakeNormalizedRadius - 1f) * 4f;
                height = Mathf.Lerp(height, lakeBottom, blend);
            }
            foreach (Vector4 basin in PoolBasins)
            {
                float shape = GetPoolShape(x, z, basin);
                if (shape <= 0.08f)
                {
                    continue;
                }
                float depth = basin.w * Mathf.SmoothStep(
                    0f, 1f, Mathf.InverseLerp(0.32f, 1.15f, shape));
                float rim = 0.1f * (1f - Mathf.SmoothStep(
                    0f, 1f, Mathf.InverseLerp(0.25f, 0.4f, shape)));
                float poolBed = GetPoolWaterLevel(basin) + rim - depth;
                float blend = Mathf.SmoothStep(
                    0f, 1f, Mathf.InverseLerp(0.08f, 0.2f, shape));
                height = Mathf.Lerp(height, poolBed, blend);
            }
            return Mathf.Clamp(height, TerrainBottom + 0.25f, 25f);
        }

        private static float LakeRadius(float x, float z, Vector4 lake)
        {
            float u = (x - lake.x) / lake.z, v = (z - lake.y) / lake.w;
            float angle = Mathf.Atan2(v, u), seed = lake.x * .013f + lake.y * .017f;
            float shoreline = 1f + .07f * Mathf.Sin(angle * 3f + seed)
                + .045f * Mathf.Sin(angle * 5f - seed * 1.7f);
            return Mathf.Sqrt(u * u + v * v) / shoreline;
        }

        internal static float EastRiverBank(float z) => RiverCenter(z) + GetRiverHalfWidth(z);

        internal static float ShoreMoisture(float x, float z)
        {
            float bank = Mathf.Abs(x - RiverCenter(z)) - GetRiverHalfWidth(z);
            float wet = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 2.8f, bank));
            float crater = Mathf.Sqrt(Mathf.Pow((x + 43f) / 19.1f, 2f) + Mathf.Pow((z - 38f) / 14f, 2f));
            wet = Mathf.Max(wet, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 1.18f, crater)));
            foreach (Vector4 lake in LandscapeLakes)
            {
                float radius = LakeRadius(x, z, lake);
                wet = Mathf.Max(wet, 1f - Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(1f, 1f + 2.8f / Mathf.Min(lake.z, lake.w), radius)));
            }
            foreach (Vector4 basin in PoolBasins)
                wet = Mathf.Max(wet, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.13f, .25f, GetPoolShape(x, z, basin))));
            return wet;
        }

        private static float LandscapeLakeLevel(Vector4 lake)
        {
            return SampleBaseHeight(lake.x, lake.y) - 0.35f;
        }

        internal static float LandscapeHillRise(float x, float z)
        {
            float height = ForestLandscape.ValleyRidgeRise(x,z);
            for (int i = 0; i < LandscapeHills.Length; i++)
            {
                Vector4 hill = LandscapeHills[i];
                float dx = x - hill.x, dz = z - hill.y;
                if (dx*dx + dz*dz > hill.z*hill.z*9f) continue;
                // Warped, elongated ridges and a shoulder break up the round dome.
                // The broad envelope keeps traversable slopes smooth and continuous.
                float angle = i * 1.37f;
                float u = (dx*Mathf.Cos(angle) + dz*Mathf.Sin(angle))/hill.z;
                float v = (-dx*Mathf.Sin(angle) + dz*Mathf.Cos(angle))/hill.z;
                u += Mathf.Sin(v*2.1f + i)*.12f;
                float main = Mathf.Exp(-(u*u*.72f + v*v*1.65f)/.55f);
                float shoulder = Mathf.Exp(-((u-.53f)*(u-.53f)*1.8f + (v+.18f)*(v+.18f)*2.4f)/.55f)*.24f;
                float erosion = Mathf.PerlinNoise(x*.033f + i*17f + 90f,z*.033f + i*11f + 47f);
                height += hill.w*(main + shoulder)*(.89f + erosion*.22f);
            }
            float protection = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 55f, Mathf.Abs(x - RiverCenter(z))));
            foreach (Vector2 site in ObjectiveCoordinates)
                protection *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(16f, 32f, Vector2.Distance(site, new Vector2(x, z))));
            return height * protection;
        }

        private static float GetPoolShape(float x, float z, Vector4 basin)
        {
            float localX = (x - basin.x) / basin.z;
            float localZ = (z - basin.y) / basin.z;
            if (Mathf.Abs(localX) > 1.9f || Mathf.Abs(localZ) > 1.4f)
            {
                return 0f;
            }
            float main = Mathf.Exp(-(localX * localX
                + localZ * localZ * 1.7f) * 2.3f);
            float lobe = 0.85f * Mathf.Exp(-(
                Mathf.Pow(localX - 0.62f, 2f) * 4.5f
                + Mathf.Pow(localZ - 0.3f, 2f) * 6f));
            float satellite = 0.64f * Mathf.Exp(-(
                Mathf.Pow(localX + 1.05f, 2f) * 22f
                + Mathf.Pow(localZ + 0.42f, 2f) * 28f));
            float noise = (Mathf.PerlinNoise(x * 0.42f + 13f,
                z * 0.42f + 37f) - 0.5f) * 0.13f;
            return main + lobe + satellite + noise * Mathf.Clamp01(main + lobe + satellite);
        }

        private static float GetPoolWaterLevel(Vector4 basin)
        {
            return SampleBaseHeight(basin.x, basin.y) - 0.18f;
        }

        private static float SampleBaseHeight(float x, float z)
        {
            return activeTerrainFaction == MissionFaction.Automatons
                ? SampleAutomatonHeight(x, z)
                : SampleTerminidHeight(x, z);
        }

        private static float GetFordRise(float x, float z)
        {
            float riverDistance = Mathf.Abs(x - RiverCenter(z));
            if (activeTerrainFaction == MissionFaction.Automatons)
            {
                float fordA = Mathf.Exp(
                    -Mathf.Pow(z + 18f, 2f) / 10f);
                float fordB = Mathf.Exp(
                    -Mathf.Pow(z - 28f, 2f) / 12f);
                float width = Mathf.Exp(
                    -(riverDistance * riverDistance) / 34f);
                return (fordA + fordB) * width * 1.02f;
            }

            float ford1 = Mathf.Exp(
                -Mathf.Pow(z + 34f, 2f) / 9f);
            float ford2 = Mathf.Exp(
                -Mathf.Pow(z - 8f, 2f) / 11f);
            float ford3 = Mathf.Exp(
                -Mathf.Pow(z - 47f, 2f) / 12f);
            float fordWidth = Mathf.Exp(
                -(riverDistance * riverDistance) / 30f);
            return (ford1 + ford2 + ford3) * fordWidth * 1.05f;
        }

        private static float SampleTerminidHeight(float x, float z)
        {
            float broad = Mathf.PerlinNoise((x + 170f) * 0.015f, (z + 220f) * 0.013f) * 8.2f - 3.6f;
            float ridgeNoise = Mathf.Abs(Mathf.PerlinNoise(
                (x - 310f) * 0.024f,
                (z + 260f) * 0.024f) - 0.5f) * 2f;
            // Unity PerlinNoise can slightly exceed [0,1]. A fractional power
            // of a negative ridge factor made some arbitrary ground samples NaN.
            float ridges = Mathf.Pow(Mathf.Clamp01(1f - ridgeNoise), 2.35f) * 11.5f;
            float cliffMask = Mathf.Clamp01(
                Mathf.PerlinNoise((x + 430f) * 0.009f, (z - 520f) * 0.009f) * 1.55f - 0.45f);
            float cliffs = ridges * cliffMask;

            float riverCenter = RiverCenter(z);
            float riverDistance = Mathf.Abs(x - riverCenter);
            float river = -5.8f * Mathf.Exp(
                -(riverDistance * riverDistance) / 190f);
            float riverValley = -2.0f * Mathf.Exp(
                -(riverDistance * riverDistance) / 850f);
            float riverBank = 0.45f * Mathf.Exp(
                -(Mathf.Pow(riverDistance - 8f, 2f)) / 65f);

            float lakeX = x + 43f;
            float lakeZ = z - 38f;
            float lake = -8.5f * Mathf.Exp(
                -((lakeX * lakeX) / 420f + (lakeZ * lakeZ) / 230f));

            float gullyA = -5.2f * Mathf.Exp(
                -(Mathf.Pow(x - (24f + Mathf.Sin(z * 0.08f) * 11f), 2f)) / 76f);
            float gullyB = -4.4f * Mathf.Exp(
                -(Mathf.Pow(x + 17f - Mathf.Sin(z * 0.11f) * 8f, 2f)) / 92f);
            float basin = -4.6f * Mathf.Exp(
                -((x - 19f) * (x - 19f) + (z - 11f) * (z - 11f)) / 310f);
            float saddle = 3.8f * Mathf.Exp(
                -((x + 37f) * (x + 37f) + (z + 42f) * (z + 42f)) / 340f);

            float height = broad * 0.58f
                + cliffs
                + river
                + riverValley
                + riverBank
                + lake
                + gullyA
                + gullyB
                + basin
                + saddle
                + GetFordRise(x, z);
            float distanceFromLanding = Mathf.Sqrt(x * x + (z + 5f) * (z + 5f));
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11f, 28f, distanceFromLanding));
            height = Mathf.Lerp(0f, height, blend);

            return Mathf.Clamp(height, -8f, 15f);
        }

        private static float SampleAutomatonHeight(float x, float z)
        {
            float broadNoise = Mathf.PerlinNoise(
                (x - 710f) * 0.018f,
                (z + 560f) * 0.016f);
            float broad = broadNoise * 7.6f - 3.7f;

            float ridgeNoise = Mathf.Abs(Mathf.PerlinNoise(
                (x + 390f) * 0.027f,
                (z - 680f) * 0.023f) - 0.5f) * 2f;
            float ridges = Mathf.Pow(Mathf.Clamp01(1f - ridgeNoise), 2.85f) * 9.2f;
            float rockMask = Mathf.Clamp01(
                Mathf.PerlinNoise(
                    (x - 830f) * 0.011f,
                    (z + 740f) * 0.012f) * 1.45f - 0.3f);
            float rockPlateaus = ridges * rockMask;

            float rawTerrace = Mathf.PerlinNoise(
                (x + 940f) * 0.014f,
                (z - 810f) * 0.014f);
            float terrace = rawTerrace;
            float industrialShelf = (terrace - 0.48f) * 4.7f;
            float fault = -3.9f * Mathf.Exp(
                -Mathf.Pow(
                    x + 18f - Mathf.Sin(z * 0.065f) * 7f,
                    2f) / 115f);
            float basin = -3.1f * Mathf.Exp(
                -((x - 24f) * (x - 24f)
                    + (z + 17f) * (z + 17f)) / 470f);

            float riverCenter = RiverCenter(z);
            float riverDistance = Mathf.Abs(x - riverCenter);
            float river = -5.5f * Mathf.Exp(
                -(riverDistance * riverDistance) / 240f);
            float riverValley = -2.1f * Mathf.Exp(
                -(riverDistance * riverDistance) / 940f);
            float riverBank = 0.38f * Mathf.Exp(
                -Mathf.Pow(riverDistance - 9f, 2f) / 72f);

            float lakeX = x + 43f;
            float lakeZ = z - 38f;
            float lake = -8.5f * Mathf.Exp(
                -((lakeX * lakeX) / 420f + (lakeZ * lakeZ) / 230f));

            float height = broad
                + rockPlateaus
                + industrialShelf
                + fault
                + basin
                + river
                + riverValley
                + riverBank
                + lake
                + GetFordRise(x, z);
            float distanceFromLanding = Mathf.Sqrt(
                x * x + (z + 5f) * (z + 5f));
            float blend = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.InverseLerp(12f, 30f, distanceFromLanding));
            height = Mathf.Lerp(-0.35f, height, blend);
            return Mathf.Clamp(height, -8f, 15f);
        }

        private static float RiverCenter(float z)
        {
            if (activeTerrainFaction == MissionFaction.Automatons)
            {
                return 9f
                    + Mathf.Sin((z - 14f) * 0.021f) * 7f
                    + Mathf.Sin((z + 31f) * 0.043f) * 2f
                    - z * 0.035f;
            }

            return Mathf.Sin((z + 18f) * 0.026f) * 16f
                + Mathf.Sin((z - 40f) * 0.061f) * 3.2f - 8f;
        }

        private static void AddBoundaryWalls(Transform root, Terrain terrain, Material material)
        {
            float half = TerrainSize * 0.5f - 1f;
            AddWall(
                root,
                new Vector3(0f, 5.5f, half),
                new Vector3(TerrainSize + 8f, 11f, 4f),
                material);
            AddWall(
                root,
                new Vector3(0f, 5.5f, -half),
                new Vector3(TerrainSize + 8f, 11f, 4f),
                material);
            AddWall(
                root,
                new Vector3(half, 5.5f, 0f),
                new Vector3(4f, 11f, TerrainSize + 8f),
                material);
            AddWall(
                root,
                new Vector3(-half, 5.5f, 0f),
                new Vector3(4f, 11f, TerrainSize + 8f),
                material);
        }

        private static void BuildOuterGround(Transform root, Material material)
        {
            GameObject outerGround = RuntimeAssets.ScenePrimitive(
                "Outer Ground",
                PrimitiveType.Plane,
                root,
                new Vector3(0f, TerrainBottom + 0.35f, 0f),
                new Vector3((TerrainSize + 160f) / 10f, 1f, (TerrainSize + 160f) / 10f),
                material);
            Collider collider = outerGround.GetComponent<Collider>();
            if (collider != null)
            {
                Object.Destroy(collider);
            }
        }

        private static void BuildDistantBackdrop(
            Transform root,
            Material material)
        {
            BuildBackdropRing(
                root,
                material,
                TerrainSize * 0.5f + 12f,
                68,
                28f,
                32f,
                4101);
            BuildBackdropRing(
                root,
                material,
                TerrainSize * 0.5f + 55f,
                84,
                49f,
                49f,
                7307);
        }

        private static void BuildBackdropRing(
            Transform root,
            Material material,
            float radius,
            int count,
            float maximumHeight,
            float maximumWidth,
            int seed)
        {
            EnvironmentArt.BuildMountainRing(root, radius, count, maximumHeight, maximumWidth, seed);
        }

        private static IEnumerable<object> BuildWaterBodiesSteps(Transform root, Terrain terrain)
        {
            var bed = new TerrainTriangleSampler(terrain);
            Material lakeWater = CreateWaterMaterial(false);
            Material riverWater = CreateWaterMaterial(true);
            foreach (object step in BuildWetSurfaceSteps("Continuous River", root, riverWater, bed,
                new Rect(-40f, -MapHalfExtent, 76f, MapHalfExtent * 2f), 0.4f, -1)) yield return step;
            foreach (object step in BuildWetSurfaceSteps("Crater Lake", root, lakeWater, bed,
                new Rect(-62.1f, 24f, 38.2f, 28f), 0.4f, -2)) yield return step;
            for (int basinIndex = 0; basinIndex < PoolBasins.Length; basinIndex++)
            {
                Vector4 basin = PoolBasins[basinIndex];
                foreach (object step in BuildWetSurfaceSteps("Natural Pool " + basinIndex, root, lakeWater, bed,
                    new Rect(basin.x - basin.z * 1.9f,
                        basin.y - basin.z * 1.4f,
                        basin.z * 3.8f, basin.z * 2.8f),
                    0.4f, basinIndex)) yield return step;
            }
            for (int lakeIndex = 0; lakeIndex < LandscapeLakes.Length; lakeIndex++)
            {
                Vector4 lake = LandscapeLakes[lakeIndex];
                foreach (object step in BuildWetSurfaceSteps("Landscape Lake " + lakeIndex, root, lakeWater, bed,
                    new Rect(lake.x - lake.z * 1.14f, lake.y - lake.w * 1.14f, lake.z * 2.28f, lake.w * 2.28f), 0.6f, -3 - lakeIndex)) yield return step;
            }
            BuildWaterReflectionProbe(root);
            WaterInteraction interaction = root.GetComponent<WaterInteraction>();
            if (interaction == null)
            {
                interaction = root.gameObject.AddComponent<WaterInteraction>();
            }
            interaction.Initialize(root);
        }

        private static IEnumerable<object> BuildWetSurfaceSteps(
            string name,
            Transform root,
            Material material,
            TerrainTriangleSampler bed,
            Rect area,
            float spacing,
            int basinIndex)
        {
            int columns = Mathf.CeilToInt(area.width / spacing);
            int rows = Mathf.CeilToInt(area.height / spacing);
            int stride = columns + 1;
            int sampleCount = stride * (rows + 1);
            List<Vector3> vertices = new List<Vector3>(sampleCount);
            List<Vector2> uv = new List<Vector2>(sampleCount);
            List<Color> colors = new List<Color>(sampleCount);
            List<int> triangles = new List<int>();
            int[] polygon = new int[4];
            Vector4 extraLake = basinIndex <= -3 ? LandscapeLakes[-basinIndex - 3] : Vector4.zero;
            float lakeLevel = basinIndex <= -3 ? LandscapeLakeLevel(extraLake) : GetLakeWaterLevel();
            float poolLevel = basinIndex >= 0
                ? GetPoolWaterLevel(PoolBasins[basinIndex]) : 0f;

            for (int row = 0; row <= rows; row++)
            {
                if (row % 8 == 0) yield return null;
                float worldZ = Mathf.Lerp(area.yMin, area.yMax, row / (float)rows);
                float riverLevel = basinIndex == -1 ? GetRiverWaterLevel(worldZ) : 0f;
                for (int column = 0; column <= columns; column++)
                {
                    float worldX = Mathf.Lerp(area.xMin, area.xMax, column / (float)columns);
                    float ground = bed.Height(worldX, worldZ);
                    float level = basinIndex == -1 ? riverLevel
                        : basinIndex <= -2 ? lakeLevel : poolLevel;
                    float depth = level - ground;
                    float lakeX = (worldX + 43f) / 19.1f;
                    float lakeZ = (worldZ - 38f) / 14f;
                    float lakeMask = Mathf.Min(lakeLevel - ground,
                        (1f - Mathf.Sqrt(lakeX * lakeX + lakeZ * lakeZ)) * 14f);
                    float mask = depth;
                    if (basinIndex == -1)
                    {
                        mask = Mathf.Min(Mathf.Min(mask, -lakeMask),
                            GetRiverHalfWidth(worldZ) - Mathf.Abs(worldX - RiverCenter(worldZ)));
                    }
                    else if (basinIndex == -2)
                    {
                        mask = lakeMask;
                    }
                    else if (basinIndex <= -3)
                    {
                        mask = Mathf.Min(depth, (1f - LakeRadius(worldX, worldZ, extraLake)) * extraLake.w);
                    }
                    else if (basinIndex >= 0
                        && GetPoolShape(worldX, worldZ, PoolBasins[basinIndex]) <= 0.24f)
                    {
                        mask = -0.05f;
                    }
                    vertices.Add(new Vector3(worldX, level + 0.012f, worldZ));
                    uv.Add(new Vector2(worldX, worldZ) * 0.1f);
                    colors.Add(new Color(depth, basinIndex == -1 ? 1f : 0f, mask, 1f));
                }
            }

            for (int row = 0; row < rows; row++)
            {
                if (row % 16 == 0) yield return null;
                for (int column = 0; column < columns; column++)
                {
                    int first = row * stride + column;
                    int second = first + stride;
                    AddWetTriangle(first, second, second + 1,
                        vertices, uv, colors, triangles, polygon, bed);
                    AddWetTriangle(first, second + 1, first + 1,
                        vertices, uv, colors, triangles, polygon, bed);
                }
            }
            yield return null;
            // Only wet triangles need GPU vertices. The broad river sampling rectangle
            // otherwise retains hundreds of thousands of unused dry vertices.
            int[] remap = new int[vertices.Count];
            for (int i = 0; i < remap.Length; i++) remap[i] = -1;
            var wetVertices = new List<Vector3>(); var wetUv = new List<Vector2>(); var wetColors = new List<Color>();
            for (int i = 0; i < triangles.Count; i++)
            {
                if (i % 16384 == 0) yield return null;
                int old = triangles[i];
                if (remap[old] < 0)
                {
                    remap[old] = wetVertices.Count;
                    wetVertices.Add(vertices[old]); wetUv.Add(uv[old]); wetColors.Add(colors[old]);
                }
                triangles[i] = remap[old];
            }
            foreach (object step in CreateWaterMeshObjectSteps(name, root, wetVertices.ToArray(), wetUv.ToArray(),
                triangles.ToArray(), material, wetColors.ToArray())) yield return step;
        }

        private static void AddWetTriangle(
            int first,
            int second,
            int third,
            List<Vector3> vertices,
            List<Vector2> uv,
            List<Color> colors,
            List<int> triangles,
            int[] polygon,
            TerrainTriangleSampler bed)
        {
            const float minimumDepth = 0.015f;
            if (colors[first].b <= minimumDepth
                && colors[second].b <= minimumDepth
                && colors[third].b <= minimumDepth)
            {
                return;
            }
            int count = 0;
            int previous = third;
            for (int corner = 0; corner < 3; corner++)
            {
                int current = corner == 0 ? first : corner == 1 ? second : third;
                float currentDepth = colors[current].b;
                float previousDepth = colors[previous].b;
                bool currentWet = currentDepth > minimumDepth;
                bool previousWet = previousDepth > minimumDepth;
                if (currentWet != previousWet)
                {
                    float ratio = (minimumDepth - previousDepth)
                        / (currentDepth - previousDepth);
                    // The edge may cross a terrain triangle diagonal. A linear
                    // depth estimate alone can leave a small dry bank over water;
                    // refine towards the known wet endpoint without raising it.
                    Vector3 shore = Vector3.Lerp(vertices[previous], vertices[current], ratio);
                    if (shore.y - .012f - bed.Height(shore.x, shore.z) < minimumDepth)
                    {
                        float dry = ratio, wet = previousWet ? 0f : 1f;
                        for (int iteration = 0; iteration < 9; iteration++)
                        {
                            float mid = (dry + wet) * .5f;
                            Vector3 sample = Vector3.Lerp(vertices[previous], vertices[current], mid);
                            if (sample.y - .012f - bed.Height(sample.x, sample.z) >= minimumDepth) wet = mid;
                            else dry = mid;
                        }
                        ratio = wet;
                        shore = Vector3.Lerp(vertices[previous], vertices[current], ratio);
                    }
                    int intersection = vertices.Count;
                    vertices.Add(shore);
                    uv.Add(Vector2.Lerp(uv[previous], uv[current], ratio));
                    colors.Add(Color.Lerp(colors[previous], colors[current], ratio));
                    polygon[count++] = intersection;
                }
                if (currentWet)
                {
                    polygon[count++] = current;
                }
                previous = current;
            }
            for (int corner = 1; corner < count - 1; corner++)
            {
                triangles.Add(polygon[0]);
                triangles.Add(polygon[corner]);
                triangles.Add(polygon[corner + 1]);
            }
        }

        private static IEnumerable<object> CreateWaterMeshObjectSteps(
            string name,
            Transform root,
            Vector3[] vertices,
            Vector2[] uv,
            int[] triangles,
            Material material,
            Color[] colors = null)
        {
            Mesh mesh = new Mesh();
            (root.GetComponent<EnvironmentMeshOwner>() ?? root.gameObject.AddComponent<EnvironmentMeshOwner>()).Own(mesh);
            mesh.name = name + " Mesh";
            mesh.indexFormat = vertices.Length > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.uv = uv;
            if (colors != null)
            {
                mesh.colors = colors;
            }
            mesh.triangles = triangles;
            yield return null;
            mesh.RecalculateNormals();
            yield return null;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            yield return null;

            GameObject water = new GameObject(name);
            water.transform.SetParent(root, false);
            MeshFilter filter = water.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = water.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
        }

        private static Material CreateWaterMaterial(bool flowingRiver)
        {
            Material cached = flowingRiver
                ? cachedRiverWaterMaterial
                : cachedWaterMaterial;
            if (cached != null)
            {
                return cached;
            }

            Shader shader = Shader.Find("MiniHelldivers/WaterSurface");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            if (shader == null)
            {
                shader = Shader.Find("Legacy Shaders/Transparent/Diffuse");
            }

            Material material = new Material(shader);
            material.name = flowingRiver
                ? "Animated River Water"
                : "Animated Lake Water";
            material.renderQueue = 3000;

            if (material.HasProperty("_ShallowColor"))
            {
                material.SetColor("_ShallowColor", new Color(0.22f, 0.4f, 0.3f, 1f));
                material.SetColor("_DeepColor", new Color(0.025f, 0.12f, 0.11f, 1f));
                material.SetVector("_Absorption", new Vector4(0.72f, 0.32f, 0.22f, 0f));
                material.SetColor("_ReflectionColor", new Color(0.92f, 0.97f, 1f, 1f));
                material.SetColor("_FoamColor", new Color(0.72f, 0.78f, 0.69f, 1f));
                material.SetFloat("_RefractionStrength", 0.008f);
                material.SetFloat("_NormalScale1", 0.12f);
                material.SetFloat("_NormalScale2", 0.21f);
                material.SetVector("_Flow1", flowingRiver
                    ? new Vector4(0.003f, -0.016f, 0f, 0f)
                    : new Vector4(0.006f, 0.004f, 0f, 0f));
                material.SetVector("_Flow2", flowingRiver
                    ? new Vector4(-0.002f, -0.011f, 0f, 0f)
                    : new Vector4(-0.004f, 0.007f, 0f, 0f));
                material.SetFloat("_NormalStrength", flowingRiver ? 0.16f : 0.12f);
                material.SetFloat("_WaveAmplitude", flowingRiver ? 0.024f : 0.016f);
                material.SetFloat("_WaveLength", 0.23f);
                material.SetFloat("_WaveSpeed", flowingRiver ? 1.2f : 0.85f);
                material.SetVector("_WaveDirection", new Vector4(0.82f, 0.57f, 0f, 0f));
                material.SetFloat("_SpecularIntensity", 0.7f);
                material.SetFloat("_ReflectionStrength", 0.9f);
                material.SetFloat("_FoamWidth", 0.16f);
                material.SetFloat("_FoamIntensity", flowingRiver ? 0.16f : 0.08f);
                if (cachedWaterNormalA == null)
                {
                    cachedWaterNormalA = CreateWaterNormalTexture(
                        "Water Normal A",
                        5,
                        17);
                }
                if (cachedWaterNormalB == null)
                {
                    cachedWaterNormalB = CreateWaterNormalTexture(
                        "Water Normal B",
                        8,
                        83);
                }
                material.SetTexture("_NormalMap1", cachedWaterNormalA);
                material.SetTexture("_NormalMap2", cachedWaterNormalB);
            }

            if (flowingRiver)
            {
                cachedRiverWaterMaterial = material;
                return cachedRiverWaterMaterial;
            }

            cachedWaterMaterial = material;
            return cachedWaterMaterial;
        }


        private static Texture2D CreateWaterNormalTexture(
            string textureName,
            int basePeriod,
            int seed)
        {
            const int size = 128;
            Texture2D texture = new Texture2D(
                size,
                size,
                TextureFormat.RGBA32,
                true,
                true);
            texture.name = textureName;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 8;
            texture.mipMapBias = 0.15f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float height = WaterNormalHeight(
                        x,
                        y,
                        size,
                        basePeriod,
                        seed);
                    float heightX = WaterNormalHeight(
                        (x + 1) % size,
                        y,
                        size,
                        basePeriod,
                        seed);
                    float heightY = WaterNormalHeight(
                        x,
                        (y + 1) % size,
                        size,
                        basePeriod,
                        seed);
                    Vector3 normal = new Vector3(
                        -(heightX - height) * 9f,
                        -(heightY - height) * 9f,
                        1f).normalized;
                    texture.SetPixel(
                        x,
                        y,
                        new Color(
                            normal.x * 0.5f + 0.5f,
                            normal.y * 0.5f + 0.5f,
                            normal.z * 0.5f + 0.5f,
                            1f));
                }
            }

            texture.Apply(true, false);
            return texture;
        }

        private static float WaterNormalHeight(
            int x,
            int y,
            int size,
            int basePeriod,
            int seed)
        {
            float height = 0f;
            float amplitude = 0.68f;
            int period = Mathf.Max(2, basePeriod);
            for (int octave = 0; octave < 4; octave++)
            {
                height += TileableValueNoise(
                    x,
                    y,
                    size,
                    period,
                    seed + octave * 37) * amplitude;
                amplitude *= 0.5f;
                period *= 2;
            }
            return height;
        }

        private static float TileableValueNoise(
            int x,
            int y,
            int size,
            int period,
            int seed)
        {
            float gridX = x / (float)size * period;
            float gridY = y / (float)size * period;
            int x0 = Mathf.FloorToInt(gridX);
            int y0 = Mathf.FloorToInt(gridY);
            int x1 = x0 + 1;
            int y1 = y0 + 1;
            float tx = gridX - x0;
            float ty = gridY - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            int wrappedX0 = ((x0 % period) + period) % period;
            int wrappedY0 = ((y0 % period) + period) % period;
            int wrappedX1 = ((x1 % period) + period) % period;
            int wrappedY1 = ((y1 % period) + period) % period;
            float bottom = Mathf.Lerp(
                NoiseHash(wrappedX0, wrappedY0, seed),
                NoiseHash(wrappedX1, wrappedY0, seed),
                tx);
            float top = Mathf.Lerp(
                NoiseHash(wrappedX0, wrappedY1, seed),
                NoiseHash(wrappedX1, wrappedY1, seed),
                tx);
            return Mathf.Lerp(bottom, top, ty);
        }

        private static float NoiseHash(int x, int y, int seed)
        {
            unchecked
            {
                int value = x * 374761393
                    + y * 668265263
                    + seed * 1274126177;
                value = (value ^ (value >> 13)) * 1274126177;
                value ^= value >> 16;
                return (value & 0x7fffffff) / (float)int.MaxValue;
            }
        }

        private static void BuildWaterReflectionProbe(Transform root)
        {
            QualitySettings.realtimeReflectionProbes = true;
            GameObject probeObject = new GameObject("Water Reflection Probe");
            probeObject.transform.SetParent(root, false);
            probeObject.transform.position = new Vector3(-20f, 8f, 18f);

            ReflectionProbe probe = probeObject.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode =
                UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution = 128;
            probe.size = new Vector3(TerrainSize, 64f, TerrainSize);
            probe.intensity = 0.72f;
            probe.boxProjection = true;
        }

        private static IEnumerable<object> BuildTerminidTerrainSteps(Transform root, Terrain terrain)
        {
            Material rockMaterial = CreateGroundMaterial(
                "terminid_rock_surface",
                new Color(0.29f, 0.27f, 0.21f),
                0.04f,
                0.14f);
            System.Random random = new System.Random(2718);
            for (int i = 0; i < 360; i++)
            {
                if (i % 8 == 0) yield return null;
                float x = (float)(random.NextDouble() * (MapHalfExtent - 10f) * 2f - (MapHalfExtent - 10f));
                float z = (float)(random.NextDouble() * (MapHalfExtent - 10f) * 2f - (MapHalfExtent - 10f));
                int region = BattlefieldRegions.Dominant(MissionFaction.Terminids, new Vector2(x, z));
                if (region != 1 && region != 2 && region != 4 && random.NextDouble() > .42) continue;
                if (new Vector2(x, z + 10f).magnitude < 13f
                    || Mathf.Abs(x - RiverCenter(z)) < 7.6f
                    || IsInsideLake(x, z, 18f, 13f)
                    || GetWaterDepth(new Vector3(x, 0f, z)) > 0.04f)
                {
                    continue;
                }

                Vector3 surface = GetSurfacePoint(terrain, x, z, 0f);
                BuildRock(
                    root,
                    surface,
                    0.65f + (float)random.NextDouble() * 1.8f,
                    rockMaterial);
            }

            Material growthMaterial = CreateGroundMaterial(
                "terminid_growth_surface",
                new Color(0.31f, 0.25f, 0.12f),
                0.02f,
                0.24f);
            Material growthGlow = RuntimeAssets.GetMaterial(
                "terminid_growth_glow",
                new Color(0.86f, 0.34f, 0.04f),
                0f,
                0.54f,
                2.4f);
            for (int i = 0; i < 75; i++)
            {
                if (i % 8 == 0) yield return null;
                float x = (float)(random.NextDouble() * (MapHalfExtent - 12f) * 2f - (MapHalfExtent - 12f));
                float z = (float)(random.NextDouble() * (MapHalfExtent - 12f) * 2f - (MapHalfExtent - 12f));
                int region = BattlefieldRegions.Dominant(MissionFaction.Terminids, new Vector2(x, z));
                if (region != 0 && region != 3 && region != 5 && random.NextDouble() > .18) continue;
                if (new Vector2(x, z + 10f).magnitude < 14f
                    || Mathf.Abs(x - RiverCenter(z)) < 8.2f
                    || IsInsideLake(x, z, 19f, 14f)
                    || GetWaterDepth(new Vector3(x, 0f, z)) > 0.04f)
                {
                    continue;
                }

                Vector3 surface = GetSurfacePoint(terrain, x, z, 0f);
                BuildSporeCluster(
                    root,
                    surface,
                    0.65f + (float)random.NextDouble() * 1.25f,
                    growthMaterial,
                    growthGlow,
                    i * 31 + 17);
            }

            BuildCliffSpires(root, terrain, false);

            Material debrisMaterial = RuntimeAssets.GetMaterial("debris", new Color(0.22f, 0.22f, 0.18f), 0.35f, 0.32f);
            for (int i = 0; i < 12; i++)
            {
                if (i % 8 == 0) yield return null;
                float angle = i * 2.4f;
                float x = Mathf.Sin(angle) * (18f + i * 2.2f);
                float z = Mathf.Cos(angle) * (18f + i * 2.2f);
                if (GetWaterDepth(new Vector3(x, 0f, z)) > 0.04f) continue;
                Vector3 position = GetSurfacePoint(terrain, x, z, 0.55f);
                GameObject crate = RuntimeAssets.ScenePrimitive(
                    "Supply Debris",
                    PrimitiveType.Cube,
                    root,
                    position,
                    new Vector3(1.4f, 1f, 1.2f),
                    debrisMaterial);
                crate.transform.rotation = Quaternion.Euler(
                    Random.Range(-7f, 7f),
                    angle * 31f,
                    Random.Range(-5f, 5f));
                AddCoverDetails(crate, debrisMaterial, false);
            }
        }

        private static IEnumerable<object> BuildAutomatonTerrainSteps(Transform root, Terrain terrain)
        {
            Material concrete = CreateGroundMaterial(
                "automaton_concrete_surface",
                new Color(0.3f, 0.32f, 0.33f),
                0.4f,
                0.32f);
            Material darkMetal = CreateGroundMaterial(
                "automaton_metal_surface",
                new Color(0.14f, 0.16f, 0.17f),
                0.76f,
                0.44f);
            Material redGlow = RuntimeAssets.GetMaterial("automaton_red", new Color(1f, 0.08f, 0.015f), 0f, 0.58f, 4f);
            System.Random random = new System.Random(5914);

            for (int i = 0; i < 75; i++)
            {
                if (i % 8 == 0) yield return null;
                float x = (float)(random.NextDouble() * (MapHalfExtent - 10f) * 2f - (MapHalfExtent - 10f));
                float z = (float)(random.NextDouble() * (MapHalfExtent - 10f) * 2f - (MapHalfExtent - 10f));
                int region = BattlefieldRegions.Dominant(MissionFaction.Automatons, new Vector2(x, z));
                if (region != 0 && region != 3 && region != 5 && random.NextDouble() > .45) continue;
                if (new Vector2(x, z + 10f).magnitude < 15f
                    || Mathf.Abs(x - RiverCenter(z)) < 7.6f
                    || IsInsideLake(x, z, 19f, 14f)
                    || GetWaterDepth(new Vector3(x, 0f, z)) > 0.04f)
                {
                    continue;
                }

                float width = 2.5f + (float)random.NextDouble() * 4.7f;
                float height = 2.4f + (float)random.NextDouble() * 5.4f;
                float depth = 1.1f + (float)random.NextDouble() * 2.3f;
                Vector3 surface = GetSurfacePoint(terrain, x, z, height * 0.5f);
                GameObject block = RuntimeAssets.ScenePrimitive(
                    "Concrete Ruin",
                    PrimitiveType.Cube,
                    root,
                    surface,
                    new Vector3(width, height, depth),
                    i % 3 == 0 ? darkMetal : concrete);
                block.transform.rotation = Quaternion.Euler(
                    Random.Range(-4f, 4f),
                    (float)random.NextDouble() * 180f,
                    Random.Range(-3f, 3f));
                block.GetComponent<MeshFilter>().sharedMesh = EnemyModelBuilder.ArmorPlate;
                BuildRuinDetails(
                    root,
                    surface,
                    block.transform.rotation,
                    width,
                    height,
                    depth,
                    concrete,
                    darkMetal,
                    redGlow,
                    random);

                if (i % 4 == 0)
                {
                    GameObject light = RuntimeAssets.Primitive(
                        "Warning Light",
                        PrimitiveType.Cube,
                        block.transform,
                        new Vector3(0f, 0.43f, -0.53f),
                        new Vector3(0.34f, 0.08f, 0.05f),
                        redGlow);
                    Light point = light.AddComponent<Light>();
                    point.type = LightType.Point;
                    point.color = new Color(1f, 0.05f, 0.01f);
                    point.range = 7f;
                    point.intensity = 1.4f;
                }
            }

            Vector2[] factorySites = { new Vector2(84f, 12f), new Vector2(-87f, 14f),
                new Vector2(92f, -85f), new Vector2(-93f, -92f), new Vector2(51f, 101f),
                new Vector2(168f, 24f), new Vector2(-174f, 28f), new Vector2(184f, -170f),
                new Vector2(-186f, -184f), new Vector2(102f, 202f) };
            for (int i = 0; i < factorySites.Length; i++)
            {
                if (i % 8 == 0) yield return null;
                Vector2 site = factorySites[i];
                if (GetWaterDepth(new Vector3(site.x, 0f, site.y)) > 0.05f) continue;
                // Ordinary storage obstacles are scenery, never factories or spawn objectives.
                Transform tank = new GameObject("Abandoned Storage Tank Obstacle").transform;
                tank.SetParent(root, false);
                tank.position = GetSurfacePoint(terrain, site.x, site.y, 0f);
                RuntimeAssets.Primitive("Storage Tank Body", PrimitiveType.Cylinder, tank,
                    new Vector3(0f, 2.6f, 0f), new Vector3(3.8f, 2.6f, 3.8f), darkMetal, true);
                RuntimeAssets.Primitive("Storage Tank Cap", PrimitiveType.Sphere, tank,
                    new Vector3(0f, 5.1f, 0f), new Vector3(3.9f, 0.6f, 3.9f), concrete);
                for (int ring = 0; ring < 3; ring++)
                    RuntimeAssets.Primitive("Storage Tank Band", PrimitiveType.Cylinder, tank,
                        new Vector3(0f, 0.5f + ring * 2f, 0f), new Vector3(3.95f, 0.08f, 3.95f), concrete);
            }

            for (int i = 0; i < 14; i++)
            {
                if (i % 8 == 0) yield return null;
                float angle = i * 2.6f + 0.4f;
                float x = Mathf.Sin(angle) * (19f + i);
                float z = Mathf.Cos(angle) * (19f + i);
                if (GetWaterDepth(new Vector3(x, 0f, z)) > 0.04f) continue;
                Vector3 position = GetSurfacePoint(terrain, x, z, 0.62f);
                GameObject barricade = RuntimeAssets.ScenePrimitive(
                    "Automaton Barricade",
                    PrimitiveType.Cube,
                    root,
                    position,
                    new Vector3(3.8f, 1.1f, 0.45f),
                    darkMetal);
                barricade.transform.rotation = Quaternion.Euler(
                    0f,
                    angle * Mathf.Rad2Deg + 90f,
                    Random.Range(-3f, 3f));
                AddCoverDetails(barricade, darkMetal, true);
            }

            BuildCliffSpires(root, terrain, true);
        }

        private static void AddCoverDetails(GameObject cover, Material material, bool barricade)
        {
            cover.GetComponent<MeshFilter>().sharedMesh = EnemyModelBuilder.ArmorPlate;
            Material edge = RuntimeAssets.GetMaterial("cover_edge", new Color(0.31f, 0.34f, 0.33f), 0.65f, 0.3f);
            Material marking = RuntimeAssets.GetMaterial("cover_hazard_markings", new Color(0.64f, 0.48f, 0.1f), 0.1f, 0.25f);
            for (int side = -1; side <= 1; side += 2)
            {
                RuntimeAssets.Primitive("Cover Reinforcement", PrimitiveType.Cube, cover.transform,
                    new Vector3(side * 0.34f, 0f, -0.51f), new Vector3(0.045f, 0.88f, 0.05f), edge);
                RuntimeAssets.Primitive("Cover Fastener", PrimitiveType.Cylinder, cover.transform,
                    new Vector3(side * 0.34f, 0.32f, -0.55f), new Vector3(0.022f, 0.015f, 0.022f), edge)
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            if (barricade)
                for (int strip = 0; strip < 5; strip++)
                    RuntimeAssets.Primitive("Hazard Stripe", PrimitiveType.Cube, cover.transform,
                        new Vector3(-0.28f + strip * 0.14f, 0.22f, -0.517f),
                        new Vector3(0.065f, 0.09f, 0.014f), marking).transform.localRotation = Quaternion.Euler(0f, 0f, -25f);
        }

        private static void BuildCliffSpires(Transform root, Terrain terrain, bool mechanical)
        {
            Vector2[] locations = mechanical
                ? new[]
                {
                    new Vector2(-49f, -45f),
                    new Vector2(-38f, 31f),
                    new Vector2(45f, 48f),
                    new Vector2(55f, -9f),
                    new Vector2(8f, -50f),
                    new Vector2(-9f, 49f),
                    new Vector2(38f, -39f)
                }
                : new[]
                {
                    new Vector2(-52f, -38f),
                    new Vector2(-47f, -8f),
                    new Vector2(48f, 51f),
                    new Vector2(54f, 13f),
                    new Vector2(14f, -51f),
                    new Vector2(-12f, 53f),
                    new Vector2(42f, -43f)
                };

            Material rockMaterial = CreateGroundMaterial(
                mechanical ? "cliff_metal_surface" : "cliff_rock_surface",
                mechanical ? new Color(0.2f, 0.21f, 0.2f) : RockColor,
                mechanical ? 0.35f : 0.04f,
                mechanical ? 0.34f : 0.12f);

            for (int i = 0; i < locations.Length; i++)
            {
                float x = locations[i].x;
                float z = locations[i].y;
                if (GetWaterDepth(new Vector3(x, 0f, z)) > 0.04f)
                {
                    continue;
                }
                float ground = GetSurfaceHeight(terrain, x, z);
                float height = 3.5f + i * 0.4f;
                GameObject spire = BuildRockObject(
                    root,
                    mechanical ? "Broken Fortification" : "Cliff Spire",
                    new Vector3(x, ground + height * 0.45f, z),
                    new Vector3(
                        2.2f + i * 0.18f,
                        height * 0.56f,
                        2.2f + i * 0.12f),
                    rockMaterial,
                    130 + i);
                spire.transform.rotation = Quaternion.Euler(
                    Random.Range(-5f, 5f),
                    i * 31f,
                    Random.Range(-7f, 7f));
            }
        }

        private static bool IsInsideLake(float x, float z, float radiusX, float radiusZ)
        {
            float dx = (x + 43f) / radiusX;
            float dz = (z - 38f) / radiusZ;
            return dx * dx + dz * dz < 1f;
        }

        private static void BuildSporeCluster(
            Transform root,
            Vector3 surfacePosition,
            float size,
            Material growthMaterial,
            Material glowMaterial,
            int seed)
        {
            System.Random random = new System.Random(seed);
            int stalkCount = 3 + seed % 3;
            for (int i = 0; i < stalkCount; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float offset = size * (0.12f + (float)random.NextDouble() * 0.38f);
                float height = size * (0.85f + (float)random.NextDouble() * 1.15f);
                Vector3 basePosition = surfacePosition
                    + new Vector3(
                        Mathf.Sin(angle) * offset,
                        0f,
                        Mathf.Cos(angle) * offset);
                GameObject stalk = RuntimeAssets.ScenePrimitive(
                    "Spore Stalk",
                    PrimitiveType.Cylinder,
                    root,
                    basePosition + Vector3.up * height * 0.5f,
                    new Vector3(
                        size * 0.12f,
                        height * 0.5f,
                        size * 0.12f),
                    growthMaterial);
                stalk.transform.rotation = Quaternion.Euler(
                    (float)random.NextDouble() * 14f - 7f,
                    angle * Mathf.Rad2Deg,
                    (float)random.NextDouble() * 16f - 8f);

                GameObject cap = RuntimeAssets.Primitive(
                    "Spore Cap",
                    PrimitiveType.Sphere,
                    stalk.transform,
                    new Vector3(0f, 1.08f, 0f),
                    new Vector3(2.1f, 0.65f, 2.1f),
                    i % 2 == 0 ? glowMaterial : growthMaterial);
                cap.transform.localRotation = Quaternion.Euler(
                    (float)random.NextDouble() * 18f - 9f,
                    0f,
                    (float)random.NextDouble() * 18f - 9f);
            }

            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * 0.5f
                    + (float)random.NextDouble() * 0.6f;
                GameObject tendril = RuntimeAssets.ScenePrimitive(
                    "Root Tendril",
                    PrimitiveType.Capsule,
                    root,
                    surfacePosition
                        + new Vector3(
                            Mathf.Sin(angle),
                            0.08f,
                            Mathf.Cos(angle)) * size * 0.5f,
                    new Vector3(
                        size * 0.055f,
                        size * 0.52f,
                        size * 0.055f),
                    growthMaterial);
                tendril.transform.rotation = Quaternion.Euler(
                    76f,
                    angle * Mathf.Rad2Deg,
                    (float)random.NextDouble() * 18f - 9f);
            }
        }

        private static void BuildRuinDetails(
            Transform root,
            Vector3 center,
            Quaternion rotation,
            float width,
            float height,
            float depth,
            Material concrete,
            Material metal,
            Material glow,
            System.Random random)
        {
            GameObject detailRoot = new GameObject("Ruin Details");
            detailRoot.transform.SetParent(root, false);
            detailRoot.transform.position = center;
            detailRoot.transform.rotation = rotation;

            RuntimeAssets.Primitive(
                "Broken Roof",
                PrimitiveType.Cube,
                detailRoot.transform,
                new Vector3(
                    width * 0.08f,
                    height * 0.54f,
                    -depth * 0.06f),
                new Vector3(
                    width * 0.66f,
                    height * 0.12f,
                    depth * 0.72f),
                concrete).transform.localRotation = Quaternion.Euler(
                    (float)random.NextDouble() * 8f - 4f,
                    (float)random.NextDouble() * 14f - 7f,
                    (float)random.NextDouble() * 10f - 5f);

            float supportX = width * 0.38f;
            for (int side = -1; side <= 1; side += 2)
            {
                RuntimeAssets.Primitive(
                    "Reinforced Column",
                    PrimitiveType.Cube,
                    detailRoot.transform,
                    new Vector3(
                        side * supportX,
                        height * 0.08f,
                        depth * 0.36f),
                    new Vector3(
                        width * 0.11f,
                        height * 0.82f,
                        depth * 0.12f),
                    metal);
                RuntimeAssets.Primitive(
                    "Column Foot",
                    PrimitiveType.Cube,
                    detailRoot.transform,
                    new Vector3(
                        side * supportX,
                        -height * 0.42f,
                        depth * 0.36f),
                    new Vector3(
                        width * 0.2f,
                        height * 0.08f,
                        depth * 0.24f),
                    metal);
            }

            GameObject pipe = RuntimeAssets.Primitive(
                "Ruin Pipe",
                PrimitiveType.Cylinder,
                detailRoot.transform,
                new Vector3(
                    -width * 0.3f,
                    height * 0.18f,
                    -depth * 0.42f),
                new Vector3(
                    Mathf.Max(0.08f, depth * 0.08f),
                    height * 0.72f,
                    Mathf.Max(0.08f, depth * 0.08f)),
                metal);
            pipe.transform.localRotation = Quaternion.Euler(
                (float)random.NextDouble() * 8f - 4f,
                0f,
                8f);

            for (int i = 0; i < 3; i++)
            {
                GameObject debris = RuntimeAssets.Primitive(
                    "Broken Slab",
                    PrimitiveType.Cube,
                    detailRoot.transform,
                    new Vector3(
                        ((float)random.NextDouble() - 0.5f) * width * 1.2f,
                        height * 0.56f
                            + (float)random.NextDouble() * height * 0.24f,
                        ((float)random.NextDouble() - 0.5f) * depth * 1.2f),
                    new Vector3(
                        width * (0.12f + (float)random.NextDouble() * 0.18f),
                        height * 0.05f,
                        depth * (0.12f + (float)random.NextDouble() * 0.18f)),
                    i == 0 ? glow : concrete);
                debris.transform.localRotation = Quaternion.Euler(
                    (float)random.NextDouble() * 40f - 20f,
                    (float)random.NextDouble() * 180f,
                    (float)random.NextDouble() * 30f - 15f);
            }
        }

        private static void AddWall(Transform root, Vector3 position, Vector3 scale, Material material)
        {
            GameObject wall = RuntimeAssets.ScenePrimitive("Map Boundary", PrimitiveType.Cube, root, position, scale, material);
            wall.GetComponent<Renderer>().enabled = false;
            wall.isStatic = true;
        }

        private static void BuildRock(
            Transform root,
            Vector3 surfacePosition,
            float size,
            Material suppliedMaterial)
        {
            Material rockMaterial = suppliedMaterial != null
                ? suppliedMaterial
                : GetCachedRockMaterial();
            GameObject rock = BuildRockObject(
                root,
                "Rock",
                surfacePosition + Vector3.up * size * 0.34f,
                new Vector3(size * 1.5f, size * 0.72f, size * 1.15f),
                rockMaterial,
                Mathf.RoundToInt(surfacePosition.x * 13f + surfacePosition.z * 7f));
            rock.transform.rotation = Quaternion.Euler(
                Random.Range(-12f, 12f),
                Random.Range(0f, 180f),
                Random.Range(-8f, 8f));

            if (size >= 0.9f)
            {
                int baseSeed = Mathf.RoundToInt(
                    surfacePosition.x * 17f - surfacePosition.z * 11f);
                for (int i = 0; i < 2; i++)
                {
                    float angle = (i * 2.1f + baseSeed * 0.13f) * Mathf.Rad2Deg;
                    Vector3 offset = new Vector3(
                        Mathf.Sin(angle),
                        0f,
                        Mathf.Cos(angle)) * size * (1.15f + i * 0.25f);
                    float fragmentSize = size * (0.34f + i * 0.08f);
                    GameObject fragment = BuildRockObject(
                        root,
                        "Rock Fragment",
                        new Vector3(surfacePosition.x + offset.x,
                            SampleDesignedHeight(surfacePosition.x + offset.x, surfacePosition.z + offset.z)
                                + fragmentSize * 0.38f, surfacePosition.z + offset.z),
                        new Vector3(
                            fragmentSize * 1.35f,
                            fragmentSize * 0.68f,
                            fragmentSize),
                        rockMaterial,
                        baseSeed + i * 19);
                    fragment.transform.rotation = Quaternion.Euler(
                        Random.Range(-18f, 18f),
                        Random.Range(0f, 180f),
                        Random.Range(-16f, 16f));
                }
            }
        }

        private static GameObject BuildRockObject(
            Transform root,
            string name,
            Vector3 position,
            Vector3 scale,
            Material material,
            int seed,
            bool addCollider = true)
        {
            GameObject rock = new GameObject(name);
            rock.transform.SetParent(root, false);
            rock.transform.position = position;
            rock.transform.localScale = scale;

            if (EnvironmentArt.TryBuildRock(rock, seed, material, addCollider)) return rock;

            Mesh mesh = GetRockMesh(seed);
            MeshFilter filter = rock.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = rock.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (addCollider)
            {
                MeshCollider collider = rock.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
            }
            return rock;
        }

        private static Material GetCachedRockMaterial()
        {
            if (cachedRockMaterial == null)
            {
                cachedRockMaterial = CreateGroundMaterial(
                    "procedural_rock_surface",
                    new Color(0.27f, 0.255f, 0.21f),
                    0.02f,
                    0.12f);
            }
            return cachedRockMaterial;
        }

        private static Mesh GetRockMesh(int seed)
        {
            int key = ((seed % 8) + 8) % 8;
            Mesh cached;
            if (RockMeshes.TryGetValue(key, out cached))
            {
                return cached;
            }

            Mesh mesh = CreateRockMesh(2701 + key * 977);
            RockMeshes[key] = mesh;
            return mesh;
        }

        private static Mesh CreateRockMesh(int seed)
        {
            Vector3[] sourceVertices =
            {
                new Vector3(-1f, 1.618f, 0f),
                new Vector3(1f, 1.618f, 0f),
                new Vector3(-1f, -1.618f, 0f),
                new Vector3(1f, -1.618f, 0f),
                new Vector3(0f, -1f, 1.618f),
                new Vector3(0f, 1f, 1.618f),
                new Vector3(0f, -1f, -1.618f),
                new Vector3(0f, 1f, -1.618f),
                new Vector3(1.618f, 0f, -1f),
                new Vector3(1.618f, 0f, 1f),
                new Vector3(-1.618f, 0f, -1f),
                new Vector3(-1.618f, 0f, 1f)
            };
            int[] sourceTriangles =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };

            List<Vector3> vertices = new List<Vector3>(240);
            List<Vector2> uvs = new List<Vector2>(240);
            List<int> triangles = new List<int>(240);
            for (int i = 0; i < sourceTriangles.Length; i += 3)
            {
                Vector3 a = sourceVertices[sourceTriangles[i]].normalized;
                Vector3 b = sourceVertices[sourceTriangles[i + 1]].normalized;
                Vector3 c = sourceVertices[sourceTriangles[i + 2]].normalized;
                Vector3 ab = (a + b).normalized;
                Vector3 bc = (b + c).normalized;
                Vector3 ca = (c + a).normalized;
                AddRockTriangle(vertices, uvs, triangles, a, ab, ca, seed);
                AddRockTriangle(vertices, uvs, triangles, ab, b, bc, seed);
                AddRockTriangle(vertices, uvs, triangles, ca, bc, c, seed);
                AddRockTriangle(vertices, uvs, triangles, ab, bc, ca, seed);
            }

            Mesh mesh = new Mesh();
            mesh.name = "Procedural Rock Mesh";
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddRockTriangle(
            List<Vector3> vertices,
            List<Vector2> uvs,
            List<int> triangles,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            int seed)
        {
            int start = vertices.Count;
            vertices.Add(DeformRockVertex(a, seed));
            vertices.Add(DeformRockVertex(b, seed));
            vertices.Add(DeformRockVertex(c, seed));
            uvs.Add(GetRockUv(a));
            uvs.Add(GetRockUv(b));
            uvs.Add(GetRockUv(c));
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
        }

        private static Vector2 GetRockUv(Vector3 direction)
        {
            Vector3 normalized = direction.normalized;
            float u = Mathf.Atan2(normalized.z, normalized.x)
                / (Mathf.PI * 2f) + 0.5f;
            float v = Mathf.Asin(Mathf.Clamp(normalized.y, -1f, 1f))
                / Mathf.PI + 0.5f;
            return new Vector2(u * 2f, v * 2f);
        }

        private static Vector3 DeformRockVertex(Vector3 direction, int seed)
        {
            float noiseA = Mathf.PerlinNoise(
                direction.x * 2.7f + seed * 0.013f + 19f,
                direction.z * 2.4f - seed * 0.017f + 7f);
            float noiseB = Mathf.PerlinNoise(
                direction.y * 3.2f - seed * 0.011f + 41f,
                direction.x * 2.1f + seed * 0.019f + 23f);
            float radius = 1f
                + (noiseA - 0.5f) * 0.48f
                + (noiseB - 0.5f) * 0.24f;
            return new Vector3(
                direction.x * radius * 1.16f,
                direction.y * radius * 0.82f,
                direction.z * radius);
        }

        private static void BuildDropPod(Transform root, Vector3 position, bool menu)
        {
            GameObject pod = new GameObject(menu ? "Menu Drop Pod" : "Abandoned Drop Pod Obstacle");
            pod.transform.SetParent(root, false);
            pod.transform.position = position;

            Material hull = RuntimeAssets.GetMaterial("pod_hull", new Color(0.22f, 0.26f, 0.23f), 0.65f, 0.48f);
            Material dark = RuntimeAssets.GetMaterial("pod_dark", new Color(0.055f, 0.065f, 0.06f), 0.8f, 0.42f);
            Material glow = RuntimeAssets.GetMaterial("pod_glow", new Color(0.82f, 0.93f, 0.42f), 0.1f, 0.55f, 3.5f);

            RuntimeAssets.Primitive("Pod Body", PrimitiveType.Cylinder, pod.transform, new Vector3(0f, 2.2f, 0f), new Vector3(1.7f, 2.2f, 1.7f), hull, !menu);
            RuntimeAssets.Primitive("Pod Cap", PrimitiveType.Sphere, pod.transform, new Vector3(0f, 4.35f, 0f), new Vector3(1.85f, 0.7f, 1.85f), dark);
            RuntimeAssets.Primitive("Pod Base", PrimitiveType.Cylinder, pod.transform, new Vector3(0f, 0.15f, 0f), new Vector3(2.1f, 0.15f, 2.1f), dark);
            RuntimeAssets.Primitive("Pod Light", PrimitiveType.Cube, pod.transform, new Vector3(0f, 2.3f, -1.72f), new Vector3(0.8f, 0.16f, 0.1f), glow);
            RuntimeAssets.Primitive("Pod Leg A", PrimitiveType.Cube, pod.transform, new Vector3(-1.5f, 0.35f, 0f), new Vector3(0.25f, 0.7f, 0.25f), dark);
            RuntimeAssets.Primitive("Pod Leg B", PrimitiveType.Cube, pod.transform, new Vector3(1.5f, 0.35f, 0f), new Vector3(0.25f, 0.7f, 0.25f), dark);

            Light podLight = RuntimeAssets.Primitive(
                "Pod Beacon",
                PrimitiveType.Sphere,
                pod.transform,
                new Vector3(0f, 5.2f, 0f),
                Vector3.one * 0.22f,
                glow).AddComponent<Light>();
            podLight.type = LightType.Point;
            podLight.range = 13f;
            podLight.intensity = menu ? 2.2f : 1.2f;
            podLight.color = new Color(0.75f, 0.95f, 0.35f);
        }

        private static GameObject BuildExtractionMarker(Transform root, Vector3 position)
        {
            GameObject marker = new GameObject("Extraction Zone");
            marker.transform.SetParent(root, false);
            marker.transform.position = position + Vector3.up * 0.05f;

            // A filled emissive cylinder obscures the ground and clips through
            // sloped terrain. Outline the boarding area instead.
            var outline = marker.AddComponent<LineRenderer>();
            outline.sharedMaterial = RuntimeAssets.GetMaterial("extraction_outline",
                new Color(.18f,.65f,.34f),0f,.1f,.3f);
            outline.useWorldSpace = true;
            outline.loop = true;
            outline.positionCount = 96;
            outline.widthMultiplier = .09f;
            outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            outline.receiveShadows = false;

            marker.SetActive(false);
            return marker;
        }
    }
}
