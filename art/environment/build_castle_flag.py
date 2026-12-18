"""Builds SM_CastleFlag: a wooden flagpole with a small finial and a rippled, swallow-tailed purple cloth.

The wave of the cloth is baked into the mesh (the flag is static) and the cloth is two-sided: every face is
duplicated with flipped winding, so it reads from both sides with a plain single-sided material. Authored in Unity
axes (x east, y up, z north), origin at the foot of the pole; the cloth streams along +x from the top of the pole.
Run headless from the repository root:

    blender -b --factory-startup --python art/environment/build_castle_flag.py
"""

import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART_DIR = os.path.join(ROOT, "art", "environment")
GAME_DIR = os.path.join(ROOT, "game", "Assets", "_Project", "Art", "Environment", "Towers", "Models")
NAME = "SM_CastleFlag"
POLE_MATERIAL = "M_Obstacle_Planks"
CLOTH_MATERIAL = "M_CastleFlag"
POLE_COLOR = (0.30, 0.19, 0.10, 1)
CLOTH_COLOR = (0.22, 0.06, 0.34, 1)

POLE_HEIGHT = 6.0
POLE_RADIUS = 0.12
SIDES = 8
FINIAL_RADIUS = 0.2
FINIAL_HEIGHT = 0.5
CLOTH_LENGTH = 3.0
CLOTH_HEIGHT = 2.0
CLOTH_TOP = 5.8                   # y of the upper edge of the cloth
NOTCH = 0.6                       # depth of the swallow tail
COLUMNS = 12                      # quads along the cloth
ROWS = 4                          # quads across the cloth
WAVES = 1.75                      # full ripples along the cloth
AMPLITUDE = 0.32                  # ripple height at the free end; it grows from nothing at the pole


def to_blender(x, y, z):
    return Vector((-x, -z, y))


def add_face(bm, points, uvs, uv_layer, material, outward=None):
    verts = [bm.verts.new(to_blender(*p)) for p in points]
    face = bm.faces.new(verts)
    if outward is not None:
        face.normal_update()
        if face.normal.dot(to_blender(*outward)) < 0:
            face.normal_flip()
    face.material_index = material
    for loop, uv in zip(face.loops, uvs if outward is None else [uvs[verts.index(l.vert)] for l in face.loops]):
        loop[uv_layer].uv = uv
    face.smooth = False
    return face


def ring(radius, height, index):
    angle = 2 * math.pi * index / SIDES + math.pi / SIDES
    return (radius * math.cos(angle), height, radius * math.sin(angle))


def build_pole(bm, uv_layer):
    for i in range(SIDES):
        a, b = ring(POLE_RADIUS, 0.0, i), ring(POLE_RADIUS, 0.0, i + 1)
        c, d = ring(POLE_RADIUS, POLE_HEIGHT, i + 1), ring(POLE_RADIUS, POLE_HEIGHT, i)
        mid = ring(1.0, 0.0, i + 0.5)
        u0, u1 = i / SIDES, (i + 1) / SIDES
        add_face(bm, [a, b, c, d], [(u0, 0), (u1, 0), (u1, 3), (u0, 3)], uv_layer, 0, (mid[0], 0, mid[2]))
        # Finial: a pyramid on a slightly wider collar.
        e, f = ring(FINIAL_RADIUS, POLE_HEIGHT, i), ring(FINIAL_RADIUS, POLE_HEIGHT, i + 1)
        add_face(bm, [e, f, (0.0, POLE_HEIGHT + FINIAL_HEIGHT, 0.0)], [(u0, 0), (u1, 0), ((u0 + u1) / 2, 0.3)], uv_layer, 0, (mid[0], 0.8, mid[2]))
        add_face(bm, [e, f, ring(POLE_RADIUS, POLE_HEIGHT, i + 1), ring(POLE_RADIUS, POLE_HEIGHT, i)],
                 [(u0, 0), (u1, 0), (u1, 0.1), (u0, 0.1)], uv_layer, 0, (0, -1, 0))
    add_face(bm, [ring(POLE_RADIUS, 0.0, i) for i in range(SIDES)], [(0, 0)] * SIDES, uv_layer, 0, (0, -1, 0))


def cloth_point(column, row):
    """Position on the cloth. The free edge is cut into a swallow tail; the ripple travels along x."""
    t = row / ROWS
    length = CLOTH_LENGTH - NOTCH * (1.0 - abs(2.0 * t - 1.0))
    s = column / COLUMNS
    x = POLE_RADIUS * 0.6 + s * length
    y = CLOTH_TOP - t * CLOTH_HEIGHT
    ripple = AMPLITUDE * s * math.sin(2 * math.pi * WAVES * s)
    ripple += 0.05 * s * math.sin(2.5 * y + 4.0 * s)
    return (x, y, ripple), (s, 1.0 - t)


def build_cloth(bm, uv_layer):
    for row in range(ROWS):
        for column in range(COLUMNS):
            corners = [(column, row), (column + 1, row), (column + 1, row + 1), (column, row + 1)]
            pts = [cloth_point(*c) for c in corners]
            points = [p for p, _ in pts]
            uvs = [uv for _, uv in pts]
            add_face(bm, points, uvs, uv_layer, 1)
            # Back side: separate vertices, reversed winding.
            add_face(bm, list(reversed(points)), list(reversed(uvs)), uv_layer, 1)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    build_pole(bm, uv_layer)
    build_cloth(bm, uv_layer)
    mesh = bpy.data.meshes.new(NAME)
    bm.to_mesh(mesh)
    triangles = sum(len(f.verts) - 2 for f in bm.faces)
    bm.free()
    pole = bpy.data.materials.new(POLE_MATERIAL)
    cloth = bpy.data.materials.new(CLOTH_MATERIAL)
    mesh.materials.append(pole)
    mesh.materials.append(cloth)
    obj = bpy.data.objects.new(NAME, mesh)
    bpy.context.scene.collection.objects.link(obj)

    xs = [-v.co.x for v in mesh.vertices]
    ys = [v.co.z for v in mesh.vertices]
    zs = [-v.co.y for v in mesh.vertices]
    print("BOUNDS %s min=(%.3f, %.3f, %.3f) max=(%.3f, %.3f, %.3f)" % (NAME, min(xs), min(ys), min(zs), max(xs), max(ys), max(zs)))

    os.makedirs(GAME_DIR, exist_ok=True)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(GAME_DIR, NAME + ".fbx"),
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y",
        mesh_smooth_type="OFF",
        path_mode="STRIP",
    )
    for material, color in ((pole, POLE_COLOR), (cloth, CLOTH_COLOR)):
        material.use_nodes = True
        material.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = color
        material.diffuse_color = color
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ART_DIR, NAME + ".blend"))
    print("MODEL_OK", NAME, "verts", len(mesh.vertices), "tris", triangles)


main()
