using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class UiMaterialValidation
    {
        private const string Key = "MiniHelldivers.UiMaterialValidation";
        public static void Run()
        {
            EditorWindow view = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
            view.Show(); view.Focus(); view.maximized = true;
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Key, true); Resume(); EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        { if (SessionState.GetBool(Key, false)) { EditorApplication.update -= Begin; EditorApplication.update += Begin; } }
        private static void Begin()
        {
            if (!EditorApplication.isPlaying) return;
            var game = Object.FindObjectOfType<GameManager>(); if (game == null) return;
            EditorApplication.update -= Begin; new GameObject("UI material validation").AddComponent<UiMaterialValidationDriver>().Begin(game);
        }
        internal static void Finish(bool ok, string message)
        { SessionState.SetBool(Key, false); if (ok) Debug.Log(message); else Debug.LogError("UI_MATERIAL_FAIL " + message); EditorApplication.Exit(ok ? 0 : 1); }
    }

    internal sealed class UiMaterialValidationDriver : MonoBehaviour
    {
        private const BindingFlags Fields = BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags Props = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private GameManager game; private string folder; private double started; private int errors;
        private EditorWindow view; private object group; private int originalSize, builtinCount, addedSizes;
        private PropertyInfo selectedSize;
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void Set(object target, string field, object value) { target.GetType().GetField(field, Fields).SetValue(target, value); }
        private static object Call(object target, string method, params object[] args) { return target.GetType().GetMethod(method, Fields | BindingFlags.Static).Invoke(target, args); }
        internal void Begin(GameManager manager)
        {
            game = manager; started = EditorApplication.timeSinceStartup;
            folder = Path.GetFullPath("Art/FieldPrecision/Previews"); Directory.CreateDirectory(folder);
            Time.captureDeltaTime = 1f / 30f; Application.logMessageReceived += Log;
            StartCoroutine(Guard(Check()));
        }
        private void Log(string message, string stack, LogType type)
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++; }
        private void Restore()
        {
            Time.captureDeltaTime = 0;
            if (view != null && selectedSize != null) selectedSize.SetValue(view, originalSize);
            if (group != null)
                for (int i = 0; i < addedSizes; i++)
                { int custom = (int)group.GetType().GetMethod("GetCustomCount").Invoke(group, null); group.GetType().GetMethod("RemoveCustomSize").Invoke(group, new object[] { builtinCount + custom - 1 }); }
            addedSizes = 0; Application.logMessageReceived -= Log;
        }
        private IEnumerator Guard(IEnumerator work)
        {
            while (true)
            {
                object current;
                try { Require(EditorApplication.timeSinceStartup - started < 360, "Timed out"); if (!work.MoveNext()) yield break; current = work.Current; }
                catch (Exception e) { Restore(); UiMaterialValidation.Finish(false, e.ToString()); yield break; }
                if (current is IEnumerator nested) yield return Guard(nested); else yield return current;
            }
        }
        private void SetGameSize(int width, int height)
        {
            Assembly assembly = typeof(EditorWindow).Assembly;
            if (view == null)
            {
                view = EditorWindow.GetWindow(assembly.GetType("UnityEditor.GameView"));
                selectedSize = view.GetType().GetProperty("selectedSizeIndex", Props); originalSize = (int)selectedSize.GetValue(view);
                Type sizesType = assembly.GetType("UnityEditor.GameViewSizes");
                Type singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                object sizes = singleton.GetProperty("instance", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy).GetValue(null);
                Type groupType = assembly.GetType("UnityEditor.GameViewSizeGroupType");
                group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { Enum.Parse(groupType, "Standalone") });
                builtinCount = (int)group.GetType().GetMethod("GetBuiltinCount").Invoke(group, null);
            }
            Type sizeType = assembly.GetType("UnityEditor.GameViewSize"); Type kindType = assembly.GetType("UnityEditor.GameViewSizeType");
            object size = Activator.CreateInstance(sizeType, Props, null, new[] { Enum.Parse(kindType, "FixedResolution"), (object)width, height, "UI validation " + width + "x" + height }, null);
            int index = builtinCount + (int)group.GetType().GetMethod("GetCustomCount").Invoke(group, null);
            group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { size }); addedSizes++;
            selectedSize.SetValue(view, index); view.Repaint();
        }
        private IEnumerator Capture(string name)
        {
            for (int i = 0; i < 6; i++) yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            for (int i = 0; i < 4; i++) yield return null;
        }
        private void CheckLayout(int width, int height)
        {
            float scale = HudController.ScaleFor(new Vector2(width,height),HudController.InterfaceScale);
            Vector2 canvas = new Vector2(width / scale, height / scale);
            HudController.DeploymentLayout(canvas, out Rect map, out Rect info);
            Require(map.xMin >= 0 && info.xMax <= canvas.x && map.yMax <= canvas.y - 60 && map.width > 400 && info.width >= 300, "Deployment exceeds canvas " + canvas);
            float bodyWidth = Mathf.Min(canvas.x - 40, 1480), bodyHeight = canvas.y - 222;
            float top = 40f;
            HudController.EquipmentLayout(new Vector2(bodyWidth, bodyHeight), top, out Rect grid, out Rect detail);
            Require(grid.width > 400 && detail.width >= 300 && grid.height >= 280, "Equipment too small " + canvas);
            GUIStyle title = new GUIStyle((GUIStyle)game.Hud.GetType().GetField("bodyStyle", Fields).GetValue(game.Hud)) { fontSize = grid.width / 2 < 270 ? 14 : 17, wordWrap = true };
            foreach (WeaponType type in Enum.GetValues(typeof(WeaponType)))
                Require(title.CalcHeight(new GUIContent(GameContent.GetWeapon(type).Name), (grid.width - 10) / 2 - 20) <= 39, "Weapon title clipped " + type + " at " + canvas);
        }
        private IEnumerator Check()
        {
            ValidateAtlas();
            ValidateQualitySamples();
            foreach (WeaponType type in Enum.GetValues(typeof(WeaponType)))
                Require(Resources.Load<Texture2D>("UI/Equipment/" + type) != null, "Missing weapon preview " + type);
            foreach (string shader in new[] { "MiniHelldivers/NaturalGround", "MiniHelldivers/EnvironmentSurface" })
                Require(!ShaderUtil.ShaderHasError(Shader.Find(shader)), "Shader error " + shader);
            Material surface = Resources.Load<Material>("Enemies/Roster/Surfaces/Roster_PBR");
            Require(surface.GetTexture("_OcclusionMap") != null && surface.GetTexture("_EmissionMap") != null, "Enemy maps missing");
            game.OpenMissionSelection();game.OpenDeploymentMap();game.SelectRandomLandingPoint();game.OpenLoadoutMenu();
            foreach (Vector2Int resolution in new[] { new Vector2Int(960, 640), new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560,1440), new Vector2Int(3840,2160) })
            {
                SetGameSize(resolution.x, resolution.y); for (int i = 0; i < 8; i++) yield return null;
                Require(Screen.width == resolution.x && Screen.height == resolution.y, "Game View did not resize " + Screen.width + "x" + Screen.height);
                CheckLayout(resolution.x, resolution.y);
                string suffix = "_" + resolution.x + "x" + resolution.y;
                game.OpenDeploymentMap();game.OpenMissionSelection();yield return Capture("Tasks"+suffix);
                game.BackToMainMenu();game.Hud.OpenSettings();Set(game.Hud,"settingsTab",3);yield return Capture("DisplaySettings"+suffix);
                game.Hud.HandlePauseEscape();game.OpenMissionSelection();game.OpenDeploymentMap();game.OpenLoadoutMenu();
                var scroll=(Vector2[])game.Hud.GetType().GetField("weaponScroll",Fields).GetValue(game.Hud);
                Set(game.Hud, "loadoutPage", 0); Set(game.Hud, "basicWeaponTab", 0);scroll[0]=Vector2.zero;yield return Capture("Primary" + suffix);
                scroll[0]=new Vector2(0,10000);yield return Capture("PrimaryLast" + suffix);
                Set(game.Hud, "basicWeaponTab", 1); yield return Capture("Secondary" + suffix);
                Set(game.Hud, "loadoutPage", 1);scroll[2]=new Vector2(0,10000); game.SetSelectedWeapon(WeaponSlot.Tactical, WeaponType.TacticalSpear); yield return Capture("Tactical" + suffix);
                Set(game.Hud, "loadoutPage", 2); Set(game.Hud,"supportScroll",Vector2.zero); Set(game.Hud,"hasInspectedSupport",false); yield return Capture("SupportEmpty" + suffix);
                Set(game.Hud, "supportScroll", new Vector2(0,10000)); Set(game.Hud,"hasInspectedSupport",true); Set(game.Hud, "inspectedSupport", StratagemType.OrbitalWalkingBarrage); yield return Capture("Support" + suffix);
                foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
                {
                    game.SelectedFaction = faction; game.OpenDeploymentMap(); game.SelectRandomLandingPoint();
                    Vector2 selected = game.SelectedLandingPoint;
                    Require(!game.SetSelectedLandingPoint(Vector2.one * 1000) && game.SelectedLandingPoint == selected, "Invalid landing replaced valid selection");
                    Vector2 screen = (Vector2)Call(game.Hud, "MapWorldToScreen", new Rect(0, 0, 600, 600), selected);
                    Vector2 roundtrip = (Vector2)Call(game.Hud, "MapScreenToWorld", new Rect(0, 0, 600, 600), screen);
                    Require(Vector2.Distance(selected, roundtrip) < .001, "Map coordinates do not round trip");
                    yield return Capture("Deployment_" + faction + suffix); game.BackToLoadoutMenu();
                }
                Debug.Log("UI_RESOLUTION_PASS " + resolution.x + "x" + resolution.y + " scale="+scaleFor(resolution)+" names=PASS pages=PASS landingRoundtrip=PASS invalidLandingRejected=PASS");
            }
            game.ReturnToMenu();
            foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMission(3, game.SelectedPrimary, game.SelectedSecondary, game.SelectedTactical, faction);
                EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>(); spawner.enabled = false; spawner.StopAllCoroutines();
                foreach (EnemyController enemy in EnemyController.Active.ToArray()) Object.DestroyImmediate(enemy.gameObject);
                yield return Capture("Field_" + faction);
                foreach (EnemyKind kind in faction == MissionFaction.Terminids ? new[] { EnemyKind.Warrior, EnemyKind.Charger } : new[] { EnemyKind.Trooper, EnemyKind.Devastator })
                {
                    Vector3 position = game.Player.transform.position + game.Player.transform.forward * 10;
                    position.y = MissionBuilder.GetSurfaceHeight(spawner.Terrain, position.x, position.z);
                    EnemyController enemy = EnemyController.Spawn(spawner.transform, position, kind, 1, .001f, spawner);
                    enemy.enabled = false; foreach (LODGroup lod in enemy.GetComponentsInChildren<LODGroup>()) if (lod.enabled) lod.ForceLOD(0);
                    if (kind == EnemyKind.Warrior || kind == EnemyKind.Trooper)
                        foreach (SkinnedMeshRenderer skin in enemy.GetComponentsInChildren<SkinnedMeshRenderer>())
                            Require(skin.sharedMaterial == Resources.Load<Material>("Enemies/Roster/" + kind + "/Surfaces/Surface"), "Dedicated surface not used: " + kind);
                    for (int i = 0; i < 3; i++) yield return null;
                    RenderSubject(enemy.gameObject, kind.ToString()); Object.DestroyImmediate(enemy.gameObject);
                }
                RenderSubject(game.Player.gameObject, "Player_" + faction);
                game.ReturnToMenu(); yield return null; yield return null;
            }
            Require(errors == 0, "Runtime/GUI errors " + errors);
            Restore(); UiMaterialValidation.Finish(true, "UI_MATERIAL_PASS resolutions=5 fullscreenUpTo4K=PASS dedicatedSurfaces=PASS shaders=PASS errors=0");
        }
        private static float scaleFor(Vector2Int size){return HudController.ScaleFor(size,HudController.InterfaceScale);}
        private void ValidateQualitySamples()
        {
            foreach (string kind in new[] { "Warrior", "Trooper" })
            {
                string path = "Enemies/Roster/" + kind + "/";
                Material material = Resources.Load<Material>(path + "Surfaces/Surface");
                Require(material != null && !ShaderUtil.ShaderHasError(material.shader), "Missing quality material " + kind);
                foreach (string slot in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap" })
                    Require(material.GetTexture(slot) != null, "Missing " + kind + " " + slot);
                foreach (SkinnedMeshRenderer skin in Resources.Load<GameObject>(path + kind).GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    Vector2[] uv = skin.sharedMesh.uv;
                    Require(uv.Length == skin.sharedMesh.vertexCount, "Incomplete surface UV " + kind);
                    foreach (Vector2 point in uv) Require(point.x >= 0f && point.y >= 0f && point.x <= 1f && point.y <= 1f, "Surface UV outside atlas " + kind);
                }
                var texture = new Texture2D(2, 2, TextureFormat.RGB24, false, true);
                try
                {
                    texture.LoadImage(File.ReadAllBytes("Assets/Resources/" + path + "Surfaces/Emission.png"));
                    int lit = 0; Color32[] pixels = texture.GetPixels32();
                    foreach (Color32 pixel in pixels) if (Mathf.Max(pixel.r, pixel.g, pixel.b) > 25) lit++;
                    Require((kind != "Trooper" || lit > 0) && lit < pixels.Length / 12, "Optic emission not isolated " + kind + " pixels=" + lit);
                }
                finally { Object.DestroyImmediate(texture); }
            }
            Debug.Log("ENEMY_QUALITY_SAMPLE_PASS models=2 dedicatedMaps=10 uv0=PASS emissionIsolation=PASS");
        }
        private void ValidateAtlas()
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                texture.LoadImage(File.ReadAllBytes("Assets/Resources/Enemies/Roster/Surfaces/Roster_MetallicSmoothness.png"));
                Require(texture.GetPixelBilinear(.5f, .38f).r > .65f && texture.GetPixelBilinear(.5f, .17f).r < .3f,
                    "Atlas UV direction or metal packing incorrect");
                texture.LoadImage(File.ReadAllBytes("Assets/Resources/Enemies/Roster/Surfaces/Roster_Emission.png"));
                Require(texture.GetPixelBilinear(.5f, .955f).r > .7f && texture.GetPixelBilinear(.5f, .17f).r < .01f,
                    "Optic emission bleeds into armor");
                Debug.Log("SURFACE_ATLAS_PASS uvDirection=PASS metalChannels=PASS emissionIsolation=PASS");
            }
            finally { Object.DestroyImmediate(texture); }
        }
        private void RenderSubject(GameObject subject, string name)
        {
            Bounds bounds = new Bounds(subject.transform.position + Vector3.up, Vector3.one); bool first = true;
            foreach (SkinnedMeshRenderer renderer in subject.GetComponentsInChildren<SkinnedMeshRenderer>())
            { if (renderer.name.EndsWith("LOD1")) continue; if (first) { bounds = renderer.bounds; first = false; } else bounds.Encapsulate(renderer.bounds); }
            var cameraObject = new GameObject("Material verification camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.transform.position = bounds.center + new Vector3(.9f, .3f, 1.4f).normalized * (bounds.size.magnitude * .94f);
            camera.transform.LookAt(bounds.center); camera.fieldOfView = 42; camera.nearClipPlane = .05f;
            RenderTexture target = new RenderTexture(1024, 1024, 24); camera.targetTexture = target; target.Create();
            RenderTexture previous = RenderTexture.active;
            try { camera.Render(); RenderTexture.active = target; var image = new Texture2D(1024, 1024, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0); image.Apply(); File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG()); Object.DestroyImmediate(image); }
            finally { RenderTexture.active = previous; camera.targetTexture = null; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(cameraObject); }
        }
    }
}
