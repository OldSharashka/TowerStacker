Shader "Tower/Coastal Impact"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+2" "RenderType"="Transparent" }
        Pass
        {
            ZTest Always
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Input
            {
                float3 pos : POSITION;
                float4 ribbon : TEXCOORD0;
            };

            struct Output
            {
                float4 pos : SV_POSITION;
                float4 ribbon : TEXCOORD0;
                float3 local : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            Output Vert(Input v)
            {
                Output o;
                VertexPositionInputs positions = GetVertexPositionInputs(v.pos);
                o.pos = positions.positionCS;
                o.local = v.pos;
                o.worldPos = positions.positionWS;
                o.screenPos = ComputeScreenPos(o.pos);
                o.ribbon = v.ribbon;
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                float2 screenUV = i.screenPos.xy / max(i.screenPos.w, 1e-5);
                float sceneRawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(sceneRawDepth, _ZBufferParams);
                float splashEyeDepth = -TransformWorldToView(i.worldPos).z;

                // The splash is drawn through opaque geometry, then softly faded
                // where the scene depth shows a quay or building in front of it.
                float depthSeparation = sceneEyeDepth - splashEyeDepth;
                float occlusionFade = smoothstep(-0.035, 0.095, depthSeparation);

                float3 viewDir = normalize(GetCameraPositionWS() - i.worldPos);
                float3 normal = normalize(i.worldPos - TransformObjectToWorld(float3(0,0,0)));
                float facing = saturate(dot(normal, viewDir));
                float faceFade = smoothstep(0.0, 0.10, facing);
                half foam = smoothstep(.49, .78, i.ribbon.x);
                half3 spray = lerp(half3(.22, .79, .86), half3(1, 1, .94), foam);
                half alpha = saturate(i.ribbon.y * faceFade * occlusionFade);
                return half4(spray, alpha);
            }
            ENDHLSL
        }
    }
}
