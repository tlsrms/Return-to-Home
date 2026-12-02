Shader "ReturnToHome/Regolith"
{
    Properties { _Body ("Planet center and radius", Vector) = (0,-368.64,0,368.64) }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Body;
            CBUFFER_END
            struct Input { float4 pos : POSITION; float3 normal : NORMAL; half4 paint : COLOR; };
            struct Output { float4 clip : SV_POSITION; float3 pos : TEXCOORD0; half3 normal : TEXCOORD1; half3 paint : COLOR; };
            Output Vert(Input i)
            {
                Output o;
                o.clip = TransformObjectToHClip(i.pos.xyz);
                o.pos = i.pos.xyz;
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.paint = i.paint.rgb;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                float3 geom = normalize(cross(ddx(i.pos),ddy(i.pos)));
                geom *= dot(geom,i.normal) < 0 ? -1 : 1;
                float3 ws = TransformObjectToWorld(i.pos);
                float viewDistance = length(ws - GetCameraPositionWS());
                float facet = lerp(.16,.48,smoothstep(5,25,viewDistance));
                float3 normal = normalize(lerp(i.normal,geom,facet));
                float sun = smoothstep(-.49,.88,dot(normal,normalize(float3(-.44,.81,-.39))));
                half shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(ws));
                sun *= lerp(shadow,1,GetMainLightShadowFade(ws));
                float fresnel = pow(1-saturate(dot(normal,GetWorldSpaceNormalizeViewDir(ws))),3);
                float3 q = floor(ws * 15.0);
                float grain = frac(52.9829 * frac(dot(q,float3(.06711,.00584,.03247)))) - .5;
                float detail = 1 - smoothstep(4,15,viewDistance);
                float3 radial = ws - _Body.xyz;
                float slope = 1 - saturate(dot(normal,normalize(radial)));
                float altitude = length(radial) - _Body.w;
                float exposed = smoothstep(.07,.38,slope);
                float strataPhase = altitude*2.2+.65*sin(radial.x*.13)+.4*sin(radial.z*.21);
                float seam = .5+.5*sin(strataPhase);
                float bedFade = 1-smoothstep(.40,1.75,fwidth(strataPhase));
                float bedding = smoothstep(.76,.96,seam)*bedFade;
                float mineralBed = smoothstep(.75,.94,.5+.5*sin(strataPhase*.39+.7))*bedding;
                half3 sediment = i.paint*(1-.23*exposed) + exposed*(half3(.13,.085,.057)*bedding + half3(.13,.125,.108)*mineralBed);

                // Wind ripples gather in sandy patches and taper out on exposed rock.
                float across = dot(radial,float3(.83,.29,.47));
                float along = dot(radial,float3(-.49,.06,.87));
                float drift = .5+.28*sin(across*.19+sin(along*.13))+.20*sin(along*.31);
                float phase = across*12+.95*sin(along*1.1)+2.8*sin(along*.33+across*.16);
                float ripple = sin(phase)-.31*sin(2*phase);
                float sand = (1-smoothstep(.045,.20,slope))*smoothstep(.15,.31,i.paint.r-i.paint.b);
                float resolved = 1-smoothstep(.54,1.9,fwidth(phase));
                sediment += half3(.046,.030,.020)*ripple*sand*smoothstep(.22,.80,drift)*resolved;
                half3 col = (sediment + grain*.025*detail) * lerp(half3(.54,.61,.77),half3(1.10,1.04,.96),sun);
                col += half3(.061,.063,.085) * fresnel;
                float haze = smoothstep(38,270,viewDistance);
                col = lerp(col,half3(.34,.26,.32),haze * .48);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    col = SRGBToLinear(col);
                #endif
                return half4(col,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
