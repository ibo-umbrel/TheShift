Shader "Dawnreach/CloudSea"
{
    Properties
    {
        _Layer ("Layer offset", Float) = 0
        _Opacity ("Opacity", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "DawnSky.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Layer;
                float _Opacity;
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

            float Billow(float2 p)
            {
                float sum = 0.0;
                float amp = 0.55;
                for (int i = 0; i < 5; i++)
                {
                    sum += (1.0 - abs(DR_Noise2(p) * 2.0 - 1.0)) * amp;
                    p = p * 2.07 + float2(11.7, 3.3);
                    amp *= 0.5;
                }
                return sum;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float2 drift = float2(_Time.y * 0.6, _Time.y * 0.25);
                float2 q = (p.xz + drift + _Layer * 131.0) * 0.012;
                float h = Billow(q);
                float e = 0.03;
                float hx = Billow(q + float2(e, 0));
                float hz = Billow(q + float2(0, e));
                float3 n = normalize(float3((h - hx) * 5.0, 1.0, (h - hz) * 5.0));

                float3 sunDir = normalize(_DR_SunDir.xyz + float3(0, 0.15, 0));
                float lit = saturate(dot(n, sunDir) * 0.6 + 0.45);
                float3 topColour = lerp(_DR_SkyHorizon * 1.05, _DR_SunColor * 0.9 + _DR_SkyHorizon * 0.5, saturate(_DR_SunDir.y * 3.0 + 0.6) * 0.6);
                float3 shadowColour = lerp(_DR_SkyGround * 0.75, _DR_SkyZenith * 0.9, 0.3);
                float3 col = lerp(shadowColour, topColour, smoothstep(0.35, 1.0, h) * lit);
                // Rim glow toward the sun.
                float3 viewDir = normalize(p - _WorldSpaceCameraPos);
                float toward = pow(saturate(dot(viewDir, _DR_SunDir.xyz)), 6.0);
                col += _DR_SunColor * toward * smoothstep(0.5, 1.1, h) * 0.6;
                col = lerp(col, col * float3(0.4, 0.45, 0.7), _DR_Night * 0.5);

                // The lowest layer is a solid floor; layers above it are wisps.
                float alpha = _Layer < 0.5 ? 1.0 : smoothstep(0.4, 0.85, h) * _Opacity;
                float dist = length(p.xz - _WorldSpaceCameraPos.xz);
                float f = 1.0 - exp(-pow(dist * _DR_Fog.x * 0.8, 1.5));
                col = lerp(col, DR_SkyGradient(viewDir), saturate(f));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
