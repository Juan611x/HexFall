// Shared fog for the PSX shaders: Unity's distance fog (kept per vertex, PS1-style) plus a per-pixel
// height fog and drifting noise banks that give the fog volume. The _HexFog* globals are published by
// EnvironmentApplier from the EnvironmentProfile. With height density 0 and noise strength 0 the result
// equals MixFog, so scenes that do not use the extra fog look exactly as before.
#ifndef HEXFALL_PSX_FOG_INCLUDED
#define HEXFALL_PSX_FOG_INCLUDED

float _HexFogHeightDensity;   // extra thickness at/below the base height; 0 = off
float _HexFogHeightBase;      // world height with full thickness
float _HexFogHeightFalloff;   // thinning per metre above the base
float _HexFogNoiseScale;      // noise frequency (1/m)
float _HexFogNoiseStrength;   // 0 = uniform, 1 = banks can clear completely
float4 _HexFogWind;           // xyz = drift in m/s

float PSXFogHash(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

// Smooth value noise in 0..1.
float PSXFogValueNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float n000 = PSXFogHash(i);
    float n100 = PSXFogHash(i + float3(1, 0, 0));
    float n010 = PSXFogHash(i + float3(0, 1, 0));
    float n110 = PSXFogHash(i + float3(1, 1, 0));
    float n001 = PSXFogHash(i + float3(0, 0, 1));
    float n101 = PSXFogHash(i + float3(1, 0, 1));
    float n011 = PSXFogHash(i + float3(0, 1, 1));
    float n111 = PSXFogHash(i + float3(1, 1, 1));
    return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
}

// Mixes the fog into a lit color. vertexFogFactor is the value from ComputeFogFactor in the vertex stage.
half3 PSXMixFog(half3 color, float3 positionWS, half vertexFogFactor)
{
#if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
    // Plain distance fog: identical to MixFog.
    float fog = 1.0 - ComputeFogIntensity(vertexFogFactor);

    if (_HexFogHeightDensity > 0.0 || _HexFogNoiseStrength > 0.0)
    {
        float3 toPixel = positionWS - _WorldSpaceCameraPos;
        float dist = length(toPixel);

        // Thicker near the base height, thinning exponentially above it, integrated over the view distance.
        float height = _HexFogHeightDensity * exp(-max(positionWS.y - _HexFogHeightBase, 0.0) * _HexFogHeightFalloff);
        float extra = 1.0 - exp(-height * dist);
        fog = fog + extra * (1.0 - fog);

        // Two octaves of world-space noise scrolled by the wind; mean ~1 so banks thicken and thin the fog.
        float3 p = (positionWS - _HexFogWind.xyz * _Time.y) * _HexFogNoiseScale;
        float n = PSXFogValueNoise(p) * 0.65 + PSXFogValueNoise(p * 2.03 + 17.0) * 0.35;
        fog = saturate(fog * lerp(1.0, n * 2.0, _HexFogNoiseStrength));
    }

    return lerp(color, unity_FogColor.rgb, half(fog));
#else
    return color;
#endif
}

#endif
