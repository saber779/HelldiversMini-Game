using UnityEngine;

namespace MiniHelldivers
{
    internal static class GroundTraversal
    {
        internal const float SlopeLimit = 52f;
        internal const float StepHeight = 0.38f;
        internal static bool IsWalkableNormal(Vector3 normal)
        { return Vector3.Angle(Vector3.up, normal) <= SlopeLimit + 0.5f; }
        internal static bool CanRise(float rise, float horizontalDistance)
        { return rise <= StepHeight + horizontalDistance * Mathf.Tan(SlopeLimit * Mathf.Deg2Rad); }
    }
}
