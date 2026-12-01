// Moving 3D Voronoi shared by the pickup orbs (water caustics, earth cracks), so it is not duplicated per orb.
//
//  OrbVoronoi_CellPoint  the feature point of a cell, inside the cell, on a closed loop of one cycle:
//                        0.5 + 0.5 sin(2 pi (phase + hash)). phase 0 (or any constant) gives a static pattern.
//  OrbVoronoi_Edge       F2 - F1 of the 3D pattern: near 0 on the borders between cells (27 cell evaluations).
//
// Callers sample it from the object-space direction (no UVs, no pole pinch) and feed it a phase they wrapped
// themselves (frac(wrapped time * speed)), so time never grows inside the animation.

#ifndef HEXFALL_ORB_VORONOI_INCLUDED
#define HEXFALL_ORB_VORONOI_INCLUDED

#include "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl"

#define ORBVORONOI_TAU 6.2831853

float3 OrbVoronoi_CellPoint(float3 cell, float phase)
{
    float3 h = float3(WS_Hash(cell), WS_Hash(cell + 17.31), WS_Hash(cell + 41.77));
    return 0.5 + 0.5 * sin(ORBVORONOI_TAU * (phase + h));
}

float OrbVoronoi_Edge(float3 p, float phase)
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
                float3 delta = offset + OrbVoronoi_CellPoint(baseCell + offset, phase) - local;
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

#endif
