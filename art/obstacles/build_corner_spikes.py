"""Builds SM_CornerSpikes: rope-lashed wooden spikes for a castle's outer corner (user sketch, 2026-12-17).

Local frame (Unity axes): origin = the castle's outer corner edge at the top of the outer parapet. The
masonry fills x > 0, z > 0, y < 0; everything here points away from it into x < 0 / z < 0. A copy yawed by
90 degrees fits the neighbouring corner.

Three sharpened logs fan out (one along each wall, one diagonal), each with a thin brace up from the wall
face, rope bands, planks lashed across neighbouring spikes, and a few small stakes pointing outward like a
porcupine. Sharpened tips use the log-end rings (not bark) projected along the log axis.

    blender -b --factory-startup --python art/obstacles/build_corner_spikes.py
"""

import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

ROPE_RADIUS = 0.024
ROPE_SIDES = 5
PAD = ROPE_RADIUS * 0.95
PLANK_THICKNESS = 0.06
PLANK_WIDTH = 0.26
SEED = 4242
# Butts and brace feet may sink into the masonry, but never reach the wall walk: points inside both
# parapets past this depth (x and z > DEPTH, below the parapet top) would show from the walk (0.5 m thick).
DEPTH = 0.45
# The diagonal log only grazed the corner edge (user feedback 2026-12-17): its butt runs this much further
# back into the corner along its own axis, so the visible log, planks, ropes and stakes keep their place.
B_BUTT_EXTENSION = 0.45

# (name, butt (x, y, z), horizontal angle in the xz plane (deg), elevation (deg), length, radius, tip length)
# Butts sit on the wall face (A, C) or around the corner edge (B), partly sunk into the masonry, so every
# log visibly bears on the wall (user feedback 2026-12-17: they floated just off it).
SPIKES = (
    ("A", (0.0, -0.55, 0.80), 170.0, 32.0, 3.3, 0.28, 0.75),
    ("B", (0.0, -0.60, 0.0), 226.0, 38.0, 3.5, 0.30, 0.80),
    ("C", (0.80, -0.55, 0.0), 280.0, 33.0, 3.2, 0.28, 0.75),
)
BRACES = (   # (spike, bottom point sunk into the wall face, distance along the spike where it is lashed)
    ("A", (0.02, -2.3, 1.0), 1.6),
    ("B", (0.16, -2.5, 0.16), 1.65),
    ("C", (1.0, -2.3, 0.02), 1.6),
)
PLANKS = (("A", "B", 1.0), ("B", "C", 1.05))   # spikes and the distance from the butts where the plank lies
BRACE_RADIUS = 0.14
BRACE_SIDES = 6


def unity(b):
    """Blender vector -> Unity vector (inverse of kit.to_blender)."""
    return Vector((-b.x, b.z, -b.y))


def direction(horizontal_deg, elevation_deg):
    h, e = math.radians(horizontal_deg), math.radians(elevation_deg)
    return Vector((math.cos(h) * math.cos(e), math.sin(e), math.sin(h) * math.cos(e)))


class Spike:
    """A sharpened log: Unity butt point, unit direction, frame data for the rope bands."""

    def __init__(self, bm, rng, p0, d, length, radius, tip_length, sides=kit.SIDES, back=0.0):
        """`back` extends the butt behind p0 along the axis; distances along the log stay measured from p0."""
        self.p0, self.d, self.length, self.radius, self.sides = Vector(p0), d.normalized(), length, radius, sides
        start = kit.to_blender(*(self.p0 - self.d * back))
        a1 = kit.to_blender(*(self.p0 + self.d * length))
        axis = (a1 - start).normalized()
        self.ref0 = kit.to_blender(*self.p0)
        a0 = start
        length = length + back
        ref = Vector((0, 0, 1)) if abs(axis.z) < 0.9 else Vector((1, 0, 0))
        side_a = axis.cross(ref).normalized()
        side_b = axis.cross(side_a)
        self.a0, self.axis, self.side_a, self.side_b = a0, axis, side_a, side_b
        self.roll = rng.uniform(0, 2 * math.pi)
        angles = [self.roll + 2 * math.pi * i / sides for i in range(sides)]

        def ring(center):
            return [bm.verts.new(center + radius * (math.cos(t) * side_a + math.sin(t) * side_b)) for t in angles]

        body_end = a0 + axis * (length - tip_length)
        ring0, ring1 = ring(a0), ring(body_end)
        apex = bm.verts.new(a0 + axis * length)
        layer = bm.loops.layers.uv.active
        u_offset = rng.random()
        du = 2 * math.pi * radius / sides / kit.BARK_TILE_CIRCUMFERENCE
        v_end = (length - tip_length) / kit.BARK_TILE_LENGTH
        for i in range(sides):
            j = (i + 1) % sides
            face = bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i]))
            face.material_index = kit.BARK
            face.smooth = True
            u0 = u_offset + i * du
            for loop, uv in zip(face.loops, ((u0, 0), (u0 + du, 0), (u0 + du, v_end), (u0, v_end))):
                loop[layer].uv = uv

        def project(vertex, center):
            offset = vertex.co - center
            return (0.5 + kit.CAP_UV_RADIUS * offset.dot(side_a) / radius,
                    0.5 + kit.CAP_UV_RADIUS * offset.dot(side_b) / radius)

        # Sharpened tip: a cone from the body ring to the apex with log-end faces whose rings centre on the
        # tip (UVs projected along the axis). Sharing the ring keeps the whole spike one closed shell.
        for i in range(sides):
            j = (i + 1) % sides
            face = bm.faces.new((ring1[i], ring1[j], apex))
            face.material_index = kit.LOG_END
            face.smooth = False
            uvs = [project(ring1[i], body_end), project(ring1[j], body_end), (0.5, 0.5)]
            for loop, uv in zip(face.loops, uvs):
                loop[layer].uv = uv
        butt = bm.faces.new(list(ring0))
        butt.material_index = kit.LOG_END
        butt.smooth = False
        for loop, vertex in zip(butt.loops, ring0):
            loop[layer].uv = project(vertex, a0)
        for cap_ring in (ring0, ring1):
            for i in range(sides):
                edge = bm.edges.get((cap_ring[i], cap_ring[(i + 1) % sides]))
                if edge is not None:
                    edge.smooth = False

    def point(self, s):
        return self.p0 + self.d * s

    def _surface(self, phi):
        sector = 2 * math.pi / self.sides
        local = (phi - self.roll) % sector - sector / 2
        return self.radius * math.cos(sector / 2) / math.cos(local)

    def lash(self, bm, s, turns=1, pitch=0.045, rng=None, samples=None, bump=0.0, top=None, tilt=0.005):
        """Rope turns hugging the faces at distance s along the log. With `bump`, the turns rise over the
        side facing the Unity vector `top` (a plank lying across the log)."""
        corners = samples is None
        count = self.sides if corners else samples
        top_phi = 0.0
        if top is not None:
            tb = kit.to_blender(*top)
            top_phi = math.atan2(tb.dot(self.side_b), tb.dot(self.side_a))
        for turn in range(turns):
            centre = self.ref0 + self.axis * (s + (turn - (turns - 1) / 2) * pitch)
            phase = rng.uniform(0, 2 * math.pi) if rng else 0.0
            pts = []
            for i in range(count):
                phi = self.roll + 2 * math.pi * i / count if corners else 2 * math.pi * i / count
                d = (self.radius + PAD) if corners else self._surface(phi) + PAD
                if bump:
                    d += bump * max(0.0, math.cos(phi - top_phi)) ** 4
                offset = d * (math.cos(phi) * self.side_a + math.sin(phi) * self.side_b)
                pts.append(unity(centre + offset + self.axis * tilt * math.sin(phi + phase)))
            kit.add_rope_loop(bm, pts, ROPE_RADIUS, sides=ROPE_SIDES, plane_normal=unity(self.axis))


def add_box(bm, centre, u, w, n, half):
    """Closed box (one shell) with axes u, w, n and half extents `half`, plank material."""
    verts = {}
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                co = (centre + u * half[0] * (2 * a - 1) + w * half[1] * (2 * b - 1) + n * half[2] * (2 * c - 1))
                verts[(a, b, c)] = (bm.verts.new(kit.to_blender(*co)), co)
    layer = bm.loops.layers.uv.active
    for axis in range(3):
        for side in (0, 1):
            others = [i for i in range(3) if i != axis]
            keys = []
            for p, q in ((0, 0), (1, 0), (1, 1), (0, 1)):
                key = [0, 0, 0]
                key[axis], key[others[0]], key[others[1]] = side, p, q
                keys.append(tuple(key))
            face = bm.faces.new([verts[k][0] for k in keys])
            face.material_index = kit.PLANKS
            face.smooth = False
            for loop, key in zip(face.loops, keys):
                rel = verts[key][1] - centre
                coords = (rel.dot(u), rel.dot(w), rel.dot(n))
                # The grain of the plank texture runs along V: map the plank's length (axis 0) to V.
                if 0 in others:
                    across = others[1] if others[0] == 0 else others[0]
                    uv = (coords[across], coords[0])
                else:
                    uv = (coords[others[0]], coords[others[1]])
                loop[layer].uv = (uv[0] / kit.PLANK_TILE, uv[1] / kit.PLANK_TILE)


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rng = random.Random(SEED)
    bm = kit.new_bmesh()
    spikes = {}
    for name, p0, h, e, length, radius, tip in SPIKES:
        back = B_BUTT_EXTENSION if name == "B" else 0.0
        spikes[name] = Spike(bm, rng, p0, direction(h, e), length, radius, tip, back=back)
    up = Vector((0, 1, 0))

    # Braces: thin logs from the wall face up to the middle of each spike, lashed there.
    for name, bottom, s in BRACES:
        spike = spikes[name]
        top = spike.point(s) - up * 0.04
        kit.add_log(bm, bottom, tuple(top), BRACE_RADIUS, rng, sides=BRACE_SIDES)
        spike.lash(bm, s, turns=3, pitch=0.05, rng=rng)

    # Second band nearer each tip.
    for spike in spikes.values():
        spike.lash(bm, spike.length - 0.75 - 0.25, turns=2, pitch=0.05, rng=rng)

    # Planks across neighbouring spikes, lashed at both crossings.
    plank_frames = []
    for first, second, s in PLANKS:
        a, b = spikes[first], spikes[second]
        lift = up * (max(a.radius, b.radius) + PLANK_THICKNESS / 2 + 0.005)
        p, q = a.point(s) + lift, b.point(s) + lift
        u = (q - p).normalized()
        w = (a.d + b.d).normalized()
        w = (w - u * w.dot(u)).normalized()
        n = u.cross(w)
        if n.y < 0:
            n = -n
        length = (q - p).length + 0.34
        add_box(bm, (p + q) / 2, u, w, n, (length / 2, PLANK_WIDTH / 2, PLANK_THICKNESS / 2))
        plank_frames.append((p, q, n))
        for spike in (a, b):
            spike.lash(bm, s, turns=1, rng=rng, samples=16, bump=PLANK_THICKNESS + 0.02, top=up)

    # Porcupine stakes: small sharpened logs tied to the planks and the spikes, pointing outward.
    mounts = []
    for p, q, n in plank_frames:
        for t in (0.34, 0.68):
            mounts.append(p + (q - p) * t + n * (PLANK_THICKNESS * 0.2))
    for name, s in (("A", 0.55), ("B", 0.75), ("C", 0.6)):
        spike = spikes[name]
        mounts.append(spike.point(s) + up * spike.radius * 0.6)
    for base in mounts:
        d = direction(rng.uniform(190, 260), rng.uniform(25, 62))
        length = rng.uniform(0.9, 1.5)
        stake = Spike(bm, rng, base - d * 0.05, d, length, rng.uniform(0.05, 0.07), length * 0.42, sides=6)
        stake.lash(bm, 0.26, turns=1, rng=rng)

    box_lo, box_hi = (-4.0, -2.8, -4.0), (1.6, 2.5, 1.6)
    check(bm)
    kit.finish("SM_CornerSpikes", bm, (0, 0, 0), tolerance=0.005, limits=(box_lo, box_hi))


def check(bm):
    """Butts and brace feet may sink a little into the masonry, but nothing deeper than DEPTH."""
    bad = []
    for v in bm.verts:
        x, y, z = -v.co.x, v.co.z, -v.co.y
        if x > DEPTH and z > DEPTH and y < 0.05:
            bad.append((round(x, 3), round(y, 3), round(z, 3)))
    print("MASONRY_VERTS", len(bad), bad[:6])
    if bad:
        sys.exit(1)


build()
