"""Builds SM_TowerRoof: the pointed orange-slate roof of the tutorial castle corner towers.

A flared 12-sided cone that overhangs the 8 x 8 m square shaft, with a thin eave band and a flat
soffit that closes it from below. Authored in Unity axes (x east, y up, z north), origin at the
centre of the soffit, which sits on the top of the shaft. Run headless from the repository root:

    blender -b --factory-startup --python art/environment/build_tower_roof.py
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
TEXTURE = os.path.join(ROOT, "game", "Assets", "ThirdParty", "ScreamingBrainStudios", "TinyTexturePack1", "Roofs_07-128x128.png")
NAME = "SM_TowerRoof"
MATERIAL = "M_TowerRoof"
FALLBACK_COLOR = (0.75, 0.40, 0.20, 1)

SIDES = 12
ANGLE_OFFSET = math.radians(15)   # puts a vertex on each diagonal, over the shaft corners
EAVE_THICKNESS = 0.15
# Slope profile from the eave up: (radius, height). The low ring is a gentle kick, the rest a steep spire.
PROFILE = ((6.0, EAVE_THICKNESS), (4.9, 1.35), (0.0, 10.0))
TILES_AROUND = 18                 # whole tiles around the eave, so the texture wraps without a seam
TILE = 2.0                        # metres per texture tile along the slope and on the soffit


def to_blender(x, y, z):
    return Vector((-x, -z, y))


def ring_point(radius, height, index):
    angle = ANGLE_OFFSET + 2 * math.pi * index / SIDES
    return (radius * math.cos(angle), height, radius * math.sin(angle))


def add_face(bm, uv_layer, points, uvs, outward, smooth):
    verts = [bm.verts.new(to_blender(*p)) for p in points]
    uv_of = dict(zip(verts, uvs))
    face = bm.faces.new(verts)
    face.normal_update()
    if face.normal.dot(to_blender(*outward)) < 0:
        face.normal_flip()
    for loop in face.loops:
        loop[uv_layer].uv = uv_of[loop.vert]
    face.smooth = smooth
    return face


def build(bm):
    uv_layer = bm.loops.layers.uv.new("UVMap")
    u_step = TILES_AROUND / SIDES

    # Slope: one band of quads per profile step, triangles at the apex. v grows along the slope.
    v = [0.0]
    for (r0, h0), (r1, h1) in zip(PROFILE, PROFILE[1:]):
        v.append(v[-1] + math.hypot(r1 - r0, h1 - h0) / TILE)
    for step in range(len(PROFILE) - 1):
        (r0, h0), (r1, h1) = PROFILE[step], PROFILE[step + 1]
        for i in range(SIDES):
            mid = ring_point(1.0, 0.0, i + 0.5)
            outward = (mid[0], 0.6, mid[2])
            u0, u1 = i * u_step, (i + 1) * u_step
            if r1 == 0.0:
                points = [ring_point(r0, h0, i), ring_point(r0, h0, i + 1), (0.0, h1, 0.0)]
                uvs = [(u0, v[step]), (u1, v[step]), ((u0 + u1) / 2, v[step + 1])]
            else:
                points = [ring_point(r0, h0, i), ring_point(r0, h0, i + 1), ring_point(r1, h1, i + 1), ring_point(r1, h1, i)]
                uvs = [(u0, v[step]), (u1, v[step]), (u1, v[step + 1]), (u0, v[step + 1])]
            add_face(bm, uv_layer, points, uvs, outward, smooth=True)

    # Eave band: the thin vertical edge of the slates, below the slope.
    eave = PROFILE[0][0]
    band_v = EAVE_THICKNESS / TILE
    for i in range(SIDES):
        mid = ring_point(1.0, 0.0, i + 0.5)
        points = [ring_point(eave, 0.0, i), ring_point(eave, 0.0, i + 1), ring_point(eave, EAVE_THICKNESS, i + 1), ring_point(eave, EAVE_THICKNESS, i)]
        uvs = [(i * u_step, -band_v), ((i + 1) * u_step, -band_v), ((i + 1) * u_step, 0.0), (i * u_step, 0.0)]
        add_face(bm, uv_layer, points, uvs, (mid[0], 0.0, mid[2]), smooth=False)

    # Soffit: flat polygon closing the roof from below, mapped from above.
    points = [ring_point(eave, 0.0, i) for i in range(SIDES)]
    uvs = [(p[0] / TILE, p[2] / TILE) for p in points]
    add_face(bm, uv_layer, points, uvs, (0.0, -1.0, 0.0), smooth=False)

    # Weld the slope rings so smooth shading blends across the sides; band and soffit stay hard-edged.
    slope = [v for f in bm.faces if f.smooth for v in f.verts]
    bmesh.ops.remove_doubles(bm, verts=list(set(slope)), dist=1e-4)


def preview_material(material):
    material.use_nodes = True
    nodes = material.node_tree.nodes
    bsdf = nodes["Principled BSDF"]
    if os.path.exists(TEXTURE):
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(TEXTURE)
        tex.interpolation = "Closest"
        material.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = FALLBACK_COLOR
    bsdf.inputs["Roughness"].default_value = 1.0
    material.diffuse_color = FALLBACK_COLOR


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bm = bmesh.new()
    build(bm)
    mesh = bpy.data.meshes.new(NAME)
    bm.to_mesh(mesh)
    triangles = sum(len(f.verts) - 2 for f in bm.faces)
    bm.free()
    material = bpy.data.materials.new(MATERIAL)
    mesh.materials.append(material)
    obj = bpy.data.objects.new(NAME, mesh)
    bpy.context.scene.collection.objects.link(obj)

    xs = [-v.co.x for v in mesh.vertices]
    ys = [v.co.z for v in mesh.vertices]
    zs = [-v.co.y for v in mesh.vertices]
    print("BOUNDS %s min=(%.3f, %.3f, %.3f) max=(%.3f, %.3f, %.3f)" % (NAME, min(xs), min(ys), min(zs), max(xs), max(ys), max(zs)))
    downward = [p for p in mesh.polygons if p.normal.z < -0.5]
    if len(downward) != 1:
        print("NORMALS_VIOLATION", NAME, "downward faces:", len(downward))
        sys.exit(1)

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
    preview_material(material)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ART_DIR, NAME + ".blend"))
    print("MODEL_OK", NAME, "verts", len(mesh.vertices), "tris", triangles)


main()
