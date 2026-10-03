Shader "MiniHelldivers/WaterSurface"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.08, 0.38, 0.40, 0.30)
        _MidColor ("Mid Color", Color) = (0.025, 0.21, 0.29, 0.62)
        _DeepColor ("Deep Color", Color) = (0.015, 0.12, 0.20, 0.96)
        _ReflectionColor ("Reflection Tint", Color) = (0.62, 0.82, 0.88, 1)
        _FoamColor ("Foam Color", Color) = (0.78, 0.90, 0.86, 1)
        _SSSColor ("Subsurface Color", Color) = (0.08, 0.42, 0.38, 1)
        _NormalMap1 ("Water Normal A", 2D) = "bump" {}
        _NormalMap2 ("Water Normal B", 2D) = "bump" {}
        _NormalScale1 ("Normal Scale A", Float) = 0.045
        _NormalScale2 ("Normal Scale B", Float) = 0.072
        _Flow1 ("Flow A", Vector) = (0.010, 0.004, 0, 0)
        _Flow2 ("Flow B", Vector) = (-0.006, 0.009, 0, 0)
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.58
        _NormalFadeStart ("Normal Fade Start", Float) = 16
        _NormalFadeEnd ("Normal Fade End", Float) = 85
        _WaveAmplitude ("Wave Amplitude", Range(0, 0.5)) = 0.10
        _WaveLength ("Wave Length", Range(0.05, 1.5)) = 0.16
        _WaveSpeed ("Wave Speed", Range(0, 5)) = 1.12
        _WaveDirection ("Wave Direction", Vector) = (0.82, 0.57, 0, 0)
        _DepthFade ("Depth Fade Distance", Range(0.1, 20)) = 9
        _DepthFadePower ("Depth Fade Power", Range(0.25, 4)) = 1.35
        _DepthShallowEnd ("Shallow To Mid", Range(0.05, 0.8)) = 0.26
        _DepthMidEnd ("Mid To Deep", Range(0.1, 0.95)) = 0.62
        _ShallowAlphaMultiplier ("Shallow Alpha Multiplier", Range(0, 1)) = 0.62
        _DeepOpacity ("Deep Opacity", Range(0, 1)) = 0.98
        _FresnelPower ("Fresnel Power", Range(1, 10)) = 5.2
        _SpecularPower ("Specular Power", Range(4, 256)) = 92
        _SpecularIntensity ("Specular Intensity", Range(0, 4)) = 1.35
        _ReflectionStrength ("Reflection Strength", Range(0, 2)) = 0.78
        _SSSIntensity ("Subsurface Intensity", Range(0, 3)) = 0.72
        _SSSPower ("Subsurface Power", Range(0.5, 8)) = 2.8
        _RefractionStrength ("Refraction Strength", Range(0, 0.12)) = 0.04
        _FoamWidth ("Foam Width", Range(0.05, 3)) = 0.55
        _FoamIntensity ("Foam Intensity", Range(0, 2)) = 0.58
        _LakeClipEnabled ("Clip River Under Lake", Range(0, 1)) = 0
        _LakeClipCenter ("Lake Clip Center", Vector) = (-43, 38, 0, 0)
        _LakeClipSize ("Lake Clip Size", Vector) = (17, 12.5, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "WaterForward"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GlobalIllumination.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_NormalMap1);
            SAMPLER(sampler_NormalMap1);
            TEXTURE2D(_NormalMap2);
            SAMPLER(sampler_NormalMap2);

            CBUFFER_START(UnityPerMaterial)
            float4 _ShallowColor;
            float4 _MidColor;
            float4 _DeepColor;
            float4 _ReflectionColor;
            float4 _FoamColor;
            float4 _SSSColor;
            float _NormalScale1;
            float _NormalScale2;
            float4 _Flow1;
            float4 _Flow2;
            float _NormalStrength;
            float _NormalFadeStart;
            float _NormalFadeEnd;
            float _WaveAmplitude;
            float _WaveLength;
            float _WaveSpeed;
            float4 _WaveDirection;
            float _DepthFade;
            float _DepthFadePower;
            float _DepthShallowEnd;
            float _DepthMidEnd;
            float _ShallowAlphaMultiplier;
            float _DeepOpacity;
            float _FresnelPower;
            float _SpecularPower;
            float _SpecularIntensity;
            float _ReflectionStrength;
            float _SSSIntensity;
            float _SSSPower;
            float _RefractionStrength;
            float _FoamWidth;
            float _FoamIntensity;
            float _LakeClipEnabled;
            float4 _LakeClipCenter;
            float4 _LakeClipSize;
            CBUFFER_END

            #define MAX_WATER_RIPPLES 8
            float4 _WaterRipples[MAX_WATER_RIPPLES];
            float4 _WaterRippleParams[MAX_WATER_RIPPLES];
            float _WaterRippleCount;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float eyeDepth : TEXCOORD4;
                half4 color : COLOR;
                half fogFactor : TEXCOORD5;
            };

            float WaveHeight(float2 position, float timeValue)
            {
                float2 direction = normalize(_WaveDirection.xy);
                float2 crossDirection = float2(-direction.y, direction.x);
                float primary = sin(
                    dot(position, direction) * _WaveLength * 6.28318
                    + timeValue * _WaveSpeed);
                float secondary = sin(
                    dot(position, crossDirection) * _WaveLength * 10.4
                    - timeValue * _WaveSpeed * 1.37);
                float detail = sin(
                    dot(position, float2(0.71, -0.71)) * _WaveLength * 17.1
                    + timeValue * _WaveSpeed * 1.83);
                float rippleHeight = 0.0;
                int rippleCount = min(
                    (int)_WaterRippleCount,
                    MAX_WATER_RIPPLES);
                [loop]
                for (int rippleIndex = 0;
                    rippleIndex < MAX_WATER_RIPPLES;
                    rippleIndex++)
                {
                    if (rippleIndex >= rippleCount)
                    {
                        break;
                    }

                    float4 ripple = _WaterRipples[rippleIndex];
                    float4 rippleParam = _WaterRippleParams[rippleIndex];
                    float age = timeValue - ripple.z;
                    if (age < 0.0 || age > rippleParam.w)
                    {
                        continue;
                    }

                    float distanceToRipple = distance(position, ripple.xy);
                    float radius = max(ripple.w, 0.05);
                    float envelope = saturate(
                        1.0 - distanceToRipple / radius);
                    float ring = sin(
                        distanceToRipple * 8.5
                        - age * rippleParam.y);
                    float decay = exp(-age * rippleParam.z);
                    rippleHeight += ring
                        * envelope
                        * envelope
                        * decay
                        * rippleParam.x;
                }

                return primary
                    + secondary * 0.48
                    + detail * 0.22
                    + rippleHeight;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(input.positionOS.xyz);
                float3 positionWS = positionInputs.positionWS;
                float timeValue = _Time.y;
                float height = WaveHeight(positionWS.xz, timeValue);
                float sampleOffset = 0.12;
                float heightX = WaveHeight(
                    positionWS.xz + float2(sampleOffset, 0),
                    timeValue);
                float heightZ = WaveHeight(
                    positionWS.xz + float2(0, sampleOffset),
                    timeValue);

                positionWS.y += height * _WaveAmplitude;
                float slopeX = (heightX - height) / sampleOffset * _WaveAmplitude;
                float slopeZ = (heightZ - height) / sampleOffset * _WaveAmplitude;

                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.positionWS = positionWS;
                output.normalWS = normalize(float3(-slopeX, 1.0, -slopeZ));
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.eyeDepth = -TransformWorldToView(positionWS).z;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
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

                float2 uv1 = input.positionWS.xz * _NormalScale1
                    + _Time.y * _Flow1.xy;
                float2 uv2 = input.positionWS.xz * _NormalScale2
                    + _Time.y * _Flow2.xy;
                float3 normalA = SAMPLE_TEXTURE2D(
                    _NormalMap1,
                    sampler_NormalMap1,
                    uv1).xyz * 2.0 - 1.0;
                float3 normalB = SAMPLE_TEXTURE2D(
                    _NormalMap2,
                    sampler_NormalMap2,
                    uv2).xyz * 2.0 - 1.0;
                float3 detailNormal = normalize(float3(
                    normalA.xy + normalB.xy,
                    normalA.z * normalB.z));

                float viewDistance = length(_WorldSpaceCameraPos - input.positionWS);
                float normalFade = 1.0 - saturate(
                    (viewDistance - _NormalFadeStart)
                    / max(0.01, _NormalFadeEnd - _NormalFadeStart));
                float3 normalWS = normalize(
                    input.normalWS
                    + float3(detailNormal.x, 0.0, detailNormal.y)
                        * _NormalStrength
                        * normalFade);
                float3 viewDirection = normalize(
                    _WorldSpaceCameraPos - input.positionWS);

                Light mainLight = GetMainLight();
                float3 lightDirection = mainLight.direction;
                float3 lightColor = mainLight.color;

                float2 screenUv = input.screenPos.xy
                    / max(input.screenPos.w, 0.0001);
                float rawDepth = SampleSceneDepth(screenUv);
                float sceneDepth = LinearEyeDepth(
                    rawDepth,
                    _ZBufferParams);
                float depthDelta = max(0.0, sceneDepth - input.eyeDepth);
                float sceneDepthBlend = pow(
                    saturate(depthDelta / _DepthFade),
                    _DepthFadePower);
                float authoredDepthBlend = pow(
                    saturate(input.color.r),
                    _DepthFadePower);
                float depthBlend = saturate(max(
                    sceneDepthBlend,
                    authoredDepthBlend));
                float shallowToMid = smoothstep(
                    _DepthShallowEnd,
                    _DepthMidEnd,
                    depthBlend);
                float midToDeep = smoothstep(
                    _DepthMidEnd,
                    1.0,
                    depthBlend);

                float fresnel = pow(
                    saturate(1.0 - dot(normalWS, viewDirection)),
                    _FresnelPower);
                float viewFresnel = saturate(fresnel * 1.35);

                float2 refractionOffset = normalWS.xz
                    * _RefractionStrength
                    * (1.0 - viewFresnel)
                    * (1.0 - depthBlend * 0.72);
                float2 refractionUv = clamp(
                    screenUv + refractionOffset,
                    float2(0.001, 0.001),
                    float2(0.999, 0.999));
                float3 refractedScene = SampleSceneColor(refractionUv).rgb;

                float3 shallow = _ShallowColor.rgb;
                float3 mid = _MidColor.rgb;
                float3 deep = _DeepColor.rgb;
                float3 layeredColor = lerp(
                    shallow,
                    mid,
                    shallowToMid);
                layeredColor = lerp(
                    layeredColor,
                    deep,
                    midToDeep);

                float ndotl = saturate(dot(normalWS, lightDirection) * 0.55 + 0.45);
                float transmission = saturate(0.08 + depthBlend * 0.94);
                float3 transmittedColor = lerp(
                    refractedScene,
                    layeredColor,
                    transmission);
                float3 color = transmittedColor * (0.62 + ndotl * 0.38);

                float backScatter = pow(
                    saturate(dot(viewDirection, -lightDirection)),
                    _SSSPower);
                float volumeScatter = _SSSIntensity
                    * (0.38 + (1.0 - depthBlend) * 0.62)
                    * (0.24 + backScatter * 0.76);
                color += _SSSColor.rgb
                    * volumeScatter
                    * (0.35 + (1.0 - depthBlend) * 0.65);

                float perceptualRoughness = 0.14;
                float3 reflectionDirection = reflect(-viewDirection, normalWS);
                float3 reflection = GlossyEnvironmentReflection(
                    reflectionDirection,
                    input.positionWS,
                    perceptualRoughness,
                    1.0);
                float specular = pow(
                    saturate(dot(
                        reflect(-lightDirection, normalWS),
                        viewDirection)),
                    _SpecularPower) * _SpecularIntensity;

                color = lerp(
                    color,
                    reflection * _ReflectionColor.rgb,
                    viewFresnel * saturate(_ReflectionStrength));
                color += lightColor
                    * _ReflectionColor.rgb
                    * specular;

                float sceneFoam = pow(
                    1.0 - saturate(depthDelta / _FoamWidth),
                    3.0);
                float authoredEdgeFoam = pow(
                    1.0 - saturate(input.color.r),
                    4.0) * saturate(input.color.g);
                float shoreFoam = max(sceneFoam, authoredEdgeFoam);
                float foamPattern = saturate(
                    0.72
                    + sin(
                        input.positionWS.x * 2.35
                        + input.positionWS.z * 1.65
                        + _Time.y * 1.2) * 0.28);
                float foam = shoreFoam * foamPattern * _FoamIntensity;
                color = lerp(color, _FoamColor.rgb, saturate(foam));

                float shallowAlpha = _ShallowColor.a
                    * _ShallowAlphaMultiplier;
                float depthAlpha = lerp(
                    shallowAlpha,
                    _MidColor.a,
                    shallowToMid);
                depthAlpha = lerp(
                    depthAlpha,
                    _DeepOpacity,
                    midToDeep);
                float alpha = lerp(depthAlpha, 1.0, viewFresnel);
                alpha = max(
                    alpha,
                    lerp(0.06, _DeepOpacity, midToDeep));
                alpha = saturate(alpha + foam * 0.3);

                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Unlit"
}
