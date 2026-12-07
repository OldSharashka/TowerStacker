Shader "Tower/Placement Face Glass"
{
    Properties
    {
        _GlassColor("Glass Color", Color) = (0.70, 0.74, 0.96, 0.115)
        _EdgeColor("Edge Glow", Color) = (0.65, 0.71, 0.92, 0.43)
        _RimColor("Rim Highlight", Color) = (0.92, 0.88, 1, 0.86)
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
                float _InnerGlowWidth;
                float _SurfaceRadius;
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

                float2 panel = input.panel;
                float edgeDistance = 1 - max(abs(panel.x), abs(panel.y));
                half bevel = 1 - smoothstep(0.004, 0.046, edgeDistance);
                half bevelLight = smoothstep(-0.62, 0.62, panel.y - panel.x * 0.45);
                // The falloff is measured from the panel perimeter, so it stays inside the glass.
                half inwardGlow = 1 - smoothstep(0, _InnerGlowWidth, edgeDistance);
                inwardGlow *= inwardGlow;
                half3 shade = lerp(_GlassColor.rgb, half3(0.90, 0.94, 1), reflection * 0.44 + fresnel * 0.10);
                half3 edgeShade = _EdgeColor.rgb * lerp(0.82, 1, bevelLight);
                half3 color = lerp(shade, _EdgeColor.rgb, inwardGlow * 0.82);
                half opacity = saturate(_GlassColor.a + reflection * 0.06 + fresnel * 0.06);
                opacity += (1 - opacity) * inwardGlow * _EdgeColor.a;
                color = lerp(color, edgeShade, bevel * 0.75);

                float feather = max(fwidth(edgeDistance) * 0.65, 0.002);
                half rim = 1 - smoothstep(0.016 - feather, 0.016 + feather, edgeDistance);
                half highlight = rim * _RimColor.a * lerp(0.42, 1, bevelLight);
                opacity += (1 - opacity) * highlight;
                return half4(lerp(color, _RimColor.rgb, highlight), opacity * visible);
            }
            ENDHLSL
        }
    }
}
