#ifndef SHIFT_COMMON_INCLUDED
#define SHIFT_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Globals written every frame by DayNightCycle.
float4 _ShiftSkyZenith;
float4 _ShiftSkyHorizon;
float4 _ShiftSkyLow;
float4 _ShiftSunDir;      // xyz: direction toward the sun, w: sun visibility
float4 _ShiftSunColor;
float4 _ShiftMoonDir;     // xyz: direction toward the moon, w: moon visibility
float4 _ShiftMoonColor;
float4 _ShiftAmbientSky;
float4 _ShiftAmbientGround;
float4 _ShiftFog;         // x: density, y: start distance, z: cloud-haze height, w: max amount
float4 _ShiftGlow;        // x: emission boost, y: time, z: night amount, w: wind strength
float4 _ShiftCloudLit;
float4 _ShiftCloudShade;
float4 _ShiftFallTint;    // rgb: whiteout colour, a: amount

// Hand-held torches (the local player and LAN guests), written every frame by TorchLights.
#define SHIFT_MAX_TORCHES 5
float4 _ShiftTorches[SHIFT_MAX_TORCHES]; // xyz: position, w: strength (0 = off)
float4 _ShiftTorchColor;                 // rgb: colour, w: range in metres

float ShiftHash13(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float ShiftHash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float ShiftValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = ShiftHash12(i);
    float b = ShiftHash12(i + float2(1, 0));
    float c = ShiftHash12(i + float2(0, 1));
    float d = ShiftHash12(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float ShiftFbm(float2 p, int octaves)
{
    float sum = 0.0;
    float amp = 0.5;
    for (int i = 0; i < octaves; i++)
    {
        sum += ShiftValueNoise(p) * amp;
        p = p * 2.03 + float2(17.1, 9.3);
        amp *= 0.5;
    }
    return sum;
}

// Sky colour in a direction, without sun disc, stars or clouds. Shared by the skybox and the fog so distant
// islands melt into exactly the sky behind them.
float3 ShiftSkyColor(float3 dir)
{
    float e = dir.y;
    float up = saturate(e);
    float3 col = lerp(_ShiftSkyHorizon.rgb, _ShiftSkyZenith.rgb, pow(up, 0.5));
    col = lerp(col, _ShiftSkyLow.rgb, saturate(-e * 3.0));

    float sd = saturate(dot(dir, _ShiftSunDir.xyz));
    float3 sunHalo = _ShiftSunColor.rgb * (pow(sd, 6.0) * 0.45 + pow(sd, 48.0) * 0.8);
    // Warm band hugging the horizon on the sun's side.
    float horizonBand = exp(-abs(e) * 9.0) * pow(saturate(dot(normalize(float3(dir.x, 0, dir.z) + 1e-4), normalize(float3(_ShiftSunDir.x, 0, _ShiftSunDir.z) + 1e-4)) * 0.5 + 0.5), 3.0);
    col += sunHalo * _ShiftSunDir.w + _ShiftSunColor.rgb * horizonBand * 0.35 * _ShiftSunDir.w;

    float md = saturate(dot(dir, _ShiftMoonDir.xyz));
    col += _ShiftMoonColor.rgb * pow(md, 24.0) * 0.12 * _ShiftMoonDir.w;
    return col;
}

float ShiftFogAmount(float3 worldPos, out float3 fogColor)
{
    float3 v = worldPos - _WorldSpaceCameraPos.xyz;
    float dist = length(v);
    float3 dir = v / max(dist, 1e-4);
    float f = 1.0 - exp(-max(dist - _ShiftFog.y, 0.0) * _ShiftFog.x);
    // Haze thickens toward the cloud sea far below.
    float low = saturate((_ShiftFog.z - worldPos.y) / 70.0);
    f = saturate(f + low * low * 0.3 * saturate(dist / 160.0));
    f = min(f, _ShiftFog.w);
    float3 flatDir = normalize(float3(dir.x, clamp(dir.y, -0.25, 0.35) * 0.5, dir.z));
    fogColor = ShiftSkyColor(flatDir);
    return f;
}

float3 ShiftApplyFog(float3 color, float3 worldPos)
{
    float3 fogColor;
    float f = ShiftFogAmount(worldPos, fogColor);
    color = lerp(color, fogColor, f);
    return lerp(color, _ShiftFallTint.rgb, _ShiftFallTint.a);
}

// Warm light from every lit torch nearby. No shadows: the range is short enough that leaks stay small.
float3 ShiftTorchLight(float3 positionWS, float3 normalWS)
{
    float range = max(_ShiftTorchColor.w, 0.01);
    float sum = 0.0;
    [unroll]
    for (int i = 0; i < SHIFT_MAX_TORCHES; i++)
    {
        float4 torch = _ShiftTorches[i];
        float3 toLight = torch.xyz - positionWS;
        float dist = length(toLight);
        float falloff = saturate(1.0 - dist / range);
        falloff *= falloff;
        float wrap = saturate(dot(normalWS, toLight / max(dist, 1e-3)) * 0.65 + 0.35);
        sum += falloff * wrap * torch.w;
    }
    return sum * _ShiftTorchColor.rgb;
}

// Ambient light from the sky above and the cloud sea below.
float3 ShiftAmbient(float3 normalWS)
{
    return lerp(_ShiftAmbientGround.rgb, _ShiftAmbientSky.rgb, normalWS.y * 0.5 + 0.5);
}

#endif
