"""Generates SG_FireOrb.shadergraph (URP Unlit, additive, no shadows) with the shared generator ../orb_graph.py.

Usage: python generate_fire_orb_graph.py <out.shadergraph> <FireOrbCore.hlsl guid>
"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import orb_graph  # noqa: E402

orb_graph.build({
    "prefix": "fireorb",
    "out_path": sys.argv[1],
    "include_guid": sys.argv[2],
    "surface_fn": "FireOrb_Surface",
    "colors": [("CoreColor", (1.0, 0.92, 0.45, 1.0)), ("MidColor", (1.0, 0.42, 0.06, 1.0)), ("EdgeColor", (0.72, 0.07, 0.02, 1.0))],
    "floats": [("FlowSpeed", 0.9, "surface"), ("NoiseScale", 3.6, "surface"), ("RimPower", 2.5, "surface"),
               ("RimStrength", 0.8, "surface"), ("ColorSteps", 4.0, "surface"), ("AlphaSteps", 5.0, "surface"),
               ("TipFade", 0.6, "surface")],
    "alpha_mode": 2,
})
