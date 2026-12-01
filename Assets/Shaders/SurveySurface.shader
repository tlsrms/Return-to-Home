Shader "ReturnToEarth/SurveySurface"
{
    Properties { _SurveyTint ("Survey tint", Vector) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _SurveyTint;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : COLOR; };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                half3 normal = TransformObjectToWorldNormal(input.normalOS);
                half3 view = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(input.positionOS.xyz));
                half3 sunDirection = half3(-.44h, .81h, -.39h);
                half sun = smoothstep(-.38h, .82h, dot(normal, sunDirection));
                half edge = 1.0h - saturate(dot(normal, view));
                half specular = pow(saturate(dot(normal, normalize(sunDirection + view))), 24);
                half3 light = lerp(half3(.62h, .75h, .86h), half3(1.12h, 1.06h, .98h), sun);
                half3 paint = _SurveyTint.rgb * input.color.rgb;
                half3 lit = paint * light + half3(.055h, .10h, .13h) * edge * edge * edge
                    + half3(.17h, .18h, .17h) * specular;
                half3 srgb = lerp(paint, lit, input.color.a);
                #if defined(UNITY_COLORSPACE_GAMMA)
                    o.color = srgb;
                #else
                    o.color = SRGBToLinear(srgb);
                #endif
                return o;
            }
            half4 Frag(Varyings input) : SV_Target { return half4(input.color, 1); }
            ENDHLSL
        }
    }
}
