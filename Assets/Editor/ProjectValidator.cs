using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MiniHelldivers.Editor
{
    public static class ProjectValidator
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string UrpAssetPath = "Assets/Settings/MiniHelldiversURP.asset";
        private const string UrpRendererPath = "Assets/Settings/MiniHelldiversRenderer.asset";
        private const string SmokeTestKey = "MiniHelldivers.SmokeTest";
        private const string GameplayPreviewKey = "MiniHelldivers.GameplayPreview";
        private static int smokeFrames;
        private static int gameplayPreviewFrames;
        private static float smokeDiveStartY;
        private static bool smokeDiveRaised;
        private static float smokeHealthBeforeDiveHit;
        private static bool smokeDiveInvincible;
        private static bool smokeNormalStratagemValid;
        private static bool smokeExtractionCodeValid;
        private static bool smokeExtractionBeaconValid;
        private static bool smokeNestExplosiveValid;
        private static bool smokeWaterInteractionValid;

        [InitializeOnLoadMethod]
        private static void ResumeSmokeTestAfterReload()
        {
            if (SessionState.GetBool(SmokeTestKey, false))
            {
                smokeFrames = 0;
                EditorApplication.update -= SmokeTestUpdate;
                EditorApplication.update += SmokeTestUpdate;
            }
        }

        [InitializeOnLoadMethod]
        private static void ResumeGameplayPreviewAfterReload()
        {
            if (SessionState.GetBool(GameplayPreviewKey, false))
            {
                gameplayPreviewFrames = 0;
                EditorApplication.update -= GameplayPreviewUpdate;
                EditorApplication.update += GameplayPreviewUpdate;
            }
        }

        [MenuItem("Mini Helldivers/Setup Project")]
        public static void SetupProject()
        {
            EnsureFolders();
            EnsureUrpAssets();
            EnsureMainScene();

            PlayerSettings.companyName = "Local";
            PlayerSettings.productName = "Mini Helldivers";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;

            QualitySettings.vSyncCount = 1;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Mini Helldivers project setup completed.");
        }

        private static void EnsureUrpAssets()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Settings"))
            {
                AssetDatabase.CreateFolder("Assets", "Settings");
            }

            UniversalRendererData rendererData =
                AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UrpRendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                rendererData.name = "MiniHelldiversRenderer";
                AssetDatabase.CreateAsset(rendererData, UrpRendererPath);
                ResourceReloader.ReloadAllNullIn(
                    rendererData,
                    UniversalRenderPipelineAsset.packagePath);
                EditorUtility.SetDirty(rendererData);
            }

            UniversalRenderPipelineAsset pipeline =
                AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(rendererData);
                pipeline.name = "MiniHelldiversURP";
                AssetDatabase.CreateAsset(pipeline, UrpAssetPath);
            }

            pipeline.supportsCameraDepthTexture = true;
            pipeline.supportsCameraOpaqueTexture = true;
            pipeline.msaaSampleCount = 4;
            pipeline.renderScale = 1f;

            AerialFogFeature fogFeature = null;
            for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
            {
                fogFeature = rendererData.rendererFeatures[i] as AerialFogFeature;
                if (fogFeature != null)
                {
                    break;
                }
            }
            if (fogFeature == null)
            {
                fogFeature = ScriptableObject.CreateInstance<AerialFogFeature>();
                fogFeature.name = "Mini Helldivers Aerial Fog";
                fogFeature.Configure(
                    new Color(0.12f, 0.145f, 0.15f, 1f),
                    0.012f,
                    18f,
                    0.34f,
                    0.06f,
                    -1f,
                    0.72f);
                AssetDatabase.AddObjectToAsset(fogFeature, rendererData);
                rendererData.rendererFeatures.Add(fogFeature);
                rendererData.SetDirty();
            }
            EditorUtility.SetDirty(rendererData);
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Mini Helldivers/Open Main Scene")]
        public static void OpenMainScene()
        {
            SetupProject();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        [MenuItem("Mini Helldivers/Build Windows x64")]
        public static void BuildWindows()
        {
            SetupProject();
            string outputDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Windows"));
            Directory.CreateDirectory(outputDirectory);
            string executablePath = Path.Combine(outputDirectory, "MiniHelldivers.exe");

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new string[] { ScenePath },
                locationPathName = executablePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildPipeline.BuildPlayer(options);
        }

        public static void RunSmokeTest()
        {
            SetupProject();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            smokeFrames = 0;
            SessionState.SetBool(SmokeTestKey, true);
            EditorApplication.update += SmokeTestUpdate;
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Mini Helldivers/Capture Gameplay Preview")]
        public static void CaptureGameplayPreview()
        {
            SetupProject();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            gameplayPreviewFrames = 0;
            SessionState.SetBool(GameplayPreviewKey, true);
            EditorApplication.update -= GameplayPreviewUpdate;
            EditorApplication.update += GameplayPreviewUpdate;
            EditorApplication.isPlaying = true;
        }

        private static void GameplayPreviewUpdate()
        {
            if (!EditorApplication.isPlaying)
            {
                return;
            }

            gameplayPreviewFrames++;
            if (gameplayPreviewFrames == 3)
            {
                GameManager game = Object.FindObjectOfType<GameManager>();
                if (game != null)
                {
                    game.StartMission(
                        1,
                        WeaponType.PrimaryLiberator,
                        WeaponType.SecondaryPeacemaker,
                        WeaponType.TacticalMachineGun,
                        MissionFaction.Terminids);
                }
            }

            if (gameplayPreviewFrames < 24)
            {
                return;
            }

            GameManager manager = Object.FindObjectOfType<GameManager>();
            if (manager == null || manager.Player == null || manager.Player.Camera == null)
            {
                EditorApplication.update -= GameplayPreviewUpdate;
                SessionState.SetBool(GameplayPreviewKey, false);
                EditorApplication.isPlaying = false;
                Debug.LogError("GAMEPLAY_PREVIEW_FAIL: player camera was unavailable.");
                EditorApplication.Exit(1);
                return;
            }

            const int width = 1280;
            const int height = 720;
            RenderTexture renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            manager.Player.Camera.targetTexture = renderTexture;
            manager.Player.Camera.Render();

            RenderTexture.active = renderTexture;
            Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(
                Path.Combine(Application.dataPath, "..", "GameplayPreview.png"),
                image.EncodeToPNG());

            RenderTexture.active = previous;
            manager.Player.Camera.targetTexture = null;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(renderTexture);
            EditorApplication.update -= GameplayPreviewUpdate;
            SessionState.SetBool(GameplayPreviewKey, false);
            EditorApplication.isPlaying = false;
            Debug.Log("GAMEPLAY_PREVIEW_OK");
            EditorApplication.Exit(0);
        }

        [MenuItem("Mini Helldivers/Inspect Imported Avatar")]
        public static void InspectImportedAvatar()
        {
            GameObject source = Resources.Load<GameObject>(
                "Player/TokaiTeio/source/1003_Tokai Teio");
            if (source == null)
            {
                Debug.LogError("AVATAR_INSPECT_FAIL: model resource was not found.");
                EditorApplication.Exit(1);
                return;
            }

            GameObject instance = Object.Instantiate(source);
            instance.name = "Avatar Inspection Instance";
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            SkinnedMeshRenderer[] skinned = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Transform[] bones = instance.GetComponentsInChildren<Transform>(true);
            Bounds bounds = new Bounds(instance.transform.position, Vector3.zero);
            bool hasBounds = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!hasBounds)
                {
                    bounds = renderers[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }

            string materialNames = string.Empty;
            for (int i = 0; i < skinned.Length; i++)
            {
                Material[] materials = skinned[i].sharedMaterials;
                for (int j = 0; j < materials.Length; j++)
                {
                    if (materials[j] != null)
                    {
                        materialNames += materials[j].name + "|";
                    }
                }
            }

            string boneSummary = string.Empty;
            Transform headBone = null;
            Transform tailBone = null;
            Transform rootBone = null;
            string[] wanted =
            {
                "Hips",
                "Spine",
                "Chest",
                "Head",
                "Thigh_L",
                "Knee_L",
                "Arm_L",
                "Elbow_L",
                "Hand_Attach_R",
                "Chara_1003_00_Handle"
            };
            for (int i = 0; i < wanted.Length; i++)
            {
                bool found = false;
                for (int j = 0; j < bones.Length; j++)
                {
                    if (bones[j].name == wanted[i])
                    {
                        found = true;
                        break;
                    }
                }
                boneSummary += wanted[i] + "=" + found + ";";
            }

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i].name == "Head")
                {
                    headBone = bones[i];
                }
                else if (bones[i].name == "Sp_Hi_Tail0_B_00")
                {
                    tailBone = bones[i];
                }
                else if (bones[i].name == "Chara_1003_00_Handle")
                {
                    rootBone = bones[i];
                }
            }

            Vector3 forwardFromTail = headBone != null && tailBone != null
                ? (headBone.position - tailBone.position).normalized
                : Vector3.zero;
            Vector3 headWorld = headBone != null ? headBone.position : Vector3.zero;
            Vector3 tailWorld = tailBone != null ? tailBone.position : Vector3.zero;
            Vector3 rootWorld = rootBone != null ? rootBone.position : Vector3.zero;

            Debug.Log(
                "AVATAR_INSPECT_OK"
                + " renderers=" + renderers.Length
                + " skinned=" + skinned.Length
                + " transforms=" + bones.Length
                + " bounds=" + bounds.size.ToString("F3")
                + " materials=" + materialNames
                + " bones=" + boneSummary
                + " head=" + headWorld.ToString("F3")
                + " tail=" + tailWorld.ToString("F3")
                + " root=" + rootWorld.ToString("F3")
                + " forwardFromTail=" + forwardFromTail.ToString("F3"));

            Transform hand = null;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i].name == "Hand_Attach_L")
                {
                    hand = bones[i];
                    break;
                }
            }

            string leftChain = string.Empty;
            Transform cursor = hand;
            while (cursor != null && leftChain.Length < 240)
            {
                leftChain += cursor.name + " <- ";
                cursor = cursor.parent;
            }
            Debug.Log("AVATAR_LEFT_HAND_CHAIN " + leftChain);

            Object.DestroyImmediate(instance);
            EditorApplication.Exit(0);
        }

        [MenuItem("Mini Helldivers/Capture Avatar Preview")]
        public static void CaptureAvatarPreview()
        {
            GameObject root = new GameObject("Avatar Preview Root");
            PlayerAvatar avatar;
            Transform weaponMount;
            if (!PlayerAvatar.TryCreate(root.transform, null, out avatar, out weaponMount))
            {
                Debug.LogError("AVATAR_PREVIEW_FAIL: avatar could not be created.");
                Object.DestroyImmediate(root);
                EditorApplication.Exit(1);
                return;
            }

            avatar.SetPose(
                0f,
                false,
                false,
                false,
                true,
                avatar.transform.position + avatar.transform.forward * 20f,
                true,
                0f,
                0.016f);
            GameObject previewWeaponPivot = new GameObject("Preview Weapon Pivot");
            previewWeaponPivot.transform.position = weaponMount.position;
            previewWeaponPivot.transform.rotation = Quaternion.LookRotation(
                avatar.transform.forward,
                Vector3.up);
            RuntimeAssets.Primitive(
                "Preview Weapon",
                PrimitiveType.Cube,
                previewWeaponPivot.transform,
                new Vector3(0f, 0f, 0.34f),
                new Vector3(0.16f, 0.15f, 0.72f),
                RuntimeAssets.GetMaterial("preview_weapon", new Color(0.08f, 0.09f, 0.085f), 0.7f, 0.42f));
            Transform chestBone = null;
            Transform leftHandBone = null;
            Transform rightHandBone = null;
            Transform[] allBones = avatar.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allBones.Length; i++)
            {
                if (allBones[i].name == "Chest") chestBone = allBones[i];
                if (allBones[i].name == "Hand_Attach_L") leftHandBone = allBones[i];
                if (allBones[i].name == "Hand_Attach_R") rightHandBone = allBones[i];
            }
            Debug.Log(
                "AVATAR_GRIP_POSITIONS"
                + " mount=" + weaponMount.position.ToString("F3")
                + " chest=" + (chestBone != null ? chestBone.position.ToString("F3") : "missing")
                + " leftHand=" + (leftHandBone != null ? leftHandBone.position.ToString("F3") : "missing")
                + " rightHand=" + (rightHandBone != null ? rightHandBone.position.ToString("F3") : "missing"));
            RuntimeAssets.ScenePrimitive(
                "Preview Ground",
                PrimitiveType.Plane,
                null,
                Vector3.zero,
                new Vector3(5f, 1f, 5f),
                RuntimeAssets.GetMaterial("preview_ground", new Color(0.12f, 0.14f, 0.11f), 0f, 0.1f));

            GameObject cameraObject = new GameObject("Preview Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.transform.position = new Vector3(0.18f, 1.25f, -3.65f);
            camera.transform.LookAt(new Vector3(0f, 0.92f, 0.08f));
            camera.fieldOfView = 42f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.1f, 0.09f);

            GameObject lightObject = new GameObject("Preview Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.35f;
            light.color = new Color(1f, 0.91f, 0.75f);
            lightObject.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

            const int width = 720;
            const int height = 900;
            RenderTexture renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            camera.targetTexture = renderTexture;
            camera.Render();

            RenderTexture.active = renderTexture;
            Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(
                Path.Combine(Application.dataPath, "..", "AvatarPreview.png"),
                image.EncodeToPNG());

            RenderTexture.active = previous;
            camera.targetTexture = null;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(renderTexture);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(lightObject);
            Object.DestroyImmediate(root);
            Debug.Log("AVATAR_PREVIEW_OK");
            EditorApplication.Exit(0);
        }

        [MenuItem("Mini Helldivers/Capture Terrain Preview")]
        public static void CaptureTerrainPreview()
        {
            GameObject root = new GameObject("Terrain Preview Root");
            MissionBuilder.BuildTerrainPreview(root.transform, MissionFaction.Terminids);

            GameObject cameraObject = new GameObject("Terrain Preview Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            UniversalAdditionalCameraData terrainCameraData =
                cameraObject.AddComponent<UniversalAdditionalCameraData>();
            terrainCameraData.renderPostProcessing = true;
            terrainCameraData.antialiasing =
                AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camera.transform.position = new Vector3(-62f, 60f, -76f);
            camera.transform.LookAt(new Vector3(0f, -1f, 2f));
            camera.fieldOfView = 48f;
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 300f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = new Color(0.035f, 0.045f, 0.048f);

            const int width = 1200;
            const int height = 760;
            RenderTexture renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            camera.targetTexture = renderTexture;
            camera.Render();

            RenderTexture.active = renderTexture;
            Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(
                Path.Combine(Application.dataPath, "..", "TerrainPreview.png"),
                image.EncodeToPNG());

            RenderTexture.active = previous;
            camera.targetTexture = null;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(renderTexture);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(root);
            Debug.Log("TERRAIN_PREVIEW_OK");
            EditorApplication.Exit(0);
        }

        [MenuItem("Mini Helldivers/Capture Water Preview")]
        public static void CaptureWaterPreview()
        {
            GameObject root = new GameObject("Water Preview Root");
            MissionBuilder.BuildTerrainPreview(root.transform, MissionFaction.Terminids);

            GameObject cameraObject = new GameObject("Water Preview Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            UniversalAdditionalCameraData waterCameraData =
                cameraObject.AddComponent<UniversalAdditionalCameraData>();
            waterCameraData.renderPostProcessing = true;
            waterCameraData.antialiasing =
                AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camera.transform.position = new Vector3(-20f, 2.4f, 29f);
            camera.transform.LookAt(new Vector3(-39f, 0.35f, 34f));
            camera.fieldOfView = 55f;
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = 260f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = new Color(0.035f, 0.045f, 0.048f);
            camera.depthTextureMode = DepthTextureMode.Depth;

            const int width = 1200;
            const int height = 760;
            RenderTexture renderTexture = new RenderTexture(
                width,
                height,
                24,
                RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            camera.targetTexture = renderTexture;
            camera.Render();

            RenderTexture.active = renderTexture;
            Texture2D image = new Texture2D(
                width,
                height,
                TextureFormat.RGB24,
                false);
            image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(
                Path.Combine(Application.dataPath, "..", "WaterPreview.png"),
                image.EncodeToPNG());

            RenderTexture.active = previous;
            camera.targetTexture = null;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(renderTexture);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(root);
            Debug.Log("WATER_PREVIEW_OK");
            EditorApplication.Exit(0);
        }

        private static void SmokeTestUpdate()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorApplication.update -= SmokeTestUpdate;
                SessionState.SetBool(SmokeTestKey, false);
                Debug.LogError("SMOKE_TEST_FAIL: Play Mode did not start.");
                EditorApplication.Exit(1);
                return;
            }

            smokeFrames++;
            if (smokeFrames == 3)
            {
                GameManager game = Object.FindObjectOfType<GameManager>();
                if (game == null)
                {
                    EditorApplication.update -= SmokeTestUpdate;
                    SessionState.SetBool(SmokeTestKey, false);
                    EditorApplication.isPlaying = false;
                    Debug.LogError("SMOKE_TEST_FAIL: GameManager was not bootstrapped.");
                    EditorApplication.Exit(1);
                    return;
                }

                game.StartMission(
                    5,
                    WeaponType.PrimaryDiligence,
                    WeaponType.SecondarySenator,
                    WeaponType.TacticalLaserCannon,
                    MissionFaction.Automatons);
            }

            if (smokeFrames == 6)
            {
                GameManager game = Object.FindObjectOfType<GameManager>();
                EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
                if (game != null && game.Player != null && spawner != null)
                {
                    smokeDiveStartY = game.Player.transform.position.y;
                    MethodInfo beginDive = typeof(PlayerController).GetMethod(
                        "BeginDive",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    if (beginDive != null)
                    {
                        beginDive.Invoke(
                            game.Player,
                            new object[] { game.Player.transform.forward, true });
                    }

                    EnemyKind[] kinds = (EnemyKind[])System.Enum.GetValues(typeof(EnemyKind));
                    for (int i = 0; i < kinds.Length; i++)
                    {
                        float angle = i * Mathf.PI * 2f / kinds.Length;
                        Vector3 position = game.Player.transform.position
                            + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 12f
                            + Vector3.up * 0.15f;
                        EnemyController.Spawn(
                            game.Mission.transform,
                            position,
                            kinds[i],
                            1f,
                            1f,
                            spawner);
                    }
                }
            }

            if (smokeFrames == 9)
            {
                GameManager game = Object.FindObjectOfType<GameManager>();
                smokeDiveRaised = game != null
                    && game.Player != null
                    && game.Player.transform.position.y > smokeDiveStartY + 0.08f;
                smokeDiveInvincible = game != null
                    && game.Player != null
                    && Mathf.Approximately(game.Player.Health, smokeHealthBeforeDiveHit);
            }

            if (smokeFrames == 10)
            {
                GameManager game = Object.FindObjectOfType<GameManager>();
                if (game != null && game.Player != null && game.Player.Weapon != null)
                {
                    MethodInfo toggle = typeof(WeaponSystem).GetMethod(
                        "ToggleGrenade",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    if (toggle != null)
                    {
                        toggle.Invoke(game.Player.Weapon, null);
                    }
                }
            }

            if (smokeFrames == 11)
            {
                GameManager game = Object.FindObjectOfType<GameManager>();
                if (game != null && game.Player != null && game.Player.Weapon != null)
                {
                    game.Player.Weapon.SetWeapon(WeaponType.PrimaryLiberator, false);
                    game.Player.Weapon.SetWeapon(
                        game.Player.Weapon.GetEquippedWeapon(WeaponSlot.Primary),
                        false);
                }
            }

            if (smokeFrames == 8)
            {
                GameManager game = Object.FindObjectOfType<GameManager>();
                if (game != null && game.Player != null && game.Player.Weapon != null)
                {
                    smokeHealthBeforeDiveHit = game.Player.Health;
                    game.Player.TakeDamage(30f);
                    MethodInfo toggle = typeof(WeaponSystem).GetMethod(
                        "ToggleGrenade",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    if (toggle != null)
                    {
                        toggle.Invoke(game.Player.Weapon, null);
                    }
                }
            }

            if (smokeFrames == 9)
            {
                GameManager game = Object.FindObjectOfType<GameManager>();
                if (game != null && game.Player != null && game.Player.Weapon != null)
                {
                    MethodInfo throwGrenade = typeof(WeaponSystem).GetMethod(
                        "ThrowGrenade",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    if (throwGrenade != null)
                    {
                        throwGrenade.Invoke(game.Player.Weapon, null);
                    }
                }
            }

            if (smokeFrames == 12)
            {
                GameManager game = Object.FindObjectOfType<GameManager>();
                if (game != null && game.Player != null && game.Player.Stratagem != null)
                {
                    MethodInfo completeSequence = typeof(StratagemSystem).GetMethod(
                        "CompleteSequence",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    if (completeSequence != null)
                    {
                        completeSequence.Invoke(game.Player.Stratagem, null);
                    }

                    game.Player.GrantTacticalWeapon();
                    game.Player.Weapon.SetWeapon(
                        game.Player.Weapon.GetEquippedWeapon(WeaponSlot.Primary),
                        false);
                }
            }

            if (smokeFrames == 13)
            {
                GameManager game = Object.FindObjectOfType<GameManager>();
                if (game != null && game.Player != null && game.Player.Stratagem != null)
                {
                    MethodInfo throwBeacon = typeof(StratagemSystem).GetMethod(
                        "ThrowBeacon",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    if (throwBeacon != null)
                    {
                        throwBeacon.Invoke(game.Player.Stratagem, null);
                    }
                }
            }

            if (smokeFrames == 14)
            {
                GameManager game = Object.FindObjectOfType<GameManager>();
                if (game != null && game.Player != null && game.Player.Stratagem != null)
                {
                    StratagemSystem stratagem = game.Player.Stratagem;
                    smokeNormalStratagemValid = stratagem.SequenceIndex == 5
                        && !stratagem.BeaconEquipped
                        && Object.FindObjectsOfType<EagleAirstrikeBeacon>().Length >= 1;

                    stratagem.EnableExtractionBeacon();
                    string[] extractionTokens =
                        stratagem.ExtractionSequenceDisplay.Split(' ');
                    smokeExtractionCodeValid = stratagem.ExtractionBeaconAvailable
                        && stratagem.CurrentStratagem == StratagemType.ExtractionBeacon
                        && extractionTokens.Length == 5;
                    if (smokeExtractionCodeValid)
                    {
                        MethodInfo completeSequence = typeof(StratagemSystem).GetMethod(
                            "CompleteSequence",
                            BindingFlags.Instance | BindingFlags.NonPublic);
                        MethodInfo throwBeacon = typeof(StratagemSystem).GetMethod(
                            "ThrowBeacon",
                            BindingFlags.Instance | BindingFlags.NonPublic);
                        if (completeSequence != null)
                        {
                            completeSequence.Invoke(stratagem, null);
                        }
                        if (throwBeacon != null)
                        {
                            throwBeacon.Invoke(stratagem, null);
                        }

                        EagleAirstrikeBeacon[] beacons =
                            Object.FindObjectsOfType<EagleAirstrikeBeacon>();
                        for (int i = 0; i < beacons.Length; i++)
                        {
                            if (beacons[i] != null
                                && beacons[i].PayloadType == StratagemType.ExtractionBeacon)
                            {
                                smokeExtractionBeaconValid = true;
                                break;
                            }
                        }
                    }

                    NestObjective testNest = NestObjective.Create(
                        game.Mission.transform,
                        new Vector3(110f, 0f, 110f),
                        99,
                        MissionFaction.Terminids);
                    bool weakExplosion = testNest.TryDestroyByExplosion(
                        testNest.Position,
                        3.4f,
                        100f);
                    bool strongExplosion = testNest.TryDestroyByExplosion(
                        testNest.Position + Vector3.up * 0.85f,
                        3.4f,
                        320f);
                    smokeNestExplosiveValid = !weakExplosion
                        && strongExplosion
                        && testNest.IsDestroyed;
                    Object.DestroyImmediate(testNest.gameObject);
                }
            }

            if (smokeFrames < 15)
            {
                return;
            }

            GameManager manager = Object.FindObjectOfType<GameManager>();
            Terrain terrain = Object.FindObjectOfType<Terrain>();
            float maximumWaterDepth = 0f;
            for (float x = -24f; x <= 24f; x += 2f)
            {
                maximumWaterDepth = Mathf.Max(
                    maximumWaterDepth,
                    MissionBuilder.GetWaterDepth(new Vector3(x, 0f, 0f)));
            }
            bool titanPresent = false;
            float lightAgainstHeavy = GameContent.GetArmorDamageMultiplier(
                ArmorClass.Light,
                ArmorClass.Heavy);
            Vector3 lowAimVelocity = ThrowTrajectory.CalculateVelocityFromAim(
                new Vector3(0f, -0.6f, 0.8f),
                15f);
            Vector3 horizontalAimVelocity = ThrowTrajectory.CalculateVelocityFromAim(
                Vector3.forward,
                15f);
            Vector3 highAimVelocity = ThrowTrajectory.CalculateVelocityFromAim(
                new Vector3(0f, 0.6f, 0.8f),
                15f);
            for (int i = 0; i < EnemyController.Active.Count; i++)
            {
                if (EnemyController.Active[i] != null
                    && EnemyController.Active[i].Kind == EnemyKind.Titan
                    && EnemyController.Active[i].ArmorTier == ArmorClass.Heavy)
                {
                    titanPresent = true;
                    break;
                }
            }
            bool robotHeadHittable = false;
            for (int i = 0; i < EnemyController.Active.Count; i++)
            {
                EnemyController enemy = EnemyController.Active[i];
                if (enemy == null
                    || enemy.IsDead
                    || enemy.Faction != MissionFaction.Automatons)
                {
                    continue;
                }

                Vector3 rayOrigin = enemy.HeadHitboxWorldPosition + Vector3.up * 0.8f;
                RaycastHit hit;
                if (Physics.Raycast(
                    rayOrigin,
                    Vector3.down,
                    out hit,
                    2f,
                    ~0,
                    QueryTriggerInteraction.Collide)
                    && hit.collider.GetComponentInParent<EnemyController>() == enemy)
                {
                    robotHeadHittable = true;
                    break;
                }
            }
            bool terrainVaried = false;
            if (terrain != null && terrain.terrainData != null)
            {
                float[,] heights = terrain.terrainData.GetHeights(0, 0, terrain.terrainData.heightmapResolution, terrain.terrainData.heightmapResolution);
                float minimum = 1f;
                float maximum = 0f;
                int stride = Mathf.Max(1, terrain.terrainData.heightmapResolution / 24);
                for (int z = 0; z < terrain.terrainData.heightmapResolution; z += stride)
                {
                    for (int x = 0; x < terrain.terrainData.heightmapResolution; x += stride)
                    {
                        minimum = Mathf.Min(minimum, heights[z, x]);
                        maximum = Mathf.Max(maximum, heights[z, x]);
                    }
                }
                terrainVaried = maximum - minimum > 0.12f;
            }

            bool waterSurfaceValid = false;
            WaterInteraction waterInteraction =
                Object.FindObjectOfType<WaterInteraction>();
            GameObject riverObject = GameObject.Find("Continuous River");
            GameObject lakeObject = GameObject.Find("Crater Lake");
            GameObject riverEdgeObject = GameObject.Find("Continuous River Edge");
            GameObject lakeEdgeObject = GameObject.Find("Crater Lake Edge");
            GameObject riverBottomObject = GameObject.Find("Continuous River Bottom");
            GameObject lakeBottomObject = GameObject.Find("Crater Lake Bottom");
            if (riverObject != null
                && lakeObject != null
                && riverEdgeObject != null
                && lakeEdgeObject != null
                && riverBottomObject != null
                && lakeBottomObject != null)
            {
                MeshFilter riverMesh = riverObject.GetComponent<MeshFilter>();
                MeshFilter lakeMesh = lakeObject.GetComponent<MeshFilter>();
                MeshFilter riverEdgeMesh = riverEdgeObject.GetComponent<MeshFilter>();
                MeshFilter lakeEdgeMesh = lakeEdgeObject.GetComponent<MeshFilter>();
                MeshFilter riverBottomMesh = riverBottomObject.GetComponent<MeshFilter>();
                MeshFilter lakeBottomMesh = lakeBottomObject.GetComponent<MeshFilter>();
                MeshRenderer riverRenderer = riverObject.GetComponent<MeshRenderer>();
                MeshRenderer lakeRenderer = lakeObject.GetComponent<MeshRenderer>();
                MeshRenderer riverEdgeRenderer = riverEdgeObject.GetComponent<MeshRenderer>();
                MeshRenderer lakeEdgeRenderer = lakeEdgeObject.GetComponent<MeshRenderer>();
                MeshRenderer riverBottomRenderer = riverBottomObject.GetComponent<MeshRenderer>();
                MeshRenderer lakeBottomRenderer = lakeBottomObject.GetComponent<MeshRenderer>();
                waterSurfaceValid = riverMesh != null
                    && lakeMesh != null
                    && riverEdgeMesh != null
                    && lakeEdgeMesh != null
                    && riverBottomMesh != null
                    && lakeBottomMesh != null
                    && riverRenderer != null
                    && lakeRenderer != null
                    && riverEdgeRenderer != null
                    && lakeEdgeRenderer != null
                    && riverBottomRenderer != null
                    && lakeBottomRenderer != null
                    && riverMesh.sharedMesh.vertexCount >= 1500
                    && lakeMesh.sharedMesh.vertexCount >= 800
                    && riverEdgeMesh.sharedMesh.vertexCount >= 500
                    && lakeEdgeMesh.sharedMesh.vertexCount >= 150
                    && riverRenderer.sharedMaterial.shader.name
                        == "MiniHelldivers/WaterSurface"
                    && lakeRenderer.sharedMaterial.shader.name
                        == "MiniHelldivers/WaterSurface"
                    && riverEdgeRenderer.sharedMaterial.shader.name
                        == "MiniHelldivers/WaterEdge"
                    && lakeEdgeRenderer.sharedMaterial.shader.name
                        == "MiniHelldivers/WaterEdge"
                    && riverBottomRenderer.sharedMaterial.shader.name
                        == "MiniHelldivers/WaterEdge"
                    && lakeBottomRenderer.sharedMaterial.shader.name
                        == "MiniHelldivers/WaterEdge"
                    && riverRenderer.sharedMaterial.GetFloat("_LakeClipEnabled") > 0.5f
                    && lakeRenderer.sharedMaterial.GetFloat("_LakeClipEnabled") < 0.5f
                    && riverMesh.sharedMesh.colors.Length
                        == riverMesh.sharedMesh.vertexCount
                    && lakeMesh.sharedMesh.colors.Length
                        == lakeMesh.sharedMesh.vertexCount;
            }

            if (waterInteraction != null)
            {
                WaterInteraction.EmitRipple(
                    new Vector3(9.5f, 0f, 0f),
                    2f,
                    0.08f,
                    1.2f,
                    8f,
                    2f);
                smokeWaterInteractionValid =
                    waterInteraction.RegisteredWaterRendererCount >= 2
                    && waterInteraction.ActiveRippleCount >= 1;
            }

            bool passed = manager != null
                && manager.State == GameState.Playing
                && manager.Player != null
                && manager.Player.Health > 0f
                && manager.Mission != null
                && Object.FindObjectsOfType<NestObjective>().Length == 5
                && manager.Player.Weapon != null
                && manager.SelectedFaction == MissionFaction.Automatons
                && EnemyController.Active.Count >= 10
                && Object.FindObjectOfType<PlayerAvatar>() != null
                && terrain != null
                && terrainVaried
                && waterSurfaceValid
                && smokeWaterInteractionValid
                && manager.Player.Camera != null
                && (manager.Player.Camera.depthTextureMode & DepthTextureMode.Depth) != 0
                && manager.Player.WeaponMount.parent != null
                && manager.Player.WeaponMount.parent.name == "Hand_Attach_R"
                && smokeDiveRaised
                && smokeDiveInvincible
                && manager.Player.LastDiveHorizontalSpeed >= 9f
                && maximumWaterDepth > 0.8f
                && lightAgainstHeavy < 0.2f
                && titanPresent
                && robotHeadHittable
                && lowAimVelocity.y < -1f
                && Mathf.Abs(horizontalAimVelocity.y) < 0.01f
                && highAimVelocity.y > 1f
                && !manager.Player.Weapon.GrenadeEquipped
                && manager.Player.Weapon.GetEquippedWeapon(WeaponSlot.Primary)
                    == WeaponType.PrimaryDiligence
                && manager.Player.Weapon.GetEquippedWeapon(WeaponSlot.Secondary)
                    == WeaponType.SecondarySenator
                && manager.Player.Weapon.GetEquippedWeapon(WeaponSlot.Tactical)
                    == WeaponType.TacticalLaserCannon
                && manager.Player.Weapon.TacticalUnlocked
                && manager.Player.Weapon.GetThrowableCount(ThrowableType.Stun) > 0
                && manager.Player.Weapon.GetThrowableCount(ThrowableType.HighExplosive) > 0
                && manager.Player.Weapon.GetThrowableCount(ThrowableType.Gas) > 0
                && manager.Player.Weapon.GetThrowableCount(ThrowableType.Incendiary) > 0
                && manager.Player.Weapon.CurrentSpec.Name == "R-63 Diligence"
                && manager.Player.Weapon.SelectedThrowable == ThrowableType.HighExplosive
                && manager.Player.Weapon.GrenadeCount == 2
                && Object.FindObjectsOfType<GrenadeProjectile>().Length >= 1
                && manager.Player.Stratagem != null
                && smokeNormalStratagemValid
                && smokeExtractionCodeValid
                && smokeExtractionBeaconValid
                && smokeNestExplosiveValid
                && Object.FindObjectsOfType<EagleAirstrikeBeacon>().Length >= 1;

            if (manager != null && manager.Player != null)
            {
                Debug.Log(
                    "SMOKE_STATE"
                    + " playerY=" + manager.Player.transform.position.y.ToString("F3")
                    + " diveStartY=" + smokeDiveStartY.ToString("F3")
                    + " diveRaised=" + smokeDiveRaised
                    + " diving=" + manager.Player.IsDiving
                    + " landing=" + manager.Player.IsDiveLanding
                    + " diveInvincible=" + smokeDiveInvincible
                    + " maxWaterDepth=" + maximumWaterDepth.ToString("F2")
                    + " titan=" + titanPresent
                    + " throwY=" + lowAimVelocity.y.ToString("F1")
                    + "/" + horizontalAimVelocity.y.ToString("F1")
                    + "/" + highAimVelocity.y.ToString("F1")
                    + " stratagemBeacon=" + (Object.FindObjectsOfType<EagleAirstrikeBeacon>().Length >= 1)
                    + " normalStratagem=" + smokeNormalStratagemValid
                    + " extractionCode=" + smokeExtractionCodeValid
                    + " extractionBeacon=" + smokeExtractionBeaconValid
                    + " nestExplosive=" + smokeNestExplosiveValid
                    + " grenade=" + manager.Player.Weapon.GrenadeEquipped
                    + " grenadeCount=" + manager.Player.Weapon.GrenadeCount
                    + " weapon=" + manager.Player.Weapon.CurrentSpec.Name
                    + " mount=" + manager.Player.WeaponMount.parent.name
                    + " terrain=" + (terrain != null)
                    + " terrainVaried=" + terrainVaried
                    + " waterSurface=" + waterSurfaceValid
                    + " waterInteraction=" + smokeWaterInteractionValid
                    + " enemies=" + EnemyController.Active.Count
                    + " objectives=" + Object.FindObjectsOfType<NestObjective>().Length
                    + " projectiles=" + Object.FindObjectsOfType<GrenadeProjectile>().Length);
            }

            EditorApplication.update -= SmokeTestUpdate;
            SessionState.SetBool(SmokeTestKey, false);
            EditorApplication.isPlaying = false;

            if (passed)
            {
                Debug.Log("SMOKE_TEST_PASS: terrain, avatar, dive invincibility, armor tiers, Titan, throwables, weapon return, and Eagle beacon are valid.");
                EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError("SMOKE_TEST_FAIL: runtime objects were not initialized as expected.");
                EditorApplication.Exit(1);
            }
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
            {
                AssetDatabase.CreateFolder("Assets", "Scenes");
            }
        }

        private static void EnsureMainScene()
        {
            if (!File.Exists(ScenePath))
            {
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
        }
    }
}
