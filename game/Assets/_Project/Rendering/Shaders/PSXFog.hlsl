// Shared fog for the PSX shaders: Unity's distance fog (kept per vertex, PS1-style) plus a per-pixel
// ground fog layer with its own color. The layer thins out exponentially with world height and drifting noise
// banks modulate only it, so walls, trees and the sky above stay clear. The _HexFog* globals are
// published by EnvironmentApplier from the EnvironmentProfile. With height density 0 the result equals
// MixFog, so scenes that do not use the layer look exactly as before.
#ifndef HEXFALL_PSX_FOG_INCLUDED
#define HEXFALL_PSX_FOG_INCLUDED

float _HexFogHeightDensity;   // ground fog thickness per metre of view distance; 0 = off
float _HexFogHeightBase;      // world height with full thickness
float _HexFogHeightFalloff;   // exponential rate per metre: density halves every ln2/falloff m above the base
float _HexFogHeightMaxOpacity; // cap on how much the layer can cover a pixel (0..1)
float _HexFogNoiseScale;      // noise frequency (1/m)
float _HexFogNoiseStrength;   // 0 = uniform, 1 = banks can clear completely
float4 _HexFogWind;           // xyz = drift in m/s
float4 _HexFogHeightColor;    // rgb = ground fog color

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
    if (_HexFogHeightDensity > 0.0)
    {
        // Exponential height fog: density(y) = D * exp(-falloff * (y - base)), with no upper cutoff, so the
        // layer fades smoothly forever instead of ending on a line (and follows hills, since it depends on
        // the pixel's world height, not on a fixed band). The optical depth is integrated analytically along
        // the camera -> pixel ray: dist * D * (dc - dp) / (falloff * (Py - Cy)), where dc / dp are the
        // exponentials at the camera and at the pixel. Exponents are clamped so a camera far below the
        // base cannot overflow.
        float3 toPixel = positionWS - _WorldSpaceCameraPos;
        float dist = length(toPixel);
        float k = _HexFogHeightFalloff;
        float dc = exp(min(-k * (_WorldSpaceCameraPos.y - _HexFogHeightBase), 20.0));
        float dp = exp(min(-k * (positionWS.y - _HexFogHeightBase), 20.0));
        float t = k * toPixel.y;
        // When the ray is (almost) level the average density is just the one at the camera.
        float avg = abs(t) < 1e-3 ? dc : (dc - dp) / t;
        float ground = 1.0 - exp(-_HexFogHeightDensity * dist * max(avg, 0.0));

        // Two octaves of world-space noise scrolled by the wind; mean ~1 so banks thicken and thin the layer.
        float3 p = (positionWS - _HexFogWind.xyz * _Time.y) * _HexFogNoiseScale;
        float n = PSXFogValueNoise(p) * 0.65 + PSXFogValueNoise(p * 2.03 + 17.0) * 0.35;
        ground = saturate(ground * lerp(1.0, n * 2.0, _HexFogNoiseStrength));

        // Cap so the layer never turns the floor fully opaque.
        ground = min(ground, _HexFogHeightMaxOpacity);

        color = lerp(color, _HexFogHeightColor.rgb, half(ground));
    }

    // Distance fog on top: identical to MixFog, so far away still fades to the fog color.
    return MixFog(color, vertexFogFactor);
#else
    return color;
#endif
}

#endif
