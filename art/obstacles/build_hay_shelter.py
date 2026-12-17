"""Builds SM_HayShelter: a lean-to shelter for the tutorial courtyard's south-east corner (3.2 x 5.6 x 3.2 m).

Local frame (Unity axes): origin at the bottom centre of the footprint, +x east, +z north (open front),
y up. The back (z = -1.6) leans on the south wall and the east side (x = +1.6) touches the east wall,
so everything stays inside x <= 1.6 and z >= -1.6.

Two front posts carry a beam with a crossed-brace X under it; thin rafters run from a ledger at the wall
down over the beam, and rough-hewn planks lie on top, sloped like a lean-to. The lighter wood tint is a
material remap in Unity (M_Obstacle_*_Light), not part of this script.

    blender -b --factory-startup --python art/obstacles/build_hay_shelter.py
"""

import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

BOX = (3.2, 5.6, 3.2)   # user (2026-12-17): reaches further into the courtyard
HALF_X = BOX[0] / 2
BACK_Z = -BOX[2] / 2
POST_X = 1.4
POST_Z = 1.35
POST_RADIUS = 0.13
POST_TOP = 4.63
BEAM_Y = 4.62
BEAM_RADIUS = 0.1
BEAM_HALF = POST_X + 0.15
BRACE_RADIUS = 0.06
BRACE_TOP = 4.53
BRACE_BOTTOM = 3.42
LEDGER_Y = 5.20     # user (2026-12-17): the back of the roof reaches just under the wall walk (~5.5 m)
LEDGER_Z = -1.52
LEDGER_RADIUS = 0.1
RAFTER_RADIUS = 0.06
RAFTER_X = (-1.35, -0.675, 0.0, 0.675, 1.35)
FRONT_OVERHANG = 0.25
PLANKS = 7
GAP = 0.06
PLANK_WOBBLE = 0.022
PLANK_END = 1.58
SEED = 2417


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rng = random.Random(SEED)
    bm = kit.new_bmesh()

    # Posts: slightly irregular uprights, the only parts that will get colliders.
    for sign in (-1, 1):
        radius = POST_RADIUS * rng.uniform(0.95, 1.05)
        x0 = sign * POST_X + rng.uniform(-0.012, 0.012)
        x1 = sign * POST_X + rng.uniform(-0.02, 0.02)
        kit.add_log(bm, (x0, 0.0, POST_Z + rng.uniform(-0.01, 0.01)), (x1, POST_TOP, POST_Z + rng.uniform(-0.01, 0.01)), radius, rng)

    # Front beam on the posts, ends overhanging.
    kit.add_log(bm, (-BEAM_HALF, BEAM_Y - 0.008, POST_Z), (BEAM_HALF, BEAM_Y + 0.008, POST_Z), BEAM_RADIUS, rng)

    # Crossed braces between the posts (offset in z so they do not share a plane) and a rail where the X ends.
    inner = POST_X - 0.04
    kit.add_log(bm, (-inner, BRACE_TOP, POST_Z + 0.045), (inner, BRACE_BOTTOM, POST_Z + 0.045), BRACE_RADIUS, rng)
    kit.add_log(bm, (inner, BRACE_TOP, POST_Z - 0.045), (-inner, BRACE_BOTTOM, POST_Z - 0.045), BRACE_RADIUS, rng)
    kit.add_log(bm, (-inner, BRACE_BOTTOM, POST_Z), (inner, BRACE_BOTTOM, POST_Z), 0.042, rng)

    # Back ledger against the wall.
    kit.add_log(bm, (-BEAM_HALF, LEDGER_Y, LEDGER_Z), (BEAM_HALF, LEDGER_Y, LEDGER_Z), LEDGER_RADIUS, rng)

    # Rafters: one straight line from the top of the ledger to the top of the beam, extended over the front.
    back = Vector((LEDGER_Y + LEDGER_RADIUS + RAFTER_RADIUS, LEDGER_Z + 0.0))        # (y, z) of the rafter axis
    front = Vector((BEAM_Y + BEAM_RADIUS + RAFTER_RADIUS, POST_Z))
    slope = (front.x - back.x) / (front.y - back.y)                                   # dy / dz (negative)
    rafter_start_z = BACK_Z + 0.05
    rafter_end_z = POST_Z + FRONT_OVERHANG
    y_at = lambda z: back.x + slope * (z - back.y)
    for x in RAFTER_X:
        jitter = rng.uniform(-0.01, 0.01)
        kit.add_log(bm, (x + jitter, y_at(rafter_start_z), rafter_start_z), (x + jitter, y_at(rafter_end_z), rafter_end_z), RAFTER_RADIUS * rng.uniform(0.95, 1.05), rng)

    # Planks along x, side by side down the slope. Each is built flat (kit x = across the slope, kit y =
    # thickness, kit z = along x) and its new vertices are then laid on the rafters.
    theta = math.atan(-slope)
    down = Vector((0.0, -math.sin(theta), math.cos(theta)))     # Unity (y, z) direction, back to front
    up = Vector((0.0, math.cos(theta), math.sin(theta)))
    origin = Vector((0.0, y_at(rafter_start_z), rafter_start_z)) + RAFTER_RADIUS * up
    run = (rafter_end_z - rafter_start_z) / math.cos(theta) - 0.06
    widths = [rng.uniform(0.25, 0.34) for _ in range(PLANKS)]
    scale = (run - GAP * (PLANKS - 1)) / sum(widths)
    w = 0.0
    for index, width in enumerate(widths):
        width *= scale
        before = set(bm.verts)
        materials = {}
        if index == PLANKS - 1:
            materials["+x"] = kit.BARK
        if index == 0:
            materials["-x"] = kit.BARK
        thickness = rng.uniform(0.075, 0.1)
        x0 = -PLANK_END + rng.uniform(0.0, 0.07)
        x1 = PLANK_END - rng.uniform(0.0, 0.07)
        kit.add_slab(bm, (w, 0.0, x0), (w + width, thickness, x1), rng, 6, PLANK_WOBBLE, materials, clamp_x=(0.0, run))
        for vert in set(bm.verts) - before:
            kx, ky, kz = -vert.co.x, vert.co.z, -vert.co.y       # Blender -> Unity (kit) coordinates
            ux = kz
            placed = origin + kx * down + ky * up
            vert.co = kit.to_blender(ux, placed.y, placed.z)
        w += width + GAP

    kit.finish("SM_HayShelter", bm, BOX, tolerance=0.02)


main()
