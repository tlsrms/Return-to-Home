Shader "ReturnToEarth/PlanetHabitat"
{
    Properties
    {
        _Stone ("Stone", Vector) = (.20,.53,.44,1)
        _Moss ("Upper surface", Vector) = (.59,.82,.49,1)
        _Leaf ("Foliage", Vector) = (.12,.61,.57,1)
        _Bloom ("Canopy", Vector) = (1,.60,.45,1)
        _Pollen ("Veins and bulbs", Vector) = (1,.88,.65,1)
        _Haze ("Horizon", Vector) = (.66,.91,.88,1)
        _Terrain ("Terrain", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Stone, _Moss, _Leaf, _Bloom, _Pollen, _Haze;
            float _Terrain;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionOS = input.positionOS.xyz;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                return output;
            }

            float Grain(float3 p)
            {
                p = frac(p * .3183099 + .11) * 17;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 cell = floor(p);
                float3 t = frac(p);
                t = t * t * (3 - 2 * t);
                float a = lerp(Grain(cell), Grain(cell + float3(1,0,0)), t.x);
                float b = lerp(Grain(cell + float3(0,1,0)), Grain(cell + float3(1,1,0)), t.x);
                float c = lerp(Grain(cell + float3(0,0,1)), Grain(cell + float3(1,0,1)), t.x);
                float d = lerp(Grain(cell + float3(0,1,1)), Grain(cell + 1), t.x);
                return lerp(lerp(a,b,t.y), lerp(c,d,t.y), t.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float distanceToCamera = distance(input.positionWS, GetCameraPositionWS());
                half3 normal = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 sun = half3(-.44h,.81h,-.39h);
                half diffuse = smoothstep(-.36h,.75h,dot(normal,sun));
                half3 paint;
                half heightShade;
                if (_Terrain > .5)
                {
                    float3 p = input.positionOS;
                    float patch = Noise(p * .13) * .76 + Noise(p * .47) * .24;
                    float beds = smoothstep(.32,.66,patch);
                    float lines = sin(dot(p, float3(.78,.36,.54)) * 8 + Noise(p * .85) * 6);
                    float silt = smoothstep(.6,.94,lines) * (1 - smoothstep(.22,.55,fwidth(lines)));
                    paint = lerp(_Stone.rgb, _Moss.rgb, beds);
                    paint += silt * .025 + (Noise(p * 8) - .5) * .032;
                    heightShade = 1;
                }
                else
                {
                    float coverage = smoothstep(.52, 1.8, distanceToCamera);
                    float dither = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(.06711056,.00583715))));
                    clip(coverage - dither);
                    paint = lerp(lerp(_Stone.rgb, _Leaf.rgb, input.color.r), _Bloom.rgb, input.color.g);
                    paint = lerp(paint, _Pollen.rgb, input.color.b);
                    heightShade = lerp(.58h, 1, input.color.a);
                }

                half rim = Pow4(1 - saturate(dot(view,normal)));
                half3 color = paint * lerp(half3(.57h,.73h,.80h), half3(1.12h,1.05h,.96h), diffuse) * heightShade;
                color += rim * lerp(.035h,.12h,diffuse) * _Haze.rgb;
                if (_Terrain < .5)
                    color = lerp(color, paint, input.color.b * .72h);
                half fog = smoothstep(5,31,distanceToCamera) * .87h;
                color = lerp(color, _Haze.rgb, fog);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    color = SRGBToLinear(color);
                #endif
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
