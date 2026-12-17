"""Builds SM_TowerWindow: a tall arched window in a stone frame (1.3 x 2.2 m, 0.25 m deep) whose pane glows candle orange.

Same local frame as SM_TowerDoor: origin at the bottom centre of the window on the wall face, +x out of the wall,
y up, z along the wall; the face is the plane x = 0. Frame and sill (M_CastleStone_Recess) around a 0.9 m wide opening
with a round arch, sunk 0.05 m into the wall and standing 0.35 m proud (sill 0.40). The reveal (jambs and arch soffit) is cut into
depth slices and strips so the per-vertex PSX lighting has vertices to catch a candle light placed in front of the pane
(the prefab carries that light at LIGHT). The pane is a flat slab set back at x 0.20..0.23 on the dim glass material
(M_TowerWindow_Glow) and dark wooden mullions (one vertical, two horizontal) sit just in front of it. Nothing visible is
closer than 0.2 m to the wall plane: PSX vertex snapping shifts the big wall triangles by decimetres at a distance.

    blender -b --factory-startup --python art/obstacles/build_tower_window.py
"""

import math
import os
import random
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402
import build_tower_door as door  # noqa: E402

GLOW = 6
EXTRA_MATERIALS = ("M_Obstacle_Planks_Dark", "M_CastleStone_Recess", "M_TowerWindow_Glow")
SEED = 7342
LIMITS = ((-0.06, 0.0, -0.66), (0.41, 2.21, 0.66))
HALF = 0.45                     # half the clear opening; also the arch radius
SPRING = 1.55                   # arch springing line
FRAME = 0.2
SILL_TOP = 0.12
BACK, FRONT, SILL_FRONT = -0.05, 0.35, 0.40
PANE_X = (0.20, 0.23)           # glass set well back in the reveal: nothing visible near the wall plane
LAYERS = (BACK, 0.05, 0.20, FRONT)   # depth slices of the frame, so the reveal has vertices for the per-vertex candle light
STRIPS = 6                      # slices of each jamb along y
VOUSSOIRS = 7
LIGHT = (0.33, 1.1, 0.0)        # candle light position (local), in the mouth of the reveal in front of the pane


def build(bm, rng):
    outer = HALF + FRAME
    point = lambda radius, a: (radius * math.cos(a), SPRING + radius * math.sin(a))
    door.add_prism(bm, [(-outer, 0.0), (outer, 0.0), (outer, SILL_TOP), (-outer, SILL_TOP)], BACK, SILL_FRONT)
    for x0, x1 in zip(LAYERS, LAYERS[1:]):
        for sign in (-1, 1):
            z0, z1 = sorted((sign * HALF, sign * outer))
            for k in range(STRIPS):
                y0 = SILL_TOP + (SPRING - SILL_TOP) * k / STRIPS
                y1 = SILL_TOP + (SPRING - SILL_TOP) * (k + 1) / STRIPS
                door.add_prism(bm, [(z0, y0), (z1, y0), (z1, y1), (z0, y1)], x0, x1)
        step = math.pi / VOUSSOIRS
        for k in range(VOUSSOIRS):
            a0, a1 = k * step, (k + 1) * step
            door.add_prism(bm, [point(HALF, a0), point(outer, a0), point(outer, a1), point(HALF, a1)], x0, x1)

    # Dim glass: rectangle plus the half disc of the arch (convex).
    pane = [(-HALF, SILL_TOP), (HALF, SILL_TOP)] + [point(HALF, math.pi * k / 8) for k in range(9)]
    door.add_prism(bm, pane, PANE_X[0], PANE_X[1], material=GLOW)

    # Wooden mullions just in front of the pane.
    materials = {key: door.DOOR for key in ("+x", "-x", "+y", "-y", "+z", "-z")}
    top = SPRING + HALF - 0.02
    door.add_slab_axes(bm, rng, (PANE_X[1] - 0.005, SILL_TOP, -0.02), (PANE_X[1] + 0.04, top, 0.02), 2, 0, 1, 3, 0.003, materials)
    for y in (0.75, SPRING):
        door.add_slab_axes(bm, rng, (PANE_X[1] - 0.005, y - 0.025, -HALF + 0.01), (PANE_X[1] + 0.04, y + 0.025, HALF - 0.01),
                           2, 0, 1, 3, 0.003, materials)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bm = kit.new_bmesh()
    build(bm, random.Random(SEED))
    kit.finish("SM_TowerWindow", bm, (0, 0, 0), tolerance=0.001, limits=LIMITS, extra_materials=EXTRA_MATERIALS)


main()
