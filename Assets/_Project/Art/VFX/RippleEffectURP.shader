Shader "Hidden/Ripple Effect URP"
{
    Properties
    {
        _MainTex("Base", 2D) = "white" {}
        _GradTex("Gradient", 2D) = "white" {}
        _Reflection("Reflection Color", Color) = (0, 0, 0, 0)
        _Params1("Parameters 1", Vector) = (1, 1, 0.8, 0)
        _Params2("Parameters 2", Vector) = (1, 1, 1, 0)
        _Drop1("Drop 1", Vector) = (0, 0, 0, 0)
        _Drop2("Drop 2", Vector) = (0, 0, 0, 0)
        _Drop3("Drop 3", Vector) = (0, 0, 0, 0)
        _radius("radius", Vector) = (0.5, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "RippleEffect"
            
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;

            TEXTURE2D(_GradTex);
            SAMPLER(sampler_GradTex);

            half4 _Reflection;
            float4 _Params1;
            float4 _Params2;
            float4 _Drop1;
            float4 _Drop2;
            float4 _Drop3;
            float4 _radius;

            float wave(float2 offset, float time)
            {
                float phase = time - length(offset) * _Params1.z;
                return (SAMPLE_TEXTURE2D(_GradTex, sampler_GradTex, float2(saturate(phase), 0)).a - 0.5f) * 2;
            }

            float2 displacement(float2 position, float4 drop)
            {
                float2 offset = position - drop.xy;
                float dist = length(offset);
                UNITY_BRANCH
                if (drop.w <= 0 || dist >= _radius.x || drop.z < dist * _Params1.z)
                    return 0;

                float stepSize = .01f * saturate(_radius.x - dist);
                float w = wave(offset, drop.z);
                return float2(wave(offset + float2(stepSize, 0), drop.z) - w,
                              wave(offset + float2(0, stepSize), drop.z) - w) * drop.w;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * _Params1.xy;
                float2 dw = displacement(p, _Drop1) + displacement(p, _Drop2) + displacement(p, _Drop3);
                float2 duv = dw * _Params2.xy * .2f * _Params2.z;
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + duv);
                float reflection = saturate(pow(length(dw) * 3, 3)) * _Params2.w;
                return lerp(color, _Reflection, reflection);
            }
            ENDHLSL
        }
    }
    
    Fallback Off
}