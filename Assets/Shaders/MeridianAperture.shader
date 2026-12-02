Shader "ReturnToHome/Transfer aperture"
{
    Properties { _Flow ("Transfer",Range(0,1))=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 clip:SV_POSITION; float2 xy:TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
            float _Flow;
            CBUFFER_END
            V Vert(float4 p:POSITION) { V o; o.clip=TransformObjectToHClip(p.xyz); o.xy=p.xy; return o; }
            half4 Frag(V i):SV_Target
            {
                float r=length(i.xy); clip(1-r);
                float angle=atan2(i.xy.y,i.xy.x);
                float swirl=.5+.5*cos(angle*3-r*11+_Time.y*(.36+_Flow));
                float rim=smoothstep(.83,.985,r);
                float pulse=pow(.5+.5*cos(r*33+angle*2+_Time.y*4),9)*_Flow;
                float3 color=lerp(float3(.009,.021,.028),float3(.034,.099,.107),r*swirl);
                color+=float3(.22,.64,.51)*(rim*.68+pulse*.36)*(1-smoothstep(.985,1,r));
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
