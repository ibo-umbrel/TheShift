Shader "TheShift/CloudSea"
{
    Properties
    {
        _Scale ("Scale", Float) = 0.012
        _Alpha ("Layer alpha", Range(0, 1)) = 1
        _Coverage ("Coverage", Range(0, 1)) = 0.35
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "ShiftCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Scale;
                float _Alpha;
                float _Coverage;
                float _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float Height(float2 p)
            {
                float t = _ShiftGlow.y;
                float2 q = p * _Scale + float2(t * 0.0025, t * 0.001) + _Seed;
                float big = ShiftFbm(q, 4);
                float puff = ShiftFbm(q * 3.1 + big * 1.4, 3);
                return big * 0.7 + puff * 0.45;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float h = Height(p);
                float e = 3.0;
                float hx = Height(p + float2(e, 0));
                float hz = Height(p + float2(0, e));
                float3 n = normalize(float3((h - hx) * 46.0, 1.0, (h - hz) * 46.0));

                float3 sunDir = _ShiftSunDir.xyz;
                float lit = saturate(dot(n, normalize(sunDir + float3(0, 0.25, 0))) * 0.8 + 0.25);
                float crest = saturate((h - 0.45) * 2.5);
                float3 col = lerp(_ShiftCloudShade.rgb, _ShiftCloudLit.rgb, saturate(lit * lit * 0.9 + crest * 0.5));
                // Silver lining where the low sun grazes the tops.
                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - i.positionWS);
                float rim = pow(saturate(1.0 - dot(n, viewDir)), 3.0) * saturate(dot(-viewDir, sunDir) * 0.5 + 0.5);
                col += _ShiftSunColor.rgb * rim * 0.35 * _ShiftSunDir.w;
                // Moonlit at night.
                col += _ShiftMoonColor.rgb * lit * 0.12 * _ShiftMoonDir.w;

                float alpha = saturate((h - _Coverage) * 4.0) * _Alpha;

                float3 fogColor;
                float3 v = i.positionWS - _WorldSpaceCameraPos.xyz;
                float dist = length(v);
                float3 dir = v / dist;
                float f = 1.0 - exp(-dist * _ShiftFog.x * 0.55);
                fogColor = ShiftSkyColor(normalize(float3(dir.x, -0.02, dir.z)));
                col = lerp(col, fogColor, saturate(f));
                col = lerp(col, _ShiftFallTint.rgb, _ShiftFallTint.a);
                return float4(col, alpha);
            }
            ENDHLSL
        }
    }
}
