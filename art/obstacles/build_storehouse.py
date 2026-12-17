"""Builds SM_Storehouse: a closed stone storehouse that fills an empty bay of the tutorial courtyard (3.0 x 6.0 x 4.3 m).

Local frame (Unity axes): origin at the bottom centre of the footprint, +x east (the courtyard side, where the door
is), +z north, y up. The west (x = -1.5) and north (z = +2.15) sides touch the curtain walls and the south side
(z = -2.15) touches the stair landing railing, so only the east and south walls are modelled.

Walls are stone (M_CastleStone, UVs in metres like the ProBuilder castle walls). A wooden roof sits on top: thin
logs along x (their ends show along the east eave) carry rough-hewn planks along z (their ends show along the south
eave), with gaps between the planks. The top of the planks is exactly y = 6.0, the height of the wall walk.
The door is dark vertical planks with two battens, set back inside a stone frame with a rounded arch.

    blender -b --factory-startup --python art/obstacles/build_storehouse.py
"""

import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

BOX = (3.0, 6.0, 4.3)
HALF_X = BOX[0] / 2
HALF_Z = BOX[2] / 2
TOP = BOX[1]
DOOR, STONE, RECESS = 4, 5, 6
EXTRA_MATERIALS = ("M_Obstacle_Planks_Dark", "M_CastleStone", "M_CastleStone_Recess")
SEED = 6021

# Walls: faces are recessed from the box so the roof eaves and the door frame stay inside it.
WALL_TOP = 5.62
WALL_THICKNESS = 0.35
EAST_FACE = 1.36
SOUTH_FACE = -2.01
EAST_WALL = (EAST_FACE - WALL_THICKNESS, EAST_FACE)
SOUTH_WALL = (SOUTH_FACE, SOUTH_FACE + WALL_THICKNESS)

# Door and its stone frame (on the east face, centred on z = 0).
DOOR_HALF = 0.65            # half the clear width; also the arch radius
SPRING = 2.3                # height of the arch springing line (top of the straight door part)
FRAME_WIDTH = 0.25
FRAME_FRONT = HALF_X        # frame protrudes to the box face
FRAME_BACK = EAST_FACE - 0.02
VOUSSOIRS = 9
DOOR_X = (EAST_FACE + 0.01, EAST_FACE + 0.08)   # door plane, recessed behind the frame front
DOOR_PLANKS = 5

# Roof.
ROOF_LOG_RADIUS = 0.14
ROOF_LOG_Y = WALL_TOP + 0.12
PLANK_LO = ROOF_LOG_Y + ROOF_LOG_RADIUS + 0.0
ROOF_PLANKS = 10
PLANK_GAP = 0.045
PLANK_WOBBLE = 0.02


def unity_of(vert):
    return Vector((-vert.co.x, vert.co.z, -vert.co.y))


def stone_uv(bm, face):
    """Metre UVs from the dominant axis of the face, matching the brick scale of the castle walls."""
    face.normal_update()
    n = face.normal
    # face.normal is in Blender axes: blender x = -unity x, blender y = -unity z, blender z = unity y
    ax, ay, az = abs(n.x), abs(n.z), abs(n.y)
    layer = bm.loops.layers.uv.active
    for loop in face.loops:
        u = unity_of(loop.vert)
        if ax >= ay and ax >= az:
            uv = (u.z, u.y)
        elif ay >= az:
            uv = (u.x, u.z)
        else:
            uv = (u.x, u.y)
        loop[layer].uv = uv


def add_prism(bm, poly, x0, x1, edge_material, cap_material=STONE):
    """Closed stone prism: a polygon in the z-y plane (list of (z, y), convex) extruded from x0 to x1."""
    count = len(poly)
    back = [bm.verts.new(kit.to_blender(x0, y, z)) for z, y in poly]
    front = [bm.verts.new(kit.to_blender(x1, y, z)) for z, y in poly]
    faces = [(front, cap_material), (back[::-1], cap_material)]
    for i in range(count):
        j = (i + 1) % count
        faces.append(([back[i], back[j], front[j], front[i]], edge_material(poly[i], poly[j])))
    for verts, material in faces:
        face = bm.faces.new(verts)
        face.material_index = material
        face.smooth = False
        stone_uv(bm, face)


def add_stone_box(bm, lo, hi):
    """Stone block between two Unity corners: eight shared vertices, six quads."""
    z0, z1 = lo[2], hi[2]
    poly = [(z0, lo[1]), (z1, lo[1]), (z1, hi[1]), (z0, hi[1])]
    add_prism(bm, poly, lo[0], hi[0], lambda p, q: STONE)


def is_reveal(p, q):
    """Inner faces of the door frame: the jamb sides and the arch underside."""
    near = lambda a, b: abs(a - b) < 1e-4
    if near(abs(p[0]), DOOR_HALF) and near(abs(q[0]), DOOR_HALF):
        return True
    dist = lambda pt: math.hypot(pt[0], pt[1] - SPRING)
    return near(dist(p), DOOR_HALF) and near(dist(q), DOOR_HALF)


def reveal_material(p, q):
    return RECESS if is_reveal(p, q) else STONE


def frame_material(p, q):
    """The frame is cut from the darker recess stone so it reads against the wall (all faces, not only the reveal)."""
    return RECESS


def build_walls(bm):
    add_stone_box(bm, (EAST_WALL[0], 0.0, SOUTH_WALL[0]), (EAST_WALL[1], WALL_TOP, HALF_Z))
    add_stone_box(bm, (-HALF_X, 0.0, SOUTH_WALL[0]), (EAST_WALL[0], WALL_TOP, SOUTH_WALL[1]))


def build_frame(bm):
    outer = DOOR_HALF + FRAME_WIDTH
    for sign in (-1, 1):
        z0, z1 = sorted((sign * DOOR_HALF, sign * outer))
        poly = [(z0, 0.0), (z1, 0.0), (z1, SPRING), (z0, SPRING)]
        add_prism(bm, poly, FRAME_BACK, FRAME_FRONT, frame_material, RECESS)
    step = math.pi / VOUSSOIRS
    for k in range(VOUSSOIRS):
        a0, a1 = k * step, (k + 1) * step
        point = lambda radius, a: (radius * math.cos(a), SPRING + radius * math.sin(a))
        poly = [point(DOOR_HALF, a0), point(outer, a0), point(outer, a1), point(DOOR_HALF, a1)]
        add_prism(bm, poly, FRAME_BACK, FRAME_FRONT, frame_material, RECESS)


def add_slab_axes(bm, rng, lo, hi, across, thick, along, segments, wobble, materials):
    """kit.add_slab with its x/y/z mapped to the given Unity axes (0 = x, 1 = y, 2 = z).

    lo / hi are Unity corners; the slab is built flat and its new vertices are permuted into place."""
    before = set(bm.verts)
    kit.add_slab(bm, (lo[across], lo[thick], lo[along]), (hi[across], hi[thick], hi[along]), rng, segments, wobble, materials,
                 clamp_x=(lo[across], hi[across]))
    for vert in set(bm.verts) - before:
        kx, ky, kz = -vert.co.x, vert.co.z, -vert.co.y
        unity = [0.0, 0.0, 0.0]
        unity[across], unity[thick], unity[along] = kx, ky, kz
        vert.co = kit.to_blender(*unity)


def build_door(bm, rng):
    left = -DOOR_HALF - 0.05
    width = 2 * (DOOR_HALF + 0.05)
    plank = width / DOOR_PLANKS
    for i in range(DOOR_PLANKS):
        z0 = left + i * plank - (0.012 if i else 0.0)
        z1 = left + (i + 1) * plank + (0.012 if i < DOOR_PLANKS - 1 else 0.0)
        near_centre = min(abs(z0), abs(z1)) if z0 * z1 > 0 else 0.0
        top = SPRING + math.sqrt(max(DOOR_HALF ** 2 - min(near_centre, DOOR_HALF - 0.01) ** 2, 0.0)) + 0.1
        front = DOOR_X[1] - rng.uniform(0.0, 0.012)
        materials = {key: DOOR for key in ("+x", "-x", "+y", "-y", "+z", "-z")}
        add_slab_axes(bm, rng, (DOOR_X[0], 0.0, z0), (front, top, z1), 2, 0, 1, 4, 0.008, materials)
    for y0 in (0.55, 1.55):
        materials = {key: DOOR for key in ("+x", "-x", "+y", "-y", "+z", "-z")}
        add_slab_axes(bm, rng, (DOOR_X[1] - 0.005, y0, -DOOR_HALF - 0.03), (DOOR_X[1] + 0.045, y0 + 0.17, DOOR_HALF + 0.03),
                      1, 0, 2, 3, 0.006, materials)


def build_roof(bm, rng):
    # Thin logs along x resting on the walls; their ends show along the east eave.
    count = 7
    for i in range(count):
        z = -1.95 + (2.0 + 1.95) * i / (count - 1)
        radius = ROOF_LOG_RADIUS * rng.uniform(0.95, 1.05)
        x0 = -HALF_X + rng.uniform(0.0, 0.05)
        x1 = HALF_X - rng.uniform(0.0, 0.08)
        y = ROOF_LOG_Y + rng.uniform(-0.01, 0.01)
        kit.add_log(bm, (x0, y, z + rng.uniform(-0.01, 0.01)), (x1, y + rng.uniform(-0.01, 0.01), z), radius, rng)

    # Rough-hewn planks along z over the logs, side by side with gaps; their top is exactly y = 6.0.
    usable = BOX[0] - PLANK_GAP * (ROOF_PLANKS - 1)
    widths = [rng.uniform(0.85, 1.15) for _ in range(ROOF_PLANKS)]
    scale = usable / sum(widths)
    x = -HALF_X
    for index, width in enumerate(widths):
        width *= scale
        z0 = -HALF_Z + rng.uniform(0.0, 0.07)
        z1 = HALF_Z - rng.uniform(0.0, 0.07)
        materials = {}
        if index == 0:
            materials["-x"] = kit.BARK
        if index == ROOF_PLANKS - 1:
            materials["+x"] = kit.BARK
        add_slab_axes(bm, rng, (x, PLANK_LO, z0), (x + width, TOP, z1), 0, 1, 2, 6, PLANK_WOBBLE, materials)
        x += width + PLANK_GAP


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rng = random.Random(SEED)
    bm = kit.new_bmesh()
    build_walls(bm)
    build_frame(bm)
    build_door(bm, rng)
    build_roof(bm, rng)
    kit.finish("SM_Storehouse", bm, BOX, tolerance=0.001, extra_materials=EXTRA_MATERIALS)


main()
