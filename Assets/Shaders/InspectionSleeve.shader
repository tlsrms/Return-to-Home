Shader "ReturnToHome/Inspection sleeve"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 clip:SV_POSITION; half3 normal:TEXCOORD0; float3 world:TEXCOORD1; };
            V Vert(float4 p:POSITION,float3 n:NORMAL)
            {
                V o;o.clip=TransformObjectToHClip(p.xyz);o.normal=TransformObjectToWorldNormal(n);o.world=TransformObjectToWorld(p.xyz);return o;
            }
            half4 Frag(V i):SV_Target
            {
                half3 n=normalize(i.normal);
                half edge=pow(1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.world))),2.4);
                half gloss=pow(saturate(dot(n,normalize(float3(-.42,.79,.45)))),12);
                return half4(lerp(half3(.13,.30,.30),half3(.49,.71,.61),gloss),.075+.29*edge+.09*gloss);
            }
            ENDHLSL
        }
    }
}
