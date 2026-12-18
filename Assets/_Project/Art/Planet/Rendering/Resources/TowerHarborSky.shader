Shader "Tower/Harbor Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "../ShaderLibrary/HarborLight.hlsl"

            struct Output { float4 position : SV_POSITION; float4 screen : TEXCOORD0; };
            Output Vert(float3 p : POSITION)
            {
                Output o;
                o.position = TransformObjectToHClip(p);
                o.screen = ComputeScreenPos(o.position);
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 q = floor(p);
                float2 t = frac(p);
                t = t*t*(3-2*t);
                return lerp(lerp(Hash(q),Hash(q+float2(1,0)),t.x),
                            lerp(Hash(q+float2(0,1)),Hash(q+1),t.x),t.y);
            }

            // Sparse points with a few four-point stars. Sizes are relative to the viewport.
            float Stars(float2 p)
            {
                float2 q = p*11.5;
                float2 tile = floor(q);
                float seed = Hash(tile);
                float2 offset = float2(Hash(tile+16),Hash(tile-35))*.72+.14;
                float2 d = abs(frac(q)-offset)*85;
                float r = length(d);
                float dotLight = 1-smoothstep(.18, .75+seed*1.15, r);
                float rays = saturate(1-min(d.x,d.y)*1.8) * saturate(1-r/5.0);
                float glint = (rays + .20*saturate(1-r/6.0))*smoothstep(.91,.98,seed);
                return (dotLight*.72+glint)*smoothstep(.26,.84,seed);
            }

            half4 Frag(Output i) : SV_Target
            {
                float2 uv = i.screen.xy/i.screen.w;
                float2 p = (uv-.5)*float2(_ScreenParams.x/_ScreenParams.y,1);
                half3 w = _TowerHarborLight.xyz;
                float y = uv.y + .055*p.x;
                half3 zenith = half3(.30,.64,.84)*w.x + half3(.31,.28,.56)*w.y + half3(.055,.088,.224)*w.z;
                half3 mid = half3(.73,.81,.87)*w.x + half3(.88,.50,.52)*w.y + half3(.15,.19,.40)*w.z;
                half3 low = half3(.98,.79,.79)*w.x + half3(.98,.69,.44)*w.y + half3(.31,.31,.54)*w.z;
                half3 sky = lerp(low,mid,smoothstep(-.08,.45,y));
                sky = lerp(sky,zenith,smoothstep(.34,1.03,y));

                float2 cloud = float2(p.x*3.1, 12*y + .55*sin(4*p.x));
                float mist = .68*Noise(cloud)+.32*Noise(2.9*cloud+19);
                float belt = 1-smoothstep(.04,.46,abs(y-.39));
                float edge = smoothstep(.53,.59,mist)*.54+smoothstep(.66,.70,mist)*.46;
                sky += (edge*.11 + (mist-.5)*.13)*belt*
                       (half3(.69,.65,.61)*w.x + half3(1,.70,.43)*w.y + half3(.24,.30,.79)*w.z);
                float2 delta = p-float2(-.65,.20*w.x-.035*w.y);
                float halo = exp2(-4*dot(delta,delta));
                sky += halo*(half3(.118,.071,.036)*w.x + half3(.36,.25,.065)*w.y);
                float2 moon = p-float2(min(.63, .405 * _ScreenParams.x / _ScreenParams.y),.217);
                float moonDist = length(moon);
                float crescent = (1-smoothstep(.031,.033,moonDist)) *
                                 smoothstep(.029,.031,length(moon-float2(.013,.011)));
                sky += w.z * (half3(.13,.17,.27)*exp2(-95*moonDist*moonDist) +
                              half3(.85,.79,.62)*crescent);
                float stars = Stars(p+2.6);
                sky += half3(.88,.91,1)*stars*(.09*w.x+.29*w.y+.92*w.z)*smoothstep(.04,.16,moonDist);
                sky -= .06*saturate(dot(p,p));
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    sky = SRGBToLinear(max(sky,0));
                #endif
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
