Shader "TheShift/Sky"
{
    Properties
    {
    }
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "ShiftCommon.hlsl"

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
                float3 total = 0;
                for (int layer = 0; layer < 2; layer++)
                {
                    float scale = layer == 0 ? 90.0 : 190.0;
                    float3 p = dir * scale;
                    float3 cell = floor(p);
                    float h = ShiftHash13(cell + layer * 17.0);
                    float threshold = layer == 0 ? 0.965 : 0.92;
                    if (h > threshold)
                    {
                        float3 starPos = cell + 0.5 + (float3(ShiftHash13(cell + 1.3), ShiftHash13(cell + 2.7), ShiftHash13(cell + 5.1)) - 0.5) * 0.6;
                        float d = length(p - starPos);
                        float size = layer == 0 ? 0.16 : 0.11;
                        float brightness = smoothstep(size, 0.0, d) * (h - threshold) / (1.0 - threshold);
                        float twinkle = 0.75 + 0.25 * sin(_ShiftGlow.y * (2.0 + h * 5.0) + h * 40.0);
                        float3 tint = lerp(float3(1.0, 0.85, 0.7), float3(0.75, 0.85, 1.0), ShiftHash13(cell + 9.1));
                        total += tint * brightness * twinkle * (layer == 0 ? 3.0 : 1.4);
                    }
                }
                return total;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float3 col = ShiftSkyColor(dir);
                float night = _ShiftGlow.z;
                float t = _ShiftGlow.y;

                // Sun disc.
                float sd = dot(dir, _ShiftSunDir.xyz);
                float disc = smoothstep(0.9994, 0.99975, sd);
                col += _ShiftSunColor.rgb * disc * 6.0 * saturate(_ShiftSunDir.w * 1.5);

                // Night sky: stars, a faint galactic band and a pale aurora low in the north.
                if (night > 0.01)
                {
                    float above = saturate(dir.y * 6.0 + 0.1);
                    float3 bandAxis = normalize(float3(0.35, 0.55, -0.76));
                    float band = exp(-pow(dot(dir, bandAxis) / 0.22, 2.0));
                    float dust = ShiftFbm(float2(atan2(dir.z, dir.x) * 3.0, dir.y * 6.0), 4);
                    col += float3(0.32, 0.3, 0.42) * band * dust * dust * 0.55 * night * above;
                    col += Stars(dir) * night * above * (1.0 - band * 0.3);

                    float az = atan2(dir.x, dir.z);
                    float curtain = ShiftFbm(float2(az * 2.4 + t * 0.015, t * 0.02), 3);
                    float auroraHeight = smoothstep(0.02, 0.12, dir.y) * smoothstep(0.42, 0.15, dir.y);
                    float north = saturate(-dir.z * 0.7 + 0.3);
                    col += float3(0.15, 0.55, 0.45) * pow(curtain, 3.0) * auroraHeight * north * night * 0.6;

                    // Moon.
                    float md = dot(dir, _ShiftMoonDir.xyz);
                    float moon = smoothstep(0.99935, 0.9996, md);
                    float3 moonLocal = dir - _ShiftMoonDir.xyz;
                    float maria = ShiftValueNoise(moonLocal.xy * 140.0) * 0.35;
                    col = lerp(col, _ShiftMoonColor.rgb * (1.6 - maria), moon * _ShiftMoonDir.w);
                }

                // High clouds catching the sunset light.
                if (dir.y > 0.0)
                {
                    float2 uv = dir.xz / (dir.y + 0.12);
                    float2 drift = float2(t * 0.004, t * 0.0015);
                    float n = ShiftFbm(uv * 0.9 + drift, 5);
                    float streak = ShiftFbm(float2(uv.x * 0.35, uv.y * 1.6) + drift * 0.5, 3);
                    float density = smoothstep(0.48, 0.78, n * 0.7 + streak * 0.45);
                    density *= smoothstep(0.0, 0.18, dir.y) * 0.85;
                    float sunFacing = pow(saturate(dot(dir, _ShiftSunDir.xyz) * 0.5 + 0.5), 2.0);
                    float3 cloud = lerp(_ShiftCloudShade.rgb, _ShiftCloudLit.rgb, saturate(sunFacing + (n - 0.5)));
                    col = lerp(col, cloud, density);
                }

                return float4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
