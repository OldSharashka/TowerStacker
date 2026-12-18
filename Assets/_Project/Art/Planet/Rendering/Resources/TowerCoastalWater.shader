Shader "Tower/Coastal Water"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/Art/Planet/Rendering/ShaderLibrary/HarborLight.hlsl"


            struct Input { float3 pos:POSITION; float4 ribbon:TEXCOORD0; float4 bank:TEXCOORD1; };
            struct Output { float4 pos:SV_POSITION; float4 ribbon:TEXCOORD0; float3 local:TEXCOORD1; float4 bank:TEXCOORD2; };
            Output Vert(Input v)
            {
                Output o;
                o.pos = TransformObjectToHClip(v.pos);
                o.ribbon = v.ribbon;
                o.local = v.pos;
                o.bank = v.bank;
                return o;
            }

            float hash31(float3 p)
            {
                p = frac(p * float3(.1031,.1030,.0973));
                p += dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }

            // Continuous planet-space noise keeps the surf attached through rotations and cube seams.
            float noise3(float3 p)
            {
                float3 b = floor(p);
                float3 f = frac(p);
                f = f*f*(3-2*f);
                float4 a = float4(hash31(b),hash31(b+float3(1,0,0)),
                                  hash31(b+float3(0,1,0)),hash31(b+float3(1,1,0)));
                b.z += 1;
                float4 c = float4(hash31(b),hash31(b+float3(1,0,0)),
                                  hash31(b+float3(0,1,0)),hash31(b+float3(1,1,0)));
                float4 v = lerp(a,c,f.z);
                float2 rows = lerp(v.xz,v.yw,f.x);
                return lerp(rows.x,rows.y,f.y);
            }

            half4 Frag(Output i) : SV_Target
            {
                float3 n = normalize(i.local);
                float3 viewDir = normalize(TransformWorldToObject(GetCameraPositionWS())-i.local);
                float facing = dot(n,viewDir);
                // Transient geometry uses UV0 for crest tint and opacity.
                if (i.bank.w > 1.5)
                {
                    // Keep a bright foam lip above a translucent blue-green sheet.
                    half foam = smoothstep(.49,.78,i.ribbon.x);
                    half3 spray = lerp(half3(.22,.79,.86),half3(1,1,.94),foam);
                    return half4(spray,i.ribbon.y*smoothstep(0,.10,facing));
                }
                // Joined sections share the centre and both edges.
                const float reach = .068; // CoastalWater.Reach
                float d = abs(i.ribbon.y)/reach;
                float aa = clamp(.55*fwidth(d),.012,.21);
                clip(min(facing,1-d));

                float t = _Time.y;
                float3 bankDir = normalize(i.local - i.bank.xyz*i.ribbon.y);
                float inlet = saturate(-i.bank.w);
                float headland = saturate(i.bank.w);
                float3 p = abs(n);
                float major = max(max(p.x,p.y),p.z);
                float3 cell = abs(frac((p/major+1)*1.5+.5)-.5);
                float corner = max(max(cell.x,cell.y),cell.z) * (major/1.5);
                float nearTurn = 1-smoothstep(.045,.091,corner-1.25*reach*d);
                inlet *= nearTurn;
                headland *= nearTurn;
                float3 foot = abs(bankDir);
                float axis = max(max(foot.x,foot.y),foot.z);
                float3 grid = abs(frac((foot/axis+1)*1.5+.5)-.5);
                float tipDist = max(max(grid.x,grid.y),grid.z)*(axis/1.5);

                // A warm meniscus fades through pale jade into the ocean.
                // The profile stays attached to the foundation at every angle.
                float pool = noise3(bankDir*7.2+2.4);
                // Broad, fixed variations in the shallows; the wall itself stays straight.
                // Use a separate field for the opening so its edge does not trace the shelf.
                float shoal = smoothstep(.30,.70,noise3(bankDir*6.4+11.8));
                float spread = 2*shoal-1;
                float pocket = inlet*(1-smoothstep(.025,.15,tipDist));
                float capeWeight = headland*(1-smoothstep(.018,.096,tipDist));
                float depth = .60+.155*spread+.055*(pool-.5)+.29*pocket+.10*capeWeight;
                float stretch = 1+.24*spread+.12*capeWeight+.21*pocket;
                float gapMask = smoothstep(.30,.63,pool+.14*sin(.75*t+dot(bankDir,float3(5,9,-4))));
                float glint = .018*sin(t*1.15+pool*5+dot(bankDir,float3(7,13,9)));
                // A shared phase in planet space carries the split across adjoining
                // modules. The two slow offsets keep successive passes distinct.
                float offset = dot(bankDir,float3(.61,.47,-.53));
                offset += .16*sin(dot(bankDir,float3(6,-4,5))+.68*t)
                        + .085*sin(dot(bankDir,float3(-7,8,4))-.43*t);
                float cycle = 3*frac(t/3+offset);
                // At an open tip the new strip meets the existing wash.
                float landing = smoothstep(0,1,min(i.ribbon.x,i.ribbon.z));
                float activeWash = lerp(1,smoothstep(.90,1.4,t-i.ribbon.w),landing)*(1-.85*inlet)*(1-pocket);
                float opening = smoothstep(.40,.84,cycle)*(1-smoothstep(1.52,2.20,cycle));
                float travel = smoothstep(.40,2.23,cycle);
                float split = activeWash*opening*gapMask;
                float center = (.108+travel*(.37+.09*pool))*(1+.21*spread+.34*(pool-.5));
                float halfGap = (.018+.078*travel)*opening*(.44+.74*gapMask);
                float gap = 1-smoothstep(halfGap-aa,halfGap+aa,abs(d-center));
                gap *= saturate(halfGap/aa)*split;

                // Stretch the light on the foundation side. Displace the outer
                // shelf instead of drawing a separate bright line over the sea.
                float push = travel*split;
                float edge = 1-smoothstep(.005,.148*stretch+aa+glint+.17*push,d);
                float shelf = 1-smoothstep(.05+.09*pocket,min(.98,depth+aa+.34*push),d);
                float age = t-i.ribbon.w;
                float arrival = saturate(age/.93);
                float settle = landing*(1-smoothstep(.0,1,arrival))*(1-smoothstep(.06,.36,abs(d-.75*arrival)));
                float flash = landing*smoothstep(0,.045,age) * (1-smoothstep(.055,.27,age));
                float light = saturate((.285+.115*pool+.069*spread+.105*pocket)*shelf+(.225+.10*pool+.04*spread)*edge+.22*settle*step(0,age)+.26*flash*shelf);
                float outer = smoothstep(center-aa,center+aa,d);
                light = (light+(.06+.14*outer)*split*shelf)*(1-.97*gap);
                half3 tint = lerp(half3(.22,.65,.59),half3(.98,.91,.72),edge);

                // A submerged skirt on the camera-facing side suggests the wall
                // continuing below the surface. Keep the outer edge soft.
                tint = lerp(tint,half3(.90,1,.96),.65*flash);
                float front = saturate(dot(viewDir,normalize(i.bank.xyz))*sign(i.ribbon.y));
                float shade = (.14+.39*front)*(1-smoothstep(.48+.12*front+.11*spread,.87+.095*spread,d));
                shade += .095*gap;
                float alpha = light+shade*(1-light);
                tint = lerp(half3(.008,.054,.12),tint,light/max(.001,alpha));
                // Keep the one-shot placement wave separate from the slower wash.
                float phase = saturate((t-i.ribbon.w-.035-.085*pool)/.81);
                float wave = .11+(.71+.15*pool)*phase*(1.75-.75*phase);
                float width = lerp(.106,.012,phase)*lerp(.35,1,landing);
                float ring = 1-smoothstep(width-aa,width+aa,abs(d-wave));
                ring *= smoothstep(0,.09,phase)*(1-smoothstep(.30,1,phase))*(1-.74*inlet);
                ring *= landing*saturate(width/aa)*(.35+.39*pool);
                alpha = ring+alpha*(1-ring);
                tint = lerp(tint,half3(.84,.98,.86),ring/max(.001,alpha));
                alpha *= smoothstep(0,.14,facing)*(1-smoothstep(.92,1,d));
                tint *= 1 + half3(.035,.19,.20)*_TowerHarborLight.x
                          + half3(.09,-.16,-.33)*_TowerHarborLight.y
                          - half3(.78,.49,.30)*_TowerHarborLight.z;
                return half4(tint,alpha);
            }
            ENDHLSL
        }
    }
}
