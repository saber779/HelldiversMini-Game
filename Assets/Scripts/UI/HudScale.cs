using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class HudController
    {
        private float uiScale = 1f;
        private float UiWidth { get { return Screen.width / uiScale; } }
        private float UiHeight { get { return Screen.height / uiScale; } }
        internal static float InterfaceScale
        {
            get { return Mathf.Clamp(PlayerPrefs.GetFloat("InterfaceScale", 1f), .85f, 1.4f); }
            set { PlayerPrefs.SetFloat("InterfaceScale", Mathf.Clamp(value, .85f, 1.4f)); }
        }
        internal static float ScaleFor(Vector2 pixels, float preference = 1f)
        {
            float automatic = Mathf.Max(1f, Mathf.Min(pixels.x / 1600f, pixels.y / 900f));
            return Mathf.Min(automatic * Mathf.Clamp(preference, .85f, 1.4f),
                Mathf.Min(pixels.x / 960f, pixels.y / 640f));
        }
        private Vector3 ProjectToUi(Camera camera, Vector3 world)
        {
            Vector3 point = camera.WorldToScreenPoint(world);
            point.x /= uiScale; point.y /= uiScale;
            return point;
        }
    }
}
