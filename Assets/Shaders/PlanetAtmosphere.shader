Shader "ReturnToEarth/PlanetAtmosphere"
{
    Properties
    {
        _Zenith ("Deep space", Vector) = (.023,.031,.067,1)
        _Haze ("Horizon dust", Vector) = (.23,.17,.23,1)
        _Cloud ("Starlight", Vector) = (.95,.92,.83,1)
        _Satellite ("Satellite", Vector) = (.66,.56,.46,1)
        _Body ("Local planet center and radius", Vector) = (0,-368.64,0,368.64)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" }
        Pass
        {
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Zenith, _Haze, _Cloud, _Satellite, _Body;
            CBUFFER_END

            struct Varyings { float4 clip : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings Vert(float4 pos : POSITION)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(pos.xyz);
                o.clip.z = UNITY_RAW_FAR_CLIP_VALUE * o.clip.w;
                o.direction = pos.xyz;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(.1031,.1030,.0973));
                q += dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }

            float Noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }

            half3 Stars(float2 uv, float scale, float threshold, float radius)
            {
                float2 p=uv*scale, cell=floor(p);
                float seed=Hash(cell);
                float2 center=.16+.68*float2(Hash(cell+13.2),Hash(cell-7.8));
                float dist=length(frac(p)-center);
                float aa=clamp(max(fwidth(p.x),fwidth(p.y))*.55,.008,.19);
                float core=1-smoothstep(radius*.32,radius+aa,dist);
                float flux=step(threshold,seed)*core*min(1,radius/max(aa,.001));
                return flux*lerp(half3(.62,.75,1),_Cloud.rgb,Hash(cell+6.4));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 ray=normalize(i.direction);
                float3 localUp=normalize(GetCameraPositionWS()-_Body.xyz+.00001);
                float elevation=dot(ray,localUp);
                float horizon=1-smoothstep(-.055,.26,elevation);
                half3 color=lerp(_Zenith.rgb,_Haze.rgb,horizon*.78);

                float2 dustUV=float2(dot(ray,float3(.46,.19,-.86)),dot(ray,float3(.37,.86,.33)));
                float dust=Noise(dustUV*6.1)*.55+Noise(dustUV*17.3)*.30+Noise(dustUV*52)*.15;
                float band=dot(ray,normalize(float3(-.34,.82,.45)))+(dust-.5)*.16;
                float veil=exp(-band*band*66)*smoothstep(.23,.79,dust);
                color+=half3(.104,.093,.142)*veil*(1-.60*horizon);

                float3 axis=abs(ray);
                float major=max(axis.x,max(axis.y,axis.z));
                float2 uv=axis.x>=major ? ray.yz/major+float2(sign(ray.x)*4,0) :
                          axis.y>=major ? ray.zx/major+float2(0,sign(ray.y)*5) :
                                          ray.xy/major+float2(sign(ray.z)*7,4);
                color+=(Stars(uv,99,.973,.105)*.74+Stars(uv+3.71,36,.983,.078))*(1-.72*horizon);
                float3 moon=normalize(float3(-.67,.42,-.72));
                float3 side=normalize(cross(float3(0,1,0),moon));
                float2 disk=float2(dot(ray,side),dot(ray,cross(moon,side)))/.115;
                float2 tilt=float2(.96*disk.x+.28*disk.y,-.28*disk.x+.96*disk.y);
                float ringDistance=length(float2(tilt.x,tilt.y*3.8));
                float facing=smoothstep(.90,.96,dot(ray,moon));
                float ring=smoothstep(1.26,1.33,ringDistance)*(1-smoothstep(1.90,1.97,ringDistance));
                ring*=facing*(.48+.19*sin(ringDistance*67)+.10*sin(ringDistance*131));
                half3 ringColor=lerp(_Satellite.rgb,_Cloud.rgb,.55);
                color=lerp(color,ringColor,ring*step(0,tilt.y));
                float r2=dot(disk,disk);
                float3 normal=float3(disk,sqrt(saturate(1-r2)));
                float daylight=smoothstep(-.07,.66,dot(normal,normalize(float3(-.72,.45,.29))));
                float strata=.5+.5*sin((tilt.y+normal.z*.13)*32 + 1.2*sin(tilt.x*4));
                half3 moonColor=lerp(half3(.095,.081,.134),lerp(_Satellite.rgb,_Cloud.rgb,.13+.28*strata),daylight);
                moonColor+=half3(.12,.09,.07)*daylight*pow(1-normal.z,5);
                color=lerp(color,moonColor,facing*(1-smoothstep(.99,1.016,r2)));
                color=lerp(color,ringColor,ring*(1-step(0,tilt.y)));
                float sun=saturate(dot(ray,normalize(float3(-.44,.81,-.39))));
                color+=half3(1,.84,.64)*(pow(sun,110)*.11+smoothstep(.9996,.99983,sun));
                #if !defined(UNITY_COLORSPACE_GAMMA)
                color=SRGBToLinear(color);
                #endif
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
