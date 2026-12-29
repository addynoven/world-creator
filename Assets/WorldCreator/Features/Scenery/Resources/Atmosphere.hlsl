#ifndef WORLDCREATOR_ATMOSPHERE_INCLUDED
#define WORLDCREATOR_ATMOSPHERE_INCLUDED

// Set from Atmosphere.cs. One palette shared by the sky, the fog and the light.
float4 _SkyTop, _SkyMid, _SkyHorizon, _SunColor, _Dusk, _Mist, _ShadeSky, _ShadeGround;
float4 _SunDirection;
float _FogStart, _FogDensity;

// Integer hash and f = p - i: float hashes left a one-pixel spike along whole-numbered lines.
float Hash21(int2 p)
{
    uint h = (uint(p.x + 32768) * 1597334673u) ^ (uint(p.y + 32768) * 3812015801u);
    h = (h ^ (h >> 16)) * 1597334673u;
    return float(h >> 8) / 16777216.0;
}

float Noise2(float2 p)
{
    float2 cell = floor(p), f = p - cell;
    int2 i = int2(cell);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash21(i), Hash21(i + int2(1, 0)), f.x),
                lerp(Hash21(i + int2(0, 1)), Hash21(i + int2(1, 1)), f.x), f.y);
}

float Fbm2(float2 p)
{
    float v = 0.0, a = 0.5;
    for (int i = 0; i < 4; i++)
    {
        v += a * Noise2(p);
        p = p * 2.13 + 17.7;
        a *= 0.5;
    }
    return v;
}

// The colour the air has when looking along dir: one rose dusk all round, with a warm glow by the sun.
float3 HazeColor(float3 dir)
{
    float2 flat = normalize(dir.xz + 1e-5);
    float2 sun = normalize(_SunDirection.xz + 1e-5);
    float toSun = saturate(dot(flat, sun) * 0.5 + 0.5);
    return lerp(_Dusk.rgb, _SkyHorizon.rgb, pow(toSun, 5.0));
}

float3 ApplyHaze(float3 color, float3 positionWS)
{
    float3 toPoint = positionWS - _WorldSpaceCameraPos;
    float dist = length(toPoint);
    float3 dir = toPoint / max(dist, 1e-4);
    // From high up the air is clearer, or a whole city turns pale and flat.
    float clear = _FogStart + max(0.0, _WorldSpaceCameraPos.y - 8.0) * 2.0;
    float amount = 1.0 - exp(-max(0.0, dist - clear) * _FogDensity);
    color = lerp(color, HazeColor(dir), amount);
    // Mist pools underneath the floating town.
    float low = saturate((-positionWS.y - 11.0) / 22.0);
    return lerp(color, _Mist.rgb, low * 0.6);
}

#endif
