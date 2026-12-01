Shader "TheShift/Waterfall"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.62, 0.8, 0.88, 1)
        _Speed ("Fall speed", Float) = 9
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "ShiftCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Speed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv : TEXCOORD0;   // x: across (0..1), y: metres fallen from the lip, z: total height, w: seed
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 uv : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = input.uv;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float t = _ShiftGlow.y;
                float across = i.uv.x;
                float fallen = i.uv.y;
                float seed = i.uv.w;
                // Water accelerates away from the lip, so streaks stretch as they fall.
                float stretch = 0.35 + saturate(fallen / 30.0) * 0.6;
                float2 p = float2(across * 9.0 + seed * 13.0, fallen * 0.18 / stretch - t * _Speed * 0.18);
                float streak = ShiftFbm(p, 3);
                float fine = ShiftValueNoise(float2(across * 26.0 + seed, fallen * 0.9 - t * _Speed * 1.1));
                float foamTop = saturate(1.0 - fallen / 2.5);
                float edge = smoothstep(0.0, 0.18, across) * smoothstep(1.0, 0.82, across);

                float density = saturate(streak * 1.25 + fine * 0.35 - 0.15);
                float3 white = float3(1, 1, 1);
                float streaks = density * density;
                float3 col = lerp(_Tint.rgb * 0.5, white * 0.92, saturate(streaks * 0.95 + foamTop * 0.7));

                float3 ambient = ShiftAmbient(float3(0, 0.3, 0));
                Light mainLight = GetMainLight();
                float3 lit = col * (ambient * 0.75 + mainLight.color * 0.24);

                float alpha = (0.32 + density * 0.6 + foamTop * 0.2) * edge;
                // The column frays and thins far below until it vanishes into the clouds.
                float fade = saturate((i.positionWS.y - (_ShiftFog.z - 60.0)) / 40.0);
                alpha *= fade * saturate(1.0 - fallen / (i.uv.z + 0.01) * 0.15);
                lit = ShiftApplyFog(lit, i.positionWS);
                return float4(lit, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
