Shader "MiniHelldivers/Foliage"
{
    Properties
    {
        _BaseMap("Leaf Atlas", 2D) = "white" {}
        _BumpMap("Leaf Normal", 2D) = "bump" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Float) = 0.38
        _WindStrength("Wind Metres", Float) = 0.14
        _BumpScale("Normal Strength", Float) = 0.35
        _Triplanar("Unused", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST; half4 _BaseColor; half _Cutoff; half _WindStrength; half _BumpScale; half _Triplanar;
        CBUFFER_END
        float3 _LightDirection;
        struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float2 uv:TEXCOORD0; half4 color:COLOR; };
        struct V { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; float2 uv:TEXCOORD2; half4 color:COLOR; half fog:TEXCOORD3; half3 tangent:TEXCOORD4; half3 bitangent:TEXCOORD5; };
        float3 Wind(float3 world,half weight)
        {
            float phase=world.x*.11+world.z*.073;
            float breeze=sin(_Time.y*1.15+phase)+sin(_Time.y*2.4+phase*1.7)*.23;
            return world+float3(breeze,0,breeze*.45)*_WindStrength*weight;
        }
        V vert(A a)
        {
            V v; v.world=Wind(TransformObjectToWorld(a.positionOS.xyz),a.color.r);
            v.positionCS=TransformWorldToHClip(v.world);
            VertexNormalInputs normals=GetVertexNormalInputs(a.normalOS,a.tangentOS);
            v.normal=normals.normalWS;v.tangent=normals.tangentWS;v.bitangent=normals.bitangentWS;
            v.uv=TRANSFORM_TEX(a.uv,_BaseMap); v.color=a.color; v.fog=ComputeFogFactor(v.positionCS.z); return v;
        }
        V shadowVert(A a)
        {
            V v=vert(a); v.positionCS=TransformWorldToHClip(ApplyShadowBias(v.world,normalize(v.normal),_LightDirection));
            #if UNITY_REVERSED_Z
                v.positionCS.z=min(v.positionCS.z,UNITY_NEAR_CLIP_VALUE*v.positionCS.w);
            #else
                v.positionCS.z=max(v.positionCS.z,UNITY_NEAR_CLIP_VALUE*v.positionCS.w);
            #endif
            return v;
        }
        half4 alphaOnly(V v):SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.uv).a-_Cutoff); return 0; }
        half4 frag(V v, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC):SV_Target
        {
            half4 leaf=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.uv); clip(leaf.a-_Cutoff);
            half3 bump=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,v.uv),_BumpScale);
            half3 normal=normalize(v.tangent*bump.x+v.bitangent*bump.y+v.normal*bump.z);
            normal *= IS_FRONT_VFACE(face, 1.0h, -1.0h);
            Light light=GetMainLight(TransformWorldToShadowCoord(v.world));
            half facing=dot(normal,light.direction);
            half diffuse=saturate(facing)*.83+saturate(-facing)*.22;
            half occlusion=lerp(.48h,1.0h,v.color.g);
            half3 ambient=max(SampleSH(normal),half3(.095,.115,.075))*occlusion;
            half shade=lerp(.88,1.12,v.color.b);
            half3 color=leaf.rgb*_BaseColor.rgb*shade*(ambient+light.color*diffuse*light.shadowAttenuation);
            return half4(MixFog(color,v.fog),1);
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex shadowVert
            #pragma fragment alphaOnly
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment alphaOnly
            ENDHLSL
        }
    }
}
