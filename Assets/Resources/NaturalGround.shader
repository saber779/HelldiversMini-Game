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
        _DetailNormal("Soil Grain Normal", 2D) = "bump" {}
        _RockDetailNormal("Mineral Pore Normal", 2D) = "bump" {}
        _SurfaceMask("Soil AO / Smoothness", 2D) = "white" {}
        _RockMask("Rock AO / Smoothness", 2D) = "white" {}
        _ForestMask("Humus AO / Smoothness", 2D) = "white" {}
        _BaseColor("Soil Tint", Color) = (0.48,0.46,0.39,1)
        _RockColor("Slope Rock", Color) = (0.32,0.34,0.33,1)
        _WetColor("Wet Sediment", Color) = (0.23,0.27,0.24,1)
        _Industrial("Industrial ground", Range(0,1)) = 0
        _Smoothness("Dry Smoothness Multiplier", Float) = 1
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
            TEXTURE2D(_DetailNormal); SAMPLER(sampler_DetailNormal);
            TEXTURE2D(_RockDetailNormal); SAMPLER(sampler_RockDetailNormal);
            TEXTURE2D(_SurfaceMask); SAMPLER(sampler_SurfaceMask);
            TEXTURE2D(_RockMask); SAMPLER(sampler_RockMask);
            TEXTURE2D(_ForestMask); SAMPLER(sampler_ForestMask);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _RockColor;
            half4 _WetColor;
            half _Smoothness;
            half _Industrial;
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
                // A second world scale breaks the obvious repeated soil tiles.
                // Keep this broad and subtle so rock/shore/forest masks remain legible.
                float2 macroUV=float2(input.world.x*.023+input.world.z*.017,input.world.z*.023-input.world.x*.017);
                half3 macro=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,macroUV).rgb;
                half macroLuma=dot(macro,half3(.2126,.7152,.0722));
                soil*=lerp(.80,1.17,saturate(macroLuma*1.9));
                forest*=lerp(.88,1.10,saturate(macroLuma*1.8));
                half slope=smoothstep(0.12,0.48,1-abs(normalize(input.normal).y));
                // Broad mineral/organic regions blend continuously. Missing UV1
                // on the distant ground keeps its existing neutral appearance.
                half regionPresent=step(.5,input.region.b);
                half3 regionalTint=lerp(half3(1,1,1),input.region.rgb,regionPresent);
                half scree=input.region.a*regionPresent*smoothstep(.27,.76,input.color.b)*(1-slope);
                half wet=saturate(input.color.g);
                half cover=saturate(input.color.r)*(1-slope)*(.74+input.color.b*.26);
                half wear = regionPresent * saturate(input.color.a) * (1-slope);
                half sediment = smoothstep(.045,.35,wet) * (1-smoothstep(.55,.92,wet));
                half grainMask = smoothstep(.24,.66,macroLuma*1.15 + input.color.b*.38);
                half gravel = sediment * lerp(.22,.64,grainMask) + wear * lerp(.20,.52,input.color.b);
                half rockBlend = saturate(slope + scree + gravel * (1-slope));
                cover *= (1-wear*.87)*(1-sediment*.42);
                half3 churn = lerp(half3(.78,.62,.45),half3(.57,.64,.66),_Industrial);
                half3 aggregate = lerp(half3(1.42,1.20,.90),half3(1.16,1.24,1.29),_Industrial);
                half3 albedo=lerp(lerp(soil*lerp(1,churn,wear),forest,cover)*_BaseColor.rgb,
                    rock*_RockColor.rgb*lerp(1,aggregate,saturate(gravel*1.5)),rockBlend);
                albedo*=regionalTint * lerp(half3(1,1,1),lerp(half3(.78,.60,.47),half3(.64,.70,.74),_Industrial),wear*.85);
                half mud = smoothstep(.34,.99,wet + (grainMask-.5)*.18);
                albedo=lerp(albedo,albedo*_WetColor.rgb,mud*.73)*(.9+input.color.b*.2);
                half3 micro=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,input.world.xz*.43));
                half3 litter=UnpackNormal(SAMPLE_TEXTURE2D(_ForestNormal,sampler_ForestNormal,input.world.xz*.36));
                micro=lerp(micro,litter,cover);
                half3 nx=UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal,sampler_RockNormal,input.world.zy*.29));
                half3 ny=UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal,sampler_RockNormal,input.world.xz*.29));
                half3 nz=UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal,sampler_RockNormal,input.world.xy*.29));
                half3 rockDetail=half3(0,nx.y,nx.x)*weights.x+half3(ny.x,0,ny.y)*weights.y+half3(nz.x,nz.y,0)*weights.z;
                half3 normal=normalize(input.normal+float3(micro.x,0,micro.y)*.4*(1-rockBlend)+rockDetail*rockBlend*.5);
                // Separate texel density for centimetre grain; mipmaps and a
                // distance fade keep the broad terrain stable at range.
                half detailFade=1-smoothstep(7,26,distance(_WorldSpaceCameraPos,input.world));
                if (detailFade>.001)
                {
                    half3 grain=UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,input.world.xz*.95));
                    half3 rx=UnpackNormal(SAMPLE_TEXTURE2D(_RockDetailNormal,sampler_RockDetailNormal,input.world.zy*.85));
                    half3 ry=UnpackNormal(SAMPLE_TEXTURE2D(_RockDetailNormal,sampler_RockDetailNormal,input.world.xz*.85));
                    half3 rz=UnpackNormal(SAMPLE_TEXTURE2D(_RockDetailNormal,sampler_RockDetailNormal,input.world.xy*.85));
                    half3 mineral=half3(0,rx.y,rx.x)*weights.x+half3(ry.x,0,ry.y)*weights.y+half3(rz.x,rz.y,0)*weights.z;
                    normal=normalize(normal+lerp(half3(grain.x,0,grain.y)*lerp(.28,.18,cover),mineral*.28,rockBlend)*detailFade*(1-wet*.45));
                }
                Light light=GetMainLight(TransformWorldToShadowCoord(input.world));
                half3 view=normalize(_WorldSpaceCameraPos-input.world);
                half diffuse=saturate(dot(normal,light.direction));
                InputData data=(InputData)0;data.positionWS=input.world;data.normalWS=normal;
                data.viewDirectionWS=view;data.shadowCoord=TransformWorldToShadowCoord(input.world);
                data.bakedGI=max(SampleSH(normal),half3(.16,.17,.15));data.shadowMask=half4(1,1,1,1);
                data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.positionCS);
                half4 soilMask=SAMPLE_TEXTURE2D(_SurfaceMask,sampler_SurfaceMask,input.world.xz*.43);
                half4 humusMask=SAMPLE_TEXTURE2D(_ForestMask,sampler_ForestMask,input.world.xz*.36);
                half4 rockMask=SAMPLE_TEXTURE2D(_RockMask,sampler_RockMask,input.world.zy*.29)*weights.x
                    +SAMPLE_TEXTURE2D(_RockMask,sampler_RockMask,input.world.xz*.29)*weights.y
                    +SAMPLE_TEXTURE2D(_RockMask,sampler_RockMask,input.world.xy*.29)*weights.z;
                half4 groundMask=lerp(lerp(soilMask,humusMask,cover),rockMask,rockBlend);
                SurfaceData surface=(SurfaceData)0;surface.albedo=albedo;
                // Moist sediment stays broken by grains and leaf litter; avoid
                // giving the entire shoreline a uniform polished highlight.
                half wetSmoothness=lerp(.24,.52,saturate(soilMask.g*.7+macroLuma*.3));
                surface.smoothness=lerp(saturate(groundMask.a*_Smoothness),wetSmoothness,mud*(1-cover*.25));
                surface.occlusion=groundMask.g*lerp(.94,1,saturate(input.color.b));surface.alpha=1;
                half3 color=UniversalFragmentPBR(data,surface).rgb;
                return half4(MixFog(color,input.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
