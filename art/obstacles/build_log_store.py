"""Builds SM_LogStore: a firewood rack for the south-west corner of the tutorial courtyard (4.1 x 1.6 x 1.5 m).

Seen from the courtyard the rack stands against the south wall (z = -15) with its west end touching the west
wall (x = -15). A light log frame like the stair scaffold (four posts, rails along both long sides, bottom cross pieces
at the ends, one X brace across the front, rope lashings) holds a hex-packed stack of dark logs (7 + 6 + 5) whose
ring ends face the courtyard (+z). Local frame (Unity axes): origin at world (-12.95, 0, -14.35); place the prefab
there. The model has one box collider on the prefab root.

    blender -b --factory-startup --python art/obstacles/build_log_store.py
"""

import math
import os
import random
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

OX, OZ = -12.95, -14.35           # world position of the model origin
SEED = 2929
LIMITS = ((-2.05, -0.01, -0.65), (2.05, 1.66, 0.85))

DARK_BARK, DARK_END = 4, 5       # extra material slots: M_Obstacle_Bark_Dark, M_Obstacle_LogEnd_Dark
POST_X = (-14.88, -11.02)
POST_Z = (-14.88, -13.68)        # back, front
POST_R, POST_TOP = 0.07, 1.6
RAIL_R = 0.05
RAIL_Y = (0.10, 1.55)
ROPE_R = 0.02

LOG_R = 0.26
PITCH = 0.525
LOG_Z0, LOG_Z1 = -14.90, -13.76
ROWS = ((-14.54, 7, 0.28), (-14.2775, 6, 0.74), (-14.015, 5, 1.19))   # first x, count, y


def L(x, y, z):
    return (x - OX, y, z - OZ)


class Builder:
    def __init__(self):
        self.rng = random.Random(SEED)
        self.bm = kit.new_bmesh()

    def frame_log(self, p0, p1, radius, jitter=0.005):
        r = self.rng
        a = [c + r.uniform(-jitter, jitter) for c in p0]
        b = [c + r.uniform(-jitter, jitter) for c in p1]
        kit.add_log(self.bm, L(*a), L(*b), radius * r.uniform(0.96, 1.04), r, sides=6)

    def stack_log(self, x, y, radius):
        r = self.rng
        tilt = 0.01
        z0 = LOG_Z0 + r.uniform(0, 0.05)
        z1 = LOG_Z1 + r.uniform(-0.04, 0.04)
        p0 = (x + r.uniform(-tilt, tilt), y + r.uniform(-tilt, tilt), z0)
        p1 = (x + r.uniform(-tilt, tilt), y + r.uniform(-tilt, tilt), z1)
        kit.add_log(self.bm, L(*p0), L(*p1), radius, r, sides=7, bark=DARK_BARK, end=DARK_END)

    def rope(self, cx, y, cz, rx, rz, points=6):
        pts = []
        phase = self.rng.uniform(0, math.pi)
        for i in range(points):
            t = phase + 2 * math.pi * i / points
            pts.append(L(cx + rx * math.cos(t), y, cz + rz * math.sin(t)))
        kit.add_rope_loop(self.bm, pts, ROPE_R, sides=4, plane_normal=(0, 1, 0))


def build():
    for default in list(bpy.data.objects):      # the factory scene's cube must not end up in the .blend
        bpy.data.objects.remove(default)
    b = Builder()
    rng = b.rng
    x_w, x_e = POST_X
    z_b, z_f = POST_Z

    for x in POST_X:
        for z in POST_Z:
            b.frame_log((x, 0.0, z), (x, POST_TOP, z), POST_R)
    for y in RAIL_Y:
        for z in POST_Z:                                             # long rails, front and back
            b.frame_log((x_w - 0.01, y, z), (x_e + 0.01, y, z), RAIL_R)
        for x in POST_X if y == RAIL_Y[0] else ():                   # bottom end pieces only; the top ones were dropped
            b.frame_log((x, y, z_b + 0.01), (x, y, z_f - 0.01), RAIL_R)

    # One long X brace in the plane of the front face. Each leg runs from the centre of one front post/rail
    # joint to the opposite one (bottom rail on one post to top rail on the other), so both ends sit inside the
    # joints and are held by the joints' rope lashings. The legs cross at the middle of the face.
    za, zb = z_f + 0.01, z_f - 0.01
    b.frame_log((x_w, RAIL_Y[0], za), (x_e, RAIL_Y[1], za), 0.04, jitter=0.0)
    b.frame_log((x_w, RAIL_Y[1], zb), (x_e, RAIL_Y[0], zb), 0.04, jitter=0.0)

    for x in POST_X:                                                 # lashings at the main joints
        for z in POST_Z:
            for y in RAIL_Y:
                b.rope(x, y + 0.0, z, 0.09, 0.09)

    for x0, count, y in ROWS:
        for k in range(count):
            radius = LOG_R * rng.uniform(0.94, 1.06)
            b.stack_log(x0 + PITCH * k + rng.uniform(-0.008, 0.008), y + rng.uniform(-0.006, 0.006), radius)

    kit.finish("SM_LogStore", b.bm, (3.0, 1.6, 1.5), tolerance=0.001, limits=LIMITS,
               extra_materials=("M_Obstacle_Bark_Dark", "M_Obstacle_LogEnd_Dark"))


build()
