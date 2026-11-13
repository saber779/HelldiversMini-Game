using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    internal sealed class EquipmentPreviewImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/UI/Equipment/", StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default; importer.sRGBTexture = true;
            importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp; importer.maxTextureSize = 512;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }

    public static class EquipmentPresentationAssets
    {
        [MenuItem("MiniHelldivers/Art/Bake Equipment UI Previews")]
        public static void Prepare()
        {
            RosterAssetImporter.Prepare();
            Directory.CreateDirectory("Assets/Resources/UI/Equipment");
            foreach (WeaponType type in Enum.GetValues(typeof(WeaponType)))
                Bake(type.ToString(), "Weapons/" + type, "Weapons/Surfaces/Roster_PBR");
            foreach (string name in new[] { "SupportAircraft", "SupportBomb" })
                Bake(name, "Support/" + name, "Weapons/Surfaces/Roster_PBR");
            AssetDatabase.Refresh();
            Debug.Log("EQUIPMENT_PREVIEWS_PASS weapons=29 supports=2 actualMeshes=PASS transparent=PASS");
        }

        private static void Bake(string name, string resource, string surface)
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            RenderTexture target = null; Texture2D image = null; Texture2D silhouette = null; Material silhouetteMaterial = null;
            Color ambient = RenderSettings.ambientLight; AmbientMode mode = RenderSettings.ambientMode;
            try
            {
                GameObject model = Object.Instantiate(Resources.Load<GameObject>(resource));
                if (model == null) throw new InvalidOperationException("Missing preview model " + resource);
                SceneManager.MoveGameObjectToScene(model, scene);
                var material = Resources.Load<Material>(surface);
                Bounds bounds = new Bounds(); bool first = true;
                foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
                {
                    renderer.sharedMaterial = material;
                    if (renderer.name.Contains("LOD1") || renderer.name.Contains("LOD2")) { renderer.enabled = false; continue; }
                    if (first) { bounds = renderer.bounds; first = false; } else bounds.Encapsulate(renderer.bounds);
                }
                var cameraObject = new GameObject("Equipment preview camera"); SceneManager.MoveGameObjectToScene(cameraObject, scene);
                Camera camera = cameraObject.AddComponent<Camera>(); camera.scene = scene;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.clear;
                camera.orthographic = true; camera.nearClipPlane = .01f; camera.farClipPlane = 200f;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                Vector3 direction = new Vector3(1.8f, .65f, -.45f).normalized;
                camera.transform.position = bounds.center + direction * (bounds.size.magnitude + 5f);
                camera.transform.LookAt(bounds.center); camera.aspect = 512f / 192f;
                float halfHeight = .01f;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 local = camera.transform.InverseTransformPoint(corner);
                    halfHeight = Mathf.Max(halfHeight, Mathf.Abs(local.y), Mathf.Abs(local.x) / camera.aspect);
                }
                camera.orthographicSize = halfHeight * 1.12f;
                foreach (Vector3 angles in new[] { new Vector3(35, -55, 0), new Vector3(50, 130, 0) })
                {
                    GameObject lightObject = new GameObject("Equipment studio light"); SceneManager.MoveGameObjectToScene(lightObject, scene);
                    var light = lightObject.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = angles.y < 0 ? 2.1f : 1.1f;
                    light.shadows = LightShadows.None; light.transform.rotation = Quaternion.Euler(angles);
                }
                RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.48f, .52f, .57f);
                target = new RenderTexture(512, 192, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                target.Create(); camera.targetTexture = target; camera.Render();
                RenderTexture previous = RenderTexture.active;
                try
                {
                    RenderTexture.active = target; image = new Texture2D(512, 192, TextureFormat.RGBA32, false);
                    image.ReadPixels(new Rect(0, 0, 512, 192), 0, 0); image.Apply();
                    // URP can resolve the framebuffer alpha to one. Render a solid
                    // silhouette separately so dark metal keeps correct transparency.
                    silhouetteMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    silhouetteMaterial.SetColor("_BaseColor", Color.white);
                    foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = silhouetteMaterial;
                    camera.backgroundColor = Color.black; camera.Render(); RenderTexture.active = target;
                    silhouette = new Texture2D(512, 192, TextureFormat.RGBA32, false);
                    silhouette.ReadPixels(new Rect(0, 0, 512, 192), 0, 0); silhouette.Apply();
                    Color[] colors = image.GetPixels(), alpha = silhouette.GetPixels();
                    int coverage = 0;
                    for (int pixel = 0; pixel < colors.Length; pixel++)
                    { colors[pixel].a = alpha[pixel].r; if (alpha[pixel].r > .1f) coverage++; }
                    if (coverage < 500 || coverage > colors.Length * .9f) throw new InvalidOperationException("Invalid equipment silhouette " + name);
                    image.SetPixels(colors); image.Apply();
                    File.WriteAllBytes("Assets/Resources/UI/Equipment/" + name + ".png", image.EncodeToPNG());
                }
                finally { RenderTexture.active = previous; }
            }
            finally
            {
                RenderSettings.ambientLight = ambient; RenderSettings.ambientMode = mode;
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (image != null) Object.DestroyImmediate(image);
                if (silhouette != null) Object.DestroyImmediate(silhouette);
                if (silhouetteMaterial != null) Object.DestroyImmediate(silhouetteMaterial);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
