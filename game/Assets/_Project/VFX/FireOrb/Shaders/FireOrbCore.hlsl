// Math of the fire orb (SG_FireOrb), kept out of the graph. Called from a Custom Function node in File mode: the
// function name below is the node name plus "_float". The vertex snap is the wind shield's shared WindShield_Snap node.
//
//  FireOrb_Surface  fragment stage. A solid, glowing fireball on the wind shield's smooth sphere:
//    - flame noise is sampled from the object-space direction (no mesh UVs, so nothing pinches at the poles);
//    - it rises: two noise layers scroll upward through the sphere (-Y in noise space), the second one faster and finer.
//      The scroll uses a flow-map phase: two copies of each layer, half a cycle apart, are cross-faded, and the phase is
//      frac(time * speed). Time never grows inside the noise, so it stays precise in long WebGL sessions and the
//      loop has no visible seam;
//    - heat = noise + facing the camera, posterised to _ColorSteps (PSX) and mapped to core (yellow/white) -> mid (orange)
//      -> edge (red);
//    - fresnel rim: brighter and more opaque at the silhouette;
//    - _TipFade thins the top of the orb into ragged tongues (alpha cut by the noise), posterised to _AlphaSteps.
//
// Additive blending (set on the graph): overlapping hot layers add up to a glowing core and the dark edge of the ramp
// simply disappears against dark ground, so it reads as light rather than as a painted ball. Two noise layers, four
// noise evaluations, no texture, no compute: WebGL2 friendly.

#ifndef HEXFALL_FIRE_ORB_CORE_INCLUDED
#define HEXFALL_FIRE_ORB_CORE_INCLUDED

#include "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl"

// One rising noise layer: the sample point slides down the noise field as the phase advances, which moves the
// pattern up the sphere. Two copies half a cycle apart cross-fade so the wrap of frac() is invisible.
float FireOrb_Layer(float3 dir, float scale, float cycle, float offset)
{
    float phaseA = frac(cycle + offset);
    float phaseB = frac(cycle + offset + 0.5);
    float3 p = dir * scale;
    float a = WS_Noise(p - float3(0.0, phaseA * 1.5, 0.0) + offset * 7.0);
    float b = WS_Noise(p - float3(0.0, phaseB * 1.5, 0.0) + offset * 7.0 + 3.7);
    float weightA = 1.0 - abs(2.0 * phaseA - 1.0);
    return lerp(b, a, weightA);
}

float FireOrb_Steps(float value, float steps)
{
    return steps >= 2.0 ? floor(saturate(value) * steps + 0.5) / steps : saturate(value);
}

void FireOrb_Surface_float(
    float3 positionOS, float4 coreColor, float4 midColor, float4 edgeColor, float flowSpeed, float noiseScale,
    float rimPower, float rimStrength, float colorSteps, float alphaSteps, float tipFade,
    out float3 color, out float alpha)
{
#ifdef SHADERGRAPH_PREVIEW
    float3 viewDir = float3(0, 0, 1);
    float3 normalWS = normalize(positionOS);
    float time = 0.0;
#else
    float3 viewDir = normalize(_WorldSpaceCameraPos - TransformObjectToWorld(positionOS));
    float3 normalWS = TransformObjectToWorldNormal(normalize(positionOS));
    float time = _Time.y;
#endif

    float3 dir = normalize(positionOS);
    float cycle = time * flowSpeed;

    // Two layers: a broad slow one and a finer, faster one. Together they make the licking tongues.
    float broad = FireOrb_Layer(dir, noiseScale, cycle, 0.0);
    float fine = FireOrb_Layer(dir, noiseScale * 2.3, cycle * 1.7, 0.31);
    float flame = smoothstep(0.22, 0.85, broad * 0.6 + fine * 0.4); // contrast: clear tongues, not a haze

    // Fresnel: 0 facing the camera, 1 at the silhouette.
    float nDotV = saturate(dot(normalize(normalWS), viewDir));
    float rim = pow(1.0 - nDotV, max(rimPower, 0.1));

    // Heat: the noise lifts it, facing the camera gives the hot core, the bottom is hotter than the top.
    float height01 = dir.y * 0.5 + 0.5;
    float heat = saturate(flame * 0.95 + nDotV * 0.3 - height01 * 0.25 - 0.12);
    heat = FireOrb_Steps(heat, colorSteps);

    // Core -> mid -> edge ramp (edge is the coolest).
    float3 ramp = lerp(edgeColor.rgb, midColor.rgb, saturate(heat * 2.0));
    ramp = lerp(ramp, coreColor.rgb, saturate(heat * 2.0 - 1.0));
    color = ramp * (1.0 + rim * rimStrength);

    // Opacity: a solid body, more at the silhouette, with the top cut into tongues by the noise.
    float cut = saturate((flame - height01 * 0.9 + 0.55) * 4.0);
    float tongues = lerp(1.0, cut, saturate(tipFade) * smoothstep(0.25, 0.85, height01));
    float body = saturate(0.55 + heat * 0.45 + rim * rimStrength * 0.4);
    alpha = FireOrb_Steps(body * tongues, alphaSteps) * coreColor.a;
}

#endif
