Shader "Tower/Harbor Boat"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/Art/Planet/Rendering/ShaderLibrary/HarborLight.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Output { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half4 tint:COLOR; };
            Output Vert(float3 p:POSITION, half4 tint:COLOR)
            {
                Output o;
                float t = _Time.y;
                if (tint.a > .8)
                {
                    p.z *= 1 + .10*sin(t*3 + sign(p.x));
                    p.y = .006 - .43*p.z*p.z;
                }
                else if (tint.a > .1)
                    p.x += .05*abs(p.z-.004)*sin(t*3.2 + 45*p.y);
                o.world = TransformObjectToWorld(p);
                o.pos = TransformWorldToHClip(o.world);
                o.tint = tint;
                return o;
            }

            half4 Frag(Output i):SV_Target
            {
                float3 n = normalize(cross(ddx(i.world),ddy(i.world)));
                float3 sun = HarborKey(normalize(float3(-.43,.84,-.36)));
                // The double-sided cloth should catch light on the visible face.
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                n *= dot(n,view) < 0 ? -1 : 1;
                float d = dot(n,sun);
                half3 c = i.tint.rgb * (.91+.14*d);
                if (_TowerHarborLight.w > 0) c = HarborPaint(c,d,.7,0);
                // Linen transmits a little skylight; keep the wake subdued after dark.
                if (i.tint.a > .8) c = i.tint.rgb * (1-.32*_TowerHarborLight.z);
                else if (i.tint.a > .1)
                {
                    half light = .82 + .24*saturate(.5 + .5*d);
                    c = lerp(c,i.tint.rgb*light,.54);
                }
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    c = SRGBToLinear(c);
                #endif
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}