Shader "TheShift/Overlay"
{
    // Unlit vertex-coloured lines and the mining crack overlay.
    Properties
    {
        _Color ("Colour", Color) = (0, 0, 0, 0.5)
        _Stage ("Crack stage", Float) = -1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "ShiftCommon.hlsl"

            TEXTURE2D_ARRAY(_ShiftCrackTex);
            SAMPLER(sampler_ShiftCrackTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Stage;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.color = input.color;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                if (_Stage >= 0)
                {
                    float4 crack = SAMPLE_TEXTURE2D_ARRAY(_ShiftCrackTex, sampler_ShiftCrackTex, i.uv, _Stage);
                    return float4(crack.rgb, crack.a * 0.85);
                }
                return _Color * i.color;
            }
            ENDHLSL
        }
    }
}
