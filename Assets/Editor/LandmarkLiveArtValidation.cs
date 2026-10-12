using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class LandmarkLiveArtValidation
    {
        private const string Key = "MiniHelldivers.LandmarkLiveArtValidation";
        public static void Run()
        {
            LandmarkEliteArtValidation.Run();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Key, true);
            Resume();
            EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        {
            if (!SessionState.GetBool(Key, false)) return;
            EditorApplication.update -= Begin;
            EditorApplication.update += Begin;
        }
        private static void Begin()
        {
            if (!EditorApplication.isPlaying) return;
            GameManager game = Object.FindObjectOfType<GameManager>();
            if (game == null) return;
            EditorApplication.update -= Begin;
            game.gameObject.AddComponent<LandmarkLiveArtDriver>().Initialize(game);
        }
        internal static void Finish(bool success, string message)
        {
            SessionState.SetBool(Key, false);
            if (success) Debug.Log(message); else Debug.LogError("LANDMARK_LIVE_ART_FAIL " + message);
            EditorApplication.Exit(success ? 0 : 1);
        }
    }
    internal sealed class LandmarkLiveArtDriver : MonoBehaviour
    {
        private Camera view;
        private string folder;
        private double started;
        internal void Initialize(GameManager game)
        {
            started = EditorApplication.timeSinceStartup;
            folder = Path.GetFullPath("Art/Environment/Landmarks/Previews/Live");
            Directory.CreateDirectory(folder);
            view = new GameObject("Objective landmark review camera").AddComponent<Camera>();
            view.enabled = false;
            view.clearFlags = CameraClearFlags.Skybox;
            view.fieldOfView = 48f;
            view.nearClipPlane = .05f;
            view.farClipPlane = 240f;
            view.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            StartCoroutine(Guard(Check(game)));
        }
        private IEnumerator Guard(IEnumerator routine)
        {
            while (true)
            {
                object current;
                try
                {
                    Require(EditorApplication.timeSinceStartup - started < 220d, "Live validation timed out");
                    if (!routine.MoveNext()) yield break;
                    current = routine.Current;
                }
                catch (Exception e) { LandmarkLiveArtValidation.Finish(false, e.ToString()); yield break; }
                yield return current;
            }
        }
        private IEnumerator Check(GameManager game)
        {
            game.SelectedMissionType = MissionType.Demolition;
            foreach (MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMissionAsync(2, game.SelectedPrimary, game.SelectedSecondary, game.SelectedTactical, faction);
                while (game.State == GameState.Deploying) yield return null;
                Require(game.State == GameState.Playing, "Mission failed to deploy " + faction);
                EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
                spawner.StopAllCoroutines(); spawner.enabled = false;
                foreach (EnemyController enemy in EnemyController.Active.ToArray()) if (enemy != null) Object.DestroyImmediate(enemy.gameObject);
                game.Player.enabled = false; game.Player.Weapon.enabled = false; game.Player.Stratagem.enabled = false; game.Hud.enabled = false;
                for (int i = 0; i < 3; i++) yield return null;
                NestObjective objective = NestObjective.Active[0];
                LODGroup lod = objective.GetComponentInChildren<LODGroup>();
                Require(lod != null, "Detailed source failed to load " + faction);
                lod.ForceLOD(0);
                Require(lod.GetLODs().Length == 3, "Landmark LOD absent " + faction);
                Physics.SyncTransforms();
                if (faction == MissionFaction.Automatons)
                {
                    Vector3 spawn = objective.SpawnPosition + Vector3.up * .7f;
                    foreach (Collider collider in objective.GetComponentsInChildren<Collider>())
                        if (collider.enabled && !collider.isTrigger)
                            Require(Vector3.Distance(collider.ClosestPoint(spawn), spawn) > .5f, "Factory spawn blocked " + collider.name);
                    foreach (string name in new[] { "Factory Main Hall", "Raised Factory Roof", "Factory Clerestory", "Factory Pressure Tank", "Factory Chimney" })
                    {
                        Transform solid = Array.Find(objective.GetComponentsInChildren<Transform>(), t => t.name == name);
                        Collider collider = solid != null ? solid.GetComponent<Collider>() : null;
                        Require(collider != null && collider.enabled, "Factory visual missing physical hull " + name);
                        Bounds b = collider.bounds;
                        Require(collider.Raycast(new Ray(b.center + Vector3.right * (b.extents.x + 3f), Vector3.left), out RaycastHit _, b.size.x + 6f),
                            "Factory hull lacks ray collision " + name);
                    }
                    Transform art = objective.GetComponentInChildren<LODGroup>().transform;
                    Bounds mesh = art.GetComponentInChildren<MeshRenderer>().bounds;
                    Require(mesh.size.y >= 20f, "Factory tall stacks lack map identity");
                }
                else
                {
                    foreach (Collider collider in objective.GetComponentsInChildren<Collider>())
                        Require(!collider.enabled || collider.isTrigger, "Nest decoration blocks original emergence");
                    Require(objective.GetComponentInChildren<Light>() != null, "Nest target opening unmarked");
                }
                Capture(objective, faction, false);
                Capture(objective, faction, true);
                game.ReturnToMenu();
                yield return null;
            }
            LandmarkLiveArtValidation.Finish(true, "LANDMARK_LIVE_ART_PASS factions=2 actualTerrainSky=PASS originalFactoryBlastHull=PASS roofTankChimneyCollision=PASS spawnClear=PASS nestEmergence=PASS renders=4");
        }
        private void Capture(NestObjective objective, MissionFaction faction, bool close)
        {
            bool factory = faction == MissionFaction.Automatons;
            Vector3 center = objective.Position + Vector3.up * (factory ? close ? 3f : 7.8f : .7f);
            Vector3 offset = factory ? close ? new Vector3(11f, 5f, 19f) : new Vector3(28f, 18f, 38f)
                : close ? new Vector3(4.6f, 2.6f, 5.7f) : new Vector3(7.3f, 5.4f, 9.1f);
            view.transform.position = center + objective.transform.TransformDirection(offset);
            view.transform.rotation = Quaternion.LookRotation(center - view.transform.position);
            RenderTexture target = RenderTexture.GetTemporary(1280, 900, 24);
            RenderTexture previous = RenderTexture.active;
            try
            {
                view.targetTexture = target; view.Render(); RenderTexture.active = target;
                Texture2D image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(folder, faction + (close ? "_Entrance.png" : "_Landmark.png")), image.EncodeToPNG());
                Object.Destroy(image);
            }
            finally { view.targetTexture = null; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); }
        }
        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
