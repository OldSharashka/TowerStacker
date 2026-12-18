Shader "Tower/District Roof"
{
    Properties
    {
        _HarborShade ("Contact shade", 2D) = "black" {}
        [HideInInspector] _HeightChange ("Relative module height change", Float) = 0
        [HideInInspector] _DistrictAccent ("Radius, elapsed seconds, second workshop lift, kind", Vector) = (0,0,0,0)
        [HideInInspector] _Finale ("Result window lights", Float) = 0
        [HideInInspector] _Landing ("District lift and score pulse", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/Art/Planet/Rendering/ShaderLibrary/HarborLight.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_HarborShade);
            SAMPLER(sampler_HarborShade);
            #include "TowerDeckMotion.hlsl"
            float _TowerStillHarbor;
            CBUFFER_START(UnityPerMaterial)
                float4 _DeckLower, _DeckUpper, _DeckCorners;
                float _Finale;
                float4 _Landing;
                float4 _DistrictAccent;
                float _HeightChange;
            CBUFFER_END

            struct Input { float3 pos:POSITION; half4 color:COLOR; float4 data:TEXCOORD0; float4 action:TEXCOORD2; };
            struct Output { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 tint:COLOR; float4 data:TEXCOORD1; half4 action:TEXCOORD2; };

            Output Vert(Input v)
            {
                Output o;
                // ActionTag matches DistrictRoofs. All distances are in planet radii.
                float3 offset = _Landing.xyz * step(7.5, v.data.z);
                float radius = _DistrictAccent.x;
                float time = _DistrictAccent.y;
                int role = (int)(v.action.w + .5);
                float3 axis = v.action.xyz;
                float phase = v.color.a;
                float moduleSeed = frac(dot(axis,float3(17.23,21.81,13.65)));
                o.action = half4(phase, role, 0, moduleSeed);
                if (radius > 0)
                {
                    if (role == 1)
                        offset = axis * (_DistrictAccent.z * radius);
                    if (role == 2 || role == 3 || role == 9)
                    {
                        // The whole street is present at release. Let the outer
                        // shops finish unfolding in order after impact.
                        float delay = role != 2 ? .33 : (phase < .55 ? .14 : .23);
                        float size = lerp(.86, 1, smoothstep(delay, delay+.23, time));
                        offset -= (v.pos - axis * (1.11 * radius)) * (1-size);
                        if (role == 9)
                        {
                            // Canvas starts rolled along the central bar. Leave both posts in place.
                            float open = smoothstep(.57 + .065*phase, .86 + .065*phase, time);
                            offset += v.data.xyw * radius * (1-open) * size * .94;
                        }
                    }
                    if (role == 4)
                    {
                        float t = saturate((time - .38 - phase*.32)/.42);
                        float growth = smoothstep(0,.75,t) + .12*16*t*t*(1-t)*(1-t);
                        offset = (v.pos - axis*(1.11*radius)) * (growth-1);
                    }
                    if (role == 5)
                    {
                        // The buried shoot rises through the bed first, then opens
                        // sideways. Travel is zero at the edge of a joined field.
                        float t = saturate((time - .16 - .48*phase)/.39);
                        float3 up = normalize(v.pos);
                        float3 rise = up * dot(axis, up);
                        float3 spread = axis - rise;
                        offset = radius * (rise * (smoothstep(0,.87,t)-1)
                                         + spread * (smoothstep(.24,1,t)-1));
                    }
                    if (_DeckLower.w != 0)
                    {
                        if (v.data.z > 7.5)
                        {
                            float weight = DeckWeight(axis, _DeckLower.xyz, _DeckUpper.xyz, _DeckCorners);
                            float height = dot(v.pos + offset, axis) - 1.11 * radius;
                            offset += axis * (height * _HeightChange + radius * _DeckUpper.w * _DeckLower.w * weight);
                        }
                        else offset += DeckTravel(v.pos, radius, _DeckLower, _DeckUpper, _DeckCorners);
                    }
                }
                // Stay in planet space. Wind travels across plots, but never
                // displaces the roots or the common lip of a joined field.
                float idle = radius > 0 ? smoothstep(.96,1.2,time) : 1;
                if (_TowerStillHarbor < .5 && (role == 5 || role == 4))
                {
                    float3 radial = normalize(v.pos);
                    float3 breeze = float3(.8,.28,-.56);
                    float3 tangent = breeze - radial * dot(radial,breeze);
                    float u = dot(radial,breeze);
                    float wave = sin(16*u - _Time.y*2.32) + .35*sin(29*u - _Time.y*3.8);
                    float tip = role == 5 ? smoothstep(1.2,3.25,v.data.w) * saturate(length(axis)*95)
                                          : smoothstep(0,10,v.data.w);
                    offset += tangent * (idle * tip * wave * length(v.pos) * (role == 5 ? .0055 : .009));
                    if (role == 5) o.action.z = idle * tip * wave;
                }
                if (_TowerStillHarbor < .5 && role == 11)
                {
                    // Stationary hoist, increasing travel towards the fly. Same wind as the orchard.
                    float3 side = cross(axis, float3(.8,.28,-.56));
                    float wave = sin(7*phase - 4.8*_Time.y + 12*moduleSeed);
                    float flutter = sin(12*phase - 7*_Time.y + 17*moduleSeed);
                    offset += length(v.pos)*phase*(side*(.014*wave + .004*flutter) + axis*.004*flutter);
                }
                if (role == 2 || role == 8 || role == 6)
                {
                    // A stable per-building phase survives rotations and neighbour updates.
                    float seed = moduleSeed;
                    float cycle = frac(_Time.y / (7.5+seed*4) + seed);
                    o.action.z = idle * smoothstep(.04,.13,cycle) * (1-smoothstep(.23,.36,cycle));
                    if (_Finale > 0 && role != 6 && _TowerHarborLight.y + _TowerHarborLight.z == 0)
                    {
                        float lit = smoothstep(0, .32, _Finale - .95 * seed);
                        o.action.z = max(o.action.z, 1.85 * lit * (1 - smoothstep(1.55, 2.6, _Finale)));
                    }
                }
                // The optional fixtures do not alter the original daytime silhouette.
                float3 local = v.pos + offset;
                if (v.data.z >= 16 && _TowerHarborLight.y + _TowerHarborLight.z == 0)
                    local = 0;
                o.world = TransformObjectToWorld(local);
                o.pos = TransformWorldToHClip(o.world);
                o.tint = v.color.rgb;
                o.data = v.data;
                if (role == 9) o.data.w = 7.55;
                return o;
            }

            float seam(float x, float width)
            {
                float d = fwidth(x);
                float aa = max(.002, d*.65);
                return (1-smoothstep(.24,.68,d)) * (1-smoothstep(width-aa,width+aa,abs(frac(x+.5)-.5)));
            }

            // A district's light order lives in module space. Rotating the
            // planet, rebuilding a seam or returning from preview cannot reseed it.
            float HarborLamp(float order, float dusk, float night)
            {
                float early = 1 - smoothstep(.37,.44,order);
                float late = 1 - smoothstep(.81,.90,order);
                float variation = .86 + .14*frac(order*4.73);
                // Share the same order as the static lamps. Early windows stay on while
                // the next group turns on, and the exact 7A.2 endpoint values survive.
                float duskTime = smoothstep(.08 + .72*order, .60 + .72*order,
                                            _TowerHarborLight.y + _TowerHarborLight.z);
                float nightTime = smoothstep(.03 + .54*order, .45 + .54*order, _TowerHarborLight.z);
                float ordinary = variation * lerp(dusk * early * duskTime, night * late, nightTime);
                float finish = smoothstep(0,.31,_Finale - .96*order) * (1-smoothstep(1.55,2.6,_Finale));
                return lerp(ordinary, 1, finish * saturate(_TowerHarborLight.y + _TowerHarborLight.z));
            }

            float PaneOrder(float seed, float2 p, float h, bool tower)
            {
                // Index the rows of shop windows separately from the upper floors.
                float storey = step(6.8,h) + step(12.95,h);
                float along = abs(p.x) > abs(p.y) ? p.y : p.x;
                float bay = tower && storey > 1 ? floor(along*.25) : sign(along)*step(2.30,abs(along));
                return frac(seed + .347*bay + .27*storey);
            }

            half3 HarborFixtures(half3 c, int k, int role, float2 p, float h, float seed,
                                float phase, float power, float sky)
            {
                if (k >= 16 && k <= 18)
                {
                    half3 bulb = k == 17 ? half3(1.30,1.34,.81) :
                        (k == 18 ? half3(1.67,.75,.27) : half3(1.65,1.22,.65));
                    float cap = smoothstep(.94,.99,sky);
                    return lerp(half3(.54,.46,.32),bulb,power*HarborLamp(phase,.58,.83)) * (.78+.22*cap);
                }
                if (role == 6 && k == 10)
                {
                    // Four glass bays with grow lights down either side of the ridge.
                    // The ivory ribs are separate, opaque parts of the kit.
                    float bay = clamp(floor((p.y+15.5)/7.75),0,3);
                    float open = HarborLamp(frac(seed + bay*.384),.43,.69)*power;
                    float2 q = float2(abs(p.x)-4.6, p.y-(bay-1.5)*7.75);
                    float strip = 1-smoothstep(.6,3.65,abs(q.x));
                    float glow = saturate(1-dot(q*q,float2(.029,.044)));
                    half3 interior = lerp(half3(.51,.90,.52),half3(1.13,1.22,.73),
                                          .22 + .36*glow + .34*strip);
                    c = lerp(c,interior,open);
                }
                if (role <= 1)
                {
                    // Three skylights follow the barrel vaults. The brass vent
                    // dividers and seams between panes stay dark.
                    if (k == 14 || (k == 11 && h > 13.4 && h < 14.1))
                    {
                        float row = clamp(round(p.x*.1),-1,1);
                        float2 q = float2(p.x-10*row,p.y);
                        float lit = power * HarborLamp(frac(seed+.327*row),.47,.78);
                        float band = 1-smoothstep(.88,1.34,abs(q.x));
                        float end = 1-smoothstep(5.26,5.88,abs(q.y));
                        float mullion = smoothstep(.12,.46,abs(abs(q.y)-1.95));
                        float pane = band*end*mullion*smoothstep(.66,.86,sky);
                        float bounce = saturate(1-dot(q*q,float2(.052,.016)));
                        c += half3(.40,.17,.035)*bounce*lit;
                        c = lerp(c,half3(1.34,.87,.37),pane*lit);
                    }
                    if (k == 12)
                    {
                        float row = abs(p.x)>13.9 ? round(p.y/7) : round(p.x*.1);
                        c = lerp(c,half3(1.23,.77,.39),power*HarborLamp(frac(seed+.327*row),.48,.76));
                    }
                    if (k == 11 && h > 21.8)
                    {
                        // Opposite red safety lights around the lip, leaving the flue dark.
                        float radius = length(p);
                        float tip = smoothstep(2.36,2.77,radius) * (1-smoothstep(.56,1.21,abs(p.x)));
                        float lit = power * HarborLamp(seed*.8,.59,.93);
                        c = lerp(c,half3(1.75,.30,.12),tip*lit);
                    }
                }
                if (k == 4)
                    c = lerp(c,half3(1.58,1.08,.42),power*HarborLamp(phase,.47,.82));
                if (role == 10 && k == 11 && h >= 12.65 && length(p)<1.92)
                    c = lerp(c,half3(1.46,.88,.33),power*HarborLamp(seed,.39,.66));
                return c;
            }

            half4 Frag(Output i) : SV_Target
            {
                float3 v = normalize(GetCameraPositionWS()-i.world);
                float3 n = normalize(cross(ddx(i.world),ddy(i.world)));
                n *= dot(n,v)<0 ? -1 : 1;
                float3 up = normalize(i.world-TransformObjectToWorld(float3(0,0,0)));
                float3 sun = HarborKey(normalize(float3(-.43,.84,-.36)));
                float ndl = dot(n,sun);
                float sky = saturate(dot(n,up));
                float warm = smoothstep(-.42,.78,ndl);
                float spec = saturate(dot(n,normalize(sun+v)));
                float rim = 1-saturate(dot(n,v));
                float2 p = i.data.xy;
                float h = i.data.w;
                int k = int(i.data.z+.5);
                half3 c = i.tint;
                half3 poolData = 0;
                // Local painted materials, filtered in screen space. Ground and
                // connector coordinates address the shared 3x6 contact atlas.
                if (k < 8)
                {
                    half4 atlas = SAMPLE_TEXTURE2D(_HarborShade,sampler_HarborShade,p);
                    float occ = atlas.a;
                    poolData = atlas.rgb;
                    if (_TowerHarborLight.x > 0)
                    {
                        // Project the upper-left key into the rotated atlas tile. Derivatives
                        // of world position keep the cast direction stable on screen flips.
                        float2 axis = float2(dot(ddx(i.world),sun), dot(ddy(i.world),sun));
                        float2 toward = (ddx(p)*axis.x + ddy(p)*axis.y) * float2(384,768);
                        float2 shift = toward * rsqrt(max(1e-16,dot(toward,toward))) * float2(7.2/384,7.2/768);
                        float a = SAMPLE_TEXTURE2D(_HarborShade,sampler_HarborShade,p-.46*shift).a;
                        float b = SAMPLE_TEXTURE2D(_HarborShade,sampler_HarborShade,p-shift).a;
                        float cast = (.59*a + .41*b) * smoothstep(-.48,.30,dot(up,sun));
                        occ = max(occ, _TowerHarborLight.x * cast);
                    }
                    if (_TowerHarborLight.y > 0)
                    {
                        // Stretch the contact shadow away from the low western key.
                        // Project screen-left into this lot and stay inside the padded atlas tile.
                        float2 toward = ddx(p) * float2(384,768);
                        toward *= rsqrt(max(1e-8,dot(toward,toward)));
                        float2 shift = toward * float2(10.5/384,10.5/768);
                        float distant = SAMPLE_TEXTURE2D(_HarborShade,sampler_HarborShade,p-shift).a;
                        float nearShade = SAMPLE_TEXTURE2D(_HarborShade,sampler_HarborShade,p-.43*shift).a;
                        occ = max(occ, _TowerHarborLight.y * max(.84*nearShade,.53*distant));
                    }
                    // Keep the original paving and field scale on both layout pages.
                    p.y = frac(p.y * 2);
                    occ *= 1 - .58 * smoothstep(0,.075,length(_Landing.xyz));
                    // Fade the contact atlas in with the bodies that cast it.
                    if (_DistrictAccent.x > 0)
                    {
                        float end = _DistrictAccent.w == 2 ? .86 : (_DistrictAccent.w == 3 ? .58 : .36);
                        occ *= smoothstep(.18,end,_DistrictAccent.y);
                    }
                    c *= 1-(half3(.31,.29,.245)+_TowerHarborLight.x*half3(.15,.105,.025))*occ*(1-smoothstep(1.3,3.4,h));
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
                        half3 shine = half3(.18,.14,.12)*gleam+.20*pow(spec,18)+.13*rim*rim;
                        c = lerp(c+shine, c*half3(.78,.88,.94)+half3(.055,.074,.08)*gleam, _TowerHarborLight.x);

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
                half3 mood = _TowerHarborLight.xyz;
                if (_TowerHarborLight.w > 0)
                    c = HarborPaint(c, ndl, dot(sun,up), rim);
                if (mood.x > 0)
                {
                    // Short, sharp metal gleam and a broader, cooler reflection in glass.
                    float glint = pow(spec,32);
                    if (k == 10) c += mood.x * half3(.13,.19,.21) * (glint+.28*rim);
                    if (k == 11 || k == 7 || k == 4) c += mood.x * half3(.24,.19,.12) * glint;
                    if (k == 9) c *= 1 - mood.x * half3(.048,.072,.064) * warm;
                    // Compress only bright diffuse colours, before placement cues and window lights.
                    half3 excess = max(c - .80, 0);
                    c -= mood.x * (excess - excess / (1 + 4.5*excess));
                }
                int role = (int)(i.action.y + .5);
                float age = _DistrictAccent.y;
                float delay = .13 + .26 * (k >= 16 || k == 4 ? i.action.x : i.action.w);
                float power = _DistrictAccent.x > 0 ? smoothstep(delay,delay+.31,age) : 1;
                bool evening = mood.y + mood.z > 0;
                float seed = i.action.w;
                if (evening)
                {
                    c = HarborFixtures(c,k,role,p,h,seed,i.action.x,power,sky);
                    if (k < 8)
                    {
                        half3 spill = lerp(half3(.64,.30,.075),half3(.47,.48,.15),poolData.b);
                        float pool = poolData.r * power * HarborLamp(poolData.g,.46,.82);
                        c += spill * pool * (1-smoothstep(1,4.2,h));
                    }
                }
                if (role == 2 || role == 8)
                {
                    // Keep the facade lamps. A lantern and inset roof windows
                    // carry the same warm light when the player looks straight down.
                    bool tower = role == 8;
                    float t = age - (tower ? .32 : .43 + .31*i.action.x);
                    float pulse = smoothstep(0,.13,t)*(1-smoothstep(.24,.45,t));
                    float light = pulse + .43*i.action.z;
                    if (evening)
                    {
                        float order = tower ? seed*.62 : seed;
                        if (k == 12) order = PaneOrder(seed,p,h,tower);
                        if (!tower && k == 9) order = frac(seed + step(0,p.x)*.37);
                        float steady = power*HarborLamp(order,.53,.84);
                        light = lerp(light, saturate(pulse + steady + i.action.z*.24*(1-steady)), smoothstep(0,.4,mood.y+mood.z));
                        if (k == 8 && h < 12.8)
                            c += half3(.32,.143,.044) * light * (1-smoothstep(4.6,12.8,h));
                        if (k == 13) c += half3(.38,.18,.06)*light;
                    }
                    if (k == 12) c = lerp(c,half3(1.25,.87,.40),light);
                    if (tower && (k == 10 || k == 11 || k == 15))
                    {
                        float lantern = k == 11 ? .72 : 1;
                        c = lerp(c,half3(1.32,.93,.50),light*lantern);
                    }
                    if (k == 9)
                    {
                        if (tower)
                        {
                            float pool = 1-smoothstep(3,11,length(p));
                            c += half3(.55,.35,.07)*pool*light;
                        }
                        else
                        {
                            // A small pair of glazed panes below the ridge. The
                            // outline follows the roof slope and softens at distance.
                            // Keep the opposite slope clear for chimneys and dormers.
                            float2 q = float2(abs(p.x)-3.55, p.y+2.68);
                            float2 d = abs(q) - float2(1.52,1.16);
                            float edge = max(d.x,d.y);
                            float aa = max(.12,.52*max(fwidth(p.x),fwidth(p.y)));
                            float frame = 1-smoothstep(.15-aa,.15+aa,edge);
                            float pane = 1-smoothstep(-.19-aa,-.19+aa,edge);
                            c = lerp(c,half3(.93,.57,.33)*(1-.46*mood.z),frame*.83);
                            c = lerp(c,lerp(half3(.32,.42,.46),half3(1.27,1.02,.59),light),pane);
                            c += half3(.37,.24,.045)*light*(1-smoothstep(0,2.3,edge));
                        }
                    }
                }
                if (role == 6 && k == 10)
                    c += half3(.015,.054,.04)*mood.z + half3(.17,.082,.026)*mood.y*pow(spec,6);
                if (role == 5) c *= 1 + .074*i.action.z;
                if (role == 6 && k == 10 && sky > .55)
                    c += half3(.12,.14,.095)*i.action.z;
                if (_DistrictAccent.x > 0)
                {
                    if (role == 7)
                    {
                        // Hot copper reflection travels inside the lot only.
                        float d = abs(i.action.x - ((age - .38) * 1.92 - .22));
                        c = lerp(c,half3(1.24,.89,.51),.86*(1-smoothstep(.025,.20,d)));
                    }
                    if (role == 6 && k == 10 && sky > .55)
                    {
                        float across = (p.y + .45*p.x) / 40 + .5;
                        float d = abs(across - (1.8*smoothstep(.21,.99,age) - .29 - .17*i.action.x));
                        float band = 1 - smoothstep(.03,.22,d);
                        c = lerp(c,half3(1.12,1.08,.95),.88*band + .09*(1-smoothstep(0,.34,d)));
                    }
                }
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    c = SRGBToLinear(c);
                #endif
                c += _Landing.w * (c * half3(.29,.22,.105) + half3(.078,.038,.006));
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
