using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class FieldPrecisionValidation
    {
        private const string Key = "MiniHelldivers.FieldPrecision";
        public static void Prepare()
        {
            PlayerActionAssetSetup.Prepare();
            EnemyQualitySampleSetup.Prepare();
            foreach (string name in new[] { "Soil", "Rock", "Bark" })
            {
                string path = "Assets/Resources/Environment/Surfaces/Detail" + name + "_Normal.png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer == null || importer.textureType != TextureImporterType.NormalMap || importer.sRGBTexture
                    || !importer.mipmapEnabled || importer.anisoLevel != 16)
                    throw new InvalidOperationException("Incorrect detail texture import " + path);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (texture.width != 2048 || texture.height != 2048) throw new InvalidOperationException("Detail texture reduced " + name);
            }
            EnvironmentAssetImporter.PrepareMaterials();
            PlayerActionValidation.ValidateClipQuality();
            foreach (string name in new[] { "TerrainTerminid", "TerrainAutomaton", "Rock", "Bark" })
            {
                var material = Resources.Load<Material>("Environment/Surfaces/" + name);
                if (material.GetTexture("_DetailNormal") == null || ShaderUtil.ShaderHasError(material.shader))
                    throw new InvalidOperationException("Detail surface incomplete " + name);
            }
            foreach (float preference in new[] { .85f, 1f, 1.4f })
                foreach (Vector2 pixels in new[] { new Vector2(960,640),new Vector2(1280,720),new Vector2(1920,1080),new Vector2(2560,1440),new Vector2(3840,2160) })
                {
                    Vector2 canvas = pixels / HudController.ScaleFor(pixels, preference);
                    HudController.DeploymentLayout(canvas, out Rect map, out Rect info);
                    HudController.EquipmentLayout(new Vector2(Mathf.Min(canvas.x-40,1480),canvas.y-222),82,out Rect grid,out Rect detail);
                    if (map.width < 400 || info.xMax > canvas.x || grid.width < 400 || detail.height < 330 || detail.xMax > canvas.x)
                        throw new InvalidOperationException("UI scale preference clips layout " + pixels + " " + preference);
                }
            Directory.CreateDirectory("Art/FieldPrecision");
            File.Copy("Art/CombatEvolution/QualitySamples.asset.json", "Art/FieldPrecision/QualitySamples.asset.json", true);
            Debug.Log("FIELD_PRECISION_ASSETS_PASS clips=40 sculptBakes=2 detailTextures=3 native2K=PASS normalImport=PASS shaders=PASS");
        }
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Key, true); Resume(); EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        { if (SessionState.GetBool(Key, false)) { EditorApplication.update -= Begin; EditorApplication.update += Begin; } }
        private static void Begin()
        {
            if (!EditorApplication.isPlaying) return;
            var game = Object.FindObjectOfType<GameManager>(); if (game == null) return;
            EditorApplication.update -= Begin; game.gameObject.AddComponent<FieldPrecisionDriver>().Initialize(game);
        }
        internal static void Finish(bool ok, string message)
        {
            SessionState.SetBool(Key, false);
            if (ok) Debug.Log(message); else Debug.LogError("FIELD_PRECISION_LIVE_FAIL " + message);
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }

    [DefaultExecutionOrder(10000)]
    internal sealed class FieldPrecisionDriver : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameManager game;
        private PlayerController player;
        private bool sample;
        private static string PreviewDirectory => Environment.GetEnvironmentVariable("FIELD_PRECISION_PREVIEWS")
            ?? "Art/FieldPrecision/Previews";
        private double started;
        private int errors;
        private readonly Vector3 origin = new Vector3(1100, 25, 1100);
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void Set(object target, string field, object value) { target.GetType().GetField(field, Private).SetValue(target, value); }
        private static object Invoke(object target, string name, params object[] args) { return target.GetType().GetMethod(name, Private).Invoke(target, args); }
        internal void Initialize(GameManager manager)
        {
            game = manager; started = EditorApplication.timeSinceStartup;
            Directory.CreateDirectory(PreviewDirectory);
            Application.logMessageReceived += Log; StartCoroutine(Guard(Check()));
        }
        private void Log(string message, string stack, LogType type)
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++; }
        private IEnumerator Guard(IEnumerator work)
        {
            while (true)
            {
                object next;
                try { Require(EditorApplication.timeSinceStartup - started < 420, "Timed out"); if (!work.MoveNext()) yield break; next = work.Current; }
                catch (Exception e) { FieldPrecisionValidation.Finish(false, e.ToString()); yield break; }
                if (next is IEnumerator nested) yield return Guard(nested); else yield return next;
            }
        }
        private void Update()
        {
            if (!sample || player == null) return;
            Vector3 velocity = player.transform.forward * (player.IsRunning ? 7.2f : 2.88f);
            player.GetComponent<CharacterController>().Move((velocity + Vector3.down * 2) * Time.deltaTime);
            Set(player,"horizontalVelocity",velocity);
            player.Camera.transform.SetPositionAndRotation(player.transform.position+new Vector3(0,1.8f,-3),Quaternion.identity);
        }
        private void LateUpdate()
        {
            if (!sample || player == null) return;
            Invoke(player,"UpdateVisualAnimation");
        }
        private IEnumerator Frames(int count) { for (int i = 0; i < count; i++) yield return null; }
        private IEnumerator Check()
        {
            Time.captureDeltaTime = 1f / 60f;
            game.ReviewMapSeed = 20261124;
            foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMissionAsync(3, game.SelectedPrimary, game.SelectedSecondary, game.SelectedTactical, faction);
                while (game.State == GameState.Deploying) yield return null;
                Require(game.State == GameState.Playing, "Mission failed to load");
                var owner = Object.FindObjectOfType<EnemySpawner>(); owner.StopAllCoroutines(); owner.enabled = false;
                foreach (var old in EnemyController.Active.ToArray()) Object.DestroyImmediate(old.gameObject);
                player = game.Player; player.enabled = false; player.Weapon.enabled = false; player.Stratagem.enabled = false; game.Hud.enabled = false;
                var capsule = player.GetComponent<CharacterController>(); capsule.enabled = false;
                if (faction == MissionFaction.Terminids)
                {
                    var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.SetParent(owner.transform, false);
                    floor.transform.position = origin + Vector3.down * .5f; floor.transform.localScale = new Vector3(200, 1, 200);
                    player.transform.SetPositionAndRotation(origin + Vector3.up * .02f, Quaternion.identity);
                    player.Camera.transform.SetPositionAndRotation(origin + new Vector3(0, 2, -3), Quaternion.identity);
                    capsule.enabled = true; sample = true;
                    foreach (WeaponType type in new[] { WeaponType.PrimaryLiberator, WeaponType.SecondaryPeacemaker, WeaponType.TacticalMachineGun })
                        yield return CheckWeapon(type);
                    yield return CheckRun();
                    sample = false;
                    yield return CheckDive(capsule);
                    CaptureEnemies(owner);
                }
                CaptureGround(owner, faction);
                CaptureRoute(owner, faction);
                game.ReturnToMenu(); player = null; yield return Frames(3);
            }
            Require(errors == 0, "Runtime errors: " + errors);
            Time.captureDeltaTime = 0;
            FieldPrecisionValidation.Finish(true, "FIELD_PRECISION_LIVE_PASS weaponFamilies=3 actualReloadAmmo=PASS carryAimReload=PASS handContacts=PASS terrainDetailRendered=2 errors=0");
        }
        private IEnumerator CheckRun()
        {
            player.Weapon.SetWeapon(WeaponType.PrimaryLiberator, true);
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player, false);
            typeof(PlayerController).GetProperty("IsRunning").SetValue(player, true);
            yield return Frames(35);
            var contacts = (PlayerFootPlacement)typeof(PlayerAvatar).GetField("footPlacement", Private).GetValue(player.Avatar);
            Require(contacts != null && player.Avatar.ActionAnimation.CurrentAction == "RunCarry", "Run carry isn't using the authored rig");
            int left = 0, right = 0;
            for (int frame = 0; frame < 65; frame++)
            {
                if (contacts.Left.Planted && contacts.Left.Grounded) left++;
                if (contacts.Right.Planted && contacts.Right.Grounded) right++;
                yield return null;
            }
            CheckContacts(WeaponType.PrimaryLiberator);
            Require(left >= 8 && right >= 8, "Run did not plant both boots");
            CapturePlayer("Rifle_Run");
            Debug.Log("FIELD_RUN_PASS authored=RunCarry leftGroundedFrames=" + left + " rightGroundedFrames=" + right);
            typeof(PlayerController).GetProperty("IsRunning").SetValue(player, false);
        }
        private IEnumerator CheckDive(CharacterController capsule)
        {
            capsule.enabled = false;
            player.transform.SetPositionAndRotation(origin + Vector3.up * .025f, Quaternion.identity);
            capsule.enabled = true;
            player.Weapon.SetWeapon(WeaponType.PrimaryLiberator, true);
            Invoke(player, "BeginDive", Vector3.forward, true);
            Require(player.IsDiving, "Dive did not start");
            bool landed = false, lifted = false;
            for (int frame = 0; frame < 120 && player.IsDiving; frame++)
            {
                Invoke(player, "UpdateDive");
                Invoke(player, "UpdateVisualAnimation");
                if (!player.IsDiveLanding && frame == 12) { CapturePlayer("Rifle_DiveFlight"); lifted = true; }
                if (player.IsDiveLanding && player.DiveLandingProgress > .29f && !landed) { CapturePlayer("Rifle_DiveLanding"); landed = true; }
                yield return null;
            }
            Require(lifted && landed && !player.IsDiving && player.IsProne, "Dive did not complete to prone");
            Require(Vector3.Distance(player.Avatar.RightHandAnchor.position, player.Weapon.RearGrip.position) < .06f,
                "Dive lost the firing hand");
            for (int frame = 0; frame < 25; frame++) { Invoke(player, "UpdateVisualAnimation"); yield return null; }
            var chest = (Transform)typeof(PlayerAvatar).GetField("chest", Private).GetValue(player.Avatar);
            float chestClearance = chest.position.y - origin.y;
            Require(chestClearance > .09f && chestClearance < .34f, "Prone torso missed the floor: " + chestClearance);
            var contacts = (PlayerFootPlacement)typeof(PlayerAvatar).GetField("footPlacement", Private).GetValue(player.Avatar);
            float soleClearance = float.PositiveInfinity;
            foreach (var foot in new[] { contacts.Left, contacts.Right })
                soleClearance = Mathf.Min(soleClearance, Mathf.Min(foot.Ankle.TransformPoint(foot.Heel).y,
                    foot.Ankle.TransformPoint(foot.Toe).y) - origin.y);
            Require(soleClearance > -.035f, "Prone boots intersect the floor: " + soleClearance);
            CapturePlayer("Rifle_DiveProne");
            Debug.Log("FIELD_PRONE_CONTACT_PASS torsoClearance=" + chestClearance.ToString("F3")
                + " soleClearance=" + soleClearance.ToString("F3"));
            Debug.Log("FIELD_DIVE_PASS flight=PASS landing=PASS prone=PASS rearGrip=PASS");
        }
        private IEnumerator CheckWeapon(WeaponType type)
        {
            player.Weapon.SetWeapon(type, true);
            string family = WeaponPose.Family(type).ToString();
            string carry = family == "Rifle" ? "WalkCarry" : "Carry" + family;
            string aim = family == "Rifle" ? "AimPose" : "Aim" + family;
            string reload = family == "Rifle" ? "Reload" : "Reload" + family;
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player, false);
            yield return Frames(50);
            Require(player.Avatar.ActionAnimation.CurrentAction == carry, "Wrong carry: " + type + " " + player.Avatar.ActionAnimation.CurrentAction);
            CheckContacts(type); CapturePlayer(family + "_Carry");
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player, true);
            yield return Frames(50);
            Require(player.Avatar.ActionAnimation.CurrentAction == aim, "Wrong aim: " + type);
            CheckContacts(type); CapturePlayer(family + "_Aim");
            var magazines = (int[])typeof(WeaponSystem).GetField("magazines", Private).GetValue(player.Weapon);
            magazines[(int)type] = Mathf.Max(0, player.Weapon.CurrentSpec.MagazineSize - 5);
            int previous = player.Weapon.MagazineAmmo;
            Invoke(player.Weapon, "TryReload");
            Require(player.Weapon.IsReloading, "Reload did not start " + type);
            bool observed = false, captured = false;
            float elapsed = 0;
            while (player.Weapon.IsReloading)
            {
                yield return null; elapsed += Time.deltaTime;
                observed |= player.Avatar.ActionAnimation.CurrentAction == reload;
                Require(elapsed < player.Weapon.CurrentSpec.ReloadTime + 1, "Reload stuck " + type);
                Require(Vector3.Distance(player.Avatar.RightHandAnchor.position, player.Weapon.RearGrip.position) < .035f, "Reload lost firing hand " + type);
                if (!captured && player.Weapon.ReloadProgress > .47f) { CapturePlayer(family + "_Reload"); captured = true; }
            }
            Require(observed && captured && player.Weapon.MagazineAmmo > previous, "Reload action/ammunition failed " + type);
            yield return Frames(55); CheckContacts(type);
            Debug.Log("WEAPON_FAMILY_LIVE_PASS family=" + family + " carry=" + carry + " aim=" + aim + " reload=" + reload + " completedAmmo=" + player.Weapon.MagazineAmmo);
        }
        private void CheckContacts(WeaponType type)
        {
            float left = Vector3.Distance(player.Avatar.LeftHandAnchor.position, player.Weapon.SupportGrip.position);
            float right = Vector3.Distance(player.Avatar.RightHandAnchor.position, player.Weapon.RearGrip.position);
            Require(left < .16f && right < .035f, "Hands detached " + type + " " + left + "/" + right);
        }
        private void CapturePlayer(string label)
        {
            var camera = ReviewCamera();
            camera.transform.position = player.transform.position + new Vector3(-2.3f, 1.4f, 2.8f);
            camera.transform.LookAt(player.transform.position + Vector3.up * .96f);
            Capture(camera, label); Object.DestroyImmediate(camera.gameObject);
        }
        private void CaptureEnemies(EnemySpawner owner)
        {
            var light = new GameObject("Anatomy inspection key").AddComponent<Light>(); light.type=LightType.Directional;
            light.intensity=1.25f; light.transform.rotation=Quaternion.Euler(42,-34,0);
            var camera=ReviewCamera();
            foreach (EnemyKind kind in new[] { EnemyKind.Scavenger,EnemyKind.Warrior,EnemyKind.Trooper })
            {
                var enemy=EnemyController.Spawn(owner.transform,origin+Vector3.right*12,kind,1,.001f,owner);enemy.enabled=false;
                foreach (LODGroup lod in enemy.GetComponentsInChildren<LODGroup>()) if(lod.enabled)lod.ForceLOD(0);
                for(int i=0;i<15;i++) enemy.AnimationRig.Tick(Vector3.zero,1f/60f,false,false,-1,0,false,null,false);
                Bounds bounds=new Bounds(enemy.Position+Vector3.up,Vector3.zero);bool first=true;
                foreach(SkinnedMeshRenderer skin in enemy.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if(skin.name.EndsWith("LOD1"))continue;
                    if(first){bounds=skin.bounds;first=false;}else bounds.Encapsulate(skin.bounds);
                }
                camera.transform.position=bounds.center+new Vector3(.9f,.45f,1.25f).normalized*bounds.extents.magnitude*2.9f;
                camera.transform.LookAt(bounds.center);Capture(camera,kind+"_Studio");
                camera.transform.position=bounds.center+new Vector3(-.9f,.45f,-1.25f).normalized*bounds.extents.magnitude*2.9f;
                camera.transform.LookAt(bounds.center);Capture(camera,kind+"_Rear");
                if (kind != EnemyKind.Trooper)
                {
                    var closeSkin = Array.Find(enemy.GetComponentsInChildren<SkinnedMeshRenderer>(), x => x.name.EndsWith("LOD0"));
                    var farSkin = Array.Find(enemy.GetComponentsInChildren<SkinnedMeshRenderer>(), x => x.name.EndsWith("LOD1"));
                    Require(closeSkin.sharedMaterials.Length == 2 && closeSkin.sharedMaterials[1].name == "FieldCuticle"
                        && farSkin.sharedMaterials.Length == 1, "Incorrect near/far material slots: " + kind);
                    enemy.AnimationRig.Tick(Vector3.zero,1f/60f,true,false,.29f,0,false,owner.Terrain,true);
                    Require(enemy.AnimationRig.BodyOffset.y < -.055f, "Attack windup does not load the stance: " + kind);
                    enemy.AnimationRig.Tick(Vector3.zero,1f/60f,true,false,.67f,0,false,owner.Terrain,true);
                    Require(enemy.AnimationRig.BodyOffset.y < -.02f, "Attack recovery does not catch weight: " + kind);
                }
                Object.DestroyImmediate(enemy.gameObject);
            }
            Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(light.gameObject);
        }
        private void CaptureGround(EnemySpawner owner, MissionFaction faction)
        {
            Vector3 point = Vector3.zero; bool found = false;
            for (int x = -70; x < 80 && !found; x += 12)
                for (int z = -70; z < 80 && !found; z += 12)
                {
                    Vector3 p = new Vector3(x, 0, z);
                    if (MissionBuilder.GetWaterDepth(p) > .01f) continue;
                    p.y = MissionBuilder.GetSurfaceHeight(owner.Terrain, x, z); point = p; found = true;
                }
            Require(found, "No dry ground for near-field inspection");
            var camera = ReviewCamera(); camera.fieldOfView = 55;
            camera.transform.position = point + new Vector3(1.4f, 2.3f, -1.5f); camera.transform.LookAt(point);
            // Use a fixed unshadowed key for the A/B normal-map check. A patch
            // underneath the canopy can legitimately receive only flat ambient.
            Light oldSun=RenderSettings.sun;
            var key=new GameObject("Surface inspection key").AddComponent<Light>();key.type=LightType.Directional;
            key.intensity=1.1f;key.transform.rotation=Quaternion.Euler(58,-30,0);RenderSettings.sun=key;
            Color32[] detailed=Capture(camera, faction + "_GroundNear");
            Material ground=EnvironmentArt.Surface(faction==MissionFaction.Terminids?"TerrainTerminid":"TerrainAutomaton");
            Texture soilDetail=ground.GetTexture("_DetailNormal"),rockDetail=ground.GetTexture("_RockDetailNormal");
            var flat=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
            flat.SetPixels(new[]{new Color(.5f,.5f,1,1),new Color(.5f,.5f,1,1),new Color(.5f,.5f,1,1),new Color(.5f,.5f,1,1)});flat.Apply();
            try
            {
                ground.SetTexture("_DetailNormal",flat);ground.SetTexture("_RockDetailNormal",flat);
                Color32[] plain=Capture(camera,null);int changed=0;
                for(int i=0;i<plain.Length;i++)if(Math.Abs(plain[i].r-detailed[i].r)+Math.Abs(plain[i].g-detailed[i].g)+Math.Abs(plain[i].b-detailed[i].b)>3)changed++;
                Require(changed>100,"Terrain detail does not reach the rendered ground " + faction+" pixels="+changed);
                Debug.Log("FIELD_DETAIL_RENDER_PASS faction="+faction+" changedPixels="+changed+" native2K=PASS actualGround=PASS");
            }
            finally {ground.SetTexture("_DetailNormal",soilDetail);ground.SetTexture("_RockDetailNormal",rockDetail);Object.DestroyImmediate(flat);RenderSettings.sun=oldSun;Object.DestroyImmediate(key.gameObject);}
            var rock = new GameObject("Rock near-field review"); rock.transform.SetParent(owner.transform, false);
            rock.transform.position = origin + Vector3.right * 8;
            rock.AddComponent<MeshFilter>().sharedMesh = EnvironmentArt.Mesh("Boulder0", "Stone", 0);
            rock.AddComponent<MeshRenderer>().sharedMaterial = EnvironmentArt.Surface("Rock");
            camera.transform.position = rock.transform.position + new Vector3(2, 1.2f, -2);
            camera.transform.LookAt(rock.transform.position + Vector3.up * .45f);
            Capture(camera, faction + "_RockNear"); Object.DestroyImmediate(camera.gameObject);
        }
        private static void CaptureRoute(EnemySpawner owner, MissionFaction faction)
        {
            var camera = ReviewCamera();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = 58f; camera.farClipPlane = 515f;
            Vector3 Point(float x, float z, float height) => new Vector3(x,
                MissionBuilder.GetSurfaceHeight(owner.Terrain, x, z) + height, z);
            var nest = NestObjective.Active[0].Position;
            bool robots = faction == MissionFaction.Automatons;
            Shot("ForestEdge", Point(121, 200, 2.2f), Point(178, 207, 5f));
            Shot("RiverBank", Point(robots ? 23f : -11f, 154, 1.68f), Point(robots ? 5f : -26f, 174, 1f));
            Shot("Compound", Point(nest.x - 19, nest.z - 10, 2.1f), nest + Vector3.up * 3);
            Shot("Horizon", Point(280, 152, 2.3f), Point(380, 167, 8f));
            Object.DestroyImmediate(camera.gameObject);
            void Shot(string section, Vector3 position, Vector3 look)
            {
                camera.transform.position = position;
                camera.transform.LookAt(look);
                Capture(camera, faction + "_Route_" + section);
            }
        }

        private static Camera ReviewCamera()
        {
            var camera = new GameObject("Precision review camera").AddComponent<Camera>(); camera.enabled = false;
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .16f, .19f);
            camera.fieldOfView = 42; camera.nearClipPlane = .04f; camera.farClipPlane = 90;
            return camera;
        }
        private static Color32[] Capture(Camera camera, string label)
        {
            var target = RenderTexture.GetTemporary(1000, 800, 24); var previous = RenderTexture.active;
            var image = new Texture2D(1000, 800, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1000, 800), 0, 0); image.Apply();
                if(label!=null)File.WriteAllBytes(Path.Combine(PreviewDirectory, label + ".png"), image.EncodeToPNG());
                return image.GetPixels32();
            }
            finally { camera.targetTexture = null; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(image); }
        }
        private void OnDestroy() { Application.logMessageReceived -= Log; }
    }
}
