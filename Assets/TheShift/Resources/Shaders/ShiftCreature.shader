Shader "TheShift/Creature"
{
    // The model shader for the boss encounter's creatures: vertex colours with emission from alpha (like
    // TheShift/VertexLit), plus a white hit flash, a slow pulse through the glowing cells, and a voxel-by-voxel
    // dissolve that spreads out from a point and leaves glowing edges.
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Emission ("Emission from alpha", Float) = 0
        _EmissionTint ("Emission tint", Color) = (1, 1, 1, 1)
        _NoFog ("Skip fog", Float) = 0
        _Flash ("Hit flash", Range(0, 1)) = 0
        _Pulse ("Glow pulse", Range(0, 1)) = 0
        _Dissolve ("Dissolve", Range(0, 1)) = 0
        _DissolveOrigin ("Dissolve origin (world)", Vector) = (0, 0, 0, 0)
        _DissolveRadius ("Dissolve radius", Float) = 40
        _CellSize ("Voxel size", Float) = 1
        _EdgeColor ("Dissolve edge colour", Color) = (1, 0.5, 0.3, 1)
        _RimColor ("Rim light", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "ShiftCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float _Emission;
            float4 _EmissionTint;
            float _NoFog;
            float _Flash;
            float _Pulse;
            float _Dissolve;
            float4 _DissolveOrigin;
            float _DissolveRadius;
            float _CellSize;
            float4 _EdgeColor;
            float4 _RimColor;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 color : COLOR;
        };

        // Dissolve order for this fragment's voxel: random per cell, but sooner near the origin, so it spreads.
        float DissolveKey(float3 positionOS, float3 normalOS, float3 positionWS)
        {
            float3 cell = floor(positionOS / _CellSize - normalOS * 0.5);
            float h = ShiftHash13(cell + 17.0);
            float d = saturate(distance(positionWS, _DissolveOrigin.xyz) / max(_DissolveRadius, 0.01));
            return h * 0.3 + d * 0.7;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 color : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                float3 normalOS : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.positionOS = input.positionOS.xyz;
                o.normalOS = input.normalOS;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float edge = 0.0;
                if (_Dissolve > 0.0001)
                {
                    float key = DissolveKey(i.positionOS, i.normalOS, i.positionWS);
                    clip(key - _Dissolve);
                    edge = 1.0 - saturate((key - _Dissolve) / 0.05);
                }
                float3 n = normalize(i.normalWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = saturate(dot(n, mainLight.direction));
                float3 albedo = SRGBToLinear(i.color.rgb) * _Tint.rgb;
                float3 color = albedo * (mainLight.color * ndl * mainLight.shadowAttenuation + ShiftAmbient(n) * 0.95);
                color += albedo * ShiftTorchLight(i.positionWS, n);
                // Light runs through the glowing cells in slow waves.
                float wave = sin(_ShiftGlow.y * 2.6 - dot(i.positionWS, float3(0.11, 0.07, 0.13))) * 0.5 + 0.5;
                float glow = i.color.a * _Emission * (1.0 + _Pulse * (wave * 1.6 - 0.6));
                color += albedo * _EmissionTint.rgb * glow;
                color = lerp(color, float3(1.0, 0.96, 0.92) * 2.2, _Flash * 0.75);
                // A soft rim keeps dark shapes readable against the sky and at dusk.
                float rim = pow(1.0 - saturate(dot(n, normalize(GetWorldSpaceViewDir(i.positionWS)))), 3.0);
                color += _RimColor.rgb * rim;
                color += _EdgeColor.rgb * edge * 4.0;
                if (_NoFog < 0.5)
                {
                    color = ShiftApplyFog(color, i.positionWS);
                }
                return float4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            float3 _LightDirection;

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalOS : TEXCOORD2;
            };

            ShadowVaryings ShadowVert(Attributes input)
            {
                ShadowVaryings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = positionCS;
                o.positionWS = positionWS;
                o.positionOS = input.positionOS.xyz;
                o.normalOS = input.normalOS;
                return o;
            }

            float4 ShadowFrag(ShadowVaryings i) : SV_Target
            {
                if (_Dissolve > 0.0001)
                {
                    clip(DissolveKey(i.positionOS, i.normalOS, i.positionWS) - _Dissolve);
                }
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

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalOS : TEXCOORD2;
            };

            DepthVaryings DepthVert(Attributes input)
            {
                DepthVaryings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = input.positionOS.xyz;
                o.normalOS = input.normalOS;
                return o;
            }

            float4 DepthFrag(DepthVaryings i) : SV_Target
            {
                if (_Dissolve > 0.0001)
                {
                    clip(DissolveKey(i.positionOS, i.normalOS, i.positionWS) - _Dissolve);
                }
                return 0;
            }
            ENDHLSL
        }
    }
}
