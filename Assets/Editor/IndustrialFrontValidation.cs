using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class IndustrialFrontValidation
    {
        private const string Key = "MiniHelldivers.IndustrialFront.Check";
        internal static readonly EnemyKind[] Roster = { EnemyKind.Charger, EnemyKind.Hunter, EnemyKind.BileSpewer,
            EnemyKind.Titan, EnemyKind.HiveGuard, EnemyKind.BroodCommander, EnemyKind.Stalker, EnemyKind.Shrieker, EnemyKind.PheromoneCaller };
        private static readonly string[] Scenery = { "IndustrialFactory", "CargoContainer", "TrenchWall", "RadarMast", "PipeManifold", "TankWreck", "RuinedTower" };

        public static void Bake()
        {
            foreach (string name in Scenery)
            {
                string group = name == "IndustrialFactory" ? "Landmarks" : "Battlefield";
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/{group}/Source/{name}.fbx");
                var filter = fbx.GetComponentsInChildren<MeshFilter>().Single(x => x.name == name + "_LOD0");
                var asset = AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Resources/Environment/{group}/Meshes/{filter.name}.asset");
                int before = asset.triangles.Length;
                var mesh = new Mesh { name = filter.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(new[] { new CombineInstance { mesh = filter.sharedMesh, transform = filter.transform.localToWorldMatrix } });
                mesh.RecalculateBounds();
                Require(mesh.triangles.Length >= before && mesh.triangles.Length / 3 < 60000, "Invalid near mesh " + name);
                EditorUtility.CopySerialized(mesh, asset); EditorUtility.SetDirty(asset); Object.DestroyImmediate(mesh);
            }
            AssetDatabase.SaveAssets();
            foreach (EnemyKind kind in Roster)
            {
                var asset = Resources.Load<GameObject>($"Enemies/Roster/{kind}/{kind}");
                var skins = asset.GetComponentsInChildren<SkinnedMeshRenderer>();
                var near = skins.Single(x => x.name.EndsWith("LOD0")); var far = skins.Single(x => x.name.EndsWith("LOD1"));
                Require(near.sharedMesh.subMeshCount == 2 && far.sharedMesh.subMeshCount == 1, "Material slots " + kind);
                Require(near.sharedMesh.GetIndexCount(1) > 120 && near.sharedMesh.GetIndexCount(1) < 13200, "Near mesh budget " + kind);
                Require(near.sharedMesh.bindposes.Length == near.bones.Length && far.sharedMesh.bindposes.Length == far.bones.Length, "Rig " + kind);
            }
            var shader = Shader.Find("MiniHelldivers/BattlefieldGroundDetail");
            Require(shader != null && !ShaderUtil.ShaderHasError(shader), "Industrial ground shader");
            Debug.Log("INDUSTRIAL_FRONT_IMPORT_PASS refittedProps=7 closeRigs=9 distantSingleMaterial=PASS shader=PASS");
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
            var game = Object.FindObjectOfType<GameManager>(); if (!game) return;
            EditorApplication.update -= Begin;
            game.gameObject.AddComponent<IndustrialFrontDriver>().Begin(game);
        }
        internal static void Require(bool pass,string message) { if (!pass) throw new InvalidOperationException(message); }
        internal static void Finish(bool pass,string message)
        {
            SessionState.SetBool(Key, false);
            if (pass) Debug.Log(message); else Debug.LogError(message);
            EditorApplication.Exit(pass ? 0 : 1);
        }
    }

    internal sealed class IndustrialFrontDriver : MonoBehaviour
    {
        private GameManager game;
        private int errors;
        private double deadline;
        private string preview;
        internal void Begin(GameManager value)
        {
            game = value;
            deadline = EditorApplication.timeSinceStartup + 220;
            preview = Environment.GetEnvironmentVariable("INDUSTRIAL_FRONT_PREVIEWS") ?? "Art/IndustrialFront/Previews";
            Directory.CreateDirectory(preview);
            Application.logMessageReceived += OnLog; StartCoroutine(CheckSafely(Check()));
        }
        private void OnLog(string condition, string stack, LogType type)
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++; }
        private void OnDestroy() { Application.logMessageReceived -= OnLog; }
        private IEnumerator CheckSafely(IEnumerator work)
        {
            while (true)
            {
                object next;
                try
                {
                    IndustrialFrontValidation.Require(EditorApplication.timeSinceStartup < deadline, "Mission or art check timed out");
                    if (!work.MoveNext()) yield break; next = work.Current;
                }
                catch (Exception ex) { IndustrialFrontValidation.Finish(false, "INDUSTRIAL_FRONT_FAIL " + ex); yield break; }
                if (next is IEnumerator nested) yield return CheckSafely(nested); else yield return next;
            }
        }
        private IEnumerator Check()
        {
            game.ReviewMapSeed = 20261124;
            Time.captureDeltaTime = 1f/60f;
            var camera = new GameObject("Industrial Front proof camera").AddComponent<Camera>();
            camera.enabled = false; camera.fieldOfView = 48; camera.nearClipPlane = .06f; camera.farClipPlane = 450;
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            foreach (MissionFaction faction in new[]{ MissionFaction.Terminids, MissionFaction.Automatons })
            {
                game.StartMissionAsync(3, game.SelectedPrimary, game.SelectedSecondary, game.SelectedTactical, faction);
                while (game.State == GameState.Deploying) yield return null;
                IndustrialFrontValidation.Require(game.State == GameState.Playing, "Deployment " + faction);
                var owner = Object.FindObjectOfType<EnemySpawner>(); owner.StopAllCoroutines(); owner.enabled = false;
                foreach (var enemy in EnemyController.Active.ToArray()) Object.DestroyImmediate(enemy.gameObject);
                game.Player.enabled = false; game.Hud.enabled = false;
                if (faction == MissionFaction.Terminids) yield return CheckRoster(camera, owner);
                else CheckMap(camera, owner.Terrain);
                game.ReturnToMenu(); yield return null; yield return null;
            }
            Time.captureDeltaTime = 0;
            IndustrialFrontValidation.Require(errors == 0, "Unexpected runtime errors: " + errors);
            IndustrialFrontValidation.Finish(true, "INDUSTRIAL_FRONT_LIVE_PASS roster=9 walkAttack=PASS twoSlotDamage=PASS factions=2 industrialRegions=6 groundedDry=PASS errors=0");
        }
        private IEnumerator CheckRoster(Camera camera, EnemySpawner owner)
        {
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f,.14f,.16f);
            var key = new GameObject("Detail studio key").AddComponent<Light>();
            key.type = LightType.Directional; key.intensity = 1.4f; key.transform.rotation = Quaternion.Euler(45,-36,0);
            var origin = new Vector3(1100,38,1100);
            camera.farClipPlane = 32;
            foreach (EnemyKind kind in IndustrialFrontValidation.Roster)
            {
                var enemy = EnemyController.Spawn(owner.transform, origin, kind, 1f, .001f, owner); enemy.enabled = false;
                var skins = enemy.GetComponentsInChildren<SkinnedMeshRenderer>();
                var near = skins.Single(s => s.name.EndsWith("LOD0")); var far = skins.Single(s => s.name.EndsWith("LOD1"));
                foreach (var lod in enemy.GetComponentsInChildren<LODGroup>()) if (lod.enabled) lod.ForceLOD(0);
                for (int i=0; i<12; i++) enemy.AnimationRig.Tick(Vector3.forward*2f,1f/60f,false,false,-1,0,false,null,false);
                for (int i=0; i<8; i++) enemy.AnimationRig.Tick(Vector3.zero,1f/60f,true,false,.31f,0,false,null,false);
                yield return null;
                IndustrialFrontValidation.Require(near.sharedMaterials[1].name == kind + " field cuticle", "Look not applied: " + kind);
                var bounds = near.bounds;
                camera.transform.position = bounds.center + new Vector3(.92f,.42f,1.22f).normalized*bounds.extents.magnitude*2.1f;
                camera.transform.LookAt(bounds.center); Capture(camera, kind.ToString());
                var head = enemy.GetComponentsInChildren<EnemyPartHitbox>().First(x => x.Kind == EnemyPartKind.Head);
                uint baseIndices = near.sharedMesh.GetIndexCount(0), detailIndices = near.sharedMesh.GetIndexCount(1);
                head.Owner.ApplyHit(head.PartIndex, 5000f, ArmorClass.Heavy, head.transform.position, Vector3.forward, out _, out _);
                IndustrialFrontValidation.Require(head.Owner.DestroyedPartCount == 1 && near.sharedMesh.subMeshCount == 2
                    && near.sharedMaterials.Length == 2 && far.sharedMesh.subMeshCount == 1
                    && near.sharedMesh.GetIndexCount(0) < baseIndices && near.sharedMesh.GetIndexCount(1) < detailIndices,
                    "Severed head retained its mesh or lost materials: " + kind);
                Object.DestroyImmediate(enemy.gameObject);
                // Isolate the studio fixtures from the previous creature's severed piece.
                origin += Vector3.right*45f;
            }
            camera.farClipPlane = 450;
            Object.DestroyImmediate(key.gameObject);
        }
        private void CheckMap(Camera camera, Terrain terrain)
        {
            camera.clearFlags = CameraClearFlags.Skybox;
            var sites = Object.FindObjectsOfType<BattlefieldSite>();
            foreach (string theme in BattlefieldArt.AutomatonThemes)
            {
                var site = sites.First(x => x.Theme == theme);
                var surface = site.transform.Find(theme + " Industrial ground finish");
                AuditGround(surface, terrain);
                var loc = site.transform.TransformPoint(new Vector3(9,10,-18));
                camera.transform.position = loc; camera.transform.LookAt(site.transform.position+Vector3.up);
                Capture(camera, theme);
            }
            var factory = Object.FindObjectsOfType<NestObjective>().Select(x => x.transform.Find("Automaton Industrial Factory")).First(x => x != null);
            AuditGround(factory.Find("Factory ground and loading lanes"),terrain);
            camera.transform.position = factory.TransformPoint(new Vector3(20,10,23));
            camera.transform.LookAt(factory.position+Vector3.up*5.5f); Capture(camera,"Factory");
        }
        private static void AuditGround(Transform item, Terrain terrain)
        {
            IndustrialFrontValidation.Require(item && item.GetComponent<Collider>() == null, "Missing or colliding finish");
            var mesh = item.GetComponent<MeshFilter>().sharedMesh;
            var verts = mesh.vertices;
            foreach (int i in mesh.triangles.Distinct())
            {
                var p = item.TransformPoint(verts[i]);
                float height = MissionBuilder.GetSurfaceHeight(terrain,p.x,p.z);
                IndustrialFrontValidation.Require(Mathf.Abs(p.y-height-.051f)<.02f && MissionBuilder.GetWaterDepth(p)<.0181f,
                    "Misplaced decorative surface " + item.name + " " + p);
            }
        }
        private void Capture(Camera camera,string label)
        {
            const int width=1000,height=720;
            var rt = RenderTexture.GetTemporary(width,height,24); var previous = RenderTexture.active;
            var tex = new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt; camera.Render(); RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,width,height),0,0); tex.Apply();
                File.WriteAllBytes(Path.Combine(preview,label+".png"),tex.EncodeToPNG());
            }
            finally { camera.targetTexture=null; RenderTexture.active=previous; RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(tex); }
        }
    }
}
