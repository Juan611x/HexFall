// Math of the earth orb (SG_EarthOrb), kept out of the graph. Called from Custom Function nodes in File mode: the
// function names below are the node names plus "_float". The vertex snap is the wind shield's shared WindShield_Snap node.
//
//  EarthOrb_Rough    vertex stage, before the snap. A small STATIC roughness: the vertex moves along its own direction by
//                    a fraction of the radius (_RoughAmplitude) following a value noise of the object-space direction,
//                    offset by a seed (_RoughSeed). It never moves (no time) and the offset depends only on the
//                    position, so vertices duplicated along UV seams stay together. Scale independent, no UVs.
//  EarthOrb_Surface  fragment stage. A solid rock on the wind shield's smooth sphere:
//    - facets: the surface normal is blended (_FacetStrength) with the flat normal of the screen-space derivatives, so
//      the rock shades in flat patches; a fixed light direction, posterised to _ColorSteps (PSX), dark -> light rock
//      with slow noise patches;
//    - cracks are the borders of a static 3D Voronoi (F2 - F1 close to 0, see OrbVoronoi.hlsl) sampled from the
//      object-space direction (no mesh UVs, so nothing pinches at the poles); a second, finer layer adds hairlines;
//    - the cracks glow amber and pulse slowly: a sine of frac(wrapped time * speed) offset by a slow noise of the
//      direction, so neighbouring regions breathe out of phase. Time is wrapped (fmod 100 s) BEFORE it is multiplied
//      by the speed and only integer harmonics are used, so the wrap is seamless exactly when speed * 100 is a whole
//      number (a multiple of 0.01 cycles per second); time never grows inside the animation (precise on WebGL);
//    - a subtle warm fresnel rim, alpha 1.
//
// Opaque (set on the graph): a solid rock needs no blending, sorts correctly against the orbiting chunks and particles
// and writes depth. 54 cell evaluations, no texture, no compute: WebGL2 friendly for a single small sphere.

#ifndef HEXFALL_EARTH_ORB_CORE_INCLUDED
#define HEXFALL_EARTH_ORB_CORE_INCLUDED

#include "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl"
#include "Assets/_Project/VFX/WindShield/Shaders/OrbVoronoi.hlsl"

#define EARTHORB_TAU 6.2831853
#define EARTHORB_TIME_WRAP 100.0

float3 EarthOrb_Direction(float3 positionOS)
{
    return positionOS * rsqrt(max(dot(positionOS, positionOS), 1e-8));
}

float EarthOrb_Steps(float value, float steps)
{
    return steps >= 2.0 ? floor(saturate(value) * steps + 0.5) / steps : saturate(value);
}

void EarthOrb_Rough_float(float3 positionOS, float amplitude, float frequency, float seed, out float3 roughOS)
{
    float3 dir = EarthOrb_Direction(positionOS);
    float n = WS_Noise(dir * frequency + seed * 1.37);
    roughOS = positionOS * (1.0 + amplitude * (n * 2.0 - 1.0));
}

void EarthOrb_Surface_float(
    float3 positionOS, float4 rockDarkColor, float4 rockLightColor, float4 crackColor, float4 crackHotColor, float4 rimColor,
    float crackScale, float crackWidth, float crackStrength, float pulseSpeed, float pulseDepth, float facetStrength,
    float rimPower, float rimStrength, float colorSteps,
    out float3 color, out float alpha)
{
#ifdef SHADERGRAPH_PREVIEW
    float3 viewDir = float3(0, 0, 1);
    float3 normalWS = normalize(positionOS);
    float3 positionWS = positionOS;
    float time = 0.0;
#else
    float3 positionWS = TransformObjectToWorld(positionOS);
    float3 viewDir = normalize(_WorldSpaceCameraPos - positionWS);
    float3 normalWS = TransformObjectToWorldNormal(normalize(positionOS));
    float time = fmod(_Time.y, EARTHORB_TIME_WRAP);
#endif

    float3 dir = EarthOrb_Direction(positionOS);
    normalWS = normalize(normalWS);

    // Facets: blend the smooth normal with the flat normal of the screen-space derivatives (facing the same way).
    float3 flatN = cross(ddy(positionWS), ddx(positionWS));
    flatN = flatN * rsqrt(max(dot(flatN, flatN), 1e-12));
    flatN = dot(flatN, normalWS) < 0.0 ? -flatN : flatN;
    float3 n = normalize(lerp(normalWS, flatN, saturate(facetStrength)));

    // Rock: fixed light, posterised, with slow patches and a finer grain.
    float3 lightDir = normalize(float3(0.45, 0.85, 0.35));
    float shade = dot(n, lightDir) * 0.5 + 0.5;
    float patches = WS_Noise(dir * 2.2 + 3.1);
    float grain = WS_Noise(dir * 7.0 + 11.7);
    float tone = EarthOrb_Steps(shade * 0.7 + (patches - 0.5) * 0.5 + (grain - 0.5) * 0.25 - 0.1, colorSteps);
    float3 rock = lerp(rockDarkColor.rgb, rockLightColor.rgb, tone);

    // Cracks: static Voronoi borders (phase 0), a coarse layer and a finer, fainter one.
    float width = max(crackWidth, 0.001);
    float edge1 = OrbVoronoi_Edge(dir * crackScale, 0.0);
    float edge2 = OrbVoronoi_Edge(dir * crackScale * 2.1 + 3.7, 0.0);
    float lines = 1.0 - smoothstep(0.0, width, edge1);
    lines = saturate(lines + (1.0 - smoothstep(0.0, width * 0.8, edge2)) * 0.35);
    float halo = 1.0 - smoothstep(0.0, width * 3.5, edge1);

    // Slow pulse, out of phase from region to region (integer harmonics only: seamless time wrap).
    float phase = frac(time * pulseSpeed);
    float region = WS_Noise(dir * 1.4 + 9.0);
    float pulse = 0.5 + 0.5 * sin(EARTHORB_TAU * (phase + region));
    float depth = saturate(pulseDepth);
    float glow = lines * crackStrength * (1.0 - depth + depth * pulse);
    float mask = EarthOrb_Steps(glow, colorSteps);
    float3 crack = lerp(crackColor.rgb, crackHotColor.rgb, EarthOrb_Steps(pulse * lines, colorSteps));

    // Warm halo of the glowing cracks on the nearby rock, then the cracks themselves.
    float3 lit = rock + crackColor.rgb * halo * 0.18 * (1.0 - depth + depth * pulse);
    float3 painted = lerp(lit, crack, saturate(mask));

    // Fresnel: 0 facing the camera, 1 at the silhouette; kept subtle.
    float nDotV = saturate(dot(normalWS, viewDir));
    float rim = pow(1.0 - nDotV, max(rimPower, 0.1));
    color = painted + rimColor.rgb * rim * rimStrength;
    alpha = 1.0;
}

#endif
