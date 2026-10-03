using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed class WaterInteraction : MonoBehaviour
    {
        public const int MaxRipples = 8;

        private struct Ripple
        {
            public Vector3 Position;
            public float StartTime;
            public float Radius;
            public float Strength;
            public float Duration;
            public float Speed;
            public float Decay;
        }

        private static WaterInteraction instance;

        private readonly List<Ripple> ripples = new List<Ripple>(MaxRipples);
        private readonly List<Renderer> waterRenderers = new List<Renderer>(4);
        private readonly Vector4[] rippleData = new Vector4[MaxRipples];
        private readonly Vector4[] rippleParams = new Vector4[MaxRipples];
        private MaterialPropertyBlock propertyBlock;
        private Transform searchRoot;

        public int RegisteredWaterRendererCount
        {
            get { return waterRenderers.Count; }
        }

        public int ActiveRippleCount
        {
            get { return ripples.Count; }
        }

        private void Awake()
        {
            instance = this;
            propertyBlock = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        public void Initialize(Transform root)
        {
            searchRoot = root;
            RefreshWaterRenderers();
        }

        public void RefreshWaterRenderers()
        {
            waterRenderers.Clear();
            if (searchRoot == null)
            {
                return;
            }

            Renderer[] renderers = searchRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer.sharedMaterial == null
                    || renderer.sharedMaterial.shader == null
                    || renderer.sharedMaterial.shader.name
                        != "MiniHelldivers/WaterSurface")
                {
                    continue;
                }

                waterRenderers.Add(renderer);
                renderer.SetPropertyBlock(propertyBlock);
            }
        }

        private void Update()
        {
            if (waterRenderers.Count == 0)
            {
                return;
            }

            float currentTime = Time.time;
            for (int i = ripples.Count - 1; i >= 0; i--)
            {
                if (currentTime - ripples[i].StartTime > ripples[i].Duration)
                {
                    ripples.RemoveAt(i);
                }
            }

            int count = Mathf.Min(ripples.Count, MaxRipples);
            for (int i = 0; i < count; i++)
            {
                Ripple ripple = ripples[ripples.Count - 1 - i];
                rippleData[i] = new Vector4(
                    ripple.Position.x,
                    ripple.Position.z,
                    ripple.StartTime,
                    ripple.Radius);
                rippleParams[i] = new Vector4(
                    ripple.Strength,
                    ripple.Speed,
                    ripple.Decay,
                    ripple.Duration);
            }

            for (int i = count; i < MaxRipples; i++)
            {
                rippleData[i] = Vector4.zero;
                rippleParams[i] = Vector4.zero;
            }

            propertyBlock.Clear();
            propertyBlock.SetFloat("_WaterRippleCount", count);
            propertyBlock.SetVectorArray("_WaterRipples", rippleData);
            propertyBlock.SetVectorArray("_WaterRippleParams", rippleParams);
            for (int i = 0; i < waterRenderers.Count; i++)
            {
                waterRenderers[i].SetPropertyBlock(propertyBlock);
            }
        }

        public static void EmitRipple(
            Vector3 position,
            float radius,
            float strength,
            float duration,
            float speed,
            float decay)
        {
            if (instance == null
                || MissionBuilder.GetWaterDepth(position) < 0.04f)
            {
                return;
            }

            if (instance.ripples.Count >= MaxRipples)
            {
                instance.ripples.RemoveAt(0);
            }

            instance.ripples.Add(new Ripple
            {
                Position = position,
                StartTime = Time.time,
                Radius = Mathf.Max(0.35f, radius),
                Strength = Mathf.Max(0f, strength),
                Duration = Mathf.Max(0.25f, duration),
                Speed = Mathf.Max(1f, speed),
                Decay = Mathf.Max(0.05f, decay)
            });
        }

        public static void EmitFootstep(Vector3 position, float size)
        {
            EmitRipple(
                position,
                Mathf.Lerp(1.1f, 2.2f, Mathf.Clamp01(size)),
                0.035f + size * 0.025f,
                1.15f,
                7.5f,
                2.4f);
        }

        public static void EmitExplosion(
            Vector3 position,
            float radius,
            float strength)
        {
            EmitRipple(
                position,
                radius,
                strength,
                1.8f,
                11f,
                1.65f);
        }
    }
}
