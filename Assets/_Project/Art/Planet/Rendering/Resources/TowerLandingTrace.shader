Shader "Tower/Landing Trace"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+12" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Output { float4 pos:SV_POSITION; float3 uv:TEXCOORD0; float facing:TEXCOORD1; };

            Output Vert(float3 pos:POSITION, float4 uv:TEXCOORD0)
            {
                Output o;
                if (uv.w < 0)
                {
                    // Plumes follow the rotating planet, then expand in camera space.
                    float3 up = normalize(pos);
                    float seed = frac(dot(up,float3(8.37,13.13,19.67)));
                    float age = _Time.y - uv.z;
                    float t = frac(max(0,age)/(5.6+1.9*seed)) * 3.2;
                    float fade = smoothstep(0,.16,t) * (1-smoothstep(.32,1,t));
                    if (fade <= 0)
                    {
                        o.pos = float4(0,0,0,1);
                        o.uv = 0;
                        o.facing = 0;
                        return o;
                    }
                    float3 breeze = float3(.8,.28,-.56);
                    float3 wind = breeze - up * dot(up,breeze);
                    float3 drift = wind * (.089*t+.108*t*t)
                                 + cross(up,wind)*(.021*sin(5*t+seed*6)*t);
                    pos += (-uv.w) * (up*(.006+.15*t) + drift);
                    uv.w *= -(.013+.043*t);
                    uv.z = .57*fade;
                }
                o.pos = TransformObjectToHClip(pos);
                o.uv = uv.xyz;
                if (uv.w > 0)
                {
                    float size = uv.w * length(TransformObjectToWorldDir(float3(0,1,0), false));
                    float3 view = TransformWorldToView(TransformObjectToWorld(pos));
                    view.xy += uv.xy * size;
                    o.pos = mul(UNITY_MATRIX_P, float4(view,1));
                    o.uv.x -= 3;
                }
                float3 eye = TransformWorldToObject(GetCameraPositionWS());
                o.facing = dot(normalize(pos), normalize(eye - pos));
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                float x = i.uv.x;
                float y = abs(i.uv.y);
                if (x < -1.5)
                {
                    float2 p = float2(x + 3, i.uv.y);
                    // Overlap the lobes so the steam keeps a soft, irregular silhouette.
                    half d = min(length(p+.08), length(p-float2(.34,.14))*1.62);
                    d = min(d,length(p-float2(-.14,.38))*1.48);
                    d = min(d,length(p+float2(.35,.19))*1.54);
                    half shade = saturate(.62 + .39*p.y - .24*p.x - .26*d);
                    half alpha = (1-smoothstep(.67, 1, d)) * i.uv.z * smoothstep(.02,.22,i.facing);
                    return half4(lerp(half3(.58,.74,.82), half3(1,.98,.88), shade), alpha);
                }
                if (x > 5)
                {
                    half crest = 1 - smoothstep(.05,.38,abs(i.uv.y-.23));
                    half wash = 1 - smoothstep(.04,1,y);
                    return half4(lerp(half3(.12,.62,.69), half3(.84,1,.96), crest),
                        (.38*wash + .51*crest) * i.uv.z * smoothstep(.05,.28,i.facing));
                }
                if (x > 1.5)
                {
                    // A small four-point glint with a soft amber edge.
                    float2 p = float2(abs(x - 3), y);
                    float d = p.x + p.y + 2.6 * p.x * p.y;
                    half star = 1 - smoothstep(.46, 1.05, d);
                    half halo = 1 - smoothstep(.05, 1, length(p));
                    return half4(lerp(half3(1,.42,.035), half3(1.5,1.23,.65), star),
                        saturate(star + .52 * halo) * i.uv.z * smoothstep(.03,.21,i.facing));
                }
                float aa = clamp(fwidth(y), .06, .52);
                half tip = smoothstep(.0,.8,x);
                half fade = smoothstep(.0,.36,x) * (1-smoothstep(.86,1,x));
                half core = 1-smoothstep(.05,.18+aa+.18*tip,y);
                half glow = 1-smoothstep(.05,1,y);
                half strength = saturate(.85*core+.38*glow)*fade*i.uv.z*smoothstep(.04,.28,i.facing);
                return half4(lerp(half3(1,.36,.035), half3(1.35,.93,.42),core*tip),strength);
            }
            ENDHLSL
        }
    }
}
