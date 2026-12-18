"""Builds SM_Bleachers: roofed wooden bleachers in an L along the tutorial courtyard's north-east inner corner.

World geometry (Unity axes, metres): the east curtain wall's inner face is x = 15 and the north wall's is z = 15; the
courtyard floor is y = 0. The east leg (against the east wall) runs from the north wall down to z = 0, the north leg
(against the north wall) from the corner west to x = 9. Local frame: origin at world (12, 0, 7); place the prefab
at (12, 0, 7).

Each leg is described in leg coordinates: a = distance from its wall, c = distance along the wall from the corner,
y = height. East leg: x = 15 - a, z = 15 - c. North leg: x = 15 - c, z = 15 - a. Tier k (1..4) has its top at
y = 0.45 k, a 0.8 m deep tread and reaches d_k = 3.2 - 0.8 (k - 1) m from the wall. The two legs meet on the
diagonal a = b (a mitred L); every tier is one continuous L.

Look: scaffold like the wooden stairs (log posts, joists, a fascia log, crossed braces and rope lashings, plank
treads with small gaps) under a lean-to roof like the hay shelter (front posts and beam, ledger on the wall,
rafters and planks, a valley log where the two roof planes meet). The model keeps ~0.02 m off both walls. The
light wood tint is a material remap in Unity (M_Obstacle_*_Light), not part of this script.

    blender -b --factory-startup --python art/obstacles/build_bleachers.py
"""

import math
import os
import random
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

OX, OZ = 12.0, 7.0               # world x, z of the model origin
WALL = 15.0
SEED = 4127
LIMITS = ((8.8 - OX, -0.04, -0.3 - OZ), (15.0 - OX, 5.6, 15.0 - OZ))

# Bleachers.
TIERS, RISE, DEPTH = 4, 0.45, 0.8
LEG_END = {"east": 15.0, "north": 6.0}        # c of the free end of each leg (z = 0, x = 9)
STATIONS = {
    "east": [0.15 + 1.5 * j for j in range(10)] + [14.8],
    "north": [0.15 + 1.5 * j for j in range(4)] + [5.8],
}
PLANK_T, PLANK_GAP, PLANK_WOBBLE = 0.06, 0.03, 0.006
MITRE_GAP = 0.025
JOIST_R, POST_R, FASCIA_R, BRACE_R, ROPE_R = 0.045, 0.065, 0.04, 0.03, 0.02
BACK_POST_A = 0.14

# Roof.
LEDGER_A, LEDGER_Y, LEDGER_R = 0.12, 5.20, 0.10
BEAM_A, BEAM_Y, BEAM_R = 3.35, 4.55, 0.10
RAFTER_R, FRONT_OVERHANG, PLANK_START = 0.06, 0.25, 0.05
ROOF_POST_R = 0.13
ROOF_POST_C = {"east": [3.35, 6.2, 9.05, 11.9, 14.75], "north": [3.35, 6.0]}
BEAM_END = {"east": 15.0, "north": 6.1}
ROOF_END = {"east": 15.1, "north": 6.1}
RAFTER_C = [0.4 + 0.77 * i for i in range(20)]
ROOF_PLANKS = 7
ROOF_GAP = 0.06
ROOF_JOINTS = {
    "east": ([4.25, 7.33, 10.41, 13.49], [5.79, 8.87, 11.95]),
    "north": ([4.25], []),
}


def d(k):
    return 3.2 - DEPTH * (k - 1)


def top(k):
    return RISE * k


def post_line(k):
    return BACK_POST_A if k == TIERS + 1 else d(k) - 0.15


def joist_y(k):
    return top(k) - PLANK_T - 0.035


def W(leg, a, c, y):
    return (WALL - a, y, WALL - c) if leg == "east" else (WALL - c, y, WALL - a)


def L(x, y, z):
    return (x - OX, y, z - OZ)


def valid(leg, k):
    return [c for c in STATIONS[leg] if c >= d(k) + 0.04]


class Builder:
    def __init__(self):
        self.rng = random.Random(SEED)
        self.bm = kit.new_bmesh()

    # -- primitives ------------------------------------------------------------------------------------------
    def log_w(self, p0, p1, radius, sides=6, jitter=0.005):
        r = self.rng
        a = (p0[0] + r.uniform(-jitter, jitter), p0[1], p0[2] + r.uniform(-jitter, jitter))
        b = (p1[0] + r.uniform(-jitter, jitter), p1[1], p1[2] + r.uniform(-jitter, jitter))
        kit.add_log(self.bm, L(*a), L(*b), radius * r.uniform(0.96, 1.04), r, sides=sides)

    def log(self, leg, p0, p1, radius, sides=6, jitter=0.005):
        """p0, p1 in leg coordinates (a, c, y)."""
        self.log_w(W(leg, p0[0], p0[1], p0[2]), W(leg, p1[0], p1[1], p1[2]), radius, sides, jitter)

    def rope_post(self, x, y, z, radius):
        pts = []
        phase = self.rng.uniform(0, math.pi)
        for i in range(4):
            t = phase + 2 * math.pi * i / 4
            pts.append(L(x + radius * math.cos(t), y, z + radius * math.sin(t)))
        kit.add_rope_loop(self.bm, pts, ROPE_R, sides=4, plane_normal=(0, 1, 0))

    def rope_cross(self, leg, a, c, y, radius, normal_axis):
        """Rope loop in the plane perpendicular to the leg's 'a' axis (normal_axis 'a') or 'c' axis."""
        pts = []
        phase = self.rng.uniform(0, math.pi)
        for i in range(4):
            t = phase + 2 * math.pi * i / 4
            u, v = radius * math.cos(t), radius * math.sin(t)
            if normal_axis == "a":
                pts.append(L(*W(leg, a, c + v, y + u)))
            else:
                pts.append(L(*W(leg, a + v, c, y + u)))
        wa = W(leg, 1, 0, 0)[0] - W(leg, 0, 0, 0)[0], W(leg, 1, 0, 0)[2] - W(leg, 0, 0, 0)[2]
        wc = W(leg, 0, 1, 0)[0] - W(leg, 0, 0, 0)[0], W(leg, 0, 1, 0)[2] - W(leg, 0, 0, 0)[2]
        n = wa if normal_axis == "a" else wc
        kit.add_rope_loop(self.bm, pts, ROPE_R, sides=4, plane_normal=(n[0], 0, n[1]))

    def slab(self, leg, width, thick, length, mapper, segments, wobble, mitre=False, materials=None):
        """A plank built flat in kit coordinates (x across, y thickness, z along), then placed by mapper to
        leg coordinates; with mitre the vertices are pushed back behind the diagonal a = c."""
        before = set(self.bm.verts)
        kit.add_slab(self.bm, (0.0, 0.0, 0.0), (width, thick, length), self.rng, segments, wobble, materials or {},
                     clamp_x=(0.0, width))
        for vert in set(self.bm.verts) - before:
            kx, ky, kz = -vert.co.x, vert.co.z, -vert.co.y
            a, c, y = mapper(kx, ky, kz)
            if mitre:
                c = max(c, a + MITRE_GAP)
            vert.co = kit.to_blender(*L(*W(leg, a, c, y)))


def segments_of(start, end, joints):
    cuts = [start] + [j for j in joints if start + 0.8 < j < end - 0.4] + [end]
    out = []
    for i in range(len(cuts) - 1):
        lo = cuts[i] + (0.015 if i else 0.0)
        hi = cuts[i + 1] - (0.015 if i < len(cuts) - 2 else 0.0)
        out.append((lo, hi))
    return out


def build_stands(b):
    rng = b.rng
    for leg in ("east", "north"):
        end = LEG_END[leg]
        for k in range(1, TIERS + 1):
            dk = d(k)
            stations = valid(leg, k)
            y_join = joist_y(k)
            a_back, a_front = post_line(k + 1), dk - 0.04

            # Posts of this tier's front line (and the wall-side line under the top tier), joists across them.
            for index, c in enumerate(stations):
                b.log(leg, (post_line(k), c, -0.03), (post_line(k), c, y_join), POST_R)
                if k == TIERS:
                    b.log(leg, (BACK_POST_A, c, -0.03), (BACK_POST_A, c, y_join), POST_R)
                b.log(leg, (a_back, c, y_join), (a_front, c, y_join), JOIST_R, sides=4)
                if index % 2 == 0:
                    x, _, z = W(leg, post_line(k), c, 0)
                    b.rope_post(x, top(k) - 0.2, z, POST_R + 0.012)

            # Fascia log along the front, up to the mitre diagonal.
            a_f = dk - 0.045
            b.log(leg, (a_f, a_f + MITRE_GAP, top(k) - 0.15), (a_f, stations[-1], top(k) - 0.15), FASCIA_R)

            # Front lattice in the riser band, one X per bay.
            y_lo, y_hi = top(k - 1) + 0.03, top(k) - 0.2
            for c0, c1 in zip(stations, stations[1:]):
                a1, a2 = post_line(k) + 0.05, post_line(k) + 0.095
                b.log(leg, (a1, c0 + 0.03, y_lo), (a1, c1 - 0.03, y_hi), BRACE_R, sides=4)
                b.log(leg, (a2, c0 + 0.03, y_hi), (a2, c1 - 0.03, y_lo), BRACE_R, sides=4)

            # Exposed end face: crossed braces between neighbouring post lines.
            c_end = stations[-1]
            if c_end == STATIONS[leg][-1]:
                h = top(k) - 0.12
                pa, pb = post_line(k), post_line(k + 1)
                c1, c2 = c_end + 0.08, c_end + 0.14
                b.log(leg, (pa, c1, 0.06), (pb, c1, h), BRACE_R, sides=4)
                b.log(leg, (pa, c2, h), (pb, c2, 0.06), BRACE_R, sides=4)
                b.rope_cross(leg, (pa + pb) / 2, (c1 + c2) / 2, (0.06 + h) / 2, 0.08, "c")

            # Seat planks: three boards across the tread, joints on the stations.
            a_lo = dk - DEPTH + 0.01 if k < TIERS else 0.03
            a_hi = dk - 0.01
            w = (a_hi - a_lo - 2 * PLANK_GAP) / 3
            for p in range(3):
                a_p = a_lo + p * (w + PLANK_GAP)
                w_p = w * rng.uniform(0.97, 1.0)
                parity = 0 if p == 1 else 1
                joints = [c for j, c in enumerate(STATIONS[leg][:-1]) if j % 2 == parity and c > dk + 0.6]
                for index, (lo, hi) in enumerate(segments_of(a_p + MITRE_GAP, end, joints)):
                    length = hi - lo - rng.uniform(0.0, 0.03)
                    first = index == 0
                    b.slab(leg, w_p, PLANK_T, length,
                           lambda kx, ky, kz, a_p=a_p, lo=lo, k=k: (a_p + kx, lo + kz, top(k) - PLANK_T + ky),
                           1 if first or length < 2.2 else 2, PLANK_WOBBLE, mitre=first)

    # Mitred corner of every tier: outer post, diagonal joist, inner back post, fascia meets the diagonal.
    for k in range(1, TIERS + 1):
        y_join = joist_y(k)
        pa = post_line(k)
        b.log("east", (pa, pa, -0.03), (pa, pa, y_join), POST_R)
        x, _, z = W("east", pa, pa, 0)
        b.rope_post(x, top(k) - 0.2, z, POST_R + 0.012)
        inner = post_line(k + 1)
        out = d(k) - 0.06
        b.log("east", (inner, inner, y_join), (out, out, y_join), JOIST_R)
        if k == TIERS:
            b.log("east", (inner, inner, -0.03), (inner, inner, y_join), POST_R)


def build_roof(b):
    rng = b.rng
    base = LEDGER_Y + LEDGER_R + RAFTER_R
    front = BEAM_Y + BEAM_R + RAFTER_R
    slope = (front - base) / (BEAM_A - LEDGER_A)          # dy / da (negative)
    y_at = lambda a: base + slope * (a - LEDGER_A)
    theta = math.atan(-slope)
    cs, sn = math.cos(theta), math.sin(theta)
    a_front = BEAM_A + FRONT_OVERHANG

    for leg in ("east", "north"):
        # Ledger on the wall.
        b.log(leg, (LEDGER_A, LEDGER_A + 0.04, LEDGER_Y), (LEDGER_A, ROOF_END[leg] - 0.05, LEDGER_Y), LEDGER_R, sides=8)

        # Front posts and beam.
        posts = ROOF_POST_C[leg]
        for c in posts[1:] if leg == "north" else posts:
            b.log(leg, (BEAM_A, c, 0.0), (BEAM_A, c, BEAM_Y + 0.01), ROOF_POST_R, sides=8, jitter=0.01)
            x, _, z = W(leg, BEAM_A, c, 0)
            b.rope_post(x, BEAM_Y - 0.22, z, ROOF_POST_R + 0.015)
        b.log(leg, (BEAM_A, posts[0], BEAM_Y - 0.008), (BEAM_A, BEAM_END[leg], BEAM_Y + 0.008), BEAM_R, sides=8, jitter=0.0)

        # Crossed braces and a rail between the posts, offset in a so they do not share a plane.
        for c0, c1 in zip(posts, posts[1:]):
            a1, a2 = BEAM_A + 0.045, BEAM_A - 0.045
            b.log(leg, (a1, c0 + 0.1, 4.45), (a1, c1 - 0.1, 3.45), 0.05, jitter=0.0)
            b.log(leg, (a2, c0 + 0.1, 3.45), (a2, c1 - 0.1, 4.45), 0.05, jitter=0.0)
            b.log(leg, (BEAM_A, c0 + 0.1, 3.45), (BEAM_A, c1 - 0.1, 3.45), 0.04, jitter=0.0)
            b.rope_cross(leg, BEAM_A, (c0 + c1) / 2, 3.95, 0.1, "a")

        # Rafters, shortened at the valley.
        for c in RAFTER_C:
            if c > ROOF_END[leg] - 0.05:
                continue
            a_end = min(a_front, c - 0.07)
            if a_end < 0.5:
                continue
            j = rng.uniform(-0.008, 0.008)
            b.log(leg, (PLANK_START, c + j, y_at(PLANK_START)), (a_end, c + j, y_at(a_end)), RAFTER_R * rng.uniform(0.95, 1.05))

        # Planks down the slope, along the wall; mitred at the valley.
        run = (a_front - PLANK_START) / cs - 0.06
        widths = [rng.uniform(0.25, 0.34) for _ in range(ROOF_PLANKS)]
        scale = (run - ROOF_GAP * (ROOF_PLANKS - 1)) / sum(widths)
        origin_a = PLANK_START + RAFTER_R * sn
        origin_y = y_at(PLANK_START) + RAFTER_R * cs
        pos = 0.0
        for index, width in enumerate(widths):
            width *= scale
            joints = ROOF_JOINTS[leg][index % 2]
            thick = rng.uniform(0.075, 0.1)
            a_start = origin_a + pos * cs
            for i, (lo, hi) in enumerate(segments_of(a_start + MITRE_GAP, ROOF_END[leg] - rng.uniform(0.0, 0.05), joints)):
                length = hi - lo
                b.slab(leg, width, thick, length,
                       lambda kx, ky, kz, pos=pos, lo=lo: (origin_a + (pos + kx) * cs + ky * sn, lo + kz,
                                                           origin_y - (pos + kx) * sn + ky * cs),
                       1 if i == 0 or length < 2.2 else 2, 0.022, mitre=(i == 0))
            pos += width + ROOF_GAP

    # Valley log under the seam where the two roof planes meet, down to the inner corner post.
    t0, t1 = 0.3, BEAM_A
    b.log("east", (t0, t0, y_at(t0) - 0.03), (t1, t1, y_at(t1) - 0.03), 0.075, sides=6, jitter=0.0)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    b = Builder()
    build_stands(b)
    build_roof(b)
    kit.finish("SM_Bleachers", b.bm, (6.2, 5.6, 15.3), tolerance=0.001, limits=LIMITS)


main()
