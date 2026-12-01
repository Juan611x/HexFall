// Math of the hit shell (SG_HitShell), kept out of the graph. Called from Custom Function nodes in File mode:
// the function names below are the node names plus "_float".
//
//  HitShell_Vertex   vertex stage. Inflates the mesh along its object-space normal so the shell floats just off the
//                    target's own surface, then applies the PSX vertex snap from the wind shield's shared include.
//  HitShell_Surface  fragment stage. A noisy sphere around the hit point (object space, so it follows the target) that
//                    grows with progress; inside it a procedural 3D pattern in world space (no model UVs) scrolled
//                    along the flow direction and stretched along it (_Stretch), so fire reads as rising tongues. Optional
//                    controls: _Cells blends toward bright cell borders (rock cracks), _Swirl rotates the pattern around
//                    the flow axis (air bands). Colour ramp A -> B by pattern intensity, fresnel rim, posterised alpha,
//                    everything times fade. The defaults (_Stretch 0.6, _Cells 0, _Swirl 0) are the original fire math.
//
// One 3D value-noise pair per pixel, no texture, no compute: WebGL2 friendly.

#ifndef HEXFALL_HIT_SHELL_CORE_INCLUDED
#define HEXFALL_HIT_SHELL_CORE_INCLUDED

#include "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl"

// normalize() that returns zero for a zero-length input instead of NaN.
float3 HitShell_SafeNormalize(float3 v)
{
    float l2 = dot(v, v);
    return l2 > 1e-12 ? v * rsqrt(l2) : float3(0, 0, 0);
}

// Cellular pattern: 1 on the borders between 3D hashed cells, 0 inside them. 3x3x3 neighbourhood, no texture.
float HitShell_Cracks(float3 p)
{
    float3 cell = floor(p);
    float3 local = p - cell;
    float f1 = 8.0;
    float f2 = 8.0;
    for (int z = -1; z <= 1; z++)
    {
        for (int y = -1; y <= 1; y++)
        {
            for (int x = -1; x <= 1; x++)
            {
                float3 offset = float3(x, y, z);
                float3 c = cell + offset;
                float3 jitter = float3(WS_Hash(c), WS_Hash(c + 17.3), WS_Hash(c + 41.7));
                float d = distance(offset + jitter, local);
                if (d < f1) { f2 = f1; f1 = d; }
                else if (d < f2) { f2 = d; }
            }
        }
    }
    return 1.0 - smoothstep(0.0, 0.22, f2 - f1);
}

void HitShell_Vertex_float(float3 positionOS, float3 normalOS, float inflate, float2 resolution, out float3 outPositionOS)
{
    float3 inflated = positionOS + HitShell_SafeNormalize(normalOS) * inflate;
    WindShield_Snap_float(inflated, resolution, outPositionOS);
}

void HitShell_Surface_float(
    float3 positionOS, float3 normalOS, float4 hitPoint, float4 flowDir, float4 colorA, float4 colorB,
    float progress, float fade, float maxRadius, float edgeNoise, float flowSpeed, float rimPower, float seed,
    float patternScale, float alphaSteps, float stretch, float cells, float swirl,
    out float3 color, out float alpha)
{
#ifdef SHADERGRAPH_PREVIEW
    float3 positionWS = positionOS;
    float3 normalWS = HitShell_SafeNormalize(normalOS);
    float3 viewDir = float3(0, 0, 1);
    float time = 0.0;
#else
    float3 positionWS = TransformObjectToWorld(positionOS);
    float3 normalWS = TransformObjectToWorldNormal(HitShell_SafeNormalize(normalOS));
    float3 viewDir = normalize(_WorldSpaceCameraPos - positionWS);
    float time = _Time.y;
#endif

    float3 seedOffset = float3(seed * 7.13, seed * 3.71, seed * 5.29);

    // Growing sphere with a ragged border: noise moves the edge in and out by up to edgeNoise of the radius.
    float radius = lerp(0.0, maxRadius, saturate(progress));
    float rag = (WS_Noise(positionWS * (patternScale * 1.7) + seedOffset + 31.0) - 0.5) * 2.0;
    float reach = radius * (1.0 + rag * edgeNoise);
    float soft = max(maxRadius * 0.12, 1e-4);
    float inside = saturate((reach - distance(positionOS, hitPoint.xyz)) / soft) * step(1e-4, progress);

    // Pattern: world-space noise stretched along the flow direction and scrolled along it.
    float3 flow = normalize(flowDir.xyz + float3(0, 1e-5, 0));
    float3 p = positionWS * patternScale;
    if (swirl != 0.0)                               // rotate around the flow axis, more with height and over time
    {
        float h = dot(p, flow);
        float angle = swirl * (h * 0.9 + time * flowSpeed * 0.35);
        float3 perp = p - flow * h;
        p = flow * h + perp * cos(angle) + cross(flow, perp) * sin(angle);
    }
    p -= flow * (dot(p, flow) * stretch);           // compress along the flow: features stretch into tongues
    p -= flow * (time * flowSpeed);                 // and travel along it
    float n = WS_Noise(p + seedOffset) * 0.65 + WS_Noise(p * 2.3 + seedOffset * 1.7 + 11.0) * 0.35;
    float tongue = smoothstep(0.32, 0.78, n);
    if (cells > 0.0)                                // blend toward bright cell borders
        tongue = lerp(tongue, HitShell_Cracks(p + seedOffset), saturate(cells));

    float nDotV = saturate(dot(normalize(normalWS), viewDir));
    float rim = pow(1.0 - nDotV, max(rimPower, 0.1));

    float mask = saturate(inside * (0.22 + tongue * 0.9) + inside * rim * 0.5) * saturate(fade);
    if (alphaSteps >= 2.0)
        mask = floor(mask * alphaSteps + 0.5) / alphaSteps;

    color = lerp(colorA.rgb, colorB.rgb, tongue) * (1.0 + rim * 0.6);
    alpha = colorA.a * mask;
}

#endif
