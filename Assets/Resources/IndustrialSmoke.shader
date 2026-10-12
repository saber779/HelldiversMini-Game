Shader "MiniHelldivers/IndustrialSmoke"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 vertex:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; half fog:TEXCOORD1; };
            V vert(A v)
            {
                V o;
                o.pos=TransformObjectToHClip(v.vertex.xyz);
                o.uv=v.uv;
                o.color=v.color;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float2 p=i.uv*2-1;
                float radial=saturate(1-dot(p,p));
                float billow=0.8+0.2*sin(p.x*11+sin(p.y*9))*sin(p.y*7);
                return half4(MixFog(i.color.rgb,i.fog),i.color.a*radial*radial*billow);
            }
            ENDHLSL
        }
    }
}
