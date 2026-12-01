"""Generates SG_EarthOrb.shadergraph (URP Unlit, OPAQUE, no shadows) with the shared generator ../orb_graph.py.

Same structure as SG_WaterOrb: a vertex Custom Function (EarthOrb_Rough, a static roughness) that runs before the shared
snap, and one fragment Custom Function (EarthOrb_Surface). The order of the surface floats must match the argument order
of EarthOrb_Surface_float in EarthOrbCore.hlsl (colours first, then the floats); the vertex floats follow positionOS in
EarthOrb_Rough_float.

Opaque on purpose: a solid rock needs no blending, writes depth and sorts correctly against the orbiting chunks.

Usage: python generate_earth_orb_graph.py <out.shadergraph> <EarthOrbCore.hlsl guid>
"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import orb_graph  # noqa: E402

orb_graph.build({
    "prefix": "earthorb",
    "out_path": sys.argv[1],
    "include_guid": sys.argv[2],
    "surface_fn": "EarthOrb_Surface",
    "vertex_fn": "EarthOrb_Rough",
    "colors": [("RockDarkColor", (0.035, 0.026, 0.02, 1.0)), ("RockLightColor", (0.16, 0.125, 0.095, 1.0)),
               ("CrackColor", (1.0, 0.45, 0.05, 1.0)), ("CrackHotColor", (1.0, 0.78, 0.28, 1.0)),
               ("RimColor", (0.25, 0.17, 0.09, 1.0))],
    "floats": [("CrackScale", 2.6, "surface"), ("CrackWidth", 0.07, "surface"), ("CrackStrength", 1.0, "surface"),
               ("PulseSpeed", 0.25, "surface"), ("PulseDepth", 0.45, "surface"), ("FacetStrength", 0.75, "surface"),
               ("RimPower", 3.0, "surface"), ("RimStrength", 0.25, "surface"), ("ColorSteps", 4.0, "surface"),
               ("RoughAmplitude", 0.05, "vertex"), ("RoughFrequency", 3.0, "vertex"), ("RoughSeed", 7.0, "vertex")],
    "alpha_mode": 0,
    "surface_type": 0,
    "zwrite_control": 0,
})
