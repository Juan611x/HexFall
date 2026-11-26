"""Builds the projectile bodies: three chunky low-poly rocks and a low-poly fireball.

Rocks: icosphere (bmesh subdivisions=2, 80 triangles, radius 0.5) with each vertex pushed radially by a seeded random
factor and then a mild non-uniform scale, flat shaded, with a cube-projected UV so a tiling rock texture maps
without heavy stretching. Fireball: the same icosphere, smooth shaded, spherical UVs, no displacement.
Deterministic: every variant uses a fixed seed.

Run headless from the repository root:

    blender -b --factory-startup --python art/vfx/projectiles/build_projectile_bodies.py

Output (one mesh object per file, named after the file):
    game/Assets/_Project/VFX/Projectiles/Models/Rock_A.fbx
    game/Assets/_Project/VFX/Projectiles/Models/Rock_B.fbx
    game/Assets/_Project/VFX/Projectiles/Models/Rock_C.fbx
    game/Assets/_Project/VFX/Projectiles/Models/Fireball.fbx
"""

import math
import os
import random

import bmesh
import bpy

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT_DIR = os.path.join(ROOT, "game", "Assets", "_Project", "VFX", "Projectiles", "Models")

RADIUS = 0.5
ROCKS = (("Rock_A", 11), ("Rock_B", 23), ("Rock_C", 37))
HALF_EXTENT_RANGE = (0.3, 0.65)


def new_icosphere():
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=RADIUS, calc_uvs=False)
    return bm


def displace_rock(bm, seed):
    rng = random.Random(seed)
    for v in bm.verts:
        v.co *= rng.uniform(0.78, 1.12)
    sx, sy, sz = rng.uniform(0.85, 1.05), rng.uniform(0.75, 0.95), rng.uniform(0.85, 1.05)
    for v in bm.verts:
        v.co.x *= sx
        v.co.y *= sy
        v.co.z *= sz


def cube_project_uvs(bm, tile=1.0):
    """Per-face box mapping: project along the dominant axis of the face normal."""
    uv = bm.loops.layers.uv.active
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for loop in f.loops:
            c = loop.vert.co
            if ax == 0:
                loop[uv].uv = (c.y * tile, c.z * tile)
            elif ax == 1:
                loop[uv].uv = (c.x * tile, c.z * tile)
            else:
                loop[uv].uv = (c.x * tile, c.y * tile)


def spherical_uvs(bm):
    """Equirectangular mapping with the wrap seam fixed per face (poles are Blender Z).

    A pole vertex has no longitude (atan2(0, 0)), so it takes the mean u of the face's other corners; otherwise
    the pole triangles next to the seam would span half the texture and smear it into a band.
    """
    uv = bm.loops.layers.uv.active
    for f in bm.faces:
        poles = [math.hypot(l.vert.co.x, l.vert.co.y) < 1e-6 for l in f.loops]
        us = [math.atan2(l.vert.co.y, l.vert.co.x) / (2.0 * math.pi) + 0.5 for l in f.loops]
        ring = [u for u, pole in zip(us, poles) if not pole]
        if max(ring) - min(ring) > 0.5:
            us = [u + 1.0 if u < 0.5 else u for u in us]
            ring = [u + 1.0 if u < 0.5 else u for u in ring]
        us = [sum(ring) / len(ring) if pole else u for u, pole in zip(us, poles)]
        for loop, u in zip(f.loops, us):
            c = loop.vert.co
            v = math.asin(max(-1.0, min(1.0, c.z / max(c.length, 1e-9)))) / math.pi + 0.5
            loop[uv].uv = (u, v)


def export(name, bm, smooth):
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.smooth = smooth
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    path = os.path.join(OUT_DIR, name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        path_mode="STRIP",
    )
    coords = [v.co for v in mesh.vertices]
    half = tuple((max(c[i] for c in coords) - min(c[i] for c in coords)) / 2.0 for i in range(3))
    print("%s: triangles=%d half-extents(x,y,z)=%.3f %.3f %.3f -> %s" % (name, len(mesh.polygons), half[0], half[1], half[2], path))
    return mesh, half


bpy.ops.wm.read_factory_settings(use_empty=True)
os.makedirs(OUT_DIR, exist_ok=True)

meshes = []
shapes = []
for name, seed in ROCKS:
    bm = new_icosphere()
    displace_rock(bm, seed)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    cube_project_uvs(bm)
    # Validate before writing, so a bad seed never leaves an invalid FBX in the Unity project.
    half = tuple((max(v.co[i] for v in bm.verts) - min(v.co[i] for v in bm.verts)) / 2.0 for i in range(3))
    assert all(HALF_EXTENT_RANGE[0] <= h <= HALF_EXTENT_RANGE[1] for h in half), (name, half)
    shape = tuple(round(c, 5) for v in bm.verts for c in v.co)
    assert shape not in shapes, "rock variants must differ: " + name
    shapes.append(shape)
    mesh, half = export(name, bm, smooth=False)
    meshes.append(mesh)

bm = new_icosphere()
spherical_uvs(bm)
export("Fireball", bm, smooth=True)
