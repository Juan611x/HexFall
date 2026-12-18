"""Builds SM_WoodStairs: a rustic wooden scaffold that dresses the tutorial courtyard stairs (3.2 x 7.1 x 11.1 m).

The blockout stairs stay as the (invisible) colliders: a 24-step flight (rise 0.25, run 0.35, x -15..-12, z -0.4..8,
ascending toward +z) and a landing (z 8..10.5, top y 6). This model only changes the look, so every number below is
the blockout's, in world metres. Local frame (Unity axes): origin at world (-13.5, 0, 0), so local x = world x + 13.5
and z, y are the world ones. Place the prefab at (-13.5, 0, 0).

Both long faces (east, and the one against the west curtain wall) carry the same scaffold: log posts, a sloped
stringer, ledgers, crossed braces interlaced between the posts and cross ties linking the two faces. Treads are
one plank per step with the top exactly on the collider tread, the landing is planks over joists like the hay
shelter roof, and the east side and the north edge of the landing have a log railing. Rope lashes the joints.

    blender -b --factory-startup --python art/obstacles/build_wood_stairs.py
"""

import math
import os
import random
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

OX = -13.5                       # world x of the model origin
SEED = 2519
LIMITS = ((-1.51, -0.05, -0.45), (1.70, 7.10, 10.71))

# Blockout (world metres).
STEPS, RISE, RUN, Z0 = 24, 0.25, 0.35, -0.4
LANDING_Z0, LANDING_Z1, DECK = 8.0, 10.5, 6.0
X_WEST, X_EAST = -15.0, -12.0

# Treads and landing planks.
TREAD_THICK = 0.06
TREAD_GAP = 0.03
PLANK_WOBBLE = 0.006

# Stringers: axis a fixed distance under the line through the tread tops.
STRINGER_R = 0.10
STRINGER_DROP = 0.30
STRINGER_Z1 = 7.95
TIE_DROP = 0.12                  # cross tie axis below the stringer axis; post tops end there
TIE_R = 0.07

# Scaffold faces: east face x values, mirrored about x = -13.5 for the west face.
POST_X, POST_R = -12.24, 0.10
LEDGER_X, LEDGER_R = -12.09, 0.05
BRACE_A_X, BRACE_B_X, BRACE_R = -12.11, -12.17, 0.045
STATIONS = (0.7, 2.3, 3.9, 5.5, 7.1, 8.4, 9.45, 10.4)
LEDGER_Y = (1.2, 2.9, 4.6)
TIE_X = (-14.92, -11.9)

# Landing frame.
BEAM_Y, BEAM_R = 5.79, 0.10      # side beams along z under the planks
JOIST_Y, JOIST_R = 5.89, 0.05    # joists along x on the beams
JOIST_Z = (8.4, 9.45, 10.4)
NORTH_Z = 10.57                  # north edge beam and rail posts (inside the 10.5..10.7 collider)
NORTH_BEAM_Y, NORTH_BEAM_R = 5.80, 0.09

# Railing.
RAIL_X = -11.95
RAIL_POST_R = 0.06
RAIL_R = 0.045
HAND, LOWER = 0.97, 0.5          # above the step line / deck
RAIL_Z = (0.7, 2.3, 3.9, 5.5, 7.1)
ROPE_R = 0.02


def line_y(z):
    """Height of the line through the tread tops (tread centres)."""
    return RISE + (RISE / RUN) * (z - Z0 - RUN / 2)


def stringer_y(z):
    return line_y(z) - STRINGER_DROP


def tie_y(z):
    if z >= LANDING_Z0:
        return JOIST_Y
    return stringer_y(z) - TIE_DROP


def post_top(z):
    return BEAM_Y - BEAM_R if z >= LANDING_Z0 else tie_y(z)


def mirror(x):
    return 2 * OX - x


def L(x, y, z):
    return (x - OX, y, z)


class Builder:
    def __init__(self):
        self.rng = random.Random(SEED)
        self.bm = kit.new_bmesh()

    def log(self, p0, p1, radius, sides=6, jitter=0.006):
        r = self.rng
        a = [p0[0] + r.uniform(-jitter, jitter), p0[1], p0[2] + r.uniform(-jitter, jitter)]
        b = [p1[0] + r.uniform(-jitter, jitter), p1[1], p1[2] + r.uniform(-jitter, jitter)]
        kit.add_log(self.bm, L(*a), L(*b), radius * r.uniform(0.96, 1.04), r, sides=sides)

    def rope(self, cx, y, cz, rx, rz, points=6):
        pts = []
        phase = self.rng.uniform(0, math.pi)
        for i in range(points):
            t = phase + 2 * math.pi * i / points
            pts.append(L(cx + rx * math.cos(t), y, cz + rz * math.sin(t)))
        kit.add_rope_loop(self.bm, pts, ROPE_R, sides=4, plane_normal=(0, 1, 0))

    def plank(self, xa, xb, z_lo, z_hi, y_top):
        """One plank: grain along x (V of the texture), top at y_top, built flat in kit coords then placed."""
        before = set(self.bm.verts)
        width, length = z_hi - z_lo, xb - xa
        kit.add_slab(self.bm, (0.0, 0.0, 0.0), (width, TREAD_THICK, length), self.rng, 3, PLANK_WOBBLE, {}, clamp_x=(0.0, width))
        for vert in set(self.bm.verts) - before:
            kx, ky, kz = -vert.co.x, vert.co.z, -vert.co.y
            vert.co = kit.to_blender(xa + kz - OX, y_top - TREAD_THICK + ky, z_lo + kx)


def build():
    b = Builder()
    rng = b.rng

    # Treads: one plank per step, top face on the collider tread.
    for k in range(STEPS):
        z = Z0 + RUN * k
        b.plank(X_WEST + 0.015 + rng.uniform(0, 0.02), X_EAST - 0.005 - rng.uniform(0, 0.02),
                z + TREAD_GAP / 2, z + RUN - TREAD_GAP / 2, RISE * (k + 1))

    # Landing: planks along x over joists over side beams.
    count = 8
    pitch = (LANDING_Z1 - LANDING_Z0) / count
    for i in range(count):
        z = LANDING_Z0 + pitch * i
        b.plank(X_WEST + 0.015 + rng.uniform(0, 0.02), X_EAST - 0.005 - rng.uniform(0, 0.02),
                z + 0.011, z + pitch - 0.011, DECK)
    for x in (POST_X, mirror(POST_X)):
        b.log((x, BEAM_Y, LANDING_Z0 - 0.05), (x, BEAM_Y, LANDING_Z1 + 0.05), BEAM_R, sides=8)
    for z in JOIST_Z:
        b.log((TIE_X[0], JOIST_Y, z), (TIE_X[1], JOIST_Y, z), JOIST_R, sides=6)
    b.log((X_WEST + 0.05, NORTH_BEAM_Y, NORTH_Z), (TIE_X[1], NORTH_BEAM_Y, NORTH_Z), NORTH_BEAM_R, sides=6)

    # Cross ties on the flight.
    for z in STATIONS:
        if z < LANDING_Z0:
            b.log((TIE_X[0], tie_y(z), z), (TIE_X[1], tie_y(z), z), TIE_R, sides=6)

    for sign in (1, -1):
        face(b, (lambda x: x) if sign == 1 else mirror)

    railing(b)
    return b


def face(b, fx):
    """One long face of the scaffold; fx maps the east x to this face."""
    # Stringer under the tread ends, following the stair slope.
    b.log((fx(POST_X), stringer_y(0.0), 0.0), (fx(POST_X), stringer_y(STRINGER_Z1), STRINGER_Z1), STRINGER_R, sides=8)

    # Posts, each rising to just under the stringer / landing beam.
    for z in STATIONS:
        b.log((fx(POST_X), -0.04, z), (fx(POST_X), post_top(z), z), POST_R, sides=8)

    # Ledgers where the posts are tall enough.
    ledgers = []
    for y in LEDGER_Y:
        start = next((z for z in STATIONS if post_top(z) >= y + 0.15), None)
        if start is None:
            continue
        b.log((fx(LEDGER_X), y, start), (fx(LEDGER_X), y, STATIONS[-1]), LEDGER_R)
        ledgers.append((y, start))

    # Crossed braces between neighbouring posts, one on each side of the posts' plane.
    crossings = []
    for z_a, z_b in zip(STATIONS, STATIONS[1:]):
        tiers = [(0.3, None)]
        if z_a >= 8.0:
            tiers = [(0.25, 2.9), (2.9, 5.45)]
        for bottom, top_fixed in tiers:
            top_a = top_fixed if top_fixed is not None else post_top(z_a) - 0.3
            top_b = top_fixed if top_fixed is not None else post_top(z_b) - 0.3
            bot_a = bottom if z_a >= 8.0 or post_top(z_a) > 0.8 else 0.1
            if top_b - bot_a >= 0.5:
                b.log((fx(BRACE_A_X), bot_a, z_a), (fx(BRACE_A_X), top_b, z_b), BRACE_R)
            if top_a - bottom >= 0.5:
                b.log((fx(BRACE_B_X), top_a, z_a), (fx(BRACE_B_X), bottom, z_b), BRACE_R)
            if top_b - bot_a >= 0.5 and top_a - bottom >= 0.5:
                # Where the two diagonals meet (lines in the y-z plane).
                ya0, ya1 = bot_a, top_b
                yb0, yb1 = top_a, bottom
                denom = (ya1 - ya0) - (yb1 - yb0)
                if abs(denom) > 1e-6:
                    t = (yb0 - ya0) / denom
                    crossings.append((z_a + t * (z_b - z_a), ya0 + t * (ya1 - ya0)))

    # Rope lashings.
    for z, y in crossings:
        b.rope(fx(-12.14), y, z, 0.12, 0.11)
    for z in STATIONS:
        b.rope(fx(POST_X), tie_y(z) if z < LANDING_Z0 else JOIST_Y, z, 0.15, 0.15)
        b.rope(fx(POST_X), post_top(z) - 0.30, z, 0.14, 0.14)
    for y, start in ledgers:
        for z in STATIONS:
            if z >= start and z in (start, 7.1, 8.4, 10.4):
                b.rope(fx(-12.19), y, z, 0.17, 0.12)


def railing(b):
    """East side of the flight and landing, and the landing's north edge."""
    hand_run = lambda z: line_y(z) + HAND
    lower_run = lambda z: line_y(z) + LOWER
    z_break = (DECK - RISE) / (RISE / RUN) + Z0 + RUN / 2          # where the step line reaches the deck
    hand_deck, lower_deck = DECK + HAND, DECK + LOWER

    # East posts: from the cross tie / joist up to the handrail.
    posts = [(z, tie_y(z) - 0.05, hand_run(z)) for z in RAIL_Z]
    posts += [(z, JOIST_Y - 0.04, hand_deck) for z in (8.4, 9.45)]
    posts += [(NORTH_Z, NORTH_BEAM_Y - 0.05, hand_deck)]
    for z, y0, y1 in posts:
        b.log((RAIL_X, y0, z), (RAIL_X, y1, z), RAIL_POST_R, sides=6)
    # North posts.
    north_x = (-14.9, -13.4)
    for x in north_x:
        b.log((x, NORTH_BEAM_Y - 0.05, NORTH_Z), (x, hand_deck, NORTH_Z), RAIL_POST_R, sides=6)

    # Rails: sloped on the flight, level on the landing and along the north edge.
    z_first = RAIL_Z[0]
    b.log((RAIL_X, hand_run(z_first), z_first), (RAIL_X, hand_deck, z_break), RAIL_R)
    b.log((RAIL_X, hand_deck, z_break), (RAIL_X, hand_deck, NORTH_Z + 0.05), RAIL_R)
    b.log((RAIL_X, lower_run(z_first), z_first), (RAIL_X, lower_deck, z_break), RAIL_R)
    b.log((RAIL_X, lower_deck, z_break), (RAIL_X, lower_deck, NORTH_Z + 0.05), RAIL_R)
    b.log((X_WEST + 0.04, hand_deck, NORTH_Z), (RAIL_X + 0.05, hand_deck, NORTH_Z), RAIL_R)
    b.log((X_WEST + 0.04, lower_deck, NORTH_Z), (RAIL_X + 0.05, lower_deck, NORTH_Z), RAIL_R)

    # Lashings at the post/rail joints and the post feet.
    for z, y0, y1 in posts:
        top = hand_run(z) if z < LANDING_Z0 else hand_deck
        low = lower_run(z) if z < LANDING_Z0 else lower_deck
        b.rope(RAIL_X, top - 0.02, z, 0.09, 0.09)
        b.rope(RAIL_X, low, z, 0.09, 0.09)
        b.rope(RAIL_X, y0 + 0.12, z, 0.1, 0.1)
    for x in north_x:
        b.rope(x, hand_deck - 0.02, NORTH_Z, 0.09, 0.09)
        b.rope(x, lower_deck, NORTH_Z, 0.09, 0.09)
        b.rope(x, NORTH_BEAM_Y + 0.05, NORTH_Z, 0.09, 0.09)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    builder = build()
    kit.finish("SM_WoodStairs", builder.bm, (3.2, 7.1, 11.1), tolerance=0.001, limits=LIMITS)


main()
