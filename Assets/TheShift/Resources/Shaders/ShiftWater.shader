Shader "TheShift/Water"
{
    Properties
    {
        _DeepColor ("Deep colour", Color) = (0.05, 0.22, 0.28, 1)
        _ShallowColor ("Shallow colour", Color) = (0.2, 0.5, 0.52, 1)
        _Alpha ("Alpha", Range(0, 1)) = 0.78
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
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "ShiftCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float sky : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(input.normalOS);
                if (n.y > 0.5)
                {
                    float t = _ShiftGlow.y;
                    p.y += (sin(p.x * 1.3 + t * 1.6) + sin(p.z * 1.7 - t * 1.3)) * 0.025;
                }
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = n;
                o.sky = input.uv.w;
                return o;
            }

            float3 WaveNormal(float2 xz, float t)
            {
                float2 g = 0;
                g += cos(xz * float2(1.3, 0.9) + t * float2(1.6, 1.1)) * float2(1.3, 0.9) * 0.08;
                g += cos(xz.yx * float2(2.7, 2.1) - t * float2(2.2, 1.7)).yx * float2(2.1, 2.7) * 0.045;
                float n1 = ShiftValueNoise(xz * 1.9 + t * 0.6);
                float n2 = ShiftValueNoise(xz * 1.9 + float2(0.15, 0) + t * 0.6);
                float n3 = ShiftValueNoise(xz * 1.9 + float2(0, 0.15) + t * 0.6);
                g += float2(n2 - n1, n3 - n1) * 0.9;
                return normalize(float3(-g.x, 1.0, -g.y));
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                if (n.y > 0.5)
                {
                    n = WaveNormal(i.positionWS.xz, _ShiftGlow.y);
                }
                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - i.positionWS);
                float fresnel = pow(1.0 - saturate(dot(viewDir, n)), 4.0) * 0.85 + 0.08;
                float3 refl = reflect(-viewDir, n);
                float3 skyRefl = ShiftSkyColor(normalize(float3(refl.x, abs(refl.y), refl.z)));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = mainLight.shadowAttenuation;
                float3 h = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(n, h)), 180.0) * 4.0 * shadow;

                float3 body = lerp(_DeepColor.rgb, _ShallowColor.rgb, 0.35 + 0.3 * n.x);
                float3 lit = body * (ShiftAmbient(float3(0, 1, 0)) * (0.4 + 0.6 * i.sky) + mainLight.color * 0.35 * shadow + ShiftTorchLight(i.positionWS, n) * 0.6);
                float3 color = lerp(lit, skyRefl * (0.4 + 0.6 * i.sky), fresnel) + mainLight.color * spec;
                color = ShiftApplyFog(color, i.positionWS);
                return float4(color, saturate(_Alpha + fresnel * 0.2));
            }
            ENDHLSL
        }
    }
}
