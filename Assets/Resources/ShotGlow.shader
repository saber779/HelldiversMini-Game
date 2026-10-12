Shader "MiniHelldivers/ShotGlow"
{
    Properties { _BaseColor("Color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 pos:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; float fog:TEXCOORD1; };
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            CBUFFER_END
            V vert(A v) { V o; o.pos=TransformObjectToHClip(v.pos.xyz); o.uv=v.uv; o.color=v.color*_BaseColor; o.fog=ComputeFogFactor(o.pos.z); return o; }
            half4 frag(V i):SV_Target
            {
                float2 p=i.uv*2-1;
                float shape=saturate(1-dot(p,p));
                float core=shape*shape;
                return half4(MixFogColor(i.color.rgb*(1+core*2),half3(0,0,0),i.fog),i.color.a*core);
            }
            ENDHLSL
        }
    }
}
