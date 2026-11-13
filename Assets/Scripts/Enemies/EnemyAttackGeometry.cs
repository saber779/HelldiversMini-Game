using UnityEngine;

namespace MiniHelldivers
{
    internal static class EnemyAttackGeometry
    {
        internal const float MeleeImpactProgress = .64f;

        // Test the committed attack, including all movement travelled this frame.
        // Distance alone lets a player behind a claw, or on a ledge, take damage.
        internal static bool Contains(Vector3 start, Vector3 end, Vector3 heading,
            Vector3 player, float reach, float height, float minimumDot)
        {
            if (Mathf.Abs(player.y - end.y) > height) return false;
            Vector3 segment = end - start; segment.y = 0f;
            Vector3 offset = player - start; offset.y = 0f;
            float t = segment.sqrMagnitude > .0001f
                ? Mathf.Clamp01(Vector3.Dot(offset, segment) / segment.sqrMagnitude) : 0f;
            Vector3 closest = start + segment * t;
            Vector3 radial = player - closest; radial.y = 0f;
            if (radial.sqrMagnitude > reach * reach) return false;
            heading.y = 0f;
            Vector3 fromStart = player - start; fromStart.y = 0f;
            return fromStart.sqrMagnitude < .04f
                || Vector3.Dot(heading.normalized, fromStart.normalized) >= minimumDot;
        }
    }
}
