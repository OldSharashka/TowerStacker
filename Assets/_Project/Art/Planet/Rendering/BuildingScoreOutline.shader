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

            float4 _ScoreOutlineSelection;
            float _ScorePlanetRadius;

            struct MeshInput
            {
                float3 positionOS : POSITION;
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

                // Modules are curved in planet-local space. Radial height is their local upward direction.
                float height = length(input.positionOS) / _ScorePlanetRadius - 1.0;
                half aboveWater = smoothstep(-0.018, 0.018, height);
                half uplight = aboveWater * (1 - smoothstep(0.035, 0.16, height));
                return half4(uplight, 0, 0, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Warm Building Uplight"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment GlowFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _ScoreGlowScreen;

            half SampleBase(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).r;
            }

            half4 GlowFragment(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float2 size = _ScoreGlowScreen.xy;
                float2 center = _ScoreGlowScreen.zw;
                #if UNITY_UV_STARTS_AT_TOP
                    center.y = 1 - center.y;
                #endif

                // Sample back toward the planet so the soft light extends away from each visible base.
                float2 radial = (uv - center) * size;
                float pixelScale = max(0.6, size.y / 1080.0);
                float2 rise = radial / max(length(radial), size.y * 0.13) * pixelScale / size;
                float2 side = float2(-rise.y * size.y, rise.x * size.x) / size;

                half baseLight = SampleBase(uv);
                half nearGlow = SampleBase(uv - rise * 3) * 0.34;
                nearGlow += (SampleBase(uv - rise * 6 + side * 3) +
                    SampleBase(uv - rise * 6 - side * 3)) * 0.14;
                half farGlow = SampleBase(uv - rise * 11) * 0.16;
                farGlow += (SampleBase(uv - rise * 17 + side * 5) +
                    SampleBase(uv - rise * 17 - side * 5)) * 0.09;
                farGlow += SampleBase(uv - rise * 24) * 0.04;

                half opacity = saturate(baseLight * 0.65 + (nearGlow + farGlow) * (1 - baseLight) * 0.84);
                half3 gold = lerp(half3(1, 0.64, 0.07), half3(1, 0.81, 0.23), baseLight);
                return half4(gold * opacity, opacity);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Rising Building Halo"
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
                half depthFade = smoothstep(0, 0.35, sceneDepth - meshDepth);

                float3 cameraOS = TransformWorldToObject(GetCameraPositionWS());
                float3 radial = normalize(input.positionOS);
                half visible = smoothstep(0.02, 0.22, dot(radial, normalize(cameraOS)) -
                    _ScorePlanetRadius / max(length(cameraOS), 0.001));

                float rise = input.uv.y;
                half baseFade = smoothstep(0, 0.18, rise);
                half topFade = 1 - smoothstep(0.32, 0.91, rise);
                // Fade the sides seen edge-on instead of projecting a hard wedge into the sky.
                float3 area = cross(ddx(input.positionOS), ddy(input.positionOS));
                float3 normalOS = area * rsqrt(max(1e-24, dot(area, area)));
                half facing = abs(dot(normalOS, normalize(cameraOS - input.positionOS)));
                visible *= smoothstep(0.02, 0.38, facing);
                half shafts = 0.5 + 0.5 * cos(input.uv.x * 8 * TWO_PI);
                half strength = baseFade * topFade * lerp(0.16, 0.40, shafts * shafts) * visible * depthFade;
                half3 gold = lerp(half3(1, 0.64, 0.06), half3(1, 0.79, 0.22), rise);
                return half4(gold * strength, strength * 0.72);
            }
            ENDHLSL
        }
    }
}
