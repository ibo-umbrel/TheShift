Shader "TheShift/Telegraph"
{
    // Warnings painted on the whale's back before an attack lands. Mode 0: a ring that fills from the centre as
    // the blow approaches, over a darkening shadow. Mode 1: a thin line with soft edges (the Glare's aim).
    Properties
    {
        _Color ("Colour", Color) = (1, 0.3, 0.55, 1)
        _Progress ("Progress", Range(0, 1)) = 0
        _Mode ("Mode", Float) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "ShiftCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Progress;
                float _Mode;
                float _Alpha;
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
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 c = i.uv * 2.0 - 1.0;
                float t = _ShiftGlow.y;
                float3 rgb;
                float a;
                if (_Mode < 0.5)
                {
                    // Blocky like the world: quantise the radius to the voxel grid of the decal.
                    float r = length(floor(c * 12.0) / 12.0 + 1.0 / 24.0);
                    float ring = step(0.84, r) * step(r, 1.0);
                    float fill = step(r, _Progress);
                    float shadow = step(r, 1.0) * (0.25 + 0.35 * _Progress);
                    float blink = 0.75 + 0.25 * sin(t * (10.0 + _Progress * 18.0));
                    rgb = lerp(float3(0.05, 0.01, 0.04), _Color.rgb * 2.0, saturate(ring * blink + fill * 0.55));
                    a = saturate(max(shadow, max(ring * blink, fill * 0.6)));
                }
                else
                {
                    float across = abs(c.x);
                    float core = 1.0 - smoothstep(0.15, 1.0, across);
                    float travel = frac(i.uv.y * 3.0 - t * 4.0);
                    rgb = _Color.rgb * (1.6 + travel * 0.8);
                    a = core * (0.55 + 0.45 * travel);
                }
                return float4(rgb, a * _Alpha * _Color.a);
            }
            ENDHLSL
        }
    }
}
