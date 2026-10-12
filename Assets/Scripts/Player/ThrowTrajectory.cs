using UnityEngine;

namespace MiniHelldivers
{
    public static class ThrowTrajectory
    {
        public static Vector3 GetOrigin(PlayerController player)
        {
            return player.WeaponMount!=null ? player.WeaponMount.position
                : player.transform.position + Vector3.up * 1.35f + player.transform.forward * 0.55f;
        }
        public static float GetHorizontalDistance(
            float pitchDegrees,
            float minimumDistance,
            float maximumDistance)
        {
            float horizontalFactor = 1f
                - Mathf.Clamp01(Mathf.Abs(pitchDegrees) / 62f);
            float eased = horizontalFactor * horizontalFactor;
            return Mathf.Lerp(minimumDistance, maximumDistance, eased);
        }

        public static float CalculateLaunchSpeed(
            float distance,
            float launchAngleDegrees)
        {
            float gravity = Mathf.Abs(Physics.gravity.y);
            float speed = Mathf.Sqrt(
                Mathf.Max(0.1f, distance) * gravity
                / Mathf.Max(
                    0.25f,
                    Mathf.Sin(launchAngleDegrees * 2f * Mathf.Deg2Rad)));
            return Mathf.Clamp(speed, 6f, 24f);
        }

        public static Vector3 CalculateVelocity(
            Vector3 horizontalDirection,
            float distance,
            float launchAngleDegrees)
        {
            horizontalDirection.y = 0f;
            if (horizontalDirection.sqrMagnitude < 0.001f)
            {
                return Vector3.zero;
            }

            horizontalDirection.Normalize();
            float speed = CalculateLaunchSpeed(distance, launchAngleDegrees);
            float angle = launchAngleDegrees * Mathf.Deg2Rad;
            return horizontalDirection * (Mathf.Cos(angle) * speed)
                + Vector3.up * (Mathf.Sin(angle) * speed);
        }

        public static Vector3 CalculateVelocityFromAim(
            Vector3 aimDirection,
            float throwSpeed)
        {
            if (aimDirection.sqrMagnitude < 0.001f)
            {
                return Vector3.forward * throwSpeed;
            }

            return aimDirection.normalized * throwSpeed;
        }
    }
}
