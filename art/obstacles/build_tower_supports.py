"""Builds SM_TowerSupports: four thick diagonal log struts that prop the tutorial tower roof's overhang.

Local frame (Unity axes): origin = centre of the top of the 8 x 8 m tower shaft, where the roof soffit sits.
One strut per wall face, at its middle: the foot is sunk into the masonry a few metres below the roof and
the log leans up and out to bear on the soffit near the eave (like the corner-spike braces, but thicker).
Two rope bands lash each strut.

    blender -b --factory-startup --python art/obstacles/build_tower_supports.py
"""

import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

HALF_WALL = 4.0          # the shaft is 8 x 8 m
RADIUS = 0.5
FOOT = (HALF_WALL - 0.45, -3.5)   # (distance from the tower axis, height): sunk so the tilted foot cap stays in the wall
HEAD = (6.7, -0.1)                # bears on the soffit (y 0) short of the eave (apothem 7.53 m), cap hidden in the roof
ROPE_RADIUS = 0.03
TURNS = 4
PITCH = 0.065
TILT = 0.008
BANDS = (1.5, 0.8)       # (distance from the foot, distance from the head) of the band centres along the log
SAMPLES = 16             # seen from 20+ m below: a light rope keeps the four struts cheap
SEED = 2412


def unity(b):
    """Blender vector -> Unity vector (inverse of kit.to_blender)."""
    return Vector((-b.x, b.z, -b.y))


def add_band(bm, rng, a0, axis, side_a, side_b, roll, s):
    """Rope turns hugging the 8-sided bark at distance s along the log (Blender frame of kit.add_log)."""
    sector = 2 * math.pi / kit.SIDES
    for turn in range(TURNS):
        centre = a0 + axis * (s + (turn - (TURNS - 1) / 2) * PITCH)
        phase = rng.uniform(0, 2 * math.pi)
        points = []
        for i in range(SAMPLES):
            a = 2 * math.pi * i / SAMPLES
            local = (a - roll) % sector - sector / 2
            d = RADIUS * math.cos(sector / 2) / math.cos(local) + ROPE_RADIUS * 0.8
            offset = d * (math.cos(a) * side_a + math.sin(a) * side_b)
            points.append(tuple(unity(centre + offset + axis * TILT * math.sin(a + phase))))
        kit.add_rope_loop(bm, points, ROPE_RADIUS, sides=5, plane_normal=tuple(unity(axis)))


def build():
    rng = random.Random(SEED)
    bm = kit.new_bmesh()
    for nx, nz in ((1, 0), (0, 1), (-1, 0), (0, -1)):
        p0 = (nx * FOOT[0], FOOT[1], nz * FOOT[0])
        p1 = (nx * HEAD[0], HEAD[1], nz * HEAD[0])
        # add_log draws its roll first: peek at it so the rope hugs the log faces.
        state = rng.getstate()
        roll = rng.uniform(0, 2 * math.pi)
        rng.setstate(state)
        kit.add_log(bm, p0, p1, RADIUS, rng)
        a0, a1 = kit.to_blender(*p0), kit.to_blender(*p1)
        length = (a1 - a0).length
        axis = (a1 - a0).normalized()
        ref = Vector((0, 0, 1)) if abs(axis.z) < 0.9 else Vector((1, 0, 0))
        side_a = axis.cross(ref).normalized()
        side_b = axis.cross(side_a)
        add_band(bm, rng, a0, axis, side_a, side_b, roll, BANDS[0])
        add_band(bm, rng, a0, axis, side_a, side_b, roll, length - BANDS[1])

    reach = HEAD[0] + RADIUS + 0.1
    limits = ((-reach, FOOT[1] - RADIUS - 0.1, -reach), (reach, 0.5, reach))
    check(bm)
    kit.finish("SM_TowerSupports", bm, (0, 0, 0), tolerance=0.005, limits=limits)


def check(bm):
    """Nothing may stick out of the roof: above the soffit, every vertex stays under the slope of its kick
    (from the eave apothem 7.53 m at y 0.15 up to the kick ring apothem 6.18 m at y 1.35; conservative)."""
    def roof_height(r):
        return 0.15 + (7.53 - r) / (7.53 - 6.18) * 1.2

    bad = [v.co for v in bm.verts if v.co.z > 0.0 and v.co.z > roof_height(max(abs(v.co.x), abs(v.co.y))) - 0.05]
    print("ROOF_POKE_VERTS", len(bad))
    if bad:
        sys.exit(1)


bpy.ops.wm.read_factory_settings(use_empty=True)
build()
