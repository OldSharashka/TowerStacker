Shader "PCGOcean_With_Outline"
{
    Properties
    {
        // ==========================================
        // [新增] 描边控制属性
        // ==========================================
        [Header(Outline Settings)]
        _OutlineColor("Outline Color", Color) = (0,0,0,1)
        _OutlineWidth("Outline Width", Range(0, 0.5)) = 0.05

        // ==========================================
        // [原始] PCGOcean 属性 (完全保留)
        // ==========================================
    	[Header(Skybox)]
    	[NoScaleOffset]_SkyboxTex("Skybox Cubemap", Cube) = "white" {}
    	_SkyboxIntensity("Skybox Intensity", Range(0, 5)) = 1.0
    	_SkyboxMip("Skybox Mip Level", Range(0, 10)) = 0
    	
    	_Color("Color",Color)=(1,1,1,1)
    	_Radius("Radius",Range(0,100)) = 51.8
		[ToggleTex(_NORMALTEX)][NoScaleOffset]_NormalTex("Nomral Tex",2D)="white"{}
    	_NormalStrength("Normal Strength",Range(0,1))=1
    	
        [Header(Surface Current)]
        _CurrentSpeed("Drift Speed",Range(0,2))=1
        _CurrentStrength("Current Tint",Range(0,2))=1
        _FleckStrength("Flecks and Glints",Range(0,2))=1
        [Header(Flow)]
    	_FlowST1("Flow ST 1",Vector)=(1,1,1,1)
    	_FlowST2("Flow ST 2",Vector)=(1,1,1,1)
    	
    	[Toggle(_WAVE)]_Wave("Vertex Wave",int)=0
    	[Header(Wave 1)]
    	[Foldout(_WAVE)]_WaveST1("Wave ST 1",Vector)=(1,1,1,1)
    	[Foldout(_WAVE)]_WaveAmplitude1("Flow Amplitidue 1",float)=1
    	[Foldout(_WAVE)]_WaveST2("Wave ST 2",Vector)=(1,1,1,1)
    	[Foldout(_WAVE)]_WaveAmplitude2("Amplitidue 2",float)=1
    	
    	[Header(Lighting)]
    	_SpecularAmount("Specular Amount",Range(0.01,40))=1
    	_SpecularStrength("Specular Strength",Range(0,10))=1
    	
    	[Header(_Reflection)]
    	_ReflectionColor("Color",Color)=(1,1,1,1)
    	_ReflectionOffset("Indirect Specular Offset",Range(-7,7)) = 8
    	_ReflectionDistort("Distort",Range(0,1))=0.1	
    	
    	[Header(Depth)]
    	[Toggle(_DEPTH)]_Depth("Enable",int)=1 
    	[Foldout(_DEPTH)]_DepthColor("Color",Color)=(1,1,1,1)
		[MinMaxRange]_DepthRange("Range ",Range(0.01,20))=0
    	[HideInInspector]_DepthRangeEnd("",float)=0.1
    	
    	[Header(Fresnel)]
    	[Toggle(_FRESNEL)]_Fresnel("Enable",int)=1
		[MinMaxRange]_FresnelRange("Range ",Range(0,1))=0.1
    	[HideInInspector]_FresnelRangeEnd("",float)=0.2
 
    	[Header(_Refraction)]
    	[Toggle(_DEPTHREFRACTION)] _DepthRefraction("Enable",int)=1
    	[Foldout(_DEPTHREFRACTION)] _RefractionDistance("Refraction Distance",Range(0.01,5))=1 
    	[Foldout(_DEPTHREFRACTION)]_RefractionAmount("Refraction Amount",Range(0,2))=0.1
    	
    	[Header(Foam)]
    	[Toggle(_FOAM)]_Foam("Enable",int)=1
    	[Foldout(_FOAM)][HDR]_FoamColor("Color",Color)=(1,1,1,1)
		[MinMaxRange]_FoamRange("Depth Range ",Range(0,1))=0
    	[HideInInspector]_FoamRangeEnd("",float)=0.1
    	[MinMaxRange]_FoamNormalRange("Normal Range ",Range(0,1))=0.9
    	[HideInInspector]_FoamNormalRangeEnd("",float)=1
    	[Foldout(_FOAM)]_FoamDistort("Distort",Range(0.01,1))=1
    }
    
    SubShader
    {
        Tags { "Queue"="Transparent-1" "RenderPipeline" = "UniversalPipeline" }

        // ------------------------------------------------------------------
        // [新增] Pass 1: Outline (借鉴 Tatoon 的做法)
        // ------------------------------------------------------------------
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_vertex _WAVE

            #include "Assets/_Project/Art/Planet/Rendering/ShaderLibrary/Common.hlsl"

            // 这里必须包含所有用到的变量，且名称与 Properties 一致
            INSTANCING_BUFFER_START
                INSTANCING_PROP(float4, _OutlineColor)
                INSTANCING_PROP(float, _OutlineWidth)
                INSTANCING_PROP(float, _Radius)
                INSTANCING_PROP(float4, _WaveST1)
                INSTANCING_PROP(float, _WaveAmplitude1)
                INSTANCING_PROP(float4, _WaveST2)
                INSTANCING_PROP(float, _WaveAmplitude2)
            INSTANCING_BUFFER_END

            struct a2v {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // 同步原有的波浪函数
            float3 GerstnerWave_Outline(float2 uv, float4 waveST, float amplitude, float3 normal)
            {
                float2 flowUV = uv + _Time.y * waveST.xy * waveST.zw;
                float flowSin = flowUV.x * waveST.x + flowUV.y * waveST.y;
                return normal * sin(flowSin * PI) * amplitude;
            }

            v2f vert(a2v v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                // 计算原始位置 (同步主 Pass 逻辑)
                float3 positionWSNormalized = normalize(TransformObjectToWorld(v.positionOS));
                float3 positionWS = positionWSNormalized * INSTANCE(_Radius);
                float3 normalWS = positionWSNormalized;

                #if _WAVE
                    positionWS += GerstnerWave_Outline(v.uv, INSTANCE(_WaveST1), INSTANCE(_WaveAmplitude1), normalWS);
                    positionWS += GerstnerWave_Outline(v.uv, INSTANCE(_WaveST2), INSTANCE(_WaveAmplitude2), normalWS);
                #endif

                // 描边挤出逻辑
                positionWS += normalWS * INSTANCE(_OutlineWidth);

                o.positionCS = TransformWorldToHClip(positionWS);
                return o;
            }

            half4 frag(v2f i) : SV_Target {
                UNITY_SETUP_INSTANCE_ID(i);
                return INSTANCE(_OutlineColor);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // ForwardLit: depth, surface current and reflections
        // ------------------------------------------------------------------
        Pass
        {
			Tags {"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
			#pragma multi_compile_instancing
            #pragma multi_compile_fog
			#pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
         
            #pragma shader_feature_local_vertex _WAVE
            #pragma shader_feature_local_fragment _NORMALTEX
			#pragma shader_feature_local_fragment _FOAM
            #pragma shader_feature_local_fragment _DEPTH
            #pragma shader_feature_local_fragment _DEPTHREFRACTION
            #pragma shader_feature_local_fragment _FRESNEL
            
			#include "Assets/_Project/Art/Planet/Rendering/ShaderLibrary/Common.hlsl"
			#include "Assets/_Project/Art/Planet/Rendering/ShaderLibrary/Lighting.hlsl"
			#include "Assets/_Project/Art/Planet/Rendering/ShaderLibrary/Geometry.hlsl"
			#include "Assets/_Project/Art/Planet/Rendering/ShaderLibrary/Lighting/ScreenSpacePlanarReflection.hlsl"

			TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
            TEXTURE2D(_FlowTex); SAMPLER(sampler_FlowTex);
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURECUBE(_SkyboxTex); SAMPLER(sampler_SkyboxTex);

			INSTANCING_BUFFER_START
                // Outline properties are shared by both passes.
                INSTANCING_PROP(float4, _OutlineColor)
                INSTANCING_PROP(float, _OutlineWidth)
                
			    INSTANCING_PROP(float, _SkyboxIntensity)
			    INSTANCING_PROP(float, _SkyboxMip)
				INSTANCING_PROP(float4,_Color)
				INSTANCING_PROP(float,_Radius)
				INSTANCING_PROP(float,_NormalStrength)
                INSTANCING_PROP(float,_CurrentSpeed)
                INSTANCING_PROP(float,_CurrentStrength)
                INSTANCING_PROP(float,_FleckStrength)
				INSTANCING_PROP(float4,_FlowST1)
				INSTANCING_PROP(float4,_FlowST2)
				INSTANCING_PROP(float4,_WaveST1)
				INSTANCING_PROP(float,_WaveAmplitude1)
            	INSTANCING_PROP(float4,_WaveST2)
				INSTANCING_PROP(float,_WaveAmplitude2)
				INSTANCING_PROP(float,_SpecularAmount)
				INSTANCING_PROP(float,_SpecularStrength)
				INSTANCING_PROP(float,_RefractionDistance)
				INSTANCING_PROP(float,_RefractionAmount)
				INSTANCING_PROP(float4,_ReflectionColor)
				INSTANCING_PROP(int,_ReflectionOffset)
				INSTANCING_PROP(float,_ReflectionDistort)
	            INSTANCING_PROP(float4,_FoamColor)
				INSTANCING_PROP(float,_FoamRange)
				INSTANCING_PROP(float,_FoamRangeEnd)
				INSTANCING_PROP(float,_FoamNormalRange)
				INSTANCING_PROP(float,_FoamNormalRangeEnd)
				INSTANCING_PROP(float,_FoamDistort)
	            INSTANCING_PROP(float4,_DepthColor)
				INSTANCING_PROP(float,_DepthRange)
				INSTANCING_PROP(float,_DepthRangeEnd)
				INSTANCING_PROP(float,_FresnelRange)
				INSTANCING_PROP(float,_FresnelRangeEnd)
			INSTANCING_BUFFER_END

            struct a2v
            {
			    float3 positionOS : POSITION;
			    float3 normalOS:NORMAL;
			    float4 tangentOS:TANGENT;
			    float2 uv:TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
			    float4 positionCS : SV_POSITION;
			    float4 positionHCS:TEXCOORD0;
            	float3 positionWS:TEXCOORD1;
				half3 normalWS:TEXCOORD2;
				half3 tangentWS:TEXCOORD3;
				half3 biTangentWS:TEXCOORD4;
				float3 viewDirWS:TEXCOORD5;
                float3 fields : TEXCOORD6;
                float3 sphereOS : TEXCOORD7;
				V2F_FOG(8)
				UNITY_VERTEX_INPUT_INSTANCE_ID
            };

			float3 GerstnerWave(float2 uv,float4 waveST,float amplitude,float3 normal)
			{
				float2 flowUV=uv+_Time.y*waveST.xy*waveST.zw;
				float flowSin=flowUV.x*waveST.x+flowUV.y*waveST.y;
				return normal*sin(flowSin*PI)*amplitude;
			}
            
            #include "Assets/_Project/Art/Planet/Rendering/ShaderLibrary/HarborLight.hlsl"

            float WindHash(float3 cell)
            {
                float3 q = frac(cell * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float WindNoise(float3 p)
            {
                float3 i = floor(p);
                float3 u = frac(p);
                u = u * u * (3.0 - 2.0 * u);
                float4 lo = float4(WindHash(i), WindHash(i + float3(0,1,0)),
                                   WindHash(i + float3(0,0,1)), WindHash(i + float3(0,1,1)));
                float4 hi = float4(WindHash(i + float3(1,0,0)), WindHash(i + float3(1,1,0)),
                                   WindHash(i + float3(1,0,1)), WindHash(i + 1.0));
                float4 alongX = lerp(lo, hi, u.x);
                float2 alongY = lerp(alongX.xz, alongX.yw, u.y);
                return lerp(alongY.x, alongY.y, u.z);
            }

            // Stable bathymetry and gentle bends in the streamlines, shared across cube faces.
            // Only the surface tracers travel. The bottom and the board never sample moving UVs.
            float3 OceanFields(float3 p)
            {
                float shelf = WindNoise(p * 2.45 + 7.1);
                float bend = WindNoise(p.zxy * 3.2 + 13.6);
                float bays = WindNoise(p.yzx * 5.7 + 18.3);
                return float3(lerp(shelf, bays, 0.28), bend - 0.5, bays - 0.5);
            }

            // An integral number of cells around the planet closes the longitude seam.
            float StreamNoise(float2 uv, float count, float seed)
            {
                float2 id = floor(uv);
                float2 f = frac(uv);
                f = f * f * (3.0 - 2.0 * f);
                float2 x = id.x + float2(0, 1);
                x -= floor(x / count) * count;
                float a = lerp(WindHash(float3(x.x, id.y, seed)), WindHash(float3(x.y, id.y, seed)), f.x);
                float b = lerp(WindHash(float3(x.x, id.y + 1, seed)), WindHash(float3(x.y, id.y + 1, seed)), f.x);
                return lerp(a, b, f.y);
            }

            // A tapered glint and a few detached flecks share a velocity but fade separately.
            float DriftFlecks(float2 uv, float aa, float count, float time, float sun)
            {
                float2 id = floor(uv);
                float2 cell = frac(uv) - 0.5;
                id.x -= floor(id.x / count) * count;
                float kind = WindHash(float3(id, 5.7));
                float seed = WindHash(float3(id, 16.1));
                float age = 0.5 + 0.5 * sin(time * (1.02 + kind * 0.7) + 6.283185 * seed);
                float visibility = smoothstep(0.66 - 0.22 * sun, 0.905, kind) * smoothstep(0.12, 0.9, age);
                float2 q = cell - (float2(seed, frac(seed * 8.14)) - 0.5) * float2(0.22, 0.51);
                float x = q.x / (0.076 + 0.176 * seed);
                float y = q.y + (0.22 - seed * 0.4) * q.x + 0.024 * sin(x * 3.0 + seed * 5.0);
                float tip = saturate(1.0 - x * x);
                float halfWidth = (0.013 + 0.026 * age) * tip * (0.85 + 0.32 * sin(x * 5.0 + seed));
                float w = clamp(aa * 0.64, 0.002, 0.075);
                float glint = saturate((halfWidth + w - abs(y)) / (2.0 * w)) * saturate(halfWidth / w * 2.0);
                float scatter = frac(seed * 13.8);
                float2 tail = q + float2(0.13 + 0.116 * scatter, (scatter - 0.5) * 0.19);
                float foam = length(tail * float2(1.7, 1.0));
                float speck = saturate((0.043 + w - foam) / (2.0 * w));
                speck += 0.72 * saturate((0.031 + w - length((tail + float2(0.079, 0.039 - scatter * 0.052)) * float2(1.8, 1))) / (2.0 * w));
                return visibility * (glint * (0.95 + sun) + speck * 0.82 * smoothstep(0.44,0.79,scatter));
            }

            // x = moving patches, y = crest flecks. Directions live in planet space.
            #include "Assets/_Project/Art/Planet/Rendering/ShaderLibrary/PlanetCurrent.hlsl"

            float2 SurfaceCurrent(float3 p, float3 fields, float time, float sun)
            {
                const float3 axis = CurrentAxis;
                const float3 along = normalize(cross(axis, float3(0,0,-1)));
                const float3 zero = cross(along, axis);
                float2 circle = float2(dot(p,zero), -dot(p,along));
                float h = dot(axis,p);
                float radius = length(circle);
                float lon = atan2(circle.y, circle.x + step(radius,0.001)) / (2.0 * PI);
                float lat = h + 0.108 * fields.y + 0.035 * fields.z;
                float awayFromPole = smoothstep(0.19,0.62,radius);
                float pixel = fwidth(lat);
                float lane = StreamNoise(float2(lon * 7.0, lat * 3.4 + 4.8), 7.0, 43.1);
                float u = lon - time * CurrentDrift;
                float major = StreamNoise(float2(u * 12.0, lat * 8.6), 12.0, 10.7);
                float minor = StreamNoise(float2((lon - time * CurrentRipple) * 24.0, lat * 23.0), 24.0, 22.5);
                // Keep the large-scale current lanes dominant. Fine detail should
                // break their edges gently without turning the ocean into wrinkles.
                float field = 0.67 * major + 0.13 * minor + 0.20 * lane;
                float swath = 0.25 * smoothstep(0.45,0.64,field) + 0.39 * smoothstep(0.548,0.58,field)
                            + 0.36 * smoothstep(0.643,0.68,field);
                float2 cells = float2(32, 12);
                float2 grid = float2(lon - time * CurrentFleck, lat) * cells;
                float flecks = DriftFlecks(grid, pixel * cells.y, cells.x, time, sun);
                // Keep the same broad current pattern in every time of day.
                float day = _TowerHarborLight.x;
                float broad = StreamNoise(float2((lon - time * CurrentDrift) * 5.0, lat * 4.6 + 13.7), 5.0, 61.3);
                swath = lerp(swath, .27 * smoothstep(.34,.76,broad), .82);
                flecks = lerp(flecks, flecks * .36, day);
                if (day > 0)
                {
                    float2 glints = float2((lon-time*CurrentRipple)*59,lat*29) + 7.36;
                    flecks += day * sun * .10 * DriftFlecks(glints,pixel*29,59,time*1.48,sun);
                }
                float fleckState = lerp(1.0,
                    0.82 * _TowerHarborLight.x + 0.55 * _TowerHarborLight.y + 0.22 * _TowerHarborLight.z,
                    step(.5, _TowerHarborLight.w));
                return float2(swath * smoothstep(0.18, 0.64, lane),
                    flecks * smoothstep(0.22,0.58,lane + 0.18 * major) * fleckState) * awayFromPole;
            }

            float3 OceanSlope(float3 p, float4 flowA, float4 flowB)
            {
                float2 xy = DecodeNormalMap(SAMPLE_TEXTURE2D_BIAS(_NormalTex, sampler_NormalTex, TransformTex_Flow(p.xy,flowA), 1.15)).xy;
                float2 zy = DecodeNormalMap(SAMPLE_TEXTURE2D_BIAS(_NormalTex, sampler_NormalTex, TransformTex_Flow(p.zy,flowB), 1.15)).xy;
                float2 xz = DecodeNormalMap(SAMPLE_TEXTURE2D_BIAS(_NormalTex, sampler_NormalTex, TransformTex_Flow(p.xz,flowA), 1.15)).xy;
                float3 w = p * p;
                float3 slope = float3(xy, 0) * w.z + float3(0, zy.yx) * w.x + float3(xz.x, 0, xz.y) * w.y;
                return slope - p * dot(p, slope);
            }

            half3 SampleCustomSkybox(float3 reflectDirWS)
            {
                half4 skyboxSample = SAMPLE_TEXTURECUBE_LOD(_SkyboxTex, sampler_SkyboxTex, reflectDirWS, INSTANCE(_SkyboxMip));
                return skyboxSample.rgb * INSTANCE(_SkyboxIntensity);
            }
            
            half3 GetCustomIndirectDiffuse(float3 normalWS)
            {
                return half3(0.05, 0.05, 0.1); 
            }
            
            v2f vert (a2v v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v,o);
	          	float3 positionWSNormalized = normalize(TransformObjectToWorld(v.positionOS));
            	float3 positionWS= positionWSNormalized * INSTANCE(_Radius);
				float3 normalWS= positionWSNormalized;
                float3 tangentWS = TransformObjectToWorldDir(v.tangentOS.xyz, false);
                tangentWS -= normalWS * dot(tangentWS, normalWS);
                if (dot(tangentWS, tangentWS) < 1e-6)
                {
                    // Saved meshes can predate tangent generation.
                    float3 axis = abs(normalWS.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0);
                    tangentWS = cross(axis, normalWS);
                }
                tangentWS = normalize(tangentWS);
				
				#if _WAVE
					positionWS += GerstnerWave(v.uv,INSTANCE(_WaveST1),INSTANCE(_WaveAmplitude1),normalWS);
					positionWS += GerstnerWave(v.uv,INSTANCE(_WaveST2),INSTANCE(_WaveAmplitude2),normalWS);
				#endif
				
            	o.positionWS=positionWS;
            	o.positionCS=TransformWorldToHClip(o.positionWS);
            	o.positionHCS=o.positionCS;
				o.normalWS=normalWS;
				o.tangentWS=tangentWS;
                o.biTangentWS = cross(normalWS, tangentWS) * (v.tangentOS.w < 0 ? -1 : 1);
                o.viewDirWS = GetWorldSpaceViewDir(o.positionWS);
                o.sphereOS = normalize(v.positionOS);
                o.fields = OceanFields(o.sphereOS);
				FOG_TRANSFER(o);
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
				UNITY_SETUP_INSTANCE_ID(i);
				half3 normalWS=normalize(i.normalWS);
            	half3 srcNormalWS=normalWS;
				half3 biTangentWS=normalize(i.biTangentWS);
				half3 tangentWS=normalize(i.tangentWS);
				half3 viewDirWS=normalize(i.viewDirWS);
                half3 cameraDirWS = -viewDirWS;
            	float3 positionWS=i.positionWS;
				half3 normalTS=float3(0,0,1);
            	
            	float fresnel=1;
            	#if _FRESNEL
            		fresnel = 1-saturate(invlerp(INSTANCE(_FresnelRange),INSTANCE(_FresnelRangeEnd),dot(viewDirWS,normalWS)));
            	#endif

            	float3 albedo=INSTANCE(_Color).rgb;
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float normalDelta = 1;
                float3 sphereDir = normalize(i.sphereOS);
                #if _NORMALTEX
                    float3 slope = OceanSlope(sphereDir, INSTANCE(_FlowST1), INSTANCE(_FlowST2));
                    // Rotate the perturbed direction once. Normalizing cancels the sphere's uniform scale.
                    float3 disturbedWS = TransformObjectToWorldDir(sphereDir + slope);
                    float3 slopeWS = disturbedWS - srcNormalWS;
                    normalTS = normalize(float3(dot(slopeWS, tangentWS), dot(slopeWS, biTangentWS), 1));
                    // Color bands carry the visible motion. Keep normal-map distortion
                    // restrained in all three states so it cannot read as surface folds.
                    float3 timeWeights = _TowerHarborLight.xyz;
                    float stateNormal = .24 * timeWeights.x + .11 * timeWeights.y + .06 * timeWeights.z;
                    float normalState = lerp(1.0, stateNormal, step(.5, _TowerHarborLight.w));
                    float strength = INSTANCE(_NormalStrength) * normalState;
                    normalWS = normalize(srcNormalWS + slopeWS * strength);
                    normalDelta = lerp(1, normalTS.z, strength);
                #endif

            	float3 reflectDirWS = normalize(reflect(cameraDirWS,lerp(srcNormalWS,normalWS,INSTANCE(_ReflectionDistort))));
            	float3 lightPositionWS = i.positionWS+float3(normalWS.x,0,normalWS.z)*INSTANCE(_RefractionAmount);
            	Light light = GetMainLight(TransformWorldToShadowCoord(lightPositionWS),lightPositionWS,unity_ProbesOcclusion);
				half3 lightDirWS=HarborKey(normalize(light.direction));
            	half3 lightCol=light.color;
            	
                float eyeDepthUnder = RawToEyeDepth(SampleSceneDepth(screenUV));
                float eyeDepthSurface = TransformWorldToEyeDepth(positionWS);
                float eyeDepthOffset = max(0.0, eyeDepthUnder - eyeDepthSurface);

            	float2 deepSurfaceUV=screenUV;
            	#if _DEPTHREFRACTION
					float refraction=saturate(invlerp(0,INSTANCE(_RefractionDistance),eyeDepthOffset))*INSTANCE(_RefractionAmount);
            		deepSurfaceUV+=normalTS.xy*refraction*rcp(eyeDepthUnder);
            	#endif
            	
            	half3 indirectDiffuse = GetCustomIndirectDiffuse(normalWS);
            	half3 indirectSpecular = SampleCustomSkybox(reflectDirWS);
            	
                float3 deepSurfaceColor = SampleSceneColor(saturate(deepSurfaceUV));
            	#if _DEPTH
            		float depth=saturate(invlerp(INSTANCE(_DepthRange),INSTANCE(_DepthRangeEnd),eyeDepthOffset));
            		float4 depthSample=INSTANCE(_DepthColor);
            		float3 depthCol=lerp(deepSurfaceColor,depthSample.rgb,depthSample.a);
					deepSurfaceColor=lerp(deepSurfaceColor,depthCol,depth);
            	#endif
            	
                float coastLight = saturate(dot(srcNormalWS,lightDirWS)*0.5+0.5);
                float facing = saturate(dot(viewDirWS, srcNormalWS));
                float ndh = saturate(dot(srcNormalWS, normalize(lightDirWS + viewDirWS)));
                float sun = pow(ndh, INSTANCE(_SpecularAmount) * 1.6);
                float flowTime = _Time.y * INSTANCE(_CurrentSpeed) * lerp(1.0, 2.6, _TowerHarborLight.x);
                float2 current = SurfaceCurrent(sphereDir, i.fields, flowTime, sun);
                float shelf = smoothstep(0.32, 0.76, i.fields.x);
                float3 water = deepSurfaceColor * float3(0.19,0.90,1.30);
                water *= 0.79 + 0.33 * coastLight;
                water += float3(0.000,0.062,0.118) * shelf;
                water += float3(0.001,0.159,0.092) * current.x * INSTANCE(_CurrentStrength) * smoothstep(0.05,0.45,facing);
                float3 aboveSurfaceColor = albedo * indirectDiffuse + indirectSpecular;
                float4 reflectionSample = IndirectSSRSpecular(screenUV,eyeDepthSurface,normalTS,INSTANCE(_ReflectionDistort));
                float4 reflectionColor = INSTANCE(_ReflectionColor);
                float reflectionAmount = max(step(0.01,reflectionSample.r),(1-light.shadowAttenuation));
                aboveSurfaceColor = lerp(aboveSurfaceColor, aboveSurfaceColor * reflectionColor.rgb, reflectionAmount * reflectionColor.a);
                float3 riverCol = lerp(water, aboveSurfaceColor, fresnel * INSTANCE(_Color).a * normalDelta * 0.18);
                float rippleLight = saturate(0.4 + dot(normalWS - srcNormalWS, lightDirWS) * 9.0);
                riverCol += lightCol * sun * (0.001 + 0.006 * rippleLight) * INSTANCE(_SpecularStrength);
                if (_TowerHarborLight.w > 0)
                {
                    float3 w = _TowerHarborLight.xyz;
                    float3 tint = float3(.80,1.57,1.23)*w.x + float3(1.52,.78,.77)*w.y
                                + float3(.48,.30,.46)*w.z;
                    // Keep dawn/night color shaping, but avoid tinting the whole dusk ocean.
                    riverCol *= lerp(float3(1.0,1.0,1.0), tint, 1.0 - w.y);
                    float gleam = pow(ndh,10) * (.34 + .66*rippleLight);
                    float reflection = pow(ndh,4) * (.088+.28*current.x) + gleam * (.51+current.x);
                    // Sunset reflection follows the light/view half-vector and is broken
                    // by the broad moving currents, instead of forming a screen-space band.
                    float3 halfVector = normalize(lightDirWS + viewDirWS);
                    float sunsetSpec = pow(saturate(dot(normalWS, halfVector)), 12.0);
                    float sunsetReflection = sunsetSpec * (.18 + .72 * current.x) + .12 * current.y * sunsetSpec;
                    riverCol += w.y * float3(.52,.24,.09) * sunsetReflection;
                    riverCol += w.y * float3(.010,.004,.001) * current.x * coastLight;
                    riverCol += reflection * (float3(.24,.316,.27)*w.x
                              + float3(.14,.30,.46)*w.z);
                    riverCol += float3(.003,.005,.019)*w.z + float3(.005,.026,.067)*w.x;

                    // Smooth broad sunlight underneath the moving glints.
                    float shelfLight = shelf * (.36 + .64*coastLight);
                    riverCol += w.x * float3(.006,.13,.062)*shelfLight;

                    // Keep deep water dark. Let the shoals and existing currents catch the night glow.
                    float grazing = 1.0 - facing;
                    float scatter = grazing * grazing * (.64 + .36 * coastLight);
                    float shallows = .38 * shelf + .62 * current.x * INSTANCE(_CurrentStrength);
                    riverCol += w.z * (float3(.004,.29,.51) * scatter
                                     + float3(.001,.105,.135) * shallows);
                }
                riverCol += (1-.48*_TowerHarborLight.z) * (1-.64*_TowerHarborLight.x) * float3(0.69, 0.98, 0.91) * current.y * smoothstep(0.12,0.55,facing) * INSTANCE(_FleckStrength);

				#if _FOAM
            		float depthFoam= invlerp(INSTANCE(_FoamRangeEnd),INSTANCE(_FoamRange),eyeDepthOffset+max(normalTS.xy)*INSTANCE(_FoamDistort))*step(0,eyeDepthOffset);
            		float normalFoam = invlerp(INSTANCE(_FoamNormalRangeEnd),INSTANCE(_FoamNormalRange),normalDelta);
                float foamParameter = saturate(depthFoam) * lerp(0.55, 1.0, saturate(normalFoam));
            		float3 foamColor=indirectDiffuse * INSTANCE(_FoamColor).rgb;
					riverCol=lerp(riverCol,foamColor,foamParameter*INSTANCE(_FoamColor).a);
            	#endif

            	FOG_MIX(i,riverCol);
            	return float4(riverCol,1);
            }
            ENDHLSL
        }
    }
    Fallback "Transparent/VertexLit"
}
