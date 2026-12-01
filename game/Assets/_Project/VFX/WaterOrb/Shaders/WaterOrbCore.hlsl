// Math of the water orb (SG_WaterOrb), kept out of the graph. Called from Custom Function nodes in File mode: the
// function names below are the node names plus "_float". The vertex snap is the wind shield's shared WindShield_Snap node.
//
//  WaterOrb_Wobble   vertex stage, before the snap. A gentle jelly-like wobble: the vertex moves along its own direction
//                    by a small fraction of the radius (_WobbleAmplitude), following two travelling sine waves over the
//                    object-space direction. Scale independent, no UVs.
//  WaterOrb_Surface  fragment stage. A translucent water ball on the wind shield's smooth sphere:
//    - caustic lines are the borders of a 3D Voronoi pattern (F2 - F1 close to 0) sampled from the object-space
//      direction (no mesh UVs, so nothing pinches at the poles); two layers, the second one finer and twice as fast;
//    - the cell points move on small closed loops: sin(2 pi (phase + hash)). The phase is frac(wrapped time * speed), so
//      time never grows inside the animation (precise in long WebGL sessions). The loop is periodic in whole cycles,
//      and time is wrapped (fmod 100 s) BEFORE it is multiplied by a speed, so the wrap is seamless exactly when
//      speed * 100 is a whole number (a multiple of 0.01 cycles per second); the second layer and the wobble's second
//      wave use integer multiples of the phase, so they stay seamless too;
//    - body colour runs deep -> shallow by height, facing the camera and a slow noise, posterised to _ColorSteps (PSX);
//      the caustic lines are painted over it in the caustic colour; a white fresnel rim brightens the silhouette;
//    - alpha = _BodyAlpha + caustics + rim, posterised to _AlphaSteps.
//
// Alpha blending (set on the graph): the ball is translucent water over the ground, not light, so it is not additive.
// 54 cell evaluations, no texture, no compute: WebGL2 friendly for a single small sphere.

#ifndef HEXFALL_WATER_ORB_CORE_INCLUDED
#define HEXFALL_WATER_ORB_CORE_INCLUDED

#include "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl"

#define WATERORB_TAU 6.2831853
#define WATERORB_TIME_WRAP 100.0

float3 WaterOrb_Direction(float3 positionOS)
{
    return positionOS * rsqrt(max(dot(positionOS, positionOS), 1e-8));
}

// The moving feature point of a Voronoi cell, inside the cell, on a closed loop of one cycle.
float3 WaterOrb_CellPoint(float3 cell, float phase)
{
    float3 h = float3(WS_Hash(cell), WS_Hash(cell + 17.31), WS_Hash(cell + 41.77));
    return 0.5 + 0.5 * sin(WATERORB_TAU * (phase + h));
}

// F2 - F1 of a 3D Voronoi pattern: near 0 on the borders between cells.
float WaterOrb_VoronoiEdge(float3 p, float phase)
{
    float3 baseCell = floor(p);
    float3 local = p - baseCell;
    float d1 = 8.0;
    float d2 = 8.0;
    [unroll]
    for (int z = -1; z <= 1; z++)
    {
        [unroll]
        for (int y = -1; y <= 1; y++)
        {
            [unroll]
            for (int x = -1; x <= 1; x++)
            {
                float3 offset = float3(x, y, z);
                float3 delta = offset + WaterOrb_CellPoint(baseCell + offset, phase) - local;
                float d = dot(delta, delta);
                if (d < d1)
                {
                    d2 = d1;
                    d1 = d;
                }
                else if (d < d2)
                {
                    d2 = d;
                }
            }
        }
    }
    return sqrt(d2) - sqrt(d1);
}

float WaterOrb_Steps(float value, float steps)
{
    return steps >= 2.0 ? floor(saturate(value) * steps + 0.5) / steps : saturate(value);
}

void WaterOrb_Wobble_float(float3 positionOS, float amplitude, float speed, float frequency, out float3 wobbledOS)
{
#ifdef SHADERGRAPH_PREVIEW
    float time = 0.0;
#else
    float time = fmod(_Time.y, WATERORB_TIME_WRAP);
#endif
    float phase = frac(time * speed);
    float3 dir = WaterOrb_Direction(positionOS);
    float waveA = sin(WATERORB_TAU * (phase + dot(dir, float3(0.83, 0.31, 0.47)) * frequency));
    float waveB = sin(WATERORB_TAU * (phase * 2.0 + dot(dir, float3(-0.29, 0.71, -0.64)) * frequency * 1.7));
    wobbledOS = positionOS * (1.0 + amplitude * (waveA * 0.6 + waveB * 0.4));
}

void WaterOrb_Surface_float(
    float3 positionOS, float4 deepColor, float4 shallowColor, float4 causticColor, float4 rimColor,
    float flowSpeed, float causticScale, float causticWidth, float causticStrength, float rimPower, float rimStrength,
    float bodyAlpha, float colorSteps, float alphaSteps,
    out float3 color, out float alpha)
{
#ifdef SHADERGRAPH_PREVIEW
    float3 viewDir = float3(0, 0, 1);
    float3 normalWS = normalize(positionOS);
    float time = 0.0;
#else
    float3 viewDir = normalize(_WorldSpaceCameraPos - TransformObjectToWorld(positionOS));
    float3 normalWS = TransformObjectToWorldNormal(normalize(positionOS));
    float time = fmod(_Time.y, WATERORB_TIME_WRAP);
#endif

    float3 dir = WaterOrb_Direction(positionOS);

    // Caustic lines: two Voronoi layers, the second finer and twice as fast.
    float phase1 = frac(time * flowSpeed);
    float phase2 = frac(time * flowSpeed * 2.0);
    float width = max(causticWidth, 0.001);
    float edge1 = WaterOrb_VoronoiEdge(dir * causticScale, phase1);
    float edge2 = WaterOrb_VoronoiEdge(dir * causticScale * 1.7 + 5.3, phase2);
    float lines = 1.0 - smoothstep(0.0, width, edge1);
    lines = saturate(lines + (1.0 - smoothstep(0.0, width, edge2)) * 0.45);
    float caustic = WaterOrb_Steps(lines * causticStrength, colorSteps);

    // Fresnel: 0 facing the camera, 1 at the silhouette.
    float nDotV = saturate(dot(normalize(normalWS), viewDir));
    float rim = pow(1.0 - nDotV, max(rimPower, 0.1));

    // Body: deeper at the bottom and at the silhouette, lighter on top and where it faces the camera, slow patches.
    float height01 = dir.y * 0.5 + 0.5;
    float patches = WS_Noise(dir * 1.8);
    float tone = WaterOrb_Steps(height01 * 0.45 + nDotV * 0.4 + (patches - 0.5) * 0.35 + 0.1, colorSteps);
    float3 body = lerp(deepColor.rgb, shallowColor.rgb, tone);
    float3 painted = lerp(body, causticColor.rgb, saturate(caustic));
    color = painted + rimColor.rgb * rim * rimStrength;

    float opacity = bodyAlpha + caustic * 0.35 + rim * rimStrength * 0.4;
    alpha = WaterOrb_Steps(opacity, alphaSteps) * deepColor.a;
}

#endif
