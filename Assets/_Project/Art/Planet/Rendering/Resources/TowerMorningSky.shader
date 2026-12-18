Shader "Tower/Morning Sky"
{
    Properties
    {
        [NoScaleOffset] _Tex ("Blue sky", Cube) = "black" {}
        [NoScaleOffset] _Tex_Blend ("Stars", Cube) = "black" {}
        _CubemapTransition ("Night sky weight", Range(0,1)) = 0
        _Exposure ("Exposure", Float) = 1
        [Gamma] _TintColor ("Tint", Color) = (.5,.5,.5,1)
        _Rotation ("Angle", Float) = 0
        _RotationSpeed ("Speed", Float) = 2
        _EnableRotation ("Rotation enabled", Float) = 1
        _CubemapPosition ("Horizon", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            samplerCUBE _Tex, _Tex_Blend;
            half4 _Tex_HDR, _Tex_Blend_HDR, _TintColor;
            half _Exposure, _CubemapTransition;
            float _Rotation, _RotationSpeed, _EnableRotation, _CubemapPosition;
            float4 _TowerHarborLight;
            struct Varyings { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; float4 screen:TEXCOORD1; };
            Varyings Vert(float4 p:POSITION)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(p);
                o.screen = ComputeScreenPos(o.pos);
                // Match the scene sky's orientation and clock, even when blending out of daylight.
                float angle = (1 - radians(_Rotation + _Time.y*_RotationSpeed)) * _EnableRotation;
                float s, c;
                sincos(angle, s, c);
                o.ray = float3(p.x*c+p.z*s, p.y-_CubemapPosition, p.z*c-p.x*s);
                return o;
            }

            float HashDay(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            // Two independent depths. Keep each halo inside its cell, even at low resolutions.
            float SunlitStars(float2 grid, float scale, float density)
            {
                float2 tile = floor(grid);
                float seed = HashDay(tile);
                float2 offset = float2(HashDay(tile+17.3), HashDay(tile-31.7))*.8+.1;
                float2 d = abs(frac(grid)-offset) * (1080 / scale);
                float r = length(d);
                float aa = max(.48, .58 * 1080 / _ScreenParams.y);
                float size = lerp(.42, 1.85, seed*seed) * min(1, 12/scale);
                float core = 1-smoothstep(size-aa, size+aa, r);
                float glow = exp2(-.16 * r*r);
                float rays = saturate(1-min(d.x,d.y)/aa) * saturate(1-r/8);
                float flare = smoothstep(.93,.99,seed) * saturate(2-scale*.1);
                return (core*.7 + glow*.28 + flare*(rays*.72 + .23*saturate(1-r/8)))
                    * smoothstep(1-density, 1.12-density, HashDay(tile+8.4));
            }

            half3 RingedPlanet(half3 sky, float2 p)
            {
                float2 q = float2(.94*p.x+.34*p.y, -.34*p.x+.94*p.y) / .041;
                float aa = .75 / (.041 * _ScreenParams.y);
                float radius = length(q);
                float disk = 1-smoothstep(1-aa,1+aa,radius);
                float3 n = float3(q,sqrt(saturate(1-dot(q,q))));
                float light = dot(n,float3(-.55,.77,.32));
                float latitude = n.y + n.z*.24;
                float belt = 1-smoothstep(.075,.135,abs(latitude-.36));
                float rim = smoothstep(.83,1,radius);
                half3 lit = lerp(half3(.94,.59,.43),half3(1,.91,.66),saturate(light + belt*.28));
                half3 body = lerp(half3(.105,.16,.51), lit, smoothstep(-.18,.64,light));
                body += half3(.16,.25,.36)*rim;
                // The near arc casts a narrow shadow on the globe. The far arc slips behind it.
                float ellipse = length(q*float2(1,3.55));
                float width = max(.025, fwidth(ellipse)*.55);
                float ring = 1-smoothstep(.14-width,.14+width,abs(ellipse-1.68));
                float front = 1-step(0,q.y);
                float shadow = 1-smoothstep(.11,.25,abs(ellipse-2.04));
                body *= 1-.26*shadow*front;
                sky += half3(.09,.075,.065)*exp2(-1.35*radius*radius);
                sky = lerp(sky,body,disk*.77);
                half3 ice = lerp(half3(.54,.67,1),half3(1,.94,.73),saturate(.65-.36*q.x));
                return lerp(sky,ice,ring*(.43+.32*front)*(1-disk*(1-front)));
            }

            half4 Frag(Varyings i):SV_Target
            {
                float2 uv = i.screen.xy / i.screen.w;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = (uv-.5)*float2(aspect,1);
                float2 sun = (uv-float2(.10,.73))*float2(aspect,1);
                float2 satellite = p-float2(min(.63,.37*aspect),.24);
                float2 axis = float2(p.x, p.y-.34*p.x+.12*p.x*p.x+.055);
                float band = exp2(-34*axis.y*axis.y);
                float daylight = exp2(-3.8*dot(sun,sun));
                half3 day = lerp(half3(.14,.32,.77),half3(.064,.088,.43),uv.y);
                day += half3(.06,.255,.26)*exp2(-7*(p.y+.12)*(p.y+.12)-1.15*p.x*p.x);
                day += half3(.225,.115,.086)*daylight;
                day += half3(.06,.092,.155)*band;

                // Leave quiet space behind the menu and around the distant planet.
                float quiet = smoothstep(.18,.46,abs(p.x))*smoothstep(.08,.18,length(satellite));
                float2 drift = float2(_Time.y*.002,1.3);
                float dust = SunlitStars((p+drift*.35)*22,22,.10+.19*band);
                float starsDay = SunlitStars((p+drift)*7.5,7.5,.22+.22*band);
                day += quiet * (half3(.20,.24,.33)*dust + half3(.51,.49,.43)*starsDay);
                day += half3(.022,.035,.064)*band;
                day = RingedPlanet(day,satellite);

                // Fade back to the exact rotating scene sky at the dusk/night boundary.
                half3 blue = DecodeHDR(texCUBE(_Tex,i.ray),_Tex_HDR);
                half3 stars = DecodeHDR(texCUBE(_Tex_Blend,i.ray),_Tex_Blend_HDR);
                // Suppress the cubemap's bright square stars as the morning sky takes over.
                stars = lerp(stars, min(stars, blue+.09), smoothstep(0,.55,_TowerHarborLight.x));
                half3 scene = lerp(blue,stars,_CubemapTransition) * unity_ColorSpaceDouble.rgb
                            * _TintColor.rgb * _Exposure;
                return half4(lerp(scene,day,_TowerHarborLight.x),1);
            }
            ENDCG
        }
    }
}
