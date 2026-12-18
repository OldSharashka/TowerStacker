Shader "Tower/Building Score Uplight"
{
    Properties
    {
        [HideInInspector] _ScoreOutlineSelection("Selected Module Quadrants", Vector) = (0,0,0,0)
        [HideInInspector] _ScorePlanetRadius("Planet Radius", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Visible Building Bases"
            ZWrite Off
            ZTest Always
            Cull Off
            ColorMask R
            Blend One One
            BlendOp Max

            HLSLPROGRAM
            #pragma vertex MaskVertex
            #pragma fragment MaskFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _TowerHarborLight;
            float4 _ScoreOutlineSelection;
            float _ScorePlanetRadius;

            struct MeshInput
            {
                float3 positionOS : POSITION;
                float4 detail : TEXCOORD0;
                float2 moduleUV : TEXCOORD1;
            };

            struct MaskVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 moduleUV : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
            };

            MaskVaryings MaskVertex(MeshInput input)
            {
                MaskVaryings output;
                // Match the roof pass so hidden street lamps cannot cast a score mask.
                if (input.detail.z >= 16 && _TowerHarborLight.y + _TowerHarborLight.z == 0)
                    input.positionOS = 0;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.moduleUV = input.moduleUV;
                output.positionOS = input.positionOS;
                return output;
            }

            half4 MaskFragment(MaskVaryings input) : SV_Target
            {
                float selected = input.moduleUV.x < 0.5
                    ? (input.moduleUV.y < 0.5 ? _ScoreOutlineSelection.x : _ScoreOutlineSelection.y)
                    : (input.moduleUV.y < 0.5 ? _ScoreOutlineSelection.w : _ScoreOutlineSelection.z);
                clip(selected - 0.5);

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float meshDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                clip(sceneDepth + 0.04 - meshDepth);

                // A multiplicative lift keeps the painted roof and wall colours.
                float height = length(input.positionOS) / _ScorePlanetRadius - 1.0;
                return half4(smoothstep(-.015, .025, height), 0, 0, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "District light"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend DstColor One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment GlowFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 GlowFragment(Varyings input) : SV_Target
            {
                half source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord).r;
                return half4(half3(.18,.16,.13) * source, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Warm quay rim"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend One OneMinusSrcAlpha
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex HaloVertex
            #pragma fragment HaloFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _ScorePlanetRadius;

            struct HaloInput
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct HaloVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            HaloVaryings HaloVertex(HaloInput input)
            {
                HaloVaryings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.positionOS = input.positionOS;
                output.uv = input.uv;
                return output;
            }

            half4 HaloFragment(HaloVaryings input) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float meshDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                half depthFade = smoothstep(-.003, .024, sceneDepth - meshDepth);

                float3 cameraOS = TransformWorldToObject(GetCameraPositionWS());
                float3 radial = normalize(input.positionOS);
                half visible = smoothstep(0.02, 0.22, dot(radial, normalize(cameraOS)) -
                    _ScorePlanetRadius / max(length(cameraOS), 0.001));

                // Walk from the inner pavement over the lip and down the quay wall.
                float distanceToLip = abs(input.uv.y - .61);
                half band = 1 - smoothstep(0, .165, distanceToLip);
                half spread = 1 - smoothstep(0, .39, distanceToLip);
                half strength = (band * .34 + spread * .32) * visible * depthFade;
                return half4(half3(1,.58,.115) * strength, strength * .66);
            }
            ENDHLSL
        }
    }
}
