using UnityEngine;

namespace MiniHelldivers
{
    internal static class PoseMath
    {
        // Works with imported bone axes as well as generated joints; rotations use world vectors.
        internal static void SolveTwoBone(Transform upper, Transform lower, Transform end,
            Vector3 target, Vector3 bendDirection)
        {
            if (upper == null || lower == null || end == null) return;
            Vector3 start = upper.position;
            float first = Vector3.Distance(start, lower.position);
            float second = Vector3.Distance(lower.position, end.position);
            Vector3 offset = target - start;
            if (first < 0.0001f || second < 0.0001f || offset.sqrMagnitude < 0.000001f) return;
            Vector3 axis = offset.normalized;
            float distance = Mathf.Clamp(offset.magnitude, Mathf.Abs(first - second) + 0.001f, first + second - 0.001f);
            Vector3 bend = Vector3.ProjectOnPlane(bendDirection, axis).normalized;
            if (bend.sqrMagnitude < 0.01f) bend = Vector3.ProjectOnPlane(lower.position - start, axis).normalized;
            if (bend.sqrMagnitude < 0.01f) bend = Vector3.Cross(axis, Vector3.right).normalized;
            float along = (first * first + distance * distance - second * second) / (2f * distance);
            float height = Mathf.Sqrt(Mathf.Max(0f, first * first - along * along));
            Vector3 desiredKnee = start + axis * along + bend * height;
            upper.rotation = Quaternion.FromToRotation(lower.position - start, desiredKnee - start) * upper.rotation;
            Vector3 desiredEnd = start + axis * distance;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position,
                desiredEnd - lower.position) * lower.rotation;
        }

        internal static float Envelope(float progress, float attack, float release)
        {
            return Mathf.SmoothStep(0f, 1f, progress / Mathf.Max(0.001f, attack))
                * (1f - Mathf.SmoothStep(0f, 1f, (progress - release) / Mathf.Max(0.001f, 1f - release)));
        }
    }
}
