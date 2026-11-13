using UnityEngine;

namespace MiniHelldivers
{
    // URP's existing secondary detail pass preserves authored UVs and normal bakes.
    internal static class SurfaceDetail
    {
        internal static void Apply(Material material, string kind, float tiling, float strength, Texture mask = null)
        {
            if (material == null || !material.HasProperty("_DetailNormalMap")) return;
            var normal = DeploymentAssets.Load<Texture2D>("SurfaceDetails/" + kind + "_Normal");
            var albedo = DeploymentAssets.Load<Texture2D>("SurfaceDetails/" + kind + "_Albedo");
            if (normal == null || albedo == null) return;
            material.SetTexture("_DetailNormalMap", normal);
            material.SetTexture("_DetailAlbedoMap", albedo);
            material.SetTextureScale("_DetailAlbedoMap", Vector2.one * tiling);
            material.SetFloat("_DetailNormalMapScale", strength);
            material.SetFloat("_DetailAlbedoMapScale", .35f);
            if (mask != null) material.SetTexture("_DetailMask", mask);
            material.DisableKeyword("_DETAIL_MULX2"); material.EnableKeyword("_DETAIL_SCALED");
        }
    }
}
