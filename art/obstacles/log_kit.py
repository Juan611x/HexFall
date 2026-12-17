"""Shared helpers for the tutorial obstacle models (logs, slabs, rope bands).

Models are authored in Unity axes (x east, y up, z north, origin at the bottom centre of the model
box) through `to_blender`, which maps them to Blender axes (-x, -z, y), which the FBX exporter and Unity importer
turn back into the same Unity axes. The scripts that import this
module live next to it and are run headless from the repository root:

    blender -b --factory-startup --python art/obstacles/build_log_wall.py
"""

import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART_DIR = os.path.join(ROOT, "art", "obstacles")
GAME_DIR = os.path.join(ROOT, "game", "Assets", "_Project", "Art", "Environment", "Obstacles", "Models")

SIDES = 8
BARK, LOG_END, ROPE, PLANKS = range(4)
MATERIAL_NAMES = ("M_Obstacle_Bark", "M_Obstacle_LogEnd", "M_Obstacle_Rope", "M_Obstacle_Planks")
TEXTURES = (
    "game/Assets/ThirdParty/AmbientCG/Bark012/Bark012_1K-JPG_Color.jpg",
    "game/Assets/ThirdParty/AmbientCG/TreeEnd002/TreeEnd002_1K-JPG_Color.jpg",
    "game/Assets/ThirdParty/AmbientCG/Rope001/Rope001_1K-JPG_Color.jpg",
    "game/Assets/ThirdParty/ScreamingBrainStudios/TinyTexturePack2/Wood_07-128x128.png",
)
FALLBACK_COLORS = ((0.30, 0.20, 0.12, 1), (0.55, 0.40, 0.25, 1), (0.60, 0.50, 0.30, 1), (0.50, 0.35, 0.20, 1))

BARK_TILE_CIRCUMFERENCE = 1.9    # a 0.6 m diameter log wraps the bark tile once (large, low-tiling bark)
BARK_TILE_LENGTH = 2.0
PLANK_TILE = 2.0
ROPE_TILE_LENGTH = 0.22          # the rope tile is 2:1, so a 0.035 m rope keeps square texels
CAP_UV_RADIUS = 0.45             # TreeEnd002 rings fill the image minus a margin


def to_blender(x, y, z):
    return Vector((-x, -z, y))


def new_bmesh():
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    return bm


def _set_uvs(bm, face, uvs):
    layer = bm.loops.layers.uv.active
    for loop, uv in zip(face.loops, uvs):
        loop[layer].uv = uv


def add_log(bm, p0, p1, radius, rng, sides=SIDES):
    """Adds a closed log between two Unity-space points: smooth bark sides, flat log-end caps."""
    a0, a1 = to_blender(*p0), to_blender(*p1)
    axis = a1 - a0
    length = axis.length
    axis.normalize()
    ref = Vector((0, 0, 1)) if abs(axis.z) < 0.9 else Vector((1, 0, 0))
    side_a = axis.cross(ref).normalized()
    side_b = axis.cross(side_a)
    roll = rng.uniform(0, 2 * math.pi)
    angles = [roll + 2 * math.pi * i / sides for i in range(sides)]

    def ring(center):
        return [bm.verts.new(center + radius * (math.cos(t) * side_a + math.sin(t) * side_b)) for t in angles]

    ring0, ring1 = ring(a0), ring(a1)
    u_offset = rng.random()
    du = 2 * math.pi * radius / sides / BARK_TILE_CIRCUMFERENCE
    v_end = length / BARK_TILE_LENGTH
    for i in range(sides):
        j = (i + 1) % sides
        face = bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i]))
        face.material_index = BARK
        face.smooth = True
        u0 = u_offset + i * du
        _set_uvs(bm, face, ((u0, 0), (u0 + du, 0), (u0 + du, v_end), (u0, v_end)))

    for center, direction in ((a0, -1), (a1, 1)):
        cap_ring = ring(center)
        if direction < 0:
            cap_ring.reverse()
        face = bm.faces.new(cap_ring)
        face.material_index = LOG_END
        face.smooth = False
        uvs = []
        for vert in cap_ring:
            offset = vert.co - center
            x = offset.dot(side_a) / radius
            y = offset.dot(side_b) / radius
            uvs.append((0.5 + CAP_UV_RADIUS * x, 0.5 + CAP_UV_RADIUS * y))
        _set_uvs(bm, face, uvs)


def add_slab(bm, lo, hi, rng, segments, wobble, face_materials, clamp_x=None):
    """Hand-hewn slab between two Unity-space corners, cut into segments along z and gently deformed.

    Each cross-section ring gets a smooth, low-frequency lateral sway, a vertical bow, a slight twist and
    an uneven width, so the slab is not perfectly straight. `wobble` is the peak offset in metres.
    UVs come from the undeformed coordinates, so the grain still runs along z.
    face_materials: dict with keys '+x', '-x', '+y', '-y', '+z', '-z' (defaults to PLANKS).
    """
    phase_sway, phase_bow, phase_twist, phase_width = (rng.uniform(0, 2 * math.pi) for _ in range(4))
    sway_freq, bow_freq = rng.uniform(0.6, 1.1), rng.uniform(0.5, 0.9)
    rings = []
    for s in range(segments + 1):
        t = s / segments
        z = lo[2] + (hi[2] - lo[2]) * t
        sway = wobble * math.sin(2 * math.pi * sway_freq * t + phase_sway)
        bow = 0.6 * wobble * math.sin(2 * math.pi * bow_freq * t + phase_bow)
        twist = 0.5 * wobble * math.sin(math.pi * t + phase_twist)
        narrow = 0.5 * wobble * (1 + math.sin(2 * math.pi * 1.7 * t + phase_width))
        ring = {}
        for sx in (0, 1):
            for sy in (0, 1):
                x = (lo[0] + narrow / 2, hi[0] - narrow / 2)[sx] + sway
                y = (lo[1], hi[1])[sy] + bow + (twist if sx else -twist) * sy
                y = min(max(y, lo[1] - wobble), hi[1])
                if clamp_x is not None:
                    x = min(max(x, clamp_x[0]), clamp_x[1])
                ring[(sx, sy)] = ((x, y, z), ((lo[0], hi[0])[sx], (lo[1], hi[1])[sy], z))
        rings.append(ring)

    def emit(name, keys):
        verts = [bm.verts.new(to_blender(*key[0])) for key in keys]
        face = bm.faces.new(verts)
        material = face_materials.get(name, PLANKS)
        face.material_index = material
        face.smooth = False
        uvs = []
        for key in keys:
            x, y, z = key[1]
            if name in ("+y", "-y"):
                u, v = x, z
            elif name in ("+x", "-x"):
                u, v = y, z
            else:
                u, v = x, y
            scale = BARK_TILE_CIRCUMFERENCE if material == BARK else PLANK_TILE
            uvs.append((u / scale, v / (BARK_TILE_LENGTH if material == BARK else PLANK_TILE)))
        _set_uvs(bm, face, uvs)

    for a, b in zip(rings, rings[1:]):
        emit("-x", (a[(0, 0)], b[(0, 0)], b[(0, 1)], a[(0, 1)]))
        emit("+x", (a[(1, 0)], a[(1, 1)], b[(1, 1)], b[(1, 0)]))
        emit("-y", (a[(0, 0)], a[(1, 0)], b[(1, 0)], b[(0, 0)]))
        emit("+y", (a[(0, 1)], b[(0, 1)], b[(1, 1)], a[(1, 1)]))
    first, last = rings[0], rings[-1]
    emit("-z", (first[(0, 0)], first[(0, 1)], first[(1, 1)], first[(1, 0)]))
    emit("+z", (last[(0, 0)], last[(1, 0)], last[(1, 1)], last[(0, 1)]))


def add_box(bm, lo, hi, rng, jitter, face_materials, clamp_x=None):
    """Rough-hewn box (flat faces, own vertices per face) between two Unity-space corners.

    face_materials: dict with keys '+x', '-x', '+y', '-y', '+z', '-z' (defaults to PLANKS).
    The plank grain runs along z: v follows z on the top, bottom and sides.
    """
    corners = {}
    for sx in (0, 1):
        for sy in (0, 1):
            for sz in (0, 1):
                x = (lo[0], hi[0])[sx]
                y = (lo[1], hi[1])[sy]
                z = (lo[2], hi[2])[sz]
                jx, jy, jz = (rng.uniform(-jitter, jitter) for _ in range(3))
                px = x + jx
                if clamp_x is not None:
                    px = min(max(px, clamp_x[0]), clamp_x[1])
                corners[(sx, sy, sz)] = ((px, y + jy * 0.5, z + jz), (x, y, z))

    faces = {
        "-x": ((0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0)),
        "+x": ((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)),
        "-y": ((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)),
        "+y": ((0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0)),
        "-z": ((0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0)),
        "+z": ((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)),
    }
    for name, keys in faces.items():
        verts = [bm.verts.new(to_blender(*corners[k][0])) for k in keys]
        face = bm.faces.new(verts)
        material = face_materials.get(name, PLANKS)
        face.material_index = material
        face.smooth = False
        uvs = []
        for k in keys:
            x, y, z = corners[k][1]
            if name in ("+y", "-y"):
                u, v = x, z
            elif name in ("+x", "-x"):
                u, v = y, z
            else:
                u, v = x, y
            scale = BARK_TILE_CIRCUMFERENCE if material == BARK else PLANK_TILE
            uvs.append((u / scale, v / (BARK_TILE_LENGTH if material == BARK else PLANK_TILE)))
        _set_uvs(bm, face, uvs)


def add_rope_loop(bm, points, radius, sides=7):
    """Closed rope tube along a planar loop of Unity-space points lying in a plane x = const."""
    pts = [to_blender(*p) for p in points]
    count = len(pts)
    normal = Vector((1, 0, 0))
    lengths = [(pts[(i + 1) % count] - pts[i]).length for i in range(count)]
    total = sum(lengths)
    tiles = max(1, round(total / ROPE_TILE_LENGTH))

    rings = []
    for i in range(count):
        tangent = (pts[(i + 1) % count] - pts[i - 1]).normalized()
        binormal = tangent.cross(normal).normalized()
        ring = []
        for k in range(sides):
            t = 2 * math.pi * k / sides
            ring.append(bm.verts.new(pts[i] + radius * (math.cos(t) * normal + math.sin(t) * binormal)))
        rings.append(ring)

    distance = 0.0
    for i in range(count):
        j = (i + 1) % count
        u0 = distance / total * tiles
        distance += lengths[i]
        u1 = distance / total * tiles
        for k in range(sides):
            m = (k + 1) % sides
            face = bm.faces.new((rings[i][k], rings[i][m], rings[j][m], rings[j][k]))
            face.material_index = ROPE
            face.smooth = True
            _set_uvs(bm, face, ((u0, k / sides), (u0, (k + 1) / sides), (u1, (k + 1) / sides), (u1, k / sides)))


def rounded_rect_yz(x, y0, y1, z0, z1, corner, steps=3):
    """Points of a rounded rectangle in the y-z plane, walked once around."""
    pts = []
    centers = (
        (z1 - corner, y1 - corner, 0),
        (z0 + corner, y1 - corner, 90),
        (z0 + corner, y0 + corner, 180),
        (z1 - corner, y0 + corner, 270),
    )
    for cz, cy, start in centers:
        for s in range(steps + 1):
            a = math.radians(start + 90 * s / steps)
            pts.append((x, cy + corner * math.sin(a), cz + corner * math.cos(a)))
    return pts


def add_knot(bm, center, radius, rng):
    """A small lumpy knot made of two flattened rope-coloured spheres."""
    for offset, scale in (((0, 0, 0), 1.0), ((0.0, -0.01, 0.045), 0.8)):
        before = set(bm.faces)
        position = to_blender(center[0] + offset[0], center[1] + offset[1], center[2] + offset[2])
        matrix = Matrix.Translation(position) @ Matrix.Diagonal((1.3, 1.0, 1.0, 1.0))
        bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=radius * scale, matrix=matrix, calc_uvs=True)
        for face in set(bm.faces) - before:
            face.material_index = ROPE
            face.smooth = True


def add_pile(bm, rng, row_z, row_y, nominal_radius, x_half, stagger, top, tilt=0.008):
    """Stacks horizontal logs along x. row_z[i] lists the z centres of row i, row_y[i] its nominal y."""
    last = len(row_z) - 1
    for index, (zs, y_nominal) in enumerate(zip(row_z, row_y)):
        for z in zs:
            radius = nominal_radius * rng.uniform(0.93, 1.04)
            y = y_nominal
            if index == 0:
                y = radius + tilt + 0.002
            if index == last:
                radius = min(radius, top - tilt - 0.002 - y)
            x0 = -(x_half - rng.uniform(0, stagger))
            x1 = x_half - rng.uniform(0, stagger)
            z_jitter = rng.uniform(-0.01, 0.01)
            p0 = (x0, y + rng.uniform(-tilt, tilt), z + z_jitter + rng.uniform(-tilt, tilt))
            p1 = (x1, y + rng.uniform(-tilt, tilt), z + z_jitter + rng.uniform(-tilt, tilt))
            add_log(bm, p0, p1, radius, rng)


def _preview_material(index, material):
    material.use_nodes = True
    nodes = material.node_tree.nodes
    bsdf = nodes["Principled BSDF"]
    path = os.path.join(ROOT, TEXTURES[index])
    if os.path.exists(path):
        image = bpy.data.images.load(path)
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = image
        tex.interpolation = "Closest"
        if index == LOG_END:
            tex.extension = "EXTEND"
        material.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = FALLBACK_COLORS[index]
    bsdf.inputs["Roughness"].default_value = 1.0
    material.diffuse_color = FALLBACK_COLORS[index]


def finish(name, bm, box, tolerance=0.001, rope_allowance=0.0):
    """Writes the mesh object, checks the bounds, exports the FBX, then textures it and saves the .blend.

    box: (x, y, z) full size of the model box in Unity axes, origin at the bottom centre.
    """
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    triangles = sum(len(f.verts) - 2 for f in bm.faces)
    bm.free()

    materials = [bpy.data.materials.new(n) for n in MATERIAL_NAMES]
    for material in materials:
        material.use_nodes = True
        material.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = FALLBACK_COLORS[materials.index(material)]
        mesh.materials.append(material)

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)

    xs = [-v.co.x for v in mesh.vertices]
    ys = [v.co.z for v in mesh.vertices]   # unity y
    zs = [-v.co.y for v in mesh.vertices]   # unity z
    lo = (min(xs), min(ys), min(zs))
    hi = (max(xs), max(ys), max(zs))
    limit = (box[0] / 2, box[1], box[2] / 2)
    ok = (lo[0] >= -limit[0] - tolerance - rope_allowance and hi[0] <= limit[0] + tolerance + rope_allowance
          and lo[1] >= -tolerance - rope_allowance and hi[1] <= limit[1] + tolerance + rope_allowance
          and lo[2] >= -limit[2] - tolerance - rope_allowance and hi[2] <= limit[2] + tolerance + rope_allowance)
    print("BOUNDS %s min=(%.3f, %.3f, %.3f) max=(%.3f, %.3f, %.3f) box=%s" % (name, *lo, *hi, box))
    if not ok:
        print("BOUNDS_VIOLATION", name)
        sys.exit(1)

    os.makedirs(GAME_DIR, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(GAME_DIR, name + ".fbx"),
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y",
        mesh_smooth_type="OFF",
        path_mode="STRIP",
    )
    for index, material in enumerate(materials):
        _preview_material(index, material)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ART_DIR, name + ".blend"))
    print("MODEL_OK", name, "verts", len(mesh.vertices), "tris", triangles)
