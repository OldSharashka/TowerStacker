Shader "Tower/Placement Face Glass"
{
    Properties
    {
        _GlassColor("Glass Color", Color) = (0.59, 0.314, 0.97, 0.42)
        _EdgeColor("Edge Glow", Color) = (0.74, 0.52, 1, 0.78)
        _RimColor("Rim Highlight", Color) = (0.935, 0.85, 1, 0.96)
        _GridColor("Cell Dividers", Color) = (0.77, 0.93, 1, 0.46)
        _InnerGlowWidth("Inner Glow Width", Range(0.05, 0.6)) = 0.25
        _SurfaceRadius("Surface Radius", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+2" "RenderType"="Transparent" }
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

            CBUFFER_START(UnityPerMaterial)
                half4 _GlassColor;
                half4 _EdgeColor;
                half4 _RimColor;
                half4 _GridColor;
                float _InnerGlowWidth;
                float _SurfaceRadius;
                float4 _OpenRows;
                float4 _FaceCue;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 panel : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float2 panel : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.positionOS = input.positionOS;
                output.panel = input.panel;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 cameraOS = TransformWorldToObject(GetCameraPositionWS());
                float3 normalOS = normalize(input.positionOS);
                float3 viewOS = normalize(cameraOS - input.positionOS);
                half facing = saturate(dot(normalOS, viewOS));
                half visible = smoothstep(0, 0.04, dot(normalOS, normalize(cameraOS)) -
                    _SurfaceRadius / max(length(cameraOS), 0.001));

                float2 reflected = reflect(-viewOS, normalOS).xy;
                float band = abs(reflected.y + reflected.x * 0.48 - 0.38);
                half reflection = (1 - smoothstep(0.04, 0.24, band)) *
                    smoothstep(-0.88, -0.2, reflected.x) * (1 - smoothstep(0.55, 0.95, reflected.x));
                half fresnel = (1 - facing) * (1 - facing);

                float now = _Time.y;
                half fadeIn = smoothstep(0, 0.28, now - _FaceCue.x);
                half fadeOut = _FaceCue.z < 0 ? 1 : 1 - smoothstep(0, 0.18, now - _FaceCue.z);
                float elapsed = now - _FaceCue.y;
                half arrival = _FaceCue.y < 0 ? 0 : 1 - smoothstep(0, 0.48, elapsed);
                half breath = 0.5 - 0.5 * cos(elapsed * 2.0943951);
                half emphasis = saturate(0.16 * breath + 0.84 * arrival + 0.44 * _FaceCue.w);

                // Derive cell coordinates from the cube projection, not the inset bevel UV.
                float2 local = input.positionOS.xy / input.positionOS.z;
                float2 grid = (local * float2(1,-1) + 1) * 1.5;
                float2 index = floor(grid);
                float row = index.y < 1 ? _OpenRows.x : (index.y < 2 ? _OpenRows.y : _OpenRows.z);
                half open = fmod(floor(row * exp2(-index.x)), 2);
                half late = saturate((4 - _OpenRows.w) / 3);
                float2 cell = abs(frac(grid) - 0.5) * 2;
                // Rounded, inset markers remain visible between tall buildings.
                float inset = lerp(0.12, 0.265, late);
                float2 q = cell - (1 - inset - 0.14);
                float sd = length(max(q,0)) + min(max(q.x,q.y),0) - 0.14;
                float feather = max(fwidth(sd) * 0.65, 0.002);
                half ring = 1 - smoothstep(0.009 + 0.018 * late, 0.009 + 0.018 * late + feather, abs(sd));
                half halo = 1 - smoothstep(0, 0.16, abs(sd));
                half strength = saturate(0.09 + 0.06 * (9 - _OpenRows.w) + late * 0.76 + emphasis * 0.22);
                half marker = step(_OpenRows.w, 3.0) * open * strength * (ring * 0.85 + halo * 0.32);

                float edgeDistance = 1 - max(abs(input.panel.x), abs(input.panel.y));
                half inwardGlow = 1 - smoothstep(0, _InnerGlowWidth, edgeDistance);
                inwardGlow *= inwardGlow;
                float edgeAA = max(fwidth(edgeDistance) * 0.65, 0.002);
                half rim = 1 - smoothstep(0.032 - edgeAA, 0.032 + edgeAA, edgeDistance);
                half3 color = lerp(_GlassColor.rgb, half3(0.90, 0.94, 1), reflection * 0.23 + fresnel * 0.06);
                // Preserve the water texture while separating late-game cells from cyan shallows.
                color = lerp(color, _EdgeColor.rgb, open * late * 0.24);
                half opacity = _GlassColor.a + reflection * 0.04 + fresnel * 0.04 + open * late * 0.08;
                half glow = inwardGlow * _EdgeColor.a * (0.9 + emphasis * 0.44);
                color = lerp(color, _EdgeColor.rgb, glow);
                opacity += (1 - opacity) * glow;
                // Only the four interior dividers. Measure distance in screen pixels
                // before compositing the rim, so the frame and last-cell markers stay dominant.
                float2 dx = ddx(grid);
                float2 dy = ddy(grid);
                float2 perPixel = max(sqrt(dx * dx + dy * dy), 1e-5);
                float2 distancePx = abs(abs(grid - 1.5) - 0.5) / perPixel;
                half divider = 1 - smoothstep(0.15, 1.22, min(distancePx.x, distancePx.y));
                half ink = divider * _GridColor.a * (1 + 0.38 * _FaceCue.w) * (1 - 0.25 * late);
                color = lerp(color, _GridColor.rgb, ink);
                opacity += (1 - opacity) * ink;

                half stroke = saturate(max(rim * _RimColor.a, marker));
                color = lerp(color, _RimColor.rgb * (1 + emphasis * 0.6), stroke);
                opacity += (1 - opacity) * stroke;
                return half4(color, saturate(opacity) * visible * fadeIn * fadeOut);
            }
            ENDHLSL
        }
    }
}
