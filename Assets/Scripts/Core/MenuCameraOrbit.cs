using UnityEngine;

namespace MiniHelldivers
{
    public sealed class MenuCameraOrbit : MonoBehaviour
    {
        private Vector3 target;
        private float radius;
        private float speed;

        public void Initialize(Vector3 lookTarget, float orbitRadius, float orbitSpeed)
        {
            target = lookTarget;
            radius = orbitRadius;
            speed = orbitSpeed;
        }

        private void Update()
        {
            float angle = Time.unscaledTime * speed;
            transform.position = target + new Vector3(Mathf.Sin(angle) * radius, 3.2f, Mathf.Cos(angle) * radius);
            transform.LookAt(target + Vector3.up * 1.2f);
        }
    }
}
