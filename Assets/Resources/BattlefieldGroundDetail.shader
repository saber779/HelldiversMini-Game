Shader "MiniHelldivers/BattlefieldGroundDetail"
{
    Properties { _BaseMap("Soil detail",2D)="white" {} _BaseColor("Tint",Color)=(1,1,1,1) _IndustrialFinish("Industrial finish",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest+20" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Offset -1,-1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _IndustrialFinish;
            CBUFFER_END
            struct A {float4 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR;};
            struct V {float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; float2 uv:TEXCOORD2; half4 color:COLOR; half fog:TEXCOORD3;};
            V vert(A a) {V o; o.world=TransformObjectToWorld(a.pos.xyz);o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(a.normal);o.uv=a.uv;o.color=a.color*_BaseColor;o.fog=ComputeFogFactor(o.pos.z);return o;}
            half4 frag(V v):SV_Target
            {
                half3 detail=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.world.xz*.38).rgb;
                float grit=detail.r*.7+detail.g*.3;
                float2 p=v.uv*2-1; float r=length(p);
                float edge=saturate((1-r)*5+(grit-.4)*.3);
                // Burnt centers and uneven ejecta blend into the same physical ground.
                half3 albedo=detail*v.color.rgb*lerp(.48,1.25,smoothstep(.08,.78,r));
                if (_IndustrialFinish > .5)
                {
                    float chips = saturate(grit * 3.6 - .2);
                    float edgeDistance = min(min(v.uv.x, v.uv.y), min(1-v.uv.x, 1-v.uv.y));
                    float coarse = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.world.xz*.19 + .17).g;
                    float paint = smoothstep(.70,.81,v.color.a);
                    float broken = (coarse-.58)*.18;
                    edge = smoothstep(0, lerp(.23,.09,paint), edgeDistance + broken*(1-paint))
                        * lerp(.43,1,saturate(chips*.77+coarse*.43));
                    albedo = v.color.rgb * lerp(.43,1.17,saturate(chips*.62+coarse*.57));
                }
                InputData data=(InputData)0;data.positionWS=v.world;data.normalWS=normalize(v.normal);
                data.viewDirectionWS=normalize(_WorldSpaceCameraPos-v.world);data.shadowCoord=TransformWorldToShadowCoord(v.world);
                data.bakedGI=max(SampleSH(data.normalWS),half3(.14,.15,.13));data.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;surface.albedo=albedo;surface.smoothness=.08;surface.occlusion=1;surface.alpha=1;
                return half4(MixFog(UniversalFragmentPBR(data,surface).rgb,v.fog),edge*v.color.a);
            }
            ENDHLSL
        }
    }
}
