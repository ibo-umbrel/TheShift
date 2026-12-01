Shader "Dawnreach/Overlay"
{
    // Block highlight, placement preview and mining cracks.
    Properties
    {
        _BlockArray ("Block textures", 2DArray) = "" {}
        _Color ("Colour", Color) = (0, 0, 0, 0.5)
        _Layer ("Texture layer (-1 for flat)", Float) = -1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_ARRAY(_BlockArray);
            SAMPLER(sampler_BlockArray);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Layer;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Layer < 0)
                {
                    return _Color;
                }
                half4 tex = SAMPLE_TEXTURE2D_ARRAY(_BlockArray, sampler_BlockArray, input.uv, _Layer);
                return half4(_Color.rgb, tex.a * _Color.a);
            }
            ENDHLSL
        }
    }
}
