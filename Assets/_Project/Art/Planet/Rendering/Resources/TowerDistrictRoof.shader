Shader "Tower/District Roof"
{
    Properties { _HarborShade ("Contact shade", 2D) = "black" {} }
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
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_HarborShade);
            SAMPLER(sampler_HarborShade);

            struct Input { float3 pos:POSITION; half4 color:COLOR; float4 data:TEXCOORD0; };
            struct Output { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 tint:COLOR; float4 data:TEXCOORD1; };

            Output Vert(Input v)
            {
                Output o;
                o.world = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(o.world);
                o.tint = v.color.rgb;
                o.data = v.data;
                return o;
            }

            float seam(float x, float width)
            {
                float d = fwidth(x);
                float aa = max(.002, d*.65);
                return (1-smoothstep(.24,.68,d)) * (1-smoothstep(width-aa,width+aa,abs(frac(x+.5)-.5)));
            }

            half4 Frag(Output i) : SV_Target
            {
                float3 v = normalize(GetCameraPositionWS()-i.world);
                float3 n = normalize(cross(ddx(i.world),ddy(i.world)));
                n *= dot(n,v)<0 ? -1 : 1;
                float3 up = normalize(i.world-TransformObjectToWorld(float3(0,0,0)));
                float3 sun = normalize(float3(-.43,.84,-.36));
                float ndl = dot(n,sun);
                float sky = saturate(dot(n,up));
                float warm = smoothstep(-.42,.78,ndl);
                float spec = saturate(dot(n,normalize(sun+v)));
                float rim = 1-saturate(dot(n,v));
                float2 p = i.data.xy;
                float h = i.data.w;
                int k = int(i.data.z+.5);
                half3 c = i.tint;
                // Local painted materials, filtered in screen space. Ground and
                // connector coordinates address the shared 3x3 contact atlas.
                if (k < 8)
                {
                    float occ = SAMPLE_TEXTURE2D(_HarborShade,sampler_HarborShade,p).a;
                    c *= 1-half3(.31,.29,.245)*occ*(1-smoothstep(1.3,3.4,h));
                    c *= lerp(.83,1,smoothstep(-3,.2,h));
                    if(k==0 && h<1.10 && c.r>c.b*1.20 && c.r>.72)
                    {
                        float2 brick=p*float2(55,92);
                        brick.x+=.5*floor(brick.y);
                        float mortar=max(seam(brick.x,.032),seam(brick.y,.046));
                        c*=1-.074*mortar;
                    }
                    if (k==5) c += .065*seam(dot(p,float2(37,83)),.05);
                    if (k==7) c += .24*pow(spec,17) + .085*rim;
                    if (k==6) c *= 1-.10*seam(p.x*52,.045);
                    if(k==0 && h>1.45 && c.g>c.b*1.36)
                        c *= 1-.08*seam(129*p.x + .14*sin(p.y*122),.13);
                }
                else
                {
                    c *= lerp(half3(.70,.71,.76),half3(1,1,1),smoothstep(.3,4.7,h));
                    if (k==9)
                    {
                        float2 roof = p;
                        if (h>16.9 && abs(p.x)>abs(p.y)) roof=p.yx;
                        float course=seam(roof.x*.53,.055);
                        c*=1-.125*course-.05*seam(roof.y*.45,.055);
                        c+=.075*seam(roof.x*.53+.13,.06)+.055*pow(spec,11);
                    }
                    if (k==10)
                    {
                        float gleam = smoothstep(.32,.40,frac(.042*p.x+.019*p.y+.59+.12*dot(n,v)));
                        c*=lerp(.77,1.04,smoothstep(2,13,h));
                        c+=half3(.18,.14,.12)*gleam+.20*pow(spec,18)+.13*rim*rim;
                    }
                    if (k==15) c*=.95+.08*sky;
                    if (k==11) c+=.24*pow(spec,16)+.055*rim;
                    if (k==12) c+=.09*pow(rim,2);
                    if (k==14) c+=.11*pow(spec,12)-.07*seam(.44*p.y,.042);
                }
                // The world-space key stays in place when the player spins the
                // planet. Sky fill is radial so far-side buildings remain legible.
                c *= lerp(half3(.76,.80,.92),half3(1.035,1.01,.95),warm)
                   * (.86+.16*sky);
                c += (1-sky)*half3(.025,.04,.064);
                c = lerp(c,half3(.15,.205,.26),smoothstep(.84,1,rim)*.40);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    c = SRGBToLinear(c);
                #endif
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
