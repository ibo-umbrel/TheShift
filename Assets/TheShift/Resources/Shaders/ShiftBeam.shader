Shader "TheShift/Beam"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.8, 0.45, 1)
        _Intensity ("Intensity", Float) = 1.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "ShiftCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - i.positionWS);
                float3 n = normalize(i.normalWS);
                float facing = abs(dot(viewDir, n));
                float core = pow(facing, 2.5);
                float t = _ShiftGlow.y;
                float flow = ShiftValueNoise(float2(i.uv.x * 6.0, i.uv.y * 4.0 - t * 0.8)) * 0.4 + 0.6;
                float fadeTop = saturate(1.0 - i.uv.y);
                float fadeBottom = saturate(i.uv.y * 20.0);
                float strength = core * flow * fadeTop * fadeTop * fadeBottom * _Intensity * (0.7 + _ShiftGlow.z * 0.6);
                return float4(_Color.rgb * strength, 1);
            }
            ENDHLSL
        }
    }
}
