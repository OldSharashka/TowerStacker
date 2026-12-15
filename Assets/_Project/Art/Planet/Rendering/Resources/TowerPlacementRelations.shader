Shader "Tower/Placement Relations"
{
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

            CBUFFER_START(UnityPerMaterial)
                float4 _Edges;
                float4 _Corners;
                float _Motion;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(float3 pos : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(pos);
                o.uv = uv;
                return o;
            }

            float segment(float2 p, float2 a, float2 b)
            {
                float2 v = b - a;
                return length(p - a - v * saturate(dot(p-a,v) / dot(v,v)));
            }

            // The far-side pointer is a screen-facing quad, separate from the water patch.
            half4 directionBadge(float2 p)
            {
                p.y = abs(p.y);
                float d = min(segment(p, float2(.67,0), float2(.11,.52)),
                              segment(p, float2(.04,0), float2(-.52,.52)));
                float aa = max(fwidth(d), .03);
                float core = 1 - smoothstep(.115 - aa * .5, .115 + aa * .5, d);
                float ink = 1 - smoothstep(.21 - aa * .5, .21 + aa * .5, d);
                return half4(lerp(float3(.105,.038,.01),float3(1.4,.78,.08),core),ink);
            }

            float mark(float2 p, float mode, bool dotted, float size, out float pulse)
            {
                pulse = 0;
                if (mode == 0) return 2;
                float start = lerp(.63, .46, _Motion);
                float t = saturate((.98 - p.x) / (.98 - start));
                pulse = _Motion * pow(saturate(1 - abs(frac(_Time.y * 1.35 - t * .62) - .5) * 3), 2);
                if (dotted)
                {
                    float stepSize = (.92 - start) / 3;
                    float x = min(3, floor(max(0, (p.x - start) / stepSize) + .5));
                    return length(float2(p.x - start - x * stepSize,p.y)) - size * 1.13;
                }
                return segment(p,float2(start,0),float2(.99,0)) - size;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (i.uv.x > 2) return directionBadge(i.uv - float2(4, 0));
                float2 p = i.uv;
                float2 a = abs(p);
                float2 dp = fwidth(p);
                float pixel = clamp(max(dp.x,dp.y), .006, .028);
                float border = abs(max(a.x,a.y) - .944);
                float light = 0.5 + 0.5 * sin(_Time.y * 4);
                float rim = 1 - smoothstep(.010, .010 + pixel, border);
                float4 base = float4(.125, .66, 1, .14);
                base = lerp(base, float4(.58, .97, 1, .72 + light * .23), rim);

                float edgeMode = a.x > a.y ? (p.x < 0 ? _Edges.x : _Edges.y)
                                           : (p.y < 0 ? _Edges.z : _Edges.w);
                float cornerMode = p.y < 0 ? (p.x < 0 ? _Corners.x : _Corners.y)
                                           : (p.x < 0 ? _Corners.z : _Corners.w);
                float size = max(.025, pixel * 1.35);
                float e, c;
                float edge = mark(float2(max(a.x,a.y),min(a.x,a.y)), edgeMode, false, size, e);
                float corner = mark(float2((a.x+a.y)*.5,(a.x-a.y)*.7071), cornerMode, true, size, c);
                float d = min(edge,corner);
                float pulse = edge < corner ? e : c;
                float core = 1 - smoothstep(-pixel * .55, pixel * .55, d);
                float key = 1 - smoothstep(.008, .008 + pixel, d);
                float halo = 1 - smoothstep(.0, .079, d);
                base = lerp(base, float4(1, .43, .035, .68), halo * .50);
                base = lerp(base, float4(.23, .069, .009, .93), key);
                return lerp(base, float4(1 + .6*pulse, .61 + .53*pulse, .055 + .39*pulse, 1), core);
            }
            ENDHLSL
        }
    }
}
