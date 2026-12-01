Shader "TheShift/Particle"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 10
        _Softness ("Edge softness", Range(0.01, 1)) = 0.6
        _Square ("Square shape", Range(0, 1)) = 0
        _Fog ("Fog amount", Range(0, 1)) = 1
        _Boost ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "ShiftCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _SrcBlend;
                float _DstBlend;
                float _Softness;
                float _Square;
                float _Fog;
                float _Boost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.color = input.color;
                o.uv = input.uv;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 c = i.uv * 2.0 - 1.0;
                float roundShape = saturate((1.0 - length(c)) / _Softness);
                float square = 1.0 - smoothstep(0.75, 1.0, max(abs(c.x), abs(c.y)));
                float shape = lerp(roundShape, square, _Square);
                float4 col = i.color;
                col.rgb *= _Boost;
                col.a *= shape;
                float3 fogColor;
                float f = ShiftFogAmount(i.positionWS, fogColor) * _Fog;
                col.rgb = lerp(col.rgb, fogColor, f);
                col.a *= 1.0 - f * 0.5;
                return col;
            }
            ENDHLSL
        }
    }
}
