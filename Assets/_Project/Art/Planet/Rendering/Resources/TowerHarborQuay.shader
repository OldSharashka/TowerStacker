Shader "Tower/Harbor Quay"
{
    Properties { _PlanetRadius ("Radius", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _PlanetRadius;
            CBUFFER_END
            struct Out { float4 pos:SV_POSITION; float3 p:TEXCOORD0; };
            Out Vert(float3 p:POSITION)
            {
                Out o;
                o.pos = TransformObjectToHClip(p);
                o.p = p / _PlanetRadius;
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                float r = length(i.p);
                float3 d = i.p/r;
                float3 a = abs(d);
                float3 p = d / max(a.x,max(a.y,a.z));
                float aa = max(.0001, fwidth(r));
                float cap = smoothstep(1.077-aa,1.077+aa,r);
                float wet = smoothstep(.996,1.074,r);
                half3 rock = lerp(half3(.195,.34,.42),half3(.516,.595,.633),wet);
                rock = lerp(rock,half3(.86,.779,.647),cap);
                float row = (r-1.016)*32;
                float brick = dot(p,float3(1,1,1))*10 + .5*floor(row);
                float mortar = smoothstep(.36,.49,abs(frac(row)-.5))*(1-saturate(aa*32));
                float joint = smoothstep(.416,.5,abs(frac(brick)-.5))*(1-saturate(fwidth(brick)));
                rock *= 1-.13*max(mortar,joint);
                rock *= .9+.12*dot(TransformObjectToWorldDir(d),float3(-.43,.84,-.36));
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    rock = SRGBToLinear(rock);
                #endif
                return half4(rock,1);
            }
            ENDHLSL
        }
    }
}
