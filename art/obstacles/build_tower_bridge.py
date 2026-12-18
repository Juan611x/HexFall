"""Builds SM_TowerBridge: a wooden walkway between the two east towers of the tutorial castle.

Local frame (Unity axes): origin at world (17, 0, 0), so local x = world x - 17 and y, z are the world ones. The bridge
runs along z between the inner tower faces (z -15 and +15); the deck top is y 18 and the deck is 2.4 m wide.
Planks lie across the span with small gaps on two long bark logs (r 0.28) that run from tower to tower, their ends
sunk 0.4 m into both shafts. Under each end, diagonal log struts spring from the tower face (feet sunk in the wall
11 m up) to the long logs, tied by a cross log, like the user's sketch. Both sides have a log railing like the stairs
(posts, handrail ~1 m above the deck, lower rail) with rope lashings at the joints.

    blender -b --factory-startup --python art/obstacles/build_tower_bridge.py
"""

import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402
import build_tower_door as door  # noqa: E402

SEED = 8113
LIMITS = ((-1.45, 10.5, -15.55), (1.45, 19.2, 15.55))

FACE = 15.0                       # inner tower faces at z = +-15
DECK, PLANK_THICK = 18.0, 0.07
DECK_HALF = 1.2
PLANK_PITCH, PLANK_GAP = 0.34, 0.04
PLANK_WOBBLE = 0.006

BEAM_X, BEAM_R = 0.8, 0.28        # the two long logs
BEAM_Y = DECK - PLANK_THICK - BEAM_R
BEAM_SINK = 0.4

STRUT_R = 0.2
STRUT_FOOT = (BEAM_X, 11.0, FACE + 0.35)      # sunk in the wall; the tilted foot cap stays inside it
STRUT_HEAD_Z = 9.0
TIE_AT = 0.55                     # cross tie position along the strut
TIE_R = 0.1

POST_X, POST_R = 1.28, 0.07
POST_COUNT = 13
RAIL_R = 0.05
HAND, LOWER = 1.0, 0.5
ROPE_R = 0.025


class Builder:
    def __init__(self):
        self.rng = random.Random(SEED)
        self.bm = kit.new_bmesh()

    def log(self, p0, p1, radius, sides=8, jitter=0.0):
        r = self.rng
        a = [c + r.uniform(-jitter, jitter) for c in p0]
        b = [c + r.uniform(-jitter, jitter) for c in p1]
        kit.add_log(self.bm, a, b, radius * r.uniform(0.98, 1.02), r, sides=sides)

    def ring(self, centre, axis, radius, points=6):
        """Rope loop around a log: a circle of `points` samples perpendicular to axis."""
        axis = Vector(axis).normalized()
        ref = Vector((0, 1, 0)) if abs(axis.y) < 0.9 else Vector((1, 0, 0))
        a = axis.cross(ref).normalized()
        b = axis.cross(a)
        phase = self.rng.uniform(0, math.pi)
        pts = []
        for i in range(points):
            t = phase + 2 * math.pi * i / points
            pts.append(tuple(Vector(centre) + radius * (math.cos(t) * a + math.sin(t) * b)))
        kit.add_rope_loop(self.bm, pts, ROPE_R, sides=4, plane_normal=tuple(axis))

    def plank(self, z0, z1):
        rng = self.rng
        x0 = -DECK_HALF + rng.uniform(0, 0.03)
        x1 = DECK_HALF - rng.uniform(0, 0.03)
        door.add_slab_axes(self.bm, rng, (x0, DECK - PLANK_THICK, z0), (x1, DECK, z1), 2, 1, 0, 2, PLANK_WOBBLE, {})


def lerp(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def build():
    b = Builder()
    count = int((2 * FACE - 0.1) / PLANK_PITCH)
    pitch = (2 * FACE - 0.1) / count
    for i in range(count):
        z = -FACE + 0.05 + pitch * i
        b.plank(z + PLANK_GAP / 2, z + pitch - PLANK_GAP / 2)

    for sx in (-1, 1):
        b.log((sx * BEAM_X, BEAM_Y, -FACE - BEAM_SINK), (sx * BEAM_X, BEAM_Y, FACE + BEAM_SINK), BEAM_R)

    for sz in (-1, 1):
        struts = []
        for sx in (-1, 1):
            foot = (sx * STRUT_FOOT[0], STRUT_FOOT[1], sz * STRUT_FOOT[2])
            head = (sx * BEAM_X, BEAM_Y, sz * STRUT_HEAD_Z)
            b.log(foot, head, STRUT_R, sides=6)
            struts.append((foot, head))
            axis = (head[0] - foot[0], head[1] - foot[1], head[2] - foot[2])
            b.ring(head, (0, 0, 1), BEAM_R + 0.03, 8)                               # on the long log
            b.ring(lerp(foot, head, 0.93), axis, STRUT_R + 0.03, 6)                  # on the strut head
            b.ring(lerp(foot, head, 0.2), axis, STRUT_R + 0.03, 6)                   # near the foot
        tie_a, tie_b = (lerp(f, h, TIE_AT) for f, h in struts)
        b.log(tie_a, tie_b, TIE_R, sides=6)
        for p in (tie_a, tie_b):
            b.ring(p, (1, 0, 0), TIE_R + 0.03, 6)

    # Railing on both sides: posts every ~2.4 m, handrail and lower rail running into the shafts.
    z_posts = [-14.6 + 29.2 * i / (POST_COUNT - 1) for i in range(POST_COUNT)]
    for sx in (-1, 1):
        x = sx * POST_X
        for z in z_posts:
            b.log((x, DECK - 0.5, z), (x, DECK + HAND + 0.05, z), POST_R, sides=6, jitter=0.004)
            b.ring((x, DECK - 0.2, z), (0, 1, 0), POST_R + 0.03, 6)
            b.ring((x, DECK + HAND - 0.02, z), (0, 1, 0), POST_R + 0.03, 6)
            b.ring((x, DECK + LOWER, z), (0, 1, 0), POST_R + 0.03, 6)
        b.log((x, DECK + HAND, -FACE - 0.2), (x, DECK + HAND, FACE + 0.2), RAIL_R, sides=6)
        b.log((x, DECK + LOWER, -FACE - 0.2), (x, DECK + LOWER, FACE + 0.2), RAIL_R, sides=6)
    return b


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    builder = build()
    kit.finish("SM_TowerBridge", builder.bm, (0, 0, 0), tolerance=0.001, limits=LIMITS)


main()
