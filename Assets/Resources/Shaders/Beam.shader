Shader "Dawnreach/Beam"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.8, 0.5, 1)
        _Intensity ("Intensity", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "DawnSky.hlsl"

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

            half4 Frag(Varyings input) : SV_Target
            {
                float3 viewDir = normalize(_WorldSpaceCameraPos - input.positionWS);
                float facing = abs(dot(normalize(input.normalWS), viewDir));
                float core = pow(facing, 3.0);
                float rise = DR_Noise2(float2(input.uv.x * 6.0, input.uv.y * 18.0 - _Time.y * 0.8));
                float fade = smoothstep(0.0, 0.04, input.uv.y) * (1.0 - smoothstep(0.35, 1.0, input.uv.y));
                float3 col = _Color.rgb * core * fade * (0.6 + rise * 0.6) * _Intensity;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
