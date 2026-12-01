Shader "ReturnToEarth/PlanetAtmosphere"
{
    Properties
    {
        _Zenith ("Zenith", Vector) = (.19,.57,.75,1)
        _Haze ("Horizon", Vector) = (.66,.91,.88,1)
        _Cloud ("Cloud and sun", Vector) = (1,.95,.78,1)
        _Satellite ("Satellite and rings", Vector) = (.64,.78,.96,1)
        _Orbit ("Orbital sky", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" }
        Pass
        {
            Cull Front
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Zenith, _Haze, _Cloud, _Satellite;
            float _Orbit;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.direction = positionOS.xyz;
                return output;
            }

            float Hash(float2 p)
            {
                return frac(52.9829189 * frac(dot(p, float2(.06711056,.00583715))));
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i),Hash(i + float2(1,0)),f.x),lerp(Hash(i + float2(0,1)),Hash(i + 1),f.x),f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.direction);
                float horizon = smoothstep(-.16,.57,ray.y);
                half3 color = lerp(_Haze.rgb,_Zenith.rgb,horizon);
                if (_Orbit > .5)
                {
                    float bands = sin(ray.x * 3 + ray.y * 14 + ray.z * 2);
                    color = lerp(_Zenith.rgb,_Haze.rgb,Pow4(saturate(.48 + .52 * bands)) * .60);
                    float2 map = float2(atan2(ray.x,ray.z),ray.y) * 192;
                    float stars = smoothstep(.996,1,Hash(floor(map))) * (1 - smoothstep(.08,.40,length(frac(map) - .5)));
                    color += stars * _Cloud.rgb;
                }
                else
                {
                    float sun = saturate(dot(ray, normalize(float3(-.56,.42,.71))));
                    color = lerp(color,_Cloud.rgb,pow(sun,16) * .37 + smoothstep(.998,.9995,sun) * .57);
                    float3 sheet = ray / max(.16, ray.y + .36);
                    float2 p = sheet.xz * float2(4,8);
                    float clouds = Noise(p) * .68 + Noise(p * 2.9) * .25 + Noise(p * 7.1) * .07;
                    clouds = smoothstep(.47,.72,clouds) * smoothstep(-.07,.14,ray.y) * (1 - smoothstep(.50,.88,ray.y));
                    color = lerp(color,_Cloud.rgb,clouds * .55);
                }

                float3 center = normalize(lerp(float3(.34,.25,.91),float3(.12,.047,.992),_Orbit));
                float3 side = normalize(cross(float3(0,1,0),center));
                float3 up = cross(center,side);
                float2 pPlanet = float2(dot(ray,side),dot(ray,up)) / lerp(.085,.127,_Orbit);
                float disk = dot(pPlanet,pPlanet);
                float depth = sqrt(saturate(1 - disk));
                float tilt = .27;
                float2 ringUV = float2(pPlanet.x + pPlanet.y * tilt,(pPlanet.y - pPlanet.x * tilt) * 4.1);
                float ringRadius = length(ringUV);
                float ring = smoothstep(1.23,1.30,ringRadius) * (1 - smoothstep(1.85,1.94,ringRadius));
                ring *= .43 + .23 * sin(ringRadius * 48) + .16 * sin(ringRadius * 21);
                half3 ringColor = lerp(_Satellite.rgb,_Cloud.rgb,.58);
                ring *= smoothstep(.72,.91,dot(ray,center));
                color = lerp(color,ringColor,ring);
                float light = saturate(dot(float3(pPlanet,depth),float3(-.55,.54,.66)) + .15);
                float strata = .5 + .5 * sin((pPlanet.y + .18 * pPlanet.x + depth * .12) * 37 + sin(pPlanet.x * 5) * 1.2);
                half3 surface = lerp(_Satellite.rgb * lerp(.33h,.96h,light),_Cloud.rgb,light * (.24 + strata * .27));
                float frontRing = ring * (1 - step(0,ringUV.y));
                surface = lerp(surface,ringColor,frontRing);
                color = lerp(color,surface,(1 - smoothstep(.96,1,disk)) * smoothstep(.72,.91,dot(ray,center)) * lerp(.56,.99,_Orbit));
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    color = SRGBToLinear(color);
                #endif
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
