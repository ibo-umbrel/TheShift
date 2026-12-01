Shader "Dawnreach/VoxelWater"
{
    Properties
    {
        _BlockArray ("Block textures", 2DArray) = "" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #define _MAIN_LIGHT_SHADOWS_CASCADE 1

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "DawnSky.hlsl"

            TEXTURE2D_ARRAY(_BlockArray);
            SAMPLER(sampler_BlockArray);

            CBUFFER_START(UnityPerMaterial)
                float _Unused;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 uv : TEXCOORD2;
                float2 light : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                // Still surfaces breathe a little.
                if (input.normalOS.y > 0.5)
                {
                    positionWS.y += sin(_Time.y * 1.3 + positionWS.x * 0.7 + positionWS.z * 0.5) * 0.025 - 0.02;
                }
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv0;
                o.light = input.uv1;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float flow = input.uv.w;
                float3 p = input.positionWS;
                float2 uv;
                float streak = 0.0;
                if (flow > 0.25)
                {
                    // Falling sheet: texture races downward, with streaks of foam.
                    float2 side = abs(n.x) > 0.5 ? p.zy : p.xy;
                    uv = float2(side.x, side.y * 0.35 + _Time.y * 1.4);
                    float lane = DR_Noise2(float2(side.x * 4.0, side.y * 0.25 + _Time.y * 2.6));
                    streak = smoothstep(0.55, 0.95, lane);
                }
                else
                {
                    uv = p.xz * 0.5 + float2(_Time.y * 0.03, _Time.y * 0.021);
                }
                half4 tex = SAMPLE_TEXTURE2D_ARRAY(_BlockArray, sampler_BlockArray, uv, 11);
                half4 tex2 = SAMPLE_TEXTURE2D_ARRAY(_BlockArray, sampler_BlockArray, uv * 0.73 + float2(0.37, _Time.y * 0.05), 11);
                float3 albedo = lerp(tex.rgb, tex2.rgb, 0.5);
                albedo = lerp(albedo, float3(0.92, 0.97, 1.0), streak * 0.6);

                float sky = input.light.x;
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(p));
                float ndl = saturate(dot(n, mainLight.direction)) * 0.6 + 0.4;
                float3 viewDir = normalize(_WorldSpaceCameraPos - p);
                float3 ambient = lerp(_DR_AmbientGround, _DR_AmbientSky, n.y * 0.5 + 0.5) * (0.15 + 0.85 * sky * sky);
                float3 col = albedo * (mainLight.color * ndl * lerp(0.4, 1.0, mainLight.shadowAttenuation) * smoothstep(0.3, 0.9, sky) + ambient + _DR_BlockLightColor * pow(input.light.y, 2.4) * 1.5);

                // Sky reflection and a hot sun glint on still water.
                float fresnel = pow(1.0 - saturate(dot(viewDir, n)), 4.0);
                float3 reflected = reflect(-viewDir, n);
                col = lerp(col, DR_SkyGradient(reflected), fresnel * 0.6 * step(0.5, n.y));
                float3 h = normalize(mainLight.direction + viewDir);
                col += mainLight.color * pow(saturate(dot(n, h)), 180.0) * 2.0 * step(0.5, n.y) * mainLight.shadowAttenuation;

                float alpha = flow > 0.25 ? 0.82 + streak * 0.15 : 0.78;
                col = DR_ApplyFog(col, p);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
