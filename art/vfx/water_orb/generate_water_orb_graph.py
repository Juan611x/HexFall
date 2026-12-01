"""Generates SG_WaterOrb.shadergraph (URP Unlit, alpha blended, no shadows) with the shared generator ../orb_graph.py.

Same structure as SG_FireOrb plus a vertex Custom Function (WaterOrb_Wobble) that runs before the shared snap.
The order of the surface floats must match the argument order of WaterOrb_Surface_float in WaterOrbCore.hlsl.

Usage: python generate_water_orb_graph.py <out.shadergraph> <WaterOrbCore.hlsl guid>
"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import orb_graph  # noqa: E402

orb_graph.build({
    "prefix": "waterorb",
    "out_path": sys.argv[1],
    "include_guid": sys.argv[2],
    "surface_fn": "WaterOrb_Surface",
    "vertex_fn": "WaterOrb_Wobble",
    "colors": [("DeepColor", (0.01, 0.07, 0.38, 1.0)), ("ShallowColor", (0.05, 0.32, 0.75, 1.0)),
               ("CausticColor", (0.45, 0.85, 1.0, 1.0)), ("RimColor", (1.0, 1.0, 1.0, 1.0))],
    "floats": [("FlowSpeed", 0.5, "surface"), ("CausticScale", 3.0, "surface"), ("CausticWidth", 0.08, "surface"),
               ("CausticStrength", 0.85, "surface"), ("RimPower", 3.2, "surface"), ("RimStrength", 0.7, "surface"),
               ("BodyAlpha", 0.7, "surface"), ("ColorSteps", 5.0, "surface"), ("AlphaSteps", 5.0, "surface"),
               ("WobbleAmplitude", 0.04, "vertex"), ("WobbleSpeed", 0.6, "vertex"), ("WobbleFrequency", 2.0, "vertex")],
    "alpha_mode": 0,
})
