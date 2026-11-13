Shader "MiniHelldivers/EnvironmentSurface"
{
    Properties
    {
        _BaseMap("Albedo", 2D) = "white" {}
        _BumpMap("Normal", 2D) = "bump" {}
        _DetailNormal("Fine Surface Normal", 2D) = "bump" {}
        _DetailScale("Fine Surface Density", Float) = 4
        _DetailStrength("Fine Surface Strength", Float) = 0.2
        _Weathering("Sheltered Weathering", Range(0,1)) = 0
        _SurfaceMask("Surface: AO (G), Smoothness (A)", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _BumpScale("Normal Strength", Float) = 0.55
        _Triplanar("World Rock Mapping", Float) = 0
        _Smoothness("Smoothness", Float) = 0.08
        _Cutoff("Cutoff", Float) = 0.38
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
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
            TEXTURE2D(_DetailNormal); SAMPLER(sampler_DetailNormal);
            TEXTURE2D(_SurfaceMask); SAMPLER(sampler_SurfaceMask);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half _BumpScale; half _Triplanar; half _Smoothness; half _Cutoff;
            half _DetailScale; half _DetailStrength; half _Weathering;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct V { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half3 tangent:TEXCOORD2; half3 bitangent:TEXCOORD3; float2 uv:TEXCOORD4; half4 color:COLOR; half fog:TEXCOORD5; };
            V vert(A v)
            {
                V o; o.world=TransformObjectToWorld(v.positionOS.xyz); o.positionCS=TransformWorldToHClip(o.world);
                VertexNormalInputs n=GetVertexNormalInputs(v.normalOS,v.tangentOS);
                o.normal=n.normalWS; o.tangent=n.tangentWS; o.bitangent=n.bitangentWS;
                o.uv=TRANSFORM_TEX(v.uv,_BaseMap); o.color=v.color; o.fog=ComputeFogFactor(o.positionCS.z); return o;
            }
            half4 frag(V v):SV_Target
            {
                half3 normal=normalize(v.normal); half3 albedo; half4 mask;
                if (_Triplanar>.5)
                {
                    float3 w=pow(abs(normal),4); w/=max(dot(w,1),.001);
                    albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.world.zy*.34).rgb*w.x
                        +SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.world.xz*.34).rgb*w.y
                        +SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.world.xy*.34).rgb*w.z;
                    mask=SAMPLE_TEXTURE2D(_SurfaceMask,sampler_SurfaceMask,v.world.zy*.34)*w.x
                        +SAMPLE_TEXTURE2D(_SurfaceMask,sampler_SurfaceMask,v.world.xz*.34)*w.y
                        +SAMPLE_TEXTURE2D(_SurfaceMask,sampler_SurfaceMask,v.world.xy*.34)*w.z;
                    half3 nx=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,v.world.zy*.34),_BumpScale);
                    half3 ny=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,v.world.xz*.34),_BumpScale);
                    half3 nz=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,v.world.xy*.34),_BumpScale);
                    normal=normalize(normal+half3(0,nx.y,nx.x)*w.x+half3(ny.x,0,ny.y)*w.y+half3(nz.x,nz.y,0)*w.z);
                }
                else
                {
                    albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.uv).rgb;
                    mask=SAMPLE_TEXTURE2D(_SurfaceMask,sampler_SurfaceMask,v.uv);
                    half3 bump=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,v.uv),_BumpScale);
                    normal=normalize(v.tangent*bump.x+v.bitangent*bump.y+normal*bump.z);
                }
                half detailFade=1-smoothstep(7,26,distance(_WorldSpaceCameraPos,v.world));
                if (detailFade>.001 && _DetailStrength>.001)
                {
                    half3 detail;
                    if (_Triplanar>.5)
                    {
                        float3 dw=pow(abs(normalize(v.normal)),4); dw/=max(dot(dw,1),.001);
                        half3 dx=UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,v.world.zy*_DetailScale));
                        half3 dy=UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,v.world.xz*_DetailScale));
                        half3 dz=UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,v.world.xy*_DetailScale));
                        detail=half3(0,dx.y,dx.x)*dw.x+half3(dy.x,0,dy.y)*dw.y+half3(dz.x,dz.y,0)*dw.z;
                    }
                    else
                    {
                        half3 dn=UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,v.uv*_DetailScale));
                        detail=v.tangent*dn.x+v.bitangent*dn.y;
                    }
                    normal=normalize(normal+detail*_DetailStrength*detailFade);
                }
                albedo*=_BaseColor.rgb*lerp(half3(1,1,1),v.color.rgb,.45);
                // Broad, orientation-dependent weathering belongs to the surface,
                // so rock faces and sheltered root shelves retain a coherent scale.
                half shelter=saturate(normalize(v.normal).y*.7+.25);
                half weather=0;
                if (_Triplanar>.5)
                {
                    half3 broad=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.world.xz*.043+v.world.y*.021).rgb;
                    half field=saturate(dot(broad,half3(.3,.5,.2))*1.9);
                    albedo*=lerp(.84,1.12,field);
                    weather=shelter*smoothstep(.38,.72,field)*_Weathering;
                }
                else weather=shelter*smoothstep(.18,.48,dot(albedo,half3(.25,.5,.25)))*_Weathering;
                albedo=lerp(albedo,albedo*half3(.72,.88,.52),weather);
                InputData data=(InputData)0;data.positionWS=v.world;data.normalWS=normal;
                data.viewDirectionWS=normalize(_WorldSpaceCameraPos-v.world);data.shadowCoord=TransformWorldToShadowCoord(v.world);
                data.bakedGI=max(SampleSH(normal),half3(.16,.17,.15));data.shadowMask=half4(1,1,1,1);
                data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(v.positionCS);
                SurfaceData surface=(SurfaceData)0;surface.albedo=albedo;surface.smoothness=saturate(mask.a*_Smoothness);
                surface.smoothness=lerp(surface.smoothness,.035,weather);
                surface.occlusion=mask.g;surface.alpha=1;
                half3 result=UniversalFragmentPBR(data,surface).rgb;
                return half4(MixFog(result,v.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
