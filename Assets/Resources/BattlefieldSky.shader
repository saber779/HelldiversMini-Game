Shader "MiniHelldivers/BattlefieldSky"
{
    Properties
    {
        _Zenith("Upper atmosphere", Color) = (.19,.28,.29,1)
        _Horizon("Horizon haze", Color) = (.48,.46,.29,1)
        _Ground("Lower atmosphere", Color) = (.22,.24,.18,1)
        _CloudLight("Cloud light", Color) = (.64,.62,.43,1)
        _CloudShadow("Cloud shadow", Color) = (.22,.26,.23,1)
        _SunColor("Sun", Color) = (1,.85,.56,1)
        _SunDirection("Sun direction", Vector) = (0,1,0,0)
        _Coverage("Cloud cover", Range(0,1)) = .56
        _Wind("Cloud drift", Vector) = (.006,.002,0,0)
        _Exposure("Exposure", Float) = 1
        _CloudTime("Cloud time override (-1 = live)", Float) = -1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 position:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 position:SV_POSITION; float3 direction:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            CBUFFER_START(UnityPerMaterial)
            half4 _Zenith, _Horizon, _Ground, _CloudLight, _CloudShadow, _SunColor;
            float4 _SunDirection, _Wind;
            float _Coverage, _Exposure, _CloudTime;
            CBUFFER_END
            V vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position=TransformObjectToHClip(v.position.xyz); o.direction=v.position.xyz; return o;
            }
            float hash(float2 p)
            {
                float3 h=frac(float3(p.xyx)*.1031); h+=dot(h,h.yzx+33.33); return frac((h.x+h.y)*h.z);
            }
            float noise(float2 p)
            {
                float2 cell=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(hash(cell),hash(cell+float2(1,0)),f.x),
                    lerp(hash(cell+float2(0,1)),hash(cell+1),f.x),f.y);
            }
            float cloudNoise(float2 p)
            {
                float value=0, weight=.55;
                [unroll] for(int j=0;j<4;j++) { value+=weight*noise(p); p=mul(float2x2(.8,-.6,.6,.8),p)*2.07+17.1; weight*=.5; }
                return value;
            }
            half4 frag(V i):SV_Target
            {
                float3 d=normalize(i.direction), sun=normalize(_SunDirection.xyz);
                float height=saturate(d.y);
                float sunDot=saturate(dot(d,sun));
                half3 sky=lerp(_Horizon.rgb,_Zenith.rgb,pow(height,.58));
                sky+=_SunColor.rgb*(pow(sunDot,7)*.11+pow(sunDot,160)*.16);
                float time=_CloudTime<0 ? _Time.y : _CloudTime;
                // Two drifting cloud decks; no volumes, extra cameras, or CPU updates.
                float2 p=d.xz/(max(d.y,0)+.24)*1.85+_Wind.xy*time;
                float n=cloudNoise(p);
                float coverage=smoothstep(.68-_Coverage*.32,.84-_Coverage*.32,n);
                float detail=noise(p*14+6.7);
                coverage=saturate(coverage+(detail-.5)*.13*coverage);
                float lit=cloudNoise(p+normalize(sun.xz+float2(.001,.002))*.16);
                float lighting=saturate(.48+(n-lit)*4.6+height*.18);
                half3 cloud=lerp(_CloudShadow.rgb,_CloudLight.rgb,lighting);
                cloud+=_SunColor.rgb*pow(sunDot,18)*.34;
                float high=cloudNoise(p*.62+float2(46.2,13.7)-_Wind.xy*time*.32);
                sky=lerp(sky,_CloudLight.rgb,smoothstep(.57,.78,high)*.16);
                sky=lerp(sky,cloud,coverage*smoothstep(-.015,.12,d.y)*.94);
                // Distant cloud silhouettes disappear into the same haze as the terrain.
                sky=lerp(_Horizon.rgb,sky,smoothstep(-.02,.14,d.y));
                float disc=smoothstep(.99965,.99986,sunDot)*(1-coverage*.86);
                sky+=_SunColor.rgb*disc*2.7;
                sky=lerp(_Ground.rgb,sky,smoothstep(-.16,.015,d.y));
                return half4(sky*_Exposure,1);
            }
            ENDHLSL
        }
    }
}
