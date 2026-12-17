"""Builds SM_TowerWindow: a tall arched window in a stone frame (1.3 x 2.2 m, 0.25 m deep) whose pane glows candle orange.

Same local frame as SM_TowerDoor: origin at the bottom centre of the window on the wall face, +x out of the wall,
y up, z along the wall; the face is the plane x = 0. Frame and sill (M_CastleStone_Recess) around a 0.9 m wide opening
with a round arch; the pane is a flat slab on the glow material (M_TowerWindow_Glow, PSX Lit with a warm emission) and
dark wooden mullions (one vertical, two horizontal) cross it.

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
LIMITS = ((-0.06, 0.0, -0.66), (0.21, 2.21, 0.66))
HALF = 0.45                     # half the clear opening; also the arch radius
SPRING = 1.55                   # arch springing line
FRAME = 0.2
SILL_TOP = 0.12
BACK, FRONT, SILL_FRONT = -0.05, 0.14, 0.20
PANE_X = (0.04, 0.07)            # clear of the wall plane (x = 0) to avoid z-fighting
VOUSSOIRS = 7


def build(bm, rng):
    outer = HALF + FRAME
    door.add_prism(bm, [(-outer, 0.0), (outer, 0.0), (outer, SILL_TOP), (-outer, SILL_TOP)], BACK, SILL_FRONT)
    for sign in (-1, 1):
        z0, z1 = sorted((sign * HALF, sign * outer))
        door.add_prism(bm, [(z0, SILL_TOP), (z1, SILL_TOP), (z1, SPRING), (z0, SPRING)], BACK, FRONT)
    step = math.pi / VOUSSOIRS
    point = lambda radius, a: (radius * math.cos(a), SPRING + radius * math.sin(a))
    for k in range(VOUSSOIRS):
        a0, a1 = k * step, (k + 1) * step
        door.add_prism(bm, [point(HALF, a0), point(outer, a0), point(outer, a1), point(HALF, a1)], BACK, FRONT)

    # Glowing pane: rectangle plus the half disc of the arch (convex).
    pane = [(-HALF, SILL_TOP), (HALF, SILL_TOP)] + [point(HALF, math.pi * k / 8) for k in range(9)]
    door.add_prism(bm, pane, PANE_X[0], PANE_X[1], material=GLOW)

    # Wooden mullions in front of the pane.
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
