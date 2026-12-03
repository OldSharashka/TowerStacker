Shader "Tower/Placement Cell Highlight"
{
    Properties
    {
        _BaseColor("Highlight", Color) = (0.55, 0.92, 0.95, 1)
        _Opacity("Opacity", Range(0, 1)) = 0.29
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 surfaceOS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings result;
                result.surfaceOS = input.positionOS.xyz;
                // Clear the wave displacement and the chord error of the picking mesh.
                result.positionCS = TransformObjectToHClip(result.surfaceOS * 1.025);
                return result;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 cameraOS = TransformWorldToObject(GetCameraPositionWS());
                float distance = max(length(cameraOS), 0.001);
                float facing = (dot(normalize(input.surfaceOS), cameraOS) - length(input.surfaceOS)) / distance;
                half visible = smoothstep(0.0, 0.04, facing);
                return half4(_BaseColor.rgb, _Opacity * _BaseColor.a * visible);
            }
            ENDHLSL
        }
    }
}
