Shader "Tower/Placement Face Glow"
{
    Properties
    {
        [HDR] _GlowColor("Glow", Color) = (1, 0.52, 0.07, 1)
        _SurfaceRadius("Surface Radius", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                float _SurfaceRadius;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float edge : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionOS = input.positionOS.xyz;
                output.edge = input.uv.x;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // The ring stays readable over buildings. Suppress the far side analytically.
                float3 cameraOS = TransformWorldToObject(GetCameraPositionWS());
                float cameraDistance = max(length(cameraOS), 0.001);
                float facing = dot(normalize(input.positionOS), cameraOS / cameraDistance);
                half nearSide = smoothstep(0.0, 0.045, facing - _SurfaceRadius / cameraDistance);
                half distanceFromCenter = abs(input.edge * 2.0 - 1.0);
                half halo = 1.0 - smoothstep(0.0, 1.0, distanceFromCenter);
                half core = 1.0 - smoothstep(0.13, 0.31, distanceFromCenter);
                half pulse = 0.9 + 0.1 * sin(_Time.y * 3.4);
                half opacity = nearSide * saturate(halo * 0.48 * pulse + core * 0.78);
                half3 radiance = _GlowColor.rgb * (halo * 0.62 + core * 1.9) * pulse * nearSide;
                return half4(radiance, opacity);
            }
            ENDHLSL
        }
    }
}
