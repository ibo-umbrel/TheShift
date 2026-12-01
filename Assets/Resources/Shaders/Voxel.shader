Shader "Dawnreach/Voxel"
{
    Properties
    {
        _BlockArray ("Block textures", 2DArray) = "" {}
        _Brightness ("Brightness", Float) = 1
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    TEXTURE2D_ARRAY(_BlockArray);
    SAMPLER(sampler_BlockArray);

    CBUFFER_START(UnityPerMaterial)
        float _Brightness;
    CBUFFER_END

    // uv0.w packs the sway flag (0-3) plus 4 * emission tenths.
    float DecodeFlag(float w) { return fmod(round(w), 4.0); }
    float DecodeEmission(float w) { return floor(round(w) / 4.0) * 0.1; }

    float3 ApplySway(float3 positionWS, float flag, float v)
    {
        float t = _Time.y;
        float phase = positionWS.x * 0.31 + positionWS.z * 0.23;
        float wind = sin(t * 1.6 + phase) * 0.6 + sin(t * 0.57 + phase * 1.9) * 0.4;
        if (flag > 0.5 && flag < 1.5)
        {
            positionWS.xz += wind * 0.04 * float2(1.0, 0.6);
            positionWS.y += sin(t * 2.1 + phase * 2.0) * 0.02;
        }
        else if (flag > 1.5 && flag < 2.5)
        {
            positionWS.xz += wind * 0.13 * saturate(v) * float2(1.0, 0.5);
        }
        else if (flag > 2.5)
        {
            positionWS.xz += wind * 0.07 * float2(0.6, 1.0);
        }
        return positionWS;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            // Always cascaded soft shadows. Defined directly rather than as keywords so build-time
            // variant stripping (which looks at every quality level) can't remove the variant the game uses.
            #define _MAIN_LIGHT_SHADOWS_CASCADE 1
            #define _SHADOWS_SOFT 1

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "DawnSky.hlsl"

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
                float4 color : COLOR;
                float4 uv : TEXCOORD2;
                float2 light : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float flag = DecodeFlag(input.uv0.w);
                positionWS = ApplySway(positionWS, flag, input.uv0.y);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.uv = input.uv0;
                o.light = input.uv1;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D_ARRAY(_BlockArray, sampler_BlockArray, input.uv.xy, input.uv.z);
                clip(tex.a - 0.5);

                float flag = DecodeFlag(input.uv.w);
                float emission = DecodeEmission(input.uv.w);
                float3 albedo = tex.rgb * input.color.rgb * (255.0 / 220.0) * _Brightness;
                float ao = input.color.a;
                float sky = input.light.x;
                float blk = input.light.y;
                float3 n = normalize(input.normalWS);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float ndl = dot(n, mainLight.direction);
                // Plants and leaves scatter light rather than shading like hard surfaces.
                ndl = flag > 0.5 ? saturate(ndl * 0.4 + 0.55) : saturate(ndl);
                float skyVisibility = smoothstep(0.3, 0.92, sky);
                float3 direct = mainLight.color * ndl * mainLight.shadowAttenuation * skyVisibility;

                float skyAmount = sky * sky;
                float3 ambient = lerp(_DR_AmbientGround, _DR_AmbientSky, n.y * 0.5 + 0.5) * (0.06 + 0.94 * skyAmount);
                float3 blockLight = _DR_BlockLightColor * pow(blk, 2.4) * 2.2;

                float3 col = albedo * (direct * lerp(ao, 1.0, 0.45) + (ambient + blockLight) * ao);
                col += albedo * emission * 2.6;
                col = DR_ApplyFog(col, input.positionWS);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv0 : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = ApplySway(positionWS, DecodeFlag(input.uv0.w), input.uv0.y);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = positionCS;
                o.uv = input.uv0.xyz;
                return o;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D_ARRAY(_BlockArray, sampler_BlockArray, input.uv.xy, input.uv.z).a;
                clip(a - 0.5);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma target 3.0

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv0 : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = ApplySway(positionWS, DecodeFlag(input.uv0.w), input.uv0.y);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = input.uv0.xyz;
                return o;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D_ARRAY(_BlockArray, sampler_BlockArray, input.uv.xy, input.uv.z).a;
                clip(a - 0.5);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
