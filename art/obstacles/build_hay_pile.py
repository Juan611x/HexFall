"""Builds SM_HayPile: a lumpy hay mound for the lean-to shelter (2.6 x 1.0 x 1.9 m, flat bottom at y 0).

Local frame (Unity axes): origin at the bottom centre of the footprint, +x east, +z north. The back
(z = -0.95) and east (x = +1.3) sides end in vertical walls where the mound meets the castle walls;
the west and front sides ramp down to the ground. UVs are projected per face along the dominant normal
axis in metres, so one hay tile is about one metre without strong stretching.

    blender -b --factory-startup --python art/obstacles/build_hay_pile.py
"""

import math
import os
import random
import sys

import bmesh
import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

NAME = "SM_HayPile"
X0, X1 = -1.3, 1.3          # west edge ramps, east edge is the wall
Z0, Z1 = -0.95, 0.95        # back edge is the wall, front edge ramps
COLS, ROWS = 5, 4           # user (2026-12-17): far fewer polygons for the PSX look
HEIGHT = 1.0
RAMP_X = 1.35               # ramp length at the west edge (m)
RAMP_Z = 1.25               # ramp length at the front edge (m)
LUMPS = 6
SEED = 931
TILE = 1.0


def ramp(t):
    """0 at the ground edge, 1 at the full height; gentle start so the foot is not a sharp wedge."""
    t = min(max(t, 0.0), 1.0)
    return t * t * (3.0 - 2.0 * t) * 0.55 + t * 0.45


def build():
    rng = random.Random(SEED)
    lumps = [(rng.uniform(X0 + 0.3, X1), rng.uniform(Z0 + 0.2, Z1 - 0.2), rng.uniform(0.38, 0.6), rng.uniform(0.2, 0.4) * rng.choice((1, 1, 1, -0.5)))
             for _ in range(LUMPS)]

    def surface(x, z):
        profile = min(1.0, 1.35 * min(ramp((x - X0) / RAMP_X), ramp((Z1 - z) / RAMP_Z)))
        shape = 0.5 + 0.12 * math.sin(1.7 * x + 0.6) * math.cos(1.3 * z)
        bumps = sum(h * math.exp(-((x - cx) ** 2 + (z - cz) ** 2) / (2 * r * r)) for cx, cz, r, h in lumps)
        return profile * (shape + bumps)

    grid = []
    for j in range(ROWS + 1):
        row = []
        for i in range(COLS + 1):
            x = X0 + (X1 - X0) * i / COLS
            z = Z0 + (Z1 - Z0) * j / ROWS
            # Jitter the interior so the grid does not read as a lattice; the borders stay straight.
            if 0 < i < COLS:
                x += rng.uniform(-0.25, 0.25) * (X1 - X0) / COLS
            if 0 < j < ROWS:
                z += rng.uniform(-0.25, 0.25) * (Z1 - Z0) / ROWS
            row.append([x, surface(x, z) * rng.uniform(0.93, 1.07), z])
        grid.append(row)
    peak = max(v[1] for row in grid for v in row)
    for row in grid:
        for v in row:
            v[1] *= HEIGHT / peak
            if v[1] < 0.004:
                v[1] = 0.0

    bm = kit.new_bmesh()
    verts = [[bm.verts.new(kit.to_blender(*v)) for v in row] for row in grid]
    uv_layer = bm.loops.layers.uv.active

    def add_face(points, outward):
        """points: Blender verts; outward: Blender-space direction the face must look to."""
        face = bm.faces.new(points)
        bm.normal_update()
        if face.normal.dot(outward) < 0:
            face.normal_flip()
        face.material_index = 0
        face.smooth = True
        return face

    up = kit.to_blender(0, 1, 0)
    for j in range(ROWS):
        for i in range(COLS):
            a, b, c, d = verts[j][i], verts[j][i + 1], verts[j + 1][i + 1], verts[j + 1][i]
            # Split each cell along the diagonal that keeps the lumps more natural.
            if (i + j) % 2:
                add_face((a, b, c), up)
                add_face((a, c, d), up)
            else:
                add_face((a, b, d), up)
                add_face((b, c, d), up)

    # Vertical walls on the back (z = Z0, Unity -z) and east (x = X1) sides, down to the ground.
    def wall(top_verts, outward):
        bottoms = []
        for v in top_verts:
            co = v.co.copy()
            co.z = 0.0
            bottoms.append(bm.verts.new(co))
        for k in range(len(top_verts) - 1):
            a, b = top_verts[k], top_verts[k + 1]
            c, d = bottoms[k + 1], bottoms[k]
            if a.co.z < 1e-6 and b.co.z < 1e-6:
                continue
            add_face((a, b, c, d), outward)

    wall([verts[0][i] for i in range(COLS + 1)], kit.to_blender(0, 0, -1))
    wall([verts[j][COLS] for j in range(ROWS + 1)], kit.to_blender(1, 0, 0))

    # Planar UVs per face along the dominant axis of its normal (Unity space), in metres.
    bm.normal_update()
    for face in bm.faces:
        n = kit.Vector((-face.normal.x, face.normal.z, -face.normal.y))
        axis = max(range(3), key=lambda k: abs(n[k]))
        for loop in face.loops:
            x, y, z = -loop.vert.co.x, loop.vert.co.z, -loop.vert.co.y
            u, v = {0: (z, y), 1: (x, z), 2: (x, y)}[axis]
            loop[uv_layer].uv = (u / TILE, v / TILE)

    mesh = bpy.data.meshes.new(NAME)
    bm.to_mesh(mesh)
    triangles = sum(len(f.verts) - 2 for f in bm.faces)
    bm.free()

    material = bpy.data.materials.new("M_Hay")
    material.use_nodes = True
    mesh.materials.append(material)
    obj = bpy.data.objects.new(NAME, mesh)
    bpy.context.scene.collection.objects.link(obj)

    xs = [-v.co.x for v in mesh.vertices]
    ys = [v.co.z for v in mesh.vertices]
    zs = [-v.co.y for v in mesh.vertices]
    print("BOUNDS %s min=(%.3f, %.3f, %.3f) max=(%.3f, %.3f, %.3f) box=(2.6, 1.0, 1.9)" % (NAME, min(xs), min(ys), min(zs), max(xs), max(ys), max(zs)))
    if min(xs) < X0 - 0.01 or max(xs) > X1 + 0.01 or min(zs) < Z0 - 0.01 or max(zs) > Z1 + 0.01 or min(ys) < -0.001 or max(ys) > 1.02:
        print("BOUNDS_VIOLATION", NAME)
        sys.exit(1)

    # Material look in the preview only; Unity remaps the slot to M_Hay.
    path = os.path.join(kit.ROOT, "game/Assets/ThirdParty/TextureCan/Ground0018/ground_0018_color_1k.jpg")
    nodes = material.node_tree.nodes
    if os.path.exists(path):
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(path)
        tex.interpolation = "Closest"
        material.node_tree.links.new(tex.outputs["Color"], nodes["Principled BSDF"].inputs["Base Color"])
    nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0

    os.makedirs(kit.GAME_DIR, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(kit.GAME_DIR, NAME + ".fbx"),
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y",
        mesh_smooth_type="OFF",
        path_mode="STRIP",
    )
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(kit.ART_DIR, NAME + ".blend"))
    print("MODEL_OK", NAME, "verts", len(mesh.vertices), "tris", triangles)


bpy.ops.wm.read_factory_settings(use_empty=True)
build()
