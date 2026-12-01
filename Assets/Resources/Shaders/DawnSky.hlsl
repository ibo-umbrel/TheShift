#ifndef DAWNREACH_SKY_INCLUDED
#define DAWNREACH_SKY_INCLUDED

// Globals written every frame by SkySystem. The sky, fog and lighting all read the same values,
// so distant islands melt into exactly the sky colour behind them.
float3 _DR_SkyZenith;
float3 _DR_SkyHorizon;
float3 _DR_SkyGround;
float4 _DR_SunDir;      // xyz: direction toward the sun, w: sun disc visibility
float3 _DR_SunColor;
float4 _DR_MoonDir;     // xyz: direction toward the moon, w: moon visibility
float _DR_Night;
float4 _DR_Fog;         // x: density, y: unused, z: cloud level, w: max fog
float3 _DR_AmbientSky;
float3 _DR_AmbientGround;
float3 _DR_BlockLightColor;
float _DR_Whiteout;

float DR_Hash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float DR_Hash21(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float DR_Noise2(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = DR_Hash21(i);
    float b = DR_Hash21(i + float2(1, 0));
    float c = DR_Hash21(i + float2(0, 1));
    float d = DR_Hash21(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float DR_Fbm2(float2 p)
{
    float sum = 0.0;
    float amp = 0.5;
    for (int i = 0; i < 5; i++)
    {
        sum += DR_Noise2(p) * amp;
        p = p * 2.02 + float2(17.3, 9.1);
        amp *= 0.5;
    }
    return sum;
}

float3 DR_SkyGradient(float3 dir)
{
    float y = dir.y;
    float up = saturate(y);
    float3 col = lerp(_DR_SkyHorizon, _DR_SkyZenith, pow(up, 0.5));
    float down = saturate(-y);
    col = lerp(col, _DR_SkyGround, saturate(pow(down, 0.45) * 1.15));
    float sd = saturate(dot(dir, _DR_SunDir.xyz));
    float band = 1.0 - abs(y);
    col += _DR_SunColor * (pow(sd, 10.0) * 0.6 + pow(sd, 3.0) * 0.25 * band * band);
    // Faint moon halo at night.
    float md = saturate(dot(dir, _DR_MoonDir.xyz));
    col += float3(0.35, 0.42, 0.6) * pow(md, 24.0) * 0.25 * _DR_MoonDir.w;
    return col;
}

float DR_FogFactor(float3 positionWS)
{
    float3 v = positionWS - _WorldSpaceCameraPos;
    float dist = length(v);
    float f = 1.0 - exp(-pow(dist * _DR_Fog.x, 1.7));
    // Thicker haze near the cloud sea so waterfalls and island roots dissolve into it.
    float nearClouds = saturate((_DR_Fog.z + 34.0 - positionWS.y) / 44.0);
    f = max(f, nearClouds * nearClouds * saturate(dist / 40.0));
    return min(saturate(f), _DR_Fog.w);
}

float3 DR_ApplyFog(float3 color, float3 positionWS)
{
    float3 v = positionWS - _WorldSpaceCameraPos;
    float3 dir = normalize(v);
    float f = DR_FogFactor(positionWS);
    return lerp(color, DR_SkyGradient(dir), f);
}

#endif
