// Shared fog for the PSX shaders: Unity's distance fog (kept per vertex, PS1-style) plus a per-pixel
// ground fog layer with its own color. The layer thins out exponentially with world height and drifting noise
// banks modulate only it (raymarched through the layer, so it reads as volume), so walls, trees and the sky above stay clear. The _HexFog* globals are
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
// positionSS is the pixel's screen position (SV_POSITION.xy); it only seeds the ray dither.
half3 PSXMixFog(half3 color, float3 positionWS, half vertexFogFactor, float2 positionSS)
{
#if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
    if (_HexFogHeightDensity > 0.0)
    {
        // Raymarched ground layer. Density at height y is D * exp(-falloff * (y - base)) times a drifting
        // noise modulation, with no hard cutoff, so the layer fades smoothly and follows hills (it depends
        // on world height, not on a fixed band). Sampling the noise along the camera -> pixel ray, not just
        // at the surface point, is what makes the banks read as volumes with parallax instead of a pattern
        // painted on the floor.
        float3 toPixel = positionWS - _WorldSpaceCameraPos;
        float dist = max(length(toPixel), 1e-4);
        float3 dir = toPixel / dist;
        float k = max(_HexFogHeightFalloff, 1e-3);

        // Only the part of the ray under the layer top matters: above it the density is below ~2%.
        float top = _HexFogHeightBase + clamp(3.9 / k, 0.5, 30.0);
        float s0 = 0.0;
        float s1 = dist;
        if (dir.y > 1e-4)
            s1 = min(dist, (top - _WorldSpaceCameraPos.y) / dir.y);
        else if (dir.y < -1e-4)
            s0 = max(0.0, (top - _WorldSpaceCameraPos.y) / dir.y);
        else if (_WorldSpaceCameraPos.y > top)
            s1 = 0.0;

        float opticalDepth = 0.0;
        if (s1 > s0)
        {
            const int STEPS = 8;
            float stepLen = (s1 - s0) / STEPS;
            // Interleaved gradient noise offsets where the samples fall so the stepping turns into fine dither.
            float jitter = frac(52.9829189 * frac(dot(positionSS, float2(0.06711056, 0.00583715))));
            [unroll]
            for (int i = 0; i < STEPS; i++)
            {
                float3 pos = _WorldSpaceCameraPos + dir * (s0 + (i + jitter) * stepLen);
                float density = _HexFogHeightDensity * exp(min(-k * (pos.y - _HexFogHeightBase), 20.0));
                // Two octaves of world-space noise scrolled by the wind; mean ~1 so banks thicken and thin the layer.
                float3 p = (pos - _HexFogWind.xyz * _Time.y) * _HexFogNoiseScale;
                float n = PSXFogValueNoise(p) * 0.65 + PSXFogValueNoise(p * 2.03 + 17.0) * 0.35;
                opticalDepth += density * lerp(1.0, n * 2.0, _HexFogNoiseStrength) * stepLen;
            }
        }

        // Cap so the layer never turns the floor fully opaque.
        float ground = min(1.0 - exp(-opticalDepth), _HexFogHeightMaxOpacity);

        color = lerp(color, _HexFogHeightColor.rgb, half(ground));
    }

    // Distance fog on top: identical to MixFog, so far away still fades to the fog color.
    return MixFog(color, vertexFogFactor);
#else
    return color;
#endif
}

#endif
