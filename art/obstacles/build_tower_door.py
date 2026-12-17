"""Builds SM_TowerDoor: the storehouse door (dark planks, arched stone voussoir frame) set in a deep stone reveal.

Local frame (Unity axes): origin at the foot of the door on the wall face, +x points out of the wall, y up, z along
the wall. The wall face is the plane x = 0; the frame stands 0.35 m proud of it and sinks 0.05 m into it, the
planks sit back at x 0.22..0.29 inside the reveal (nothing visible within 0.2 m of the wall plane: PSX vertex snapping
shifts the big wall triangles by decimetres at a distance and would flicker). A threshold stone reaches x 0.40. Rotate the prefab about y to put it on another face: yaw 0 faces +x, 270 faces +z, 90 faces -z,
180 faces -x. 2.95 m clear height under the arch, 1.3 m clear width, 1.8 m with the frame.

    blender -b --factory-startup --python art/obstacles/build_tower_door.py
"""

import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

DOOR, RECESS = 4, 5
EXTRA_MATERIALS = ("M_Obstacle_Planks_Dark", "M_CastleStone_Recess")
SEED = 6021
LIMITS = ((-0.06, 0.0, -0.93), (0.41, 3.22, 0.93))

DOOR_HALF = 0.65
SPRING = 2.3
FRAME_WIDTH = 0.25
FRAME_FRONT, FRAME_BACK = 0.35, -0.05
THRESHOLD = (0.05, 0.40)        # threshold stone: height, front
VOUSSOIRS = 9
DOOR_X = (0.22, 0.29)           # planks set back inside a deep reveal, 0.22 m off the wall plane: the PSX vertex snapping
                                # shifts the huge wall triangles by decimetres at a distance, so nothing may sit near x = 0
DOOR_PLANKS = 5


def unity_of(vert):
    return Vector((-vert.co.x, vert.co.z, -vert.co.y))


def stone_uv(bm, face):
    face.normal_update()
    n = face.normal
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


def add_prism(bm, poly, x0, x1, material=RECESS):
    """Closed prism (recess stone by default): a convex polygon in the z-y plane extruded from x0 to x1."""
    count = len(poly)
    back = [bm.verts.new(kit.to_blender(x0, y, z)) for z, y in poly]
    front = [bm.verts.new(kit.to_blender(x1, y, z)) for z, y in poly]
    faces = [front, back[::-1]]
    for i in range(count):
        j = (i + 1) % count
        faces.append([back[i], back[j], front[j], front[i]])
    for verts in faces:
        face = bm.faces.new(verts)
        face.material_index = material
        face.smooth = False
        stone_uv(bm, face)


def build_frame(bm):
    outer = DOOR_HALF + FRAME_WIDTH
    add_prism(bm, [(-outer, 0.0), (outer, 0.0), (outer, THRESHOLD[0]), (-outer, THRESHOLD[0])], FRAME_BACK, THRESHOLD[1])
    for sign in (-1, 1):
        z0, z1 = sorted((sign * DOOR_HALF, sign * outer))
        add_prism(bm, [(z0, 0.0), (z1, 0.0), (z1, SPRING), (z0, SPRING)], FRAME_BACK, FRAME_FRONT)
    step = math.pi / VOUSSOIRS
    point = lambda radius, a: (radius * math.cos(a), SPRING + radius * math.sin(a))
    for k in range(VOUSSOIRS):
        a0, a1 = k * step, (k + 1) * step
        add_prism(bm, [point(DOOR_HALF, a0), point(outer, a0), point(outer, a1), point(DOOR_HALF, a1)], FRAME_BACK, FRAME_FRONT)


def add_slab_axes(bm, rng, lo, hi, across, thick, along, segments, wobble, materials):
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
    materials = {key: DOOR for key in ("+x", "-x", "+y", "-y", "+z", "-z")}
    for i in range(DOOR_PLANKS):
        z0 = left + i * plank - (0.012 if i else 0.0)
        z1 = left + (i + 1) * plank + (0.012 if i < DOOR_PLANKS - 1 else 0.0)
        near_centre = min(abs(z0), abs(z1)) if z0 * z1 > 0 else 0.0
        top = SPRING + math.sqrt(max(DOOR_HALF ** 2 - min(near_centre, DOOR_HALF - 0.01) ** 2, 0.0)) + 0.1
        front = DOOR_X[1] - rng.uniform(0.0, 0.012)
        add_slab_axes(bm, rng, (DOOR_X[0], 0.0, z0), (front, top, z1), 2, 0, 1, 4, 0.008, materials)
    for y0 in (0.55, 1.55):
        add_slab_axes(bm, rng, (DOOR_X[1] - 0.005, y0, -DOOR_HALF - 0.03), (DOOR_X[1] + 0.045, y0 + 0.17, DOOR_HALF + 0.03),
                      1, 0, 2, 3, 0.006, materials)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rng = random.Random(SEED)
    bm = kit.new_bmesh()
    build_frame(bm)
    build_door(bm, rng)
    kit.finish("SM_TowerDoor", bm, (0, 0, 0), tolerance=0.001, limits=LIMITS, extra_materials=EXTRA_MATERIALS)


if __name__ == "__main__":
    main()
