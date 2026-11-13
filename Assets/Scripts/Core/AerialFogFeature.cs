using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniHelldivers
{
    [DisallowMultipleRendererFeature("Mini Helldivers Aerial Fog")]
    public sealed class AerialFogFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader fogShader;
        [SerializeField] private Color fogColor =
            new Color(0.11f, 0.14f, 0.15f, 1f);
        [SerializeField, Range(0f, 0.08f)] private float distanceDensity = 0.014f;
        [SerializeField, Range(0f, 100f)] private float distanceStart = 18f;
        [SerializeField, Range(0f, 2f)] private float heightDensity = 0.42f;
        [SerializeField, Range(0.001f, 1f)] private float heightFalloff = 0.065f;
        [SerializeField] private float heightBase = -1f;
        [SerializeField, Range(0f, 1f)] private float fogIntensity = 0.78f;

        private Material material;
        private AerialFogPass fogPass;

        public void Configure(
            Color color,
            float density,
            float start,
            float hDensity,
            float hFalloff,
            float hBase,
            float intensity)
        {
            fogColor = color;
            distanceDensity = density;
            distanceStart = start;
            heightDensity = hDensity;
            heightFalloff = hFalloff;
            heightBase = hBase;
            fogIntensity = intensity;
            fogShader = Shader.Find("Hidden/MiniHelldivers/AerialFog");
        }

        public override void Create()
        {
            if (fogShader == null)
            {
                fogShader = Shader.Find("Hidden/MiniHelldivers/AerialFog");
            }
            if (fogShader == null)
            {
                return;
            }

            material = CoreUtils.CreateEngineMaterial(fogShader);
            fogPass = new AerialFogPass(material);
            fogPass.renderPassEvent =
                RenderPassEvent.BeforeRenderingPostProcessing;
        }

        public override void AddRenderPasses(
            ScriptableRenderer renderer,
            ref RenderingData renderingData)
        {
            if (material == null || fogPass == null)
            {
                return;
            }

            CameraType cameraType = renderingData.cameraData.cameraType;
            if (cameraType != CameraType.Game
                && cameraType != CameraType.SceneView)
            {
                return;
            }

            MissionAtmosphere atmosphere=MissionAtmosphere.Current;
            fogPass.Setup(
                material,
                atmosphere!=null ? RenderSettings.fogColor : fogColor,
                atmosphere!=null ? atmosphere.DistanceDensity : distanceDensity,
                atmosphere!=null ? 28f : distanceStart,
                atmosphere!=null ? .2f : heightDensity,
                heightFalloff,
                heightBase,
                atmosphere!=null ? atmosphere.HazeIntensity : fogIntensity);
            renderer.EnqueuePass(fogPass);
        }

        protected override void Dispose(bool disposing)
        {
            fogPass?.Dispose();
            fogPass = null;
            CoreUtils.Destroy(material);
            material = null;
        }

        private sealed class AerialFogPass : ScriptableRenderPass
        {
            private readonly Material material;
            private RTHandle temporaryTarget;
            private Color fogColor;
            private float distanceDensity;
            private float distanceStart;
            private float heightDensity;
            private float heightFalloff;
            private float heightBase;
            private float fogIntensity;

            private static readonly ProfilingSampler ProfilingSampler =
                new ProfilingSampler("Mini Helldivers Aerial Fog");

            public AerialFogPass(Material material)
            {
                this.material = material;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public void Setup(
                Material fogMaterial,
                Color color,
                float density,
                float start,
                float hDensity,
                float hFalloff,
                float hBase,
                float intensity)
            {
                fogColor = color;
                distanceDensity = density;
                distanceStart = start;
                heightDensity = hDensity;
                heightFalloff = hFalloff;
                heightBase = hBase;
                fogIntensity = intensity;
            }

            public override void OnCameraSetup(
                CommandBuffer cmd,
                ref RenderingData renderingData)
            {
                RenderTextureDescriptor descriptor =
                    renderingData.cameraData.cameraTargetDescriptor;
                descriptor.depthBufferBits = 0;
                descriptor.msaaSamples = 1;
                RenderingUtils.ReAllocateIfNeeded(
                    ref temporaryTarget,
                    descriptor,
                    FilterMode.Bilinear,
                    TextureWrapMode.Clamp,
                    name: "_MiniHelldiversAerialFog");
            }

            public override void Execute(
                ScriptableRenderContext context,
                ref RenderingData renderingData)
            {
                if (material == null || temporaryTarget == null)
                {
                    return;
                }

                CommandBuffer cmd = CommandBufferPool.Get(
                    "Mini Helldivers Aerial Fog");
                using (new ProfilingScope(cmd, ProfilingSampler))
                {
                    Color effectiveColor = RenderSettings.fog
                        ? RenderSettings.fogColor
                        : fogColor;
                    float densityScale = Mathf.InverseLerp(
                        0.004f,
                        0.009f,
                        RenderSettings.fogDensity);
                    float effectiveDensity = RenderSettings.fog
                        ? Mathf.Lerp(
                            distanceDensity * 0.72f,
                            distanceDensity * 1.4f,
                            densityScale)
                        : distanceDensity;
                    float effectiveIntensity = RenderSettings.fog
                        ? fogIntensity
                        : 0f;

                    material.SetColor("_FogColor", effectiveColor);
                    material.SetFloat("_DistanceDensity", effectiveDensity);
                    material.SetFloat("_DistanceStart", distanceStart);
                    material.SetFloat("_HeightDensity", heightDensity);
                    material.SetFloat("_HeightFalloff", heightFalloff);
                    material.SetFloat("_HeightBase", heightBase);
                    material.SetFloat("_FogIntensity", effectiveIntensity);

                    RTHandle source =
                        renderingData.cameraData.renderer.cameraColorTargetHandle;
                    Blitter.BlitCameraTexture(
                        cmd,
                        source,
                        temporaryTarget,
                        material,
                        0);
                    Blitter.BlitCameraTexture(
                        cmd,
                        temporaryTarget,
                        source);
                }
                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }

            public void Dispose()
            {
                temporaryTarget?.Release();
                temporaryTarget = null;
            }
        }
    }
}
