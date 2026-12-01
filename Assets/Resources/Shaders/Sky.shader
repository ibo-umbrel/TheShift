Shader "Dawnreach/Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "DawnSky.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            float3 Stars(float3 dir)
            {
                // Slowly wheeling star field, brighter toward the zenith.
                float a = _Time.y * 0.004;
                float c = cos(a), s = sin(a);
                float3 d = float3(dir.x * c - dir.z * s, dir.y, dir.x * s + dir.z * c);
                float3 col = 0;
                for (int layer = 0; layer < 2; layer++)
                {
                    float scale = layer == 0 ? 120.0 : 260.0;
                    float3 p = d * scale;
                    float3 cell = floor(p);
                    float h = DR_Hash31(cell + layer * 17.0);
                    float threshold = layer == 0 ? 0.985 : 0.965;
                    if (h > threshold)
                    {
                        float3 centre = cell + 0.5 + (float3(DR_Hash31(cell + 1.3), DR_Hash31(cell + 2.7), DR_Hash31(cell + 4.1)) - 0.5) * 0.6;
                        float dist = length(p - centre);
                        float twinkle = 0.65 + 0.35 * sin(_Time.y * (2.0 + h * 5.0) + h * 40.0);
                        float size = layer == 0 ? 0.16 : 0.1;
                        float bright = smoothstep(size, 0.0, dist) * twinkle * (layer == 0 ? 1.6 : 0.8);
                        float3 tint = lerp(float3(0.75, 0.85, 1.0), float3(1.0, 0.88, 0.7), frac(h * 91.0));
                        col += tint * bright;
                    }
                }
                // A soft band of galaxy haze.
                float band = exp(-pow(dot(d, normalize(float3(0.3, 0.5, 0.8))) * 3.2, 2.0));
                col += float3(0.18, 0.2, 0.32) * band * DR_Fbm2(d.xz * 6.0 + d.y * 3.0) * 0.5;
                return col * saturate(dir.y * 4.0 + 0.2);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.dir);
                float3 col = DR_SkyGradient(dir);

                // Sun disc with a soft corona.
                float sd = dot(dir, _DR_SunDir.xyz);
                float disc = smoothstep(0.9993, 0.9997, sd);
                col += _DR_SunColor * (disc * 6.0 + pow(saturate(sd), 300.0) * 1.5) * _DR_SunDir.w;

                // Stars and moon.
                col += Stars(dir) * _DR_Night;
                float md = dot(dir, _DR_MoonDir.xyz);
                float moon = smoothstep(0.99955, 0.9998, md);
                float craters = DR_Fbm2(dir.xz * 400.0);
                col += float3(0.85, 0.88, 0.95) * moon * (0.75 + craters * 0.35) * _DR_MoonDir.w * 1.6;

                // High streaky clouds catching the low sun.
                if (dir.y > 0.0)
                {
                    float2 uv = dir.xz / (dir.y + 0.12);
                    float2 drift = float2(_Time.y * 0.004, _Time.y * 0.0015);
                    float shape = DR_Fbm2(uv * float2(0.9, 2.6) + drift);
                    float detail = DR_Fbm2(uv * 3.1 - drift * 2.0);
                    float cover = smoothstep(0.5, 0.78, shape * 0.75 + detail * 0.35);
                    cover *= smoothstep(0.0, 0.12, dir.y) * (1.0 - smoothstep(0.55, 0.95, dir.y));
                    float sunSide = pow(saturate(dot(normalize(float3(dir.x, 0.0, dir.z)), normalize(float3(_DR_SunDir.x, 0.0, _DR_SunDir.z))) * 0.5 + 0.5), 2.0);
                    float3 lit = lerp(_DR_SkyHorizon * 1.15, _DR_SunColor * 1.25 + _DR_SkyHorizon * 0.4, sunSide);
                    float3 shade = lerp(_DR_SkyZenith, _DR_SkyHorizon, 0.4) * 0.8;
                    float3 cloud = lerp(shade, lit, saturate(detail * 1.4 - 0.1));
                    cloud = lerp(cloud, float3(0.1, 0.12, 0.2), _DR_Night * 0.75);
                    col = lerp(col, cloud, cover * 0.85);
                }

                col = lerp(col, float3(1, 1, 1), _DR_Whiteout);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
