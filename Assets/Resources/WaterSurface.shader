Shader "MiniHelldivers/WaterSurface"
{
    Properties
    {
        _ShallowColor ("Shallow Scattering", Color) = (0.22, 0.40, 0.30, 1)
        _DeepColor ("Deep Scattering", Color) = (0.025, 0.12, 0.11, 1)
        _Absorption ("Light Absorption Per Meter", Vector) = (0.72, 0.32, 0.22, 0)
        _ReflectionColor ("Reflection Tint", Color) = (0.92, 0.97, 1, 1)
        _FoamColor ("Foam Color", Color) = (0.72, 0.78, 0.69, 1)
        _NormalMap1 ("Water Normal A", 2D) = "bump" {}
        _NormalMap2 ("Water Normal B", 2D) = "bump" {}
        _NormalScale1 ("Normal Scale A", Float) = 0.12
        _NormalScale2 ("Normal Scale B", Float) = 0.21
        _Flow1 ("Flow A", Vector) = (0.006, 0.004, 0, 0)
        _Flow2 ("Flow B", Vector) = (-0.004, 0.007, 0, 0)
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.25
        _WaveAmplitude ("Wave Amplitude", Range(0, 0.5)) = 0.035
        _WaveLength ("Wave Frequency", Float) = 0.23
        _WaveSpeed ("Wave Speed", Float) = 0.85
        _WaveDirection ("Wave Direction", Vector) = (0.82, 0.57, 0, 0)
        _RefractionStrength ("Refraction Strength", Range(0, 0.05)) = 0.008
        _ReflectionStrength ("Reflection Strength", Range(0, 1)) = 0.9
        _SpecularIntensity ("Sun Glint", Range(0, 2)) = 0.7
        _FoamWidth ("Shore Foam Width", Float) = 0.16
        _FoamIntensity ("Shore Foam Intensity", Range(0, 1)) = 0.16
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "WaterForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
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
            float4 _DeepColor;
            float4 _Absorption;
            float4 _ReflectionColor;
            float4 _FoamColor;
            float _NormalScale1;
            float _NormalScale2;
            float4 _Flow1;
            float4 _Flow2;
            float _NormalStrength;
            float _WaveAmplitude;
            float _WaveLength;
            float _WaveSpeed;
            float4 _WaveDirection;
            float _RefractionStrength;
            float _ReflectionStrength;
            float _SpecularIntensity;
            float _FoamWidth;
            float _FoamIntensity;
            CBUFFER_END

            #define MAX_WATER_RIPPLES 8
            float4 _WaterRipples[MAX_WATER_RIPPLES];
            float4 _WaterRippleParams[MAX_WATER_RIPPLES];
            float _WaterRippleCount;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float eyeDepth : TEXCOORD3;
                float waterDepth : TEXCOORD4;
                half fogFactor : TEXCOORD5;
            };

            float Noise(float2 position)
            {
                float2 cell = floor(position);
                float2 fraction = frac(position);
                fraction = fraction * fraction * (3.0 - 2.0 * fraction);
                float4 seeds = float4(
                    dot(cell, float2(127.1, 311.7)),
                    dot(cell + float2(1, 0), float2(127.1, 311.7)),
                    dot(cell + float2(0, 1), float2(127.1, 311.7)),
                    dot(cell + float2(1, 1), float2(127.1, 311.7)));
                float4 values = frac(sin(seeds) * 43758.5453);
                return lerp(lerp(values.x, values.y, fraction.x),
                    lerp(values.z, values.w, fraction.x), fraction.y);
            }

            float WaveHeight(float2 position, float timeValue)
            {
                float2 direction = normalize(_WaveDirection.xy);
                float2 crossDirection = float2(-direction.y, direction.x);
                float height = sin(dot(position, direction) * _WaveLength * 6.28318
                    + timeValue * _WaveSpeed) * 0.65;
                height += sin(dot(position, crossDirection) * _WaveLength * 10.4
                    - timeValue * _WaveSpeed * 1.37) * 0.3;
                height += sin(dot(position, float2(0.71, -0.71)) * _WaveLength * 17.1
                    + timeValue * _WaveSpeed * 1.83) * 0.12;
                int count = min((int)_WaterRippleCount, MAX_WATER_RIPPLES);
                [loop]
                for (int rippleIndex = 0; rippleIndex < MAX_WATER_RIPPLES; rippleIndex++)
                {
                    if (rippleIndex >= count)
                    {
                        break;
                    }
                    float4 ripple = _WaterRipples[rippleIndex];
                    float4 parameters = _WaterRippleParams[rippleIndex];
                    float age = timeValue - ripple.z;
                    if (age < 0.0 || age > parameters.w)
                    {
                        continue;
                    }
                    float distanceToRipple = distance(position, ripple.xy);
                    float envelope = saturate(1.0 - distanceToRipple / max(ripple.w, 0.05));
                    height += sin(distanceToRipple * 8.5 - age * parameters.y)
                        * envelope * envelope * exp(-age * parameters.z) * parameters.x;
                }
                return height;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float amplitude = _WaveAmplitude * smoothstep(0.04, 0.65, input.color.r);
                float height = WaveHeight(positionWS.xz, _Time.y);
                float heightX = WaveHeight(positionWS.xz + float2(0.12, 0), _Time.y);
                float heightZ = WaveHeight(positionWS.xz + float2(0, 0.12), _Time.y);
                positionWS.y += height * amplitude;
                float3 baseNormal = TransformObjectToWorldNormal(input.normalOS);
                output.normalWS = normalize(baseNormal + float3(
                    -(heightX - height) / 0.12 * amplitude, 0,
                    -(heightZ - height) / 0.12 * amplitude));
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.eyeDepth = -TransformWorldToView(positionWS).z;
                output.waterDepth = max(0.0, input.color.r);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 screenUv = input.screenPos.xy / max(input.screenPos.w, 0.0001);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUv), _ZBufferParams);
                float intersectionDepth = max(0.0, sceneDepth - input.eyeDepth);
                float waterDepth = input.waterDepth;
                float3 viewDirection = normalize(_WorldSpaceCameraPos - input.positionWS);
                float shoreFade = smoothstep(0.015, 0.18, waterDepth);
                float detailFade = rcp(1.0 + distance(_WorldSpaceCameraPos, input.positionWS) * 0.025);
                float3 normalA = SAMPLE_TEXTURE2D(_NormalMap1, sampler_NormalMap1,
                    input.positionWS.xz * _NormalScale1 + _Time.y * _Flow1.xy).xyz * 2.0 - 1.0;
                float3 normalB = SAMPLE_TEXTURE2D(_NormalMap2, sampler_NormalMap2,
                    input.positionWS.xz * _NormalScale2 + _Time.y * _Flow2.xy).xyz * 2.0 - 1.0;
                float3 normalWS = normalize(input.normalWS
                    + float3(normalA.x + normalB.x, 0, normalA.y + normalB.y)
                        * _NormalStrength * shoreFade * detailFade);
                float fresnel = 0.02 + 0.98 * pow(
                    1.0 - saturate(dot(normalWS, viewDirection)), 5.0);
                float opticalDepth = min(intersectionDepth,
                    waterDepth / max(abs(viewDirection.y), 0.18));
                float2 refractionOffset = normalWS.xz * _RefractionStrength
                    * shoreFade * saturate(waterDepth);
                float2 refractionUv = clamp(screenUv + refractionOffset, 0.001, 0.999);
                float refractedDepth = LinearEyeDepth(
                    SampleSceneDepth(refractionUv), _ZBufferParams);
                if (refractedDepth < input.eyeDepth)
                {
                    refractionUv = screenUv;
                }
                float3 bedColor = SampleSceneColor(refractionUv).rgb;
                float3 transmittance = exp(-_Absorption.rgb * opticalDepth);
                float depthBlend = 1.0 - exp(-waterDepth * 0.55);
                float3 scattering = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthBlend);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float lighting = 0.7 + saturate(dot(normalWS, mainLight.direction))
                    * mainLight.shadowAttenuation * 0.3;
                float3 color = bedColor * transmittance
                    + scattering * (1.0 - transmittance) * lighting;
                float3 reflectionDirection = reflect(-viewDirection, normalWS);
                float3 reflection = GlossyEnvironmentReflection(
                    reflectionDirection, input.positionWS, 0.09, 1.0);
                color = lerp(color, reflection * _ReflectionColor.rgb,
                    fresnel * _ReflectionStrength);
                float3 halfDirection = normalize(mainLight.direction + viewDirection);
                float specular = pow(saturate(dot(normalWS, halfDirection)), 180.0)
                    * _SpecularIntensity * mainLight.shadowAttenuation;
                color += mainLight.color * specular * shoreFade;
                float shoreDepth = min(waterDepth, intersectionDepth);
                float foamBand = 1.0 - smoothstep(0.025, _FoamWidth, shoreDepth);
                float foamNoise = Noise(input.positionWS.xz * 2.4 + _Time.y * float2(0.07, 0.04));
                float foam = foamBand * smoothstep(0.56, 0.8, foamNoise)
                    * _FoamIntensity * shoreFade;
                color = lerp(color, _FoamColor.rgb, foam);
                float alpha = smoothstep(0.015, 0.12, waterDepth)
                    * smoothstep(0.0, 0.07, intersectionDepth);
                return half4(MixFog(color, input.fogFactor), alpha);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Unlit"
}
