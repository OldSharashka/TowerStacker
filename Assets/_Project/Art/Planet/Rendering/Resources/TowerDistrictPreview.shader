Shader "Tower/District Preview"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+16" "RenderType"="Transparent" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "TowerDeckMotion.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _DeckLower, _DeckUpper, _DeckCorners;
            float3 _Approach;
            float _PlanetRadius;
        CBUFFER_END
        struct Input { float3 pos:POSITION; half4 color:COLOR; float4 data:TEXCOORD0; float4 action:TEXCOORD2; };
        struct Varyings { float4 pos:SV_POSITION; float3 localPos:TEXCOORD0; half3 tint:COLOR; float2 data:TEXCOORD1; };

        Varyings Vert(Input v)
        {
            Varyings o;
            float3 p = v.pos / _PlanetRadius;
            int role = (int)(v.action.w + .5);
            // Match the first frame of the landing, before growth and unfolding.
            if (role == 5) p -= v.action.xyz;
            if (v.data.z > 7.5)
            {
                float3 axis = v.action.xyz;
                float weight = DeckWeight(axis, _DeckLower.xyz, _DeckUpper.xyz, _DeckCorners);
                if (role == 2 || role == 3 || role == 9)
                    p = lerp(axis*1.11, p, .86);
                if (role == 9) p += v.data.xyw * .86 * .94;
                if (role == 4) p = axis * 1.11;
                p += axis * (_DeckUpper.w * _DeckLower.w * weight);
                if (role != 4 && role != 5)
                    p += role == 1 ? axis * length(_Approach) : _Approach;
            }
            else p += DeckTravel(v.pos / _PlanetRadius, 1, _DeckLower, _DeckUpper, _DeckCorners);
            o.localPos = p;
            o.pos = TransformObjectToHClip(p * _PlanetRadius);
            o.tint = v.color.rgb;
            o.data = float2(v.data.z, v.data.w);
            return o;
        }

        half4 Frag(Varyings i) : SV_Target
        {
            float3 p = i.localPos;
            float3 up = normalize(p);
            float3 eye = TransformWorldToObject(GetCameraPositionWS()) / _PlanetRadius;
            float3 view = normalize(eye - p);
            float3 n = normalize(cross(ddx(p), ddy(p)));
            n *= dot(n,view)<0 ? -1 : 1;
            half top = saturate(dot(up,n));
            half light = smoothstep(-.42,.78,dot(TransformObjectToWorldNormal(n),normalize(float3(-.43,.84,-.36))));
            half rim = pow(1-saturate(dot(view,n)),3);
            bool model = i.data.x > 7.5;
            half3 c = i.tint * lerp(.72,1.13,light) * (.88+.12*top);
            c = lerp(c,half3(.47,.92,.91),model ? .19 : .32);
            c += rim * half3(.21,.35,.32);
            half opacity = model ? .75 : .41;
            if (!model && (i.data.x > 4.5 || i.data.y > 1.4)) opacity = .68;
            // Follow the physical deck, including its skewed corner lots.
            float3 cube = p / max(abs(p.x),max(abs(p.y),abs(p.z)));
            float3 d = abs(cube - _DeckCorners.xyz);
            float edge = max(d.x,max(d.y,d.z))*3;
            float aa = max(.003,fwidth(edge));
            float trim = model ? 0 : (1-smoothstep(.008,.008+aa,abs(edge-.974))) * top;
            c = lerp(c,half3(1,.94,.71),trim);
            opacity = lerp(opacity,.96,trim);
            #if !defined(UNITY_COLORSPACE_GAMMA)
                c = SRGBToLinear(c);
            #endif
            return half4(c,opacity);
        }
        ENDHLSL

        // Draw only the nearest surface of the translucent model. Otherwise
        // roofs, walls and the far side of the base accumulate into opaque noise.
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            half4 Depth(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest Equal
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
