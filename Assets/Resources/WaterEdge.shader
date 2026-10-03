Shader "MiniHelldivers/WaterEdge"
{
    Properties
    {
        _EdgeColor ("Wet Edge Color", Color) = (0.08, 0.30, 0.31, 0.70)
        _DeepEdgeColor ("Submerged Edge Color", Color) = (0.012, 0.075, 0.12, 0.94)
        _FoamColor ("Foam Color", Color) = (0.86, 0.94, 0.89, 1)
        _FoamTex ("Foam Texture", 2D) = "white" {}
        _FoamScale ("Foam Scale", Float) = 3.5
        _FlowSpeed ("Downward Flow Speed", Float) = 0.42
        _FoamIntensity ("Foam Intensity", Range(0, 2)) = 0.72
        _EdgeAlpha ("Edge Alpha", Range(0, 1)) = 0.82
        _FoamDepthRange ("Foam Depth Range", Range(0.05, 4)) = 0.85
        _ContactSoftness ("Contact Softness", Range(0.01, 1)) = 0.18
        _ContactOffset ("Contact Offset", Range(-0.5, 0.5)) = 0.02
        _LakeClipEnabled ("Clip River Under Lake", Range(0, 1)) = 0
        _LakeClipCenter ("Lake Clip Center", Vector) = (-43, 38, 0, 0)
        _LakeClipSize ("Lake Clip Size", Vector) = (17, 12.5, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-2"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "WaterEdgeForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_FoamTex);
            SAMPLER(sampler_FoamTex);

            CBUFFER_START(UnityPerMaterial)
            float4 _FoamTex_ST;
            float4 _EdgeColor;
            float4 _DeepEdgeColor;
            float4 _FoamColor;
            float _FoamScale;
            float _FlowSpeed;
            float _FoamIntensity;
            float _EdgeAlpha;
            float _FoamDepthRange;
            float _ContactSoftness;
            float _ContactOffset;
            float _LakeClipEnabled;
            float4 _LakeClipCenter;
            float4 _LakeClipSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float eyeDepth : TEXCOORD4;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _FoamTex);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.eyeDepth = -TransformWorldToView(output.positionWS).z;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                if (_LakeClipEnabled > 0.5)
                {
                    float2 lakeOffset = (
                        input.positionWS.xz - _LakeClipCenter.xy)
                        / max(_LakeClipSize.xy, float2(0.01, 0.01));
                    clip(dot(lakeOffset, lakeOffset) - 1.0);
                }

                float vertical = saturate(input.uv.y);
                float2 foamUv = float2(
                    input.uv.x * _FoamScale,
                    vertical * _FoamScale * 0.55
                        - _Time.y * _FlowSpeed);
                float foamTexture = SAMPLE_TEXTURE2D(
                    _FoamTex,
                    sampler_FoamTex,
                    foamUv).r;
                float ripple = sin(
                    input.uv.x * 34.0
                    + input.uv.y * 19.0
                    - _Time.y * 2.6);
                ripple = saturate(ripple * 0.5 + 0.5);

                float2 screenUv = input.screenPos.xy
                    / max(input.screenPos.w, 0.0001);
                float rawDepth = SampleSceneDepth(screenUv);
                float sceneDepth = LinearEyeDepth(
                    rawDepth,
                    _ZBufferParams);
                float signedDepthDelta = sceneDepth - input.eyeDepth;
                float depthBehind = max(0.0, signedDepthDelta);
                float shallowBank = 1.0 - saturate(
                    depthBehind / max(0.01, _FoamDepthRange));
                float contact = saturate(
                    (signedDepthDelta + _ContactOffset)
                    / max(0.01, _ContactSoftness));
                float shorelineFoam = pow(
                    saturate(1.0 - vertical * 1.22),
                    1.7);
                float bankFoam = shorelineFoam
                    * lerp(0.35, 1.0, shallowBank);
                float foam = bankFoam
                    * lerp(0.45, 1.0, foamTexture)
                    * lerp(0.62, 1.0, ripple)
                    * _FoamIntensity;

                float3 edgeColor = lerp(
                    _EdgeColor.rgb,
                    _DeepEdgeColor.rgb,
                    smoothstep(0.05, 1.0, vertical));
                float3 color = lerp(
                    edgeColor,
                    _FoamColor.rgb,
                    saturate(foam));
                float alpha = lerp(
                    _EdgeAlpha,
                    _DeepEdgeColor.a,
                    smoothstep(0.0, 0.85, vertical));
                alpha = saturate(alpha + foam * 0.35);
                alpha *= lerp(0.12, 1.0, contact);
                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Unlit"
}
