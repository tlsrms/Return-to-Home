Shader "ReturnToHome/Receiving planet"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V {float4 clip:SV_POSITION;float3 normal:TEXCOORD0;float3 world:TEXCOORD1;};
            V Vert(float4 p:POSITION) {V o;o.clip=TransformObjectToHClip(p.xyz);o.normal=p.xyz;o.world=TransformObjectToWorld(p.xyz);return o;}
            half4 Frag(V i):SV_Target
            {
                float3 n=normalize(i.normal);
                float cut=n.y+.21*n.x+.095*sin(n.z*7+n.x*4)+.028*sin(n.x*19+n.y*7);
                float sandstone=smoothstep(.33,.7,.5+.5*sin(13*cut+1.7*sin(cut*5)));
                float3 soil=lerp(float3(.27,.125,.076),float3(.61,.36,.21),sandstone);
                float cap=smoothstep(.69,.76,abs(cut));soil=lerp(soil,float3(.73,.62,.44),cap);
                float sun=smoothstep(-.20,.72,dot(n,normalize(float3(-.5,.62,.47))));
                float rim=pow(1-saturate(dot(n,normalize(GetCameraPositionWS()-i.world))),4);
                return half4(soil*lerp(float3(.13,.17,.26),float3(1.03,.91,.74),sun)+float3(.10,.15,.15)*rim,1);
            }
            ENDHLSL
        }
    }
}
