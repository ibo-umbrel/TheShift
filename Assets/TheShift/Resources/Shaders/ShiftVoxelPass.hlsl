#ifndef SHIFT_VOXEL_PASS_INCLUDED
#define SHIFT_VOXEL_PASS_INCLUDED

#include "ShiftCommon.hlsl"

TEXTURE2D_ARRAY(_ShiftBlockTex);
SAMPLER(sampler_ShiftBlockTex);

CBUFFER_START(UnityPerMaterial)
    float _Cutoff;
    float _Variation;
CBUFFER_END

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 uv : TEXCOORD0;      // xy: uv, z: texture layer, w: sky visibility
    float4 color : COLOR;       // rgb: glow light, a: ambient occlusion (cubes) or sway weight (plants)
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float3 uvLayer : TEXCOORD2;
    float4 light : TEXCOORD3;   // rgb: glow, a: sky visibility
    float ao : TEXCOORD4;
};

float3 SwayOffset(float3 positionWS, float weight)
{
    float t = _ShiftGlow.y;
    float wind = _ShiftGlow.w;
    float phase = positionWS.x * 0.55 + positionWS.z * 0.37;
    float sway = sin(t * 1.9 + phase) * 0.6 + sin(t * 3.7 + phase * 1.7) * 0.25;
    return float3(sway, 0, sway * 0.6) * 0.07 * weight * wind;
}

Varyings VoxelVert(Attributes input)
{
    Varyings o;
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
#ifdef SHIFT_CUTOUT
    positionWS += SwayOffset(positionWS, input.color.a);
    o.ao = 1.0;
#else
    o.ao = input.color.a;
#endif
    o.positionWS = positionWS;
    o.positionCS = TransformWorldToHClip(positionWS);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    o.uvLayer = input.uv.xyz;
    o.light = float4(input.color.rgb, input.uv.w);
    return o;
}

float4 VoxelFrag(Varyings i) : SV_Target
{
    float4 tex = SAMPLE_TEXTURE2D_ARRAY(_ShiftBlockTex, sampler_ShiftBlockTex, i.uvLayer.xy, i.uvLayer.z);
#ifdef SHIFT_CUTOUT
    clip(tex.a - _Cutoff);
#endif
    float3 normalWS = normalize(i.normalWS);
    float3 albedo = tex.rgb;

    // Per-block tone shift and slow large-scale variation so no two faces look stamped.
    float3 blockId = floor(i.positionWS - normalWS * 0.5);
    float h = ShiftHash13(blockId + 0.37);
    albedo *= 1.0 + (h - 0.5) * _Variation;
    float macro = ShiftValueNoise(i.positionWS.xz * 0.045 + i.positionWS.y * 0.03);
    albedo *= lerp(0.9, 1.07, macro);

    float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
    Light mainLight = GetMainLight(shadowCoord);
    float shadow = mainLight.shadowAttenuation;

#ifdef SHIFT_CUTOUT
    float ndl = 0.55 + 0.45 * saturate(dot(float3(0, 1, 0), mainLight.direction));
#else
    float ndl = saturate(dot(normalWS, mainLight.direction));
#endif

    float ao = i.ao;
    float sky = i.light.a;
    float3 sun = mainLight.color * ndl * shadow * lerp(0.55, 1.0, ao);
    float3 ambient = ShiftAmbient(normalWS) * sky * ao;
    // Even sealed caves keep a trace of light so the player is never blind.
    ambient += ShiftAmbient(normalWS) * 0.035 * ao;
    float3 glow = i.light.rgb * i.light.rgb * 1.6 * lerp(0.6, 1.0, ao) * (0.55 + _ShiftGlow.z * 0.45);
    glow += ShiftTorchLight(i.positionWS, normalWS) * lerp(0.5, 1.0, ao);

    float3 color = albedo * (sun + ambient + glow);
#ifndef SHIFT_CUTOUT
    color += tex.rgb * tex.a * _ShiftGlow.x;
#endif
    color = ShiftApplyFog(color, i.positionWS);
    return float4(color, 1.0);
}

// ---- shadow caster ----

float3 _LightDirection;

float4 ShadowVert(Attributes input) : SV_POSITION
{
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
#if UNITY_REVERSED_Z
    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#else
    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#endif
    return positionCS;
}

float4 ShadowFrag() : SV_Target
{
    return 0;
}

// ---- depth only ----

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 uvLayer : TEXCOORD0;
};

DepthVaryings DepthVert(Attributes input)
{
    DepthVaryings o;
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
#ifdef SHIFT_CUTOUT
    positionWS += SwayOffset(positionWS, input.color.a);
#endif
    o.positionCS = TransformWorldToHClip(positionWS);
    o.uvLayer = input.uv.xyz;
    return o;
}

float4 DepthFrag(DepthVaryings i) : SV_Target
{
#ifdef SHIFT_CUTOUT
    float4 tex = SAMPLE_TEXTURE2D_ARRAY(_ShiftBlockTex, sampler_ShiftBlockTex, i.uvLayer.xy, i.uvLayer.z);
    clip(tex.a - _Cutoff);
#endif
    return 0;
}

#endif
