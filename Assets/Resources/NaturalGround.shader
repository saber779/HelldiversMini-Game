Shader "MiniHelldivers/NaturalGround"
{
    Properties
    {
        _BaseMap("Ground Detail", 2D) = "white" {}
        _BumpMap("Ground Normal", 2D) = "bump" {}
        _RockMap("Rock Albedo", 2D) = "white" {}
        _RockNormal("Rock Normal", 2D) = "bump" {}
        _ForestMap("Forest Floor Albedo", 2D) = "white" {}
        _ForestNormal("Forest Floor Normal", 2D) = "bump" {}
        _BaseColor("Soil Tint", Color) = (0.48,0.46,0.39,1)
        _RockColor("Slope Rock", Color) = (0.32,0.34,0.33,1)
        _WetColor("Wet Sediment", Color) = (0.23,0.27,0.24,1)
        _Smoothness("Dry Smoothness", Float) = 0.12
        _Cutoff("Cutoff", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_RockMap); SAMPLER(sampler_RockMap);
            TEXTURE2D(_RockNormal); SAMPLER(sampler_RockNormal);
            TEXTURE2D(_ForestMap); SAMPLER(sampler_ForestMap);
            TEXTURE2D(_ForestNormal); SAMPLER(sampler_ForestNormal);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _RockColor;
            half4 _WetColor;
            half _Smoothness;
            half _Cutoff;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; half4 region:TEXCOORD1; };
            struct V { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; half4 color:TEXCOORD2; half fog:TEXCOORD3; half4 region:TEXCOORD4; };
            V vert(A input)
            {
                V o;
                o.world=TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(input.normalOS);
                o.color=input.color;
                o.region=input.region;
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(V input):SV_Target
            {
                float3 weights=pow(abs(normalize(input.normal)),4);
                weights/=max(dot(weights,1),0.001);
                half3 x=SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,input.world.zy*0.29).rgb;
                half3 y=SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,input.world.xz*0.29).rgb;
                half3 z=SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,input.world.xy*0.29).rgb;
                half3 rock=x*weights.x+y*weights.y+z*weights.z;
                half3 soil=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.world.xz*0.43).rgb;
                half3 forest=SAMPLE_TEXTURE2D(_ForestMap,sampler_ForestMap,input.world.xz*0.36).rgb;
                half slope=smoothstep(0.12,0.48,1-abs(normalize(input.normal).y));
                // Broad mineral/organic regions blend continuously. Missing UV1
                // on the distant ground keeps its existing neutral appearance.
                half regionPresent=step(.5,input.region.b);
                half3 regionalTint=lerp(half3(1,1,1),input.region.rgb,regionPresent);
                half scree=input.region.a*regionPresent*smoothstep(.27,.76,input.color.b)*(1-slope);
                half wet=saturate(input.color.g);
                half cover=saturate(input.color.r)*(1-slope)*(.74+input.color.b*.26);
                half3 albedo=lerp(lerp(soil,forest,cover)*_BaseColor.rgb,rock*_RockColor.rgb,saturate(slope+scree));
                albedo*=regionalTint;
                albedo=lerp(albedo,albedo*_WetColor.rgb,wet*.7)*(.9+input.color.b*.2);
                half3 micro=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,input.world.xz*.43));
                half3 litter=UnpackNormal(SAMPLE_TEXTURE2D(_ForestNormal,sampler_ForestNormal,input.world.xz*.36));
                micro=lerp(micro,litter,cover);
                half3 nx=UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal,sampler_RockNormal,input.world.zy*.29));
                half3 ny=UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal,sampler_RockNormal,input.world.xz*.29));
                half3 nz=UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal,sampler_RockNormal,input.world.xy*.29));
                half3 rockDetail=half3(0,nx.y,nx.x)*weights.x+half3(ny.x,0,ny.y)*weights.y+half3(nz.x,nz.y,0)*weights.z;
                half3 normal=normalize(input.normal+float3(micro.x,0,micro.y)*.4*(1-slope)+rockDetail*slope*.5);
                Light light=GetMainLight(TransformWorldToShadowCoord(input.world));
                half3 view=normalize(_WorldSpaceCameraPos-input.world);
                half diffuse=saturate(dot(normal,light.direction));
                InputData data=(InputData)0;data.positionWS=input.world;data.normalWS=normal;
                data.viewDirectionWS=view;data.shadowCoord=TransformWorldToShadowCoord(input.world);
                data.bakedGI=max(SampleSH(normal),half3(.16,.17,.15));data.shadowMask=half4(1,1,1,1);
                data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.positionCS);
                SurfaceData surface=(SurfaceData)0;surface.albedo=albedo;surface.smoothness=lerp(_Smoothness,.48,wet);
                surface.occlusion=1;surface.alpha=1;
                half3 color=UniversalFragmentPBR(data,surface).rgb;
                return half4(MixFog(color,input.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
