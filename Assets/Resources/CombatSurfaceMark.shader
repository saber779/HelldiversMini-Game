Shader "MiniHelldivers/CombatSurfaceMark"
{
    Properties { _BaseColor("Color",Color)=(.12,.10,.08,.65) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            CBUFFER_END
            struct Attributes { float4 vertex:POSITION;float2 uv:TEXCOORD0; };
            struct Varyings { float4 position:SV_POSITION;float2 uv:TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o;o.position=TransformObjectToHClip(v.vertex.xyz);o.uv=v.uv;return o; }
            half4 frag(Varyings i):SV_Target
            {
                float2 p=i.uv*2-1;
                float angle=atan2(p.y,p.x);
                float edge=.74+.085*sin(angle*7)+.055*cos(angle*11);
                float r=length(p);
                half alpha=(1-smoothstep(edge*.5,edge,r))*.72 + (1-smoothstep(.06,.19,r))*.28;
                return half4(_BaseColor.rgb,_BaseColor.a*alpha);
            }
            ENDHLSL
        }
    }
}
