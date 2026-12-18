Shader "Tower/Placement Relations"
{
    Properties { _Markers ("Harbor marks", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Markers);
            SAMPLER(sampler_Markers);
            CBUFFER_START(UnityPerMaterial)
                float _Motion;
                float _Age;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 uv : TEXCOORD0;
            };

            Varyings vert(float3 pos : POSITION, float3 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(pos);
                o.uv = uv;
                return o;
            }

            half4 harborMark(float3 uv)
            {
                // Top row: jetty and buoy. Bottom left: far-side direction.
                float2 tile = float2(uv.z > 1.5 && uv.z < 2.5, uv.z < 2.5);
                float2 p = uv.xy * 2 - 1;
                float age = _Age;
                half4 icon = SAMPLE_TEXTURE2D(_Markers, sampler_Markers, (tile + clamp(uv.xy, .02, .98)) * .5);
                if (uv.z < 2.5)
                {
                    float cycle = frac(age / 2.8);
                    float d = length(float2(p.x, p.y + .11 - .17 * cycle));
                    float aa = max(.015, fwidth(d));
                    half arc = (1 - smoothstep(.015, .024 + aa, abs(d - .48)))
                             * (1 - smoothstep(.19, .36, abs(p.x))) * step(p.y, -.32)
                             * sin(cycle * PI) * _Motion;
                    half glow = saturate(1 - length((p - float2(0,.17)) * float2(.94, 1.14)));
                    half halo = glow * glow * .55;
                    half overlay = max(arc, halo) * (1 - icon.a);
                    half3 tint = lerp(half3(1,.54,.09), half3(1,.94,.72), arc);
                    icon.rgb = (icon.rgb * icon.a + tint * overlay) / max(.001, icon.a + overlay);
                    icon.a += overlay;
                }
                icon.a *= lerp(1, smoothstep(0, .14, age), _Motion);
                return icon;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (i.uv.z > .5) return harborMark(i.uv);
                float2 p = i.uv.xy;
                float2 q = abs(p) - .84;
                float d = length(max(q,0)) + min(max(q.x,q.y),0) - .114;
                float aa = clamp(fwidth(d), .003, .06);
                half rim = 1 - smoothstep(.014 - .5 * aa, .014 + .5 * aa, abs(d));
                half shade = 1 - smoothstep(.012, .038 + aa, abs(d));
                half4 water = half4(lerp(half3(.031,.17,.30), half3(.084,.51,.46), saturate(.61 - .48 * p.y)), .79);
                // Cover the last-open-cell outline underneath the active preview.
                water.a = lerp(water.a, .97, smoothstep(-.35, -.15, d)) * (1 - smoothstep(.0, aa, d));
                water = lerp(water, half4(.018,.062,.095,.74), shade);
                return lerp(water, half4(1,.91,.64,.96), rim);
            }
            ENDHLSL
        }
    }
}
