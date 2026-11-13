using UnityEngine;

namespace MiniHelldivers
{
    internal static class ForestLandscape
    {
        private static readonly int[] ValleyGroves = { 2, 6, 7 };
        internal static bool IsOldGrowth(int grove) { return grove == 2 || grove == 6 || grove == 7 || grove == 9; }
        internal static float Radius(int grove) { return IsOldGrowth(grove) ? 54f : 34f; }

        internal static Vector2 LocalPoint(Vector2 point, int grove)
        {
            Vector2 delta = point - EnvironmentArt.WoodlandCenters[grove];
            float angle = grove * 1.17f, c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            return new Vector2((delta.x * c + delta.y * s) / 1.32f, (-delta.x * s + delta.y * c) / .78f);
        }

        internal static bool IsTrail(Vector2 point, int grove, float margin = 0f)
        {
            Vector2 local = LocalPoint(point, grove);
            float center = Mathf.Sin(local.y * .055f + grove) * 7f + Mathf.Sin(local.y * .12f) * 1.4f;
            return Mathf.Abs(local.x - center) < 2.6f + margin;
        }

        // Two broad ridge shoulders enclose each valley. The floor is never cut
        // below the old terrain, so these dry valleys cannot create hidden water.
        internal static float ValleyRidgeRise(float x, float z)
        {
            float result = 0f;
            foreach (int grove in ValleyGroves)
            {
                Vector2 p = LocalPoint(new Vector2(x, z), grove);
                float length = Mathf.Exp(-Mathf.Pow(p.y / 78f, 4f));
                float bend = Mathf.Sin(p.y * .027f + grove) * 7f;
                float cross = p.x - bend;
                float left = Mathf.Exp(-Mathf.Pow((cross + 47f) / 22f, 2f));
                float right = Mathf.Exp(-Mathf.Pow((cross - 49f) / 24f, 2f));
                float erosion = .86f + Mathf.PerlinNoise(x * .032f + 131f, z * .032f + 41f) * .22f;
                result = Mathf.Max(result, (left * 11.5f + right * 14f) * length * erosion);
            }
            return result;
        }
    }

    internal sealed class WoodlandTreeInfo : MonoBehaviour
    {
        internal string Species;
        internal float Height, CrownRadius;
        internal bool OldGrowth;
    }
}
