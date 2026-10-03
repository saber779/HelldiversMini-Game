using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniHelldivers
{
    public static class MissionBuilder
    {
        private const int TerrainResolution = 257;
        private const float TerrainSize = 140f;
        private const float TerrainHeight = 30f;
        private const float TerrainBottom = -10f;

        private static readonly Color TerminidGround = new Color(0.2f, 0.205f, 0.15f);
        private static readonly Color AutomatonGround = new Color(0.18f, 0.2f, 0.21f);
        private static readonly Color RockColor = new Color(0.185f, 0.18f, 0.145f);
        private static Material cachedWaterMaterial;
        private static Material cachedRiverWaterMaterial;
        private static Material cachedWaterEdgeMaterial;
        private static Material cachedRiverWaterEdgeMaterial;
        private static Material cachedWaterBottomMaterial;
        private static Material cachedRiverWaterBottomMaterial;
        private static Texture2D cachedWaterNormalA;
        private static Texture2D cachedWaterNormalB;
        private static Texture2D cachedWaterFoamTexture;
        private static readonly Dictionary<int, Mesh> RockMeshes =
            new Dictionary<int, Mesh>();
        private static Material cachedRockMaterial;
        private static Material cachedTerminidSky;
        private static Material cachedAutomatonSky;
        private static MissionFaction activeTerrainFaction;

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
            GameManager game)
        {
            ConfigureEnvironment(faction);
            Terrain terrain = BuildTerrain(root, faction);
            MissionContext context = new MissionContext
            {
                Root = root,
                Game = game,
                Faction = faction,
                Terrain = terrain,
                ExtractionPoint = GetSurfacePoint(terrain, 14f, -5f, 0.08f)
            };

            BuildDropPod(root, context.ExtractionPoint, false);

            Vector2[] objectiveCoordinates =
            {
                new Vector2(31f, 25f),
                new Vector2(-34f, 23f),
                new Vector2(29f, -29f),
                new Vector2(-31f, -27f),
                new Vector2(2f, 40f)
            };

            for (int i = 0; i < difficulty.ObjectiveCount; i++)
            {
                Vector3 position = GetSurfacePoint(
                    terrain,
                    objectiveCoordinates[i].x,
                    objectiveCoordinates[i].y,
                    0.05f);
                NestObjective objective = NestObjective.Create(root, position, i, faction);
                context.Nests.Add(objective);
            }

            context.ExtractionMarker = BuildExtractionMarker(root, context.ExtractionPoint);

            GameObject playerObject = new GameObject("Helldiver");
            playerObject.transform.SetParent(root, false);
            CharacterController controller = playerObject.AddComponent<CharacterController>();
            PlayerController player = playerObject.AddComponent<PlayerController>();
            WeaponSystem weapon = playerObject.AddComponent<WeaponSystem>();
            Vector3 playerSpawn = GetSurfacePoint(terrain, 12f, -12f, 0.28f);
            player.Initialize(game, controller, weapon, playerSpawn, loadout);
            weapon.Initialize(player);
            StratagemSystem stratagem = playerObject.AddComponent<StratagemSystem>();
            player.AttachStratagem(stratagem);
            stratagem.Initialize(player, root, terrain);
            context.Player = player;

            EnemySpawner spawner = root.gameObject.AddComponent<EnemySpawner>();
            MissionManager mission = root.gameObject.AddComponent<MissionManager>();
            context.Spawner = spawner;
            context.Mission = mission;
            mission.Initialize(context, difficulty);
            spawner.Initialize(context, difficulty);

            for (int i = 0; i < context.Nests.Count; i++)
            {
                context.Nests[i].Initialize(context);
            }

            return context;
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
            float x = worldPosition.x;
            float z = worldPosition.z;
            float ground = SampleDesignedHeight(x, z);
            float depth = 0f;

            float riverX = RiverCenter(z);
            float riverDistance = Mathf.Abs(x - riverX);
            if (riverDistance <= 7.2f)
            {
                float riverSurface = SampleDesignedHeight(riverX, z) + 1.15f;
                depth = Mathf.Max(depth, riverSurface - ground);
            }

            float dx = (x + 43f) / 17f;
            float dz = (z - 38f) / 12.5f;
            if (dx * dx + dz * dz <= 1f)
            {
                float lakeSurface = SampleDesignedHeight(-43f, 38f) + 1.15f;
                depth = Mathf.Max(depth, lakeSurface - ground);
            }

            return Mathf.Max(0f, depth);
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
                ? new Color(0.085f, 0.105f, 0.12f)
                : new Color(0.085f, 0.09f, 0.068f);
            RenderSettings.fogDensity = robots ? 0.0065f : 0.0055f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = robots
                ? new Color(0.4f, 0.47f, 0.55f)
                : new Color(0.48f, 0.52f, 0.42f);
            RenderSettings.ambientEquatorColor = robots
                ? new Color(0.2f, 0.23f, 0.26f)
                : new Color(0.24f, 0.26f, 0.2f);
            RenderSettings.ambientGroundColor = robots
                ? new Color(0.055f, 0.06f, 0.065f)
                : new Color(0.055f, 0.058f, 0.042f);

            Light[] oldLights = Object.FindObjectsOfType<Light>();
            for (int i = 0; i < oldLights.Length; i++)
            {
                if (oldLights[i].gameObject.name == "Mission Sun")
                {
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
            sunObject.transform.rotation = robots
                ? Quaternion.Euler(54f, 148f, 0f)
                : Quaternion.Euler(48f, -34f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.skybox = GetProceduralSky(robots);
            BuildPostProcessingVolume(sunObject.transform);
        }

        private static void BuildPostProcessingVolume(Transform parent)
        {
            GameObject volumeObject = new GameObject("Mission Post Processing");
            volumeObject.transform.SetParent(parent, false);
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            VolumeProfile profile = volume.profile;

            Tonemapping tonemapping = profile.Add<Tonemapping>();
            tonemapping.mode.value = TonemappingMode.Neutral;

            ColorAdjustments color = profile.Add<ColorAdjustments>();
            color.saturation.value = -4f;
            color.contrast.value = 4f;
            color.postExposure.value = 0.22f;

            Bloom bloom = profile.Add<Bloom>();
            bloom.threshold.value = 0.88f;
            bloom.intensity.value = 0.12f;
            bloom.scatter.value = 0.62f;

            Vignette vignette = profile.Add<Vignette>();
            vignette.intensity.value = 0.16f;
            vignette.smoothness.value = 0.68f;

            volume.sharedProfile = profile;
        }

        private static Material GetProceduralSky(bool robots)
        {
            Material cached = robots ? cachedAutomatonSky : cachedTerminidSky;
            if (cached != null)
            {
                return cached;
            }

            Shader shader = Shader.Find("Skybox/Procedural");
            if (shader == null)
            {
                return null;
            }

            Material sky = new Material(shader);
            sky.name = robots ? "Automaton Sky" : "Terminid Sky";
            if (sky.HasProperty("_SkyTint"))
            {
                sky.SetColor(
                    "_SkyTint",
                    robots
                        ? new Color(0.34f, 0.43f, 0.54f)
                        : new Color(0.42f, 0.48f, 0.38f));
            }
            if (sky.HasProperty("_GroundColor"))
            {
                sky.SetColor(
                    "_GroundColor",
                    robots
                        ? new Color(0.11f, 0.13f, 0.15f)
                        : new Color(0.16f, 0.15f, 0.1f));
            }
            if (sky.HasProperty("_AtmosphereThickness"))
            {
                sky.SetFloat("_AtmosphereThickness", robots ? 1.18f : 1.05f);
            }
            if (sky.HasProperty("_Exposure"))
            {
                sky.SetFloat("_Exposure", robots ? 0.88f : 1.02f);
            }
            if (sky.HasProperty("_SunSize"))
            {
                sky.SetFloat("_SunSize", 0.035f);
            }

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
            activeTerrainFaction = faction;
            bool robots = faction == MissionFaction.Automatons;
            Color groundColor = robots ? AutomatonGround : TerminidGround;
            Material groundMaterial = CreateGroundMaterial(
                robots ? "automaton_ground_surface" : "terminid_ground_surface",
                robots ? new Color(0.23f, 0.25f, 0.27f) : new Color(0.25f, 0.26f, 0.19f),
                robots ? 0.08f : 0f,
                robots ? 0.2f : 0.12f);

            TerrainData terrainData = new TerrainData();
            terrainData.heightmapResolution = TerrainResolution;
            terrainData.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);
            float[,] heights = new float[TerrainResolution, TerrainResolution];

            for (int z = 0; z < TerrainResolution; z++)
            {
                float worldZ = Mathf.Lerp(-TerrainSize * 0.5f, TerrainSize * 0.5f, z / (TerrainResolution - 1f));
                for (int x = 0; x < TerrainResolution; x++)
                {
                    float worldX = Mathf.Lerp(-TerrainSize * 0.5f, TerrainSize * 0.5f, x / (TerrainResolution - 1f));
                    float desiredHeight = SampleDesignedHeight(worldX, worldZ);
                    heights[z, x] = Mathf.Clamp01((desiredHeight - TerrainBottom) / TerrainHeight);
                }
            }

            terrainData.SetHeights(0, 0, heights);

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
            TerrainCollider terrainCollider = terrainObject.GetComponent<TerrainCollider>();
            if (terrainCollider != null)
            {
                Object.Destroy(terrainCollider);
            }
            BuildVisibleTerrainMesh(root, groundMaterial, robots);

            Material barrierMaterial = RuntimeAssets.GetMaterial(
                robots ? "automaton_barrier" : "organic_barrier",
                robots ? new Color(0.18f, 0.2f, 0.21f) : new Color(0.13f, 0.145f, 0.118f),
                robots ? 0.55f : 0.05f,
                robots ? 0.36f : 0.2f);
            AddBoundaryWalls(root, terrain, barrierMaterial);
            BuildOuterGround(root, groundMaterial);
            BuildDistantBackdrop(root, barrierMaterial);
            BuildWaterBodies(root, terrain);

            if (robots)
            {
                BuildAutomatonTerrain(root, terrain);
            }
            else
            {
                BuildTerminidTerrain(root, terrain);
            }

            return terrain;
        }

        private static void BuildVisibleTerrainMesh(
            Transform root,
            Material material,
            bool robots)
        {
            const int resolution = 181;
            Vector3[] vertices = new Vector3[resolution * resolution];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[(resolution - 1) * (resolution - 1) * 6];

            for (int z = 0; z < resolution; z++)
            {
                float v = z / (resolution - 1f);
                float worldZ = Mathf.Lerp(-TerrainSize * 0.5f, TerrainSize * 0.5f, v);
                for (int x = 0; x < resolution; x++)
                {
                    float u = x / (resolution - 1f);
                    float worldX = Mathf.Lerp(-TerrainSize * 0.5f, TerrainSize * 0.5f, u);
                    int index = z * resolution + x;
                    vertices[index] = new Vector3(
                        worldX,
                        SampleDesignedHeight(worldX, worldZ),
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

            Mesh mesh = new Mesh();
            mesh.name = robots ? "Automaton Terrain Mesh" : "Terminid Terrain Mesh";
            mesh.indexFormat = vertices.Length > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            GameObject surface = new GameObject(
                robots ? "Automaton Ground Surface" : "Terminid Ground Surface");
            surface.transform.SetParent(root, false);
            MeshFilter filter = surface.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            MeshCollider collider = surface.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            surface.isStatic = true;
        }

        private static Material CreateGroundMaterial(
            string name,
            Color baseColor,
            float metallic,
            float smoothness)
        {
            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            texture.name = name + " Texture";
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 4;
            int textureSeed = name.GetHashCode();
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
                    texture.SetPixel(x, y, pixel);
                }
            }
            texture.Apply(true, false);
            Texture2D normalTexture = CreateGroundNormalTexture(
                name + " Normal",
                textureSeed + 419);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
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
                material.SetColor("_BaseColor", Color.white);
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
                true);
            texture.name = textureName;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 4;
            texture.mipMapBias = 0.12f;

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
            return activeTerrainFaction == MissionFaction.Automatons
                ? SampleAutomatonHeight(x, z)
                : SampleTerminidHeight(x, z);
        }

        private static float SampleTerminidHeight(float x, float z)
        {
            float broad = Mathf.PerlinNoise((x + 170f) * 0.015f, (z + 220f) * 0.013f) * 10f - 4f;
            float ridgeNoise = Mathf.Abs(Mathf.PerlinNoise(
                (x - 310f) * 0.024f,
                (z + 260f) * 0.024f) - 0.5f) * 2f;
            float ridges = Mathf.Pow(1f - ridgeNoise, 2.1f) * 15f;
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
                + saddle;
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
            float broad = broadNoise * 9f - 4.1f;

            float ridgeNoise = Mathf.Abs(Mathf.PerlinNoise(
                (x + 390f) * 0.027f,
                (z - 680f) * 0.023f) - 0.5f) * 2f;
            float ridges = Mathf.Pow(1f - ridgeNoise, 2.7f) * 12f;
            float rockMask = Mathf.Clamp01(
                Mathf.PerlinNoise(
                    (x - 830f) * 0.011f,
                    (z + 740f) * 0.012f) * 1.45f - 0.3f);
            float rockPlateaus = ridges * rockMask;

            float terrace = Mathf.Round(
                Mathf.PerlinNoise(
                    (x + 940f) * 0.014f,
                    (z - 810f) * 0.014f) * 4f) / 4f;
            float industrialShelf = (terrace - 0.48f) * 6.2f;
            float fault = -4.8f * Mathf.Exp(
                -Mathf.Pow(
                    x + 18f - Mathf.Sin(z * 0.065f) * 7f,
                    2f) / 115f);
            float basin = -3.8f * Mathf.Exp(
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
                + lake;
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
                    + Mathf.Sin((z - 14f) * 0.048f) * 8f
                    - z * 0.035f;
            }

            return Mathf.Sin((z + 18f) * 0.075f) * 18f - 8f;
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
                new Vector3(24f, 1f, 24f),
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
                76f,
                34,
                18f,
                13f,
                4101);
            BuildBackdropRing(
                root,
                material,
                91f,
                42,
                28f,
                17f,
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
            System.Random random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                float radialOffset = (float)random.NextDouble() * 7f - 3.5f;
                float currentRadius = radius + radialOffset;
                float height = maximumHeight
                    * (0.62f + (float)random.NextDouble() * 0.55f);
                float width = maximumWidth
                    * (0.7f + (float)random.NextDouble() * 0.65f);
                Vector3 position = new Vector3(
                    Mathf.Sin(angle) * currentRadius,
                    TerrainBottom + height * 0.72f,
                    Mathf.Cos(angle) * currentRadius);
                GameObject mountain = BuildRockObject(
                    root,
                    "Distant Mountain",
                    position,
                    new Vector3(width, height * 0.52f, width * 0.82f),
                    material,
                    seed + i * 23,
                    false);
                mountain.transform.rotation = Quaternion.Euler(
                    (float)random.NextDouble() * 8f - 4f,
                    angle * Mathf.Rad2Deg
                        + (float)random.NextDouble() * 24f - 12f,
                    (float)random.NextDouble() * 8f - 4f);
            }
        }

        private static void BuildWaterBodies(Transform root, Terrain terrain)
        {
            Material lakeWater = CreateWaterMaterial(false);
            Material riverWater = CreateWaterMaterial(true);
            Material lakeEdge = CreateWaterEdgeMaterial(false);
            Material riverEdge = CreateWaterEdgeMaterial(true);
            Material lakeBottom = CreateWaterBottomMaterial(false);
            Material riverBottom = CreateWaterBottomMaterial(true);
            BuildRiverBanks(root);
            BuildRiverSurface(root, riverWater, riverEdge, riverBottom);
            BuildLakeSurface(
                root,
                terrain,
                lakeWater,
                lakeEdge,
                lakeBottom);
            BuildWaterReflectionProbe(root);
            WaterInteraction interaction = root.GetComponent<WaterInteraction>();
            if (interaction == null)
            {
                interaction = root.gameObject.AddComponent<WaterInteraction>();
            }
            interaction.Initialize(root);
        }

        private static void BuildRiverBanks(Transform root)
        {
            Material bankMaterial = CreateGroundMaterial(
                "river_bank_surface",
                new Color(0.34f, 0.29f, 0.2f),
                0f,
                0.16f);
            BuildRiverBankStrip(root, -1f, bankMaterial);
            BuildRiverBankStrip(root, 1f, bankMaterial);
        }

        private static void BuildRiverBankStrip(
            Transform root,
            float side,
            Material material)
        {
            const int segments = 72;
            const float innerWidth = 6.6f;
            const float outerWidth = 14f;
            Vector3[] vertices = new Vector3[(segments + 1) * 2];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float z = Mathf.Lerp(-67f, 67f, t);
                float centerX = RiverCenter(z);
                float innerX = centerX + side * innerWidth;
                float outerX = centerX + side * outerWidth;
                float leftX = Mathf.Min(innerX, outerX);
                float rightX = Mathf.Max(innerX, outerX);
                int index = i * 2;
                vertices[index] = new Vector3(
                    leftX,
                    SampleDesignedHeight(leftX, z) + 0.035f,
                    z);
                vertices[index + 1] = new Vector3(
                    rightX,
                    SampleDesignedHeight(rightX, z) + 0.035f,
                    z);
                uv[index] = new Vector2(0f, t * 16f);
                uv[index + 1] = new Vector2(1f, t * 16f);
            }

            int triangleIndex = 0;
            for (int i = 0; i < segments; i++)
            {
                int index = i * 2;
                triangles[triangleIndex++] = index;
                triangles[triangleIndex++] = index + 2;
                triangles[triangleIndex++] = index + 1;
                triangles[triangleIndex++] = index + 1;
                triangles[triangleIndex++] = index + 2;
                triangles[triangleIndex++] = index + 3;
            }

            CreateWaterMeshObject(
                side < 0f ? "River Bank West" : "River Bank East",
                root,
                vertices,
                uv,
                triangles,
                material);
        }

        private static void BuildRiverSurface(
            Transform root,
            Material waterMaterial,
            Material edgeMaterial,
            Material bottomMaterial)
        {
            const int lengthSegments = 144;
            const int widthSegments = 10;
            const float edgeDepth = 0.58f;
            int stride = widthSegments + 1;
            Vector3[] vertices = new Vector3[(lengthSegments + 1) * stride];
            Vector2[] uv = new Vector2[vertices.Length];
            Color[] colors = new Color[vertices.Length];
            int[] triangles = new int[lengthSegments * widthSegments * 6];
            Vector3[] edgeVertices = new Vector3[(lengthSegments + 1) * 4];
            Vector2[] edgeUv = new Vector2[edgeVertices.Length];
            int[] edgeTriangles = new int[lengthSegments * 12];
            Vector3[] bottomVertices = new Vector3[vertices.Length];
            Vector2[] bottomUv = new Vector2[vertices.Length];
            int[] bottomTriangles = new int[triangles.Length];

            for (int i = 0; i <= lengthSegments; i++)
            {
                float t = i / (float)lengthSegments;
                float z = Mathf.Lerp(-67f, 67f, t);
                float centerX = RiverCenter(z);
                float centerY = SampleDesignedHeight(centerX, z) + 1.15f;
                float leftX = FindRiverShoreX(centerX, z, centerY, -1f);
                float rightX = FindRiverShoreX(centerX, z, centerY, 1f);
                float leftBottomY = Mathf.Min(
                    centerY - edgeDepth,
                    SampleDesignedHeight(leftX, z) - 0.08f);
                float rightBottomY = Mathf.Min(
                    centerY - edgeDepth,
                    SampleDesignedHeight(rightX, z) - 0.08f);
                int edgeIndex = i * 4;
                edgeVertices[edgeIndex] = new Vector3(
                    leftX,
                    centerY + 0.01f,
                    z);
                edgeVertices[edgeIndex + 1] = new Vector3(
                    leftX,
                    leftBottomY,
                    z);
                edgeVertices[edgeIndex + 2] = new Vector3(
                    rightX,
                    centerY + 0.01f,
                    z);
                edgeVertices[edgeIndex + 3] = new Vector3(
                    rightX,
                    rightBottomY,
                    z);
                edgeUv[edgeIndex] = new Vector2(t * 24f, 0f);
                edgeUv[edgeIndex + 1] = new Vector2(t * 24f, 1f);
                edgeUv[edgeIndex + 2] = new Vector2(t * 24f, 0f);
                edgeUv[edgeIndex + 3] = new Vector2(t * 24f, 1f);
                for (int j = 0; j <= widthSegments; j++)
                {
                    float widthT = j / (float)widthSegments;
                    int index = i * stride + j;
                    float x = Mathf.Lerp(leftX, rightX, widthT);
                    float groundHeight = SampleDesignedHeight(x, z);
                    float depth = Mathf.Max(0f, centerY - groundHeight);
                    float depthFactor = Mathf.SmoothStep(
                        0f,
                        1f,
                        Mathf.InverseLerp(0.18f, 1.18f, depth));
                    float edgeMask = Mathf.SmoothStep(
                        0f,
                        1f,
                        Mathf.InverseLerp(
                            0.68f,
                            1f,
                            Mathf.Abs(widthT - 0.5f) * 2f));
                    vertices[index] = new Vector3(
                        x,
                        centerY,
                        z);
                    uv[index] = new Vector2(widthT, t * 24f);
                    colors[index] = new Color(
                        depthFactor,
                        edgeMask,
                        Mathf.PerlinNoise(t * 5f, widthT * 3f),
                        1f);
                    bottomVertices[index] = new Vector3(
                        x,
                        Mathf.Min(
                            centerY - edgeDepth,
                            groundHeight - 0.08f),
                        z);
                    bottomUv[index] = new Vector2(widthT, 0f);
                }
            }

            int triangleIndex = 0;
            for (int i = 0; i < lengthSegments; i++)
            {
                for (int j = 0; j < widthSegments; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = b + 1;
                    int d = a + 1;
                    triangles[triangleIndex++] = a;
                    triangles[triangleIndex++] = c;
                    triangles[triangleIndex++] = b;
                    triangles[triangleIndex++] = a;
                    triangles[triangleIndex++] = d;
                    triangles[triangleIndex++] = c;

                    bottomTriangles[triangleIndex - 6] = a;
                    bottomTriangles[triangleIndex - 5] = c;
                    bottomTriangles[triangleIndex - 4] = b;
                    bottomTriangles[triangleIndex - 3] = a;
                    bottomTriangles[triangleIndex - 2] = d;
                    bottomTriangles[triangleIndex - 1] = c;
                }
            }

            int edgeTriangleIndex = 0;
            for (int i = 0; i < lengthSegments; i++)
            {
                int current = i * 4;
                int next = (i + 1) * 4;

                edgeTriangles[edgeTriangleIndex++] = current;
                edgeTriangles[edgeTriangleIndex++] = next;
                edgeTriangles[edgeTriangleIndex++] = current + 1;
                edgeTriangles[edgeTriangleIndex++] = current + 1;
                edgeTriangles[edgeTriangleIndex++] = next;
                edgeTriangles[edgeTriangleIndex++] = next + 1;

                edgeTriangles[edgeTriangleIndex++] = current + 2;
                edgeTriangles[edgeTriangleIndex++] = current + 3;
                edgeTriangles[edgeTriangleIndex++] = next + 2;
                edgeTriangles[edgeTriangleIndex++] = current + 3;
                edgeTriangles[edgeTriangleIndex++] = next + 3;
                edgeTriangles[edgeTriangleIndex++] = next + 2;
            }

            CreateWaterMeshObject(
                "Continuous River",
                root,
                vertices,
                uv,
                triangles,
                waterMaterial,
                colors);
            CreateWaterMeshObject(
                "Continuous River Edge",
                root,
                edgeVertices,
                edgeUv,
                edgeTriangles,
                edgeMaterial);
            CreateWaterMeshObject(
                "Continuous River Bottom",
                root,
                bottomVertices,
                bottomUv,
                bottomTriangles,
                bottomMaterial);
        }

        private static void BuildLakeSurface(
            Transform root,
            Terrain terrain,
            Material waterMaterial,
            Material edgeMaterial,
            Material bottomMaterial)
        {
            const int ringCount = 18;
            const int sideSegments = 96;
            const float edgeDepth = 0.58f;
            int verticesPerRing = sideSegments + 1;
            float centerY = SampleDesignedHeight(-43f, 38f) + 1.15f;
            Vector3[] vertices = new Vector3[1 + ringCount * verticesPerRing];
            Vector2[] uv = new Vector2[vertices.Length];
            Color[] colors = new Color[vertices.Length];
            Vector3[] bottomVertices = new Vector3[vertices.Length];
            Vector2[] bottomUv = new Vector2[vertices.Length];
            Vector3[] edgeVertices = new Vector3[(sideSegments + 1) * 2];
            Vector2[] edgeUv = new Vector2[edgeVertices.Length];
            int[] edgeTriangles = new int[sideSegments * 6];
            float[] shoreRatios = new float[sideSegments + 1];
            int[] triangles = new int[
                sideSegments * 3
                + (ringCount - 1) * sideSegments * 6];
            vertices[0] = new Vector3(-43f, centerY, 38f);
            uv[0] = new Vector2(0.5f, 0.5f);
            colors[0] = new Color(1f, 0f, 0f, 1f);
            bottomVertices[0] = new Vector3(
                -43f,
                SampleDesignedHeight(-43f, 38f) - 0.06f,
                38f);
            bottomUv[0] = new Vector2(0.5f, 0f);
            for (int side = 0; side <= sideSegments; side++)
            {
                float angle = side * Mathf.PI * 2f / sideSegments;
                shoreRatios[side] = FindLakeShoreT(angle, centerY);
            }

            for (int ring = 1; ring <= ringCount; ring++)
            {
                float ringRatio = ring / (float)ringCount;
                for (int side = 0; side <= sideSegments; side++)
                {
                    float angle = side * Mathf.PI * 2f / sideSegments;
                    int index = 1 + (ring - 1) * verticesPerRing + side;
                    float radial = shoreRatios[side] * ringRatio;
                    float x = -43f + Mathf.Sin(angle) * 17f * radial;
                    float z = 38f + Mathf.Cos(angle) * 12.5f * radial;
                    float depth = Mathf.Max(
                        0f,
                        centerY - SampleDesignedHeight(x, z));
                    float depthFactor = Mathf.SmoothStep(
                        0f,
                        1f,
                        Mathf.InverseLerp(0.25f, 4.8f, depth));
                    vertices[index] = new Vector3(
                        x,
                        centerY + 0.04f,
                        z);
                    uv[index] = new Vector2(
                        0.5f + Mathf.Sin(angle) * 0.5f * radial,
                        0.5f + Mathf.Cos(angle) * 0.5f * radial);
                    colors[index] = new Color(
                        depthFactor,
                        Mathf.SmoothStep(
                            0f,
                            1f,
                            Mathf.InverseLerp(0.76f, 1f, ringRatio)),
                        0f,
                        1f);
                    bottomVertices[index] = new Vector3(
                        x,
                        Mathf.Min(
                            centerY - edgeDepth,
                            SampleDesignedHeight(x, z) - 0.08f),
                        z);
                    bottomUv[index] = new Vector2(uv[index].x, 0f);
                }
            }

            int triangleIndex = 0;
            int firstRing = 1;
            for (int side = 0; side < sideSegments; side++)
            {
                triangles[triangleIndex++] = 0;
                triangles[triangleIndex++] = firstRing + side;
                triangles[triangleIndex++] = firstRing + side + 1;
            }

            for (int ring = 1; ring < ringCount; ring++)
            {
                int inner = 1 + (ring - 1) * verticesPerRing;
                int outer = 1 + ring * verticesPerRing;
                for (int side = 0; side < sideSegments; side++)
                {
                    int a = inner + side;
                    int b = outer + side;
                    int c = outer + side + 1;
                    int d = inner + side + 1;
                    triangles[triangleIndex++] = a;
                    triangles[triangleIndex++] = b;
                    triangles[triangleIndex++] = c;
                    triangles[triangleIndex++] = a;
                    triangles[triangleIndex++] = c;
                    triangles[triangleIndex++] = d;
                }
            }

            int outerRing = 1 + (ringCount - 1) * verticesPerRing;
            for (int side = 0; side <= sideSegments; side++)
            {
                Vector3 top = vertices[outerRing + side];
                float bottomY = Mathf.Min(
                    centerY - edgeDepth,
                    SampleDesignedHeight(top.x, top.z) - 0.08f);
                int index = side * 2;
                edgeVertices[index] = new Vector3(
                    top.x,
                    centerY + 0.04f,
                    top.z);
                edgeVertices[index + 1] = new Vector3(
                    top.x,
                    bottomY,
                    top.z);
                edgeUv[index] = new Vector2(side * 24f / sideSegments, 0f);
                edgeUv[index + 1] = new Vector2(
                    side * 24f / sideSegments,
                    1f);
            }

            int edgeTriangleIndex = 0;
            for (int side = 0; side < sideSegments; side++)
            {
                int current = side * 2;
                int next = (side + 1) * 2;
                edgeTriangles[edgeTriangleIndex++] = current;
                edgeTriangles[edgeTriangleIndex++] = next;
                edgeTriangles[edgeTriangleIndex++] = current + 1;
                edgeTriangles[edgeTriangleIndex++] = current + 1;
                edgeTriangles[edgeTriangleIndex++] = next;
                edgeTriangles[edgeTriangleIndex++] = next + 1;
            }

            CreateWaterMeshObject(
                "Crater Lake",
                root,
                vertices,
                uv,
                triangles,
                waterMaterial,
                colors);
            CreateWaterMeshObject(
                "Crater Lake Edge",
                root,
                edgeVertices,
                edgeUv,
                edgeTriangles,
                edgeMaterial);
            CreateWaterMeshObject(
                "Crater Lake Bottom",
                root,
                bottomVertices,
                bottomUv,
                triangles,
                bottomMaterial);
        }

        private static float FindRiverShoreX(
            float centerX,
            float z,
            float waterLevel,
            float side)
        {
            const int steps = 56;
            const float maximumDistance = 8.5f;
            float previousDistance = 0f;
            for (int i = 0; i <= steps; i++)
            {
                float distance = maximumDistance * i / steps;
                float x = centerX + side * distance;
                if (SampleDesignedHeight(x, z) >= waterLevel - 0.035f)
                {
                    if (i == 0)
                    {
                        return centerX + side * 0.18f;
                    }

                    float low = previousDistance;
                    float high = distance;
                    for (int iteration = 0; iteration < 7; iteration++)
                    {
                        float middle = (low + high) * 0.5f;
                        if (SampleDesignedHeight(
                            centerX + side * middle,
                            z) >= waterLevel - 0.035f)
                        {
                            high = middle;
                        }
                        else
                        {
                            low = middle;
                        }
                    }
                    return centerX + side * high;
                }

                previousDistance = distance;
            }

            return centerX + side * maximumDistance;
        }

        private static float FindLakeShoreT(float angle, float waterLevel)
        {
            const int steps = 56;
            const float maximumT = 1.12f;
            float previousT = 0f;
            for (int i = 0; i <= steps; i++)
            {
                float t = maximumT * i / steps;
                float x = -43f + Mathf.Sin(angle) * 17f * t;
                float z = 38f + Mathf.Cos(angle) * 12.5f * t;
                if (SampleDesignedHeight(x, z) >= waterLevel - 0.04f)
                {
                    if (i == 0)
                    {
                        return 0.08f;
                    }

                    float low = previousT;
                    float high = t;
                    for (int iteration = 0; iteration < 7; iteration++)
                    {
                        float middle = (low + high) * 0.5f;
                        float middleX = -43f + Mathf.Sin(angle) * 17f * middle;
                        float middleZ = 38f + Mathf.Cos(angle) * 12.5f * middle;
                        if (SampleDesignedHeight(middleX, middleZ)
                            >= waterLevel - 0.04f)
                        {
                            high = middle;
                        }
                        else
                        {
                            low = middle;
                        }
                    }
                    return high;
                }

                previousT = t;
            }

            return maximumT;
        }

        private static void CreateWaterMeshObject(
            string name,
            Transform root,
            Vector3[] vertices,
            Vector2[] uv,
            int[] triangles,
            Material material,
            Color[] colors = null)
        {
            Mesh mesh = new Mesh();
            mesh.name = name + " Mesh";
            mesh.vertices = vertices;
            mesh.uv = uv;
            if (colors != null)
            {
                mesh.colors = colors;
            }
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            GameObject water = new GameObject(name);
            water.transform.SetParent(root, false);
            MeshFilter filter = water.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = water.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
        }

        private static Material CreateWaterMaterial(bool clipRiverUnderLake)
        {
            Material cached = clipRiverUnderLake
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
            material.name = clipRiverUnderLake
                ? "Animated River Water"
                : "Animated Lake Water";
            material.renderQueue = clipRiverUnderLake ? 3001 : 3000;

            if (material.HasProperty("_ShallowColor"))
            {
                material.SetColor("_ShallowColor", new Color(0.06f, 0.34f, 0.38f, 0.30f));
                material.SetColor("_MidColor", new Color(0.022f, 0.19f, 0.27f, 0.62f));
                material.SetColor("_DeepColor", new Color(0.012f, 0.09f, 0.17f, 0.96f));
                material.SetColor("_ReflectionColor", new Color(0.52f, 0.76f, 0.78f, 1f));
                material.SetColor("_FoamColor", new Color(0.76f, 0.87f, 0.82f, 1f));
                material.SetColor("_SSSColor", new Color(0.08f, 0.42f, 0.34f, 1f));
                material.SetFloat("_SSSIntensity", 0.72f);
                material.SetFloat("_SSSPower", 2.8f);
                material.SetFloat("_RefractionStrength", 0.04f);
                material.SetFloat("_NormalScale1", 0.045f);
                material.SetFloat("_NormalScale2", 0.072f);
                material.SetVector("_Flow1", new Vector4(0.010f, 0.004f, 0f, 0f));
                material.SetVector("_Flow2", new Vector4(-0.006f, 0.009f, 0f, 0f));
                material.SetFloat("_NormalStrength", 0.58f);
                material.SetFloat("_WaveAmplitude", 0.105f);
                material.SetFloat("_WaveLength", 0.16f);
                material.SetFloat("_WaveSpeed", 1.12f);
                material.SetVector("_WaveDirection", new Vector4(0.82f, 0.57f, 0f, 0f));
                material.SetFloat("_DepthFade", 9f);
                material.SetFloat("_DepthFadePower", 1.35f);
                material.SetFloat("_DepthShallowEnd", 0.26f);
                material.SetFloat("_DepthMidEnd", 0.62f);
                material.SetFloat("_ShallowAlphaMultiplier", 0.62f);
                material.SetFloat("_DeepOpacity", 0.98f);
                material.SetFloat("_FresnelPower", 5.2f);
                material.SetFloat("_SpecularPower", 92f);
                material.SetFloat("_SpecularIntensity", 1.35f);
                material.SetFloat("_ReflectionStrength", 0.58f);
                material.SetFloat("_FoamWidth", 0.55f);
                material.SetFloat("_FoamIntensity", 0.58f);
                material.SetFloat(
                    "_LakeClipEnabled",
                    clipRiverUnderLake ? 1f : 0f);
                material.SetVector(
                    "_LakeClipCenter",
                    new Vector4(-43f, 38f, 0f, 0f));
                material.SetVector(
                    "_LakeClipSize",
                    new Vector4(17f, 12.5f, 0f, 0f));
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

            if (clipRiverUnderLake)
            {
                cachedRiverWaterMaterial = material;
                return cachedRiverWaterMaterial;
            }

            cachedWaterMaterial = material;
            return cachedWaterMaterial;
        }

        private static Material CreateWaterEdgeMaterial(bool clipRiverUnderLake)
        {
            Material cached = clipRiverUnderLake
                ? cachedRiverWaterEdgeMaterial
                : cachedWaterEdgeMaterial;
            if (cached != null)
            {
                return cached;
            }

            Material material = CreateWaterVolumeMaterial(
                false,
                clipRiverUnderLake);
            if (clipRiverUnderLake)
            {
                cachedRiverWaterEdgeMaterial = material;
            }
            else
            {
                cachedWaterEdgeMaterial = material;
            }
            return material;
        }

        private static Material CreateWaterBottomMaterial(bool clipRiverUnderLake)
        {
            Material cached = clipRiverUnderLake
                ? cachedRiverWaterBottomMaterial
                : cachedWaterBottomMaterial;
            if (cached != null)
            {
                return cached;
            }

            Material material = CreateWaterVolumeMaterial(
                true,
                clipRiverUnderLake);
            if (clipRiverUnderLake)
            {
                cachedRiverWaterBottomMaterial = material;
            }
            else
            {
                cachedWaterBottomMaterial = material;
            }
            return material;
        }

        private static Material CreateWaterVolumeMaterial(
            bool bottom,
            bool clipRiverUnderLake)
        {
            Shader shader = Shader.Find("MiniHelldivers/WaterEdge");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            if (shader == null)
            {
                shader = Shader.Find("Legacy Shaders/Transparent/Diffuse");
            }

            Material material = new Material(shader);
            material.name = bottom
                ? clipRiverUnderLake
                    ? "Animated River Bottom"
                    : "Animated Lake Bottom"
                : clipRiverUnderLake
                    ? "Animated River Edge"
                    : "Animated Lake Edge";
            material.renderQueue = bottom
                ? clipRiverUnderLake ? 2996 : 2995
                : clipRiverUnderLake ? 2998 : 2997;

            if (material.HasProperty("_EdgeColor"))
            {
                material.SetColor(
                    "_EdgeColor",
                    bottom
                        ? new Color(0.018f, 0.075f, 0.095f, 0.12f)
                        : new Color(0.035f, 0.18f, 0.21f, 0.48f));
                material.SetColor(
                    "_DeepEdgeColor",
                    new Color(0.008f, 0.055f, 0.09f, 0.94f));
                material.SetColor(
                    "_FoamColor",
                    new Color(0.86f, 0.94f, 0.89f, 1f));
                material.SetFloat("_FoamScale", bottom ? 2f : 3.5f);
                material.SetFloat("_FlowSpeed", bottom ? 0.12f : 0.42f);
                material.SetFloat("_FoamIntensity", bottom ? 0f : 0.30f);
                material.SetFloat("_EdgeAlpha", bottom ? 0.12f : 0.48f);
                material.SetFloat(
                    "_FoamDepthRange",
                    bottom ? 1.2f : 0.85f);
                material.SetFloat(
                    "_ContactSoftness",
                    bottom ? 0.12f : 0.18f);
                material.SetFloat(
                    "_ContactOffset",
                    bottom ? 0.03f : 0.02f);
                material.SetFloat(
                    "_LakeClipEnabled",
                    clipRiverUnderLake ? 1f : 0f);
                material.SetVector(
                    "_LakeClipCenter",
                    new Vector4(-43f, 38f, 0f, 0f));
                material.SetVector(
                    "_LakeClipSize",
                    new Vector4(17f, 12.5f, 0f, 0f));
                if (cachedWaterFoamTexture == null)
                {
                    cachedWaterFoamTexture = CreateWaterFoamTexture(
                        "Water Edge Foam",
                        7,
                        151);
                }
                material.SetTexture("_FoamTex", cachedWaterFoamTexture);
            }
            return material;
        }

        private static Texture2D CreateWaterFoamTexture(
            string textureName,
            int basePeriod,
            int seed)
        {
            const int size = 128;
            Texture2D texture = new Texture2D(
                size,
                size,
                TextureFormat.RGBA32,
                true);
            texture.name = textureName;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 8;
            texture.mipMapBias = 0.1f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float noise = TileableValueNoise(
                        x,
                        y,
                        size,
                        basePeriod,
                        seed);
                    float ripple = Mathf.Sin(
                        x / (float)size * Mathf.PI * 12f
                        + y / (float)size * Mathf.PI * 5f) * 0.5f + 0.5f;
                    float foam = Mathf.Pow(
                        Mathf.Clamp01(noise * 0.72f + ripple * 0.28f),
                        1.4f);
                    foam = Mathf.SmoothStep(0.25f, 0.92f, foam);
                    texture.SetPixel(
                        x,
                        y,
                        new Color(foam, foam, foam, 1f));
                }
            }

            texture.Apply(true, false);
            return texture;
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
                            normal.z * 0.5f + 0.5f,
                            normal.y * 0.5f + 0.5f,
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
            probe.size = new Vector3(138f, 44f, 138f);
            probe.intensity = 0.72f;
            probe.boxProjection = true;
        }

        private static void BuildTerminidTerrain(Transform root, Terrain terrain)
        {
            Material rockMaterial = CreateGroundMaterial(
                "terminid_rock_surface",
                new Color(0.29f, 0.27f, 0.21f),
                0.04f,
                0.14f);
            System.Random random = new System.Random(2718);
            for (int i = 0; i < 72; i++)
            {
                float x = (float)(random.NextDouble() * 116f - 58f);
                float z = (float)(random.NextDouble() * 116f - 58f);
                if (new Vector2(x, z + 10f).magnitude < 13f
                    || Mathf.Abs(x - RiverCenter(z)) < 7.6f
                    || IsInsideLake(x, z, 18f, 13f))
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
            for (int i = 0; i < 34; i++)
            {
                float x = (float)(random.NextDouble() * 112f - 56f);
                float z = (float)(random.NextDouble() * 112f - 56f);
                if (new Vector2(x, z + 10f).magnitude < 14f
                    || Mathf.Abs(x - RiverCenter(z)) < 8.2f
                    || IsInsideLake(x, z, 19f, 14f))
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
                float angle = i * 2.4f;
                float x = Mathf.Sin(angle) * (18f + i * 2.2f);
                float z = Mathf.Cos(angle) * (18f + i * 2.2f);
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
            }
        }

        private static void BuildAutomatonTerrain(Transform root, Terrain terrain)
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

            for (int i = 0; i < 44; i++)
            {
                float x = (float)(random.NextDouble() * 114f - 57f);
                float z = (float)(random.NextDouble() * 114f - 57f);
                if (new Vector2(x, z + 10f).magnitude < 15f
                    || Mathf.Abs(x - RiverCenter(z)) < 7.6f
                    || IsInsideLake(x, z, 19f, 14f))
                {
                    continue;
                }

                float width = 2.5f + (float)random.NextDouble() * 4.7f;
                float height = 1.4f + (float)random.NextDouble() * 4.4f;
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

            for (int i = 0; i < 14; i++)
            {
                float angle = i * 2.6f + 0.4f;
                float x = Mathf.Sin(angle) * (19f + i);
                float z = Mathf.Cos(angle) * (19f + i);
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
            }

            BuildCliffSpires(root, terrain, true);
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
                float ground = GetSurfaceHeight(terrain, x, z);
                float height = 5.5f + i * 0.75f;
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
                        surfacePosition
                            + offset
                            + Vector3.up * fragmentSize * 0.38f,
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
            GameObject pod = new GameObject(menu ? "Menu Drop Pod" : "Reinforcement Pod");
            pod.transform.SetParent(root, false);
            pod.transform.position = position;

            Material hull = RuntimeAssets.GetMaterial("pod_hull", new Color(0.22f, 0.26f, 0.23f), 0.65f, 0.48f);
            Material dark = RuntimeAssets.GetMaterial("pod_dark", new Color(0.055f, 0.065f, 0.06f), 0.8f, 0.42f);
            Material glow = RuntimeAssets.GetMaterial("pod_glow", new Color(0.82f, 0.93f, 0.42f), 0.1f, 0.55f, 3.5f);

            RuntimeAssets.Primitive("Pod Body", PrimitiveType.Cylinder, pod.transform, new Vector3(0f, 2.2f, 0f), new Vector3(1.7f, 2.2f, 1.7f), hull);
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

            Material material = RuntimeAssets.GetMaterial(
                "extraction_zone",
                new Color(0.35f, 0.95f, 0.42f, 0.28f),
                0f,
                0.4f,
                2.5f);

            GameObject disc = RuntimeAssets.Primitive(
                "Extraction Disc",
                PrimitiveType.Cylinder,
                marker.transform,
                Vector3.zero,
                new Vector3(6.4f, 0.025f, 6.4f),
                material);
            Collider collider = disc.GetComponent<Collider>();
            if (collider != null)
            {
                Object.Destroy(collider);
            }

            marker.SetActive(false);
            return marker;
        }
    }
}
