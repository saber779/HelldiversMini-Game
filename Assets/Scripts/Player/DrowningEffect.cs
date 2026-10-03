using UnityEngine;

namespace MiniHelldivers
{
    [RequireComponent(typeof(Camera))]
    public sealed class DrowningEffect : MonoBehaviour
    {
        private float progress;

        public void Initialize()
        {
        }

        public void SetProgress(float value)
        {
            progress = Mathf.Clamp01(value);
        }

        private void OnGUI()
        {
            if (progress <= 0.001f)
            {
                return;
            }

            Color previous = GUI.color;
            float darkness = Mathf.Lerp(0f, 0.92f, progress * progress);
            GUI.color = new Color(0.012f, 0.035f, 0.045f, darkness);
            GUI.depth = -1000;
            GUI.DrawTexture(
                new Rect(0f, 0f, Screen.width, Screen.height),
                Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
