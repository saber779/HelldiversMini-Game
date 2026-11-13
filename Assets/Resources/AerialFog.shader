Shader "Hidden/MiniHelldivers/AerialFog"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

    float4 _FogColor;
    float _DistanceDensity;
    float _DistanceStart;
    float _HeightDensity;
    float _HeightFalloff;
    float _HeightBase;
    float _FogIntensity;

    half4 Frag(Varyings input) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
        float2 uv = input.texcoord;
        float3 color = SAMPLE_TEXTURE2D_X(
            _BlitTexture,
            sampler_LinearClamp,
            uv).rgb;

        float deviceDepth = SampleSceneDepth(uv);
        // The procedural sky already blends its horizon with the faction haze.
        // Reconstructing its far-plane depth fogged the entire sky a second time.
        #if UNITY_REVERSED_Z
        if(deviceDepth<.00001) return half4(color,1.0);
        #else
        if(deviceDepth>.99999) return half4(color,1.0);
        deviceDepth=lerp(UNITY_NEAR_CLIP_VALUE,1,deviceDepth);
        #endif
        float3 positionWS = ComputeWorldSpacePosition(
            uv,
            deviceDepth,
            UNITY_MATRIX_I_VP);
        float viewDistance = distance(
            positionWS,
            _WorldSpaceCameraPos);

        float distanceFog = 1.0 - exp(
            -max(0.0, viewDistance - _DistanceStart)
            * _DistanceDensity);
        float heightFactor = exp(
            -max(0.0, positionWS.y - _HeightBase)
            * _HeightFalloff);
        float heightFog = saturate(
            heightFactor * _HeightDensity) * saturate((viewDistance-6.0)/32.0);
        float fog = saturate(
            distanceFog
            + heightFog
            - distanceFog * heightFog);
        fog *= _FogIntensity;

        color = lerp(color, _FogColor.rgb, fog);
        return half4(color, 1.0);
    }
    ENDHLSL

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
        }

        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "AerialFog"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            ENDHLSL
        }
    }
}
