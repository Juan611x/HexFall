"""Builds SM_RuinedParapet_West, the ruined 2.6 m inner parapet of the tutorial castle west wall.

    0.5 x 2.6 x 23.5 m (Unity x, y, z), origin at the bottom centre.

    blender -b --factory-startup --python art/environment/build_ruined_parapet.py

The wall is a lattice of cells that follows the brick pattern of `Bricks_01-128x128.png` as `M_CastleStone`
maps it (UV in metres, tiling 0.5: one 2 x 2 m tile holds 6 courses of 1/3 m and bricks 1 m long). Every gap
is cut along the mortar joints of the texture, so it reads as missing or broken bricks:

    rows     course boundaries of the texture (the bottom row is a partial course);
    layers   west skin / core / east skin along x, so a face can lose a brick without opening a hole;
    columns  every head joint of every course (plus the half-brick lines used by broken bricks).

Faces are emitted between filled and empty cells on the shared lattice, so no vertex sits on another face's
edge (the PSX shader snaps vertices; T-junctions would crack).
"""

import os
import random
import sys

import bmesh
import bpy
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART_DIR = os.path.join(ROOT, "art", "environment")
GAME_DIR = os.path.join(ROOT, "game", "Assets", "_Project", "Art", "Environment", "Ruins", "Models")
NAME = "SM_RuinedParapet_West"
MATERIALS = ("M_CastleStone", "M_CastleStone_Recess")   # the recess material darkens roofed gaps

HALF_X, HEIGHT, HALF_Z = 0.25, 2.6, 11.75
UV_V_OFFSET = -1.3          # the ProBuilder blockout was centred: v = y - 1.3 keeps its brick rows
SKIN = 0.12                 # depth of a missing face brick
BACK_U_SHIFT = 0.5          # bricks seen at the back of a recess are offset half a brick (the next layer)

COURSE = 1.0 / 3.0
ROW_Y = [0.0] + [round(0.3 + i * COURSE, 4) for i in range(7)] + [HEIGHT]
LAYER_X = [-HALF_X, -HALF_X + SKIN, HALF_X - SKIN, HALF_X]
WEST, CORE, EAST = 0, 1, 2
ALL = (WEST, CORE, EAST)

# Rope posts (art/obstacles/build_rope_post.py) stand on both wall ends; their axes in model z (the wall sits at
# world z -3.75: north post z 7.82, south post z -15.25). The wall stops inside the log (its end corners at
# x +-0.25 stay under the 8-sided bark) and steps back further where the rope bands wrap, so the turns stay whole.
POST_Z = (-11.5, 11.57)
POST_INSIDE = 0.15            # end inside the log: hypot(0.25, 0.15) < 0.296 (bark flat distance)
POST_ROPE_CLEAR = 0.28        # end clear of the rope: hypot(0.25, 0.28) > 0.37 (rope outer radius)
POST_BANDS = ((0.22, 0.52), (2.33, 2.62))   # rope band heights (+ wobble margin)

# Head-joint offsets per texture course (metres along u, mod 1), measured from the PNG mortar columns
# (13.8, 55.6, 16.5, 63.3, 41, 39 px of 64 px per brick); near offsets share one lattice line.
JOINT_OFFSET = {0: 0.235, 1: 0.869, 2: 0.235, 3: 0.989, 4: 0.625, 5: 0.625}


def course_of(row):
    """Texture course (0..5, bottom up) of a lattice row; v of row 4 starts at 0."""
    return (row - 4) % 6


def joints(row):
    """Head joints of a row in model z (u = -z)."""
    off = JOINT_OFFSET[course_of(row)]
    out = []
    n = -20
    while n < 20:
        z = -(off + n)
        if -HALF_Z + 0.05 < z < HALF_Z - 0.05:
            out.append(round(z, 4))
        n += 1
    return sorted(out)


def brick(row, z):
    """(z0, z1) of the brick of `row` that holds z."""
    edges = [-HALF_Z] + joints(row) + [HALF_Z]
    for a, b in zip(edges, edges[1:]):
        if a <= z < b:
            return a, b
    raise ValueError((row, z))


class Wall:
    def __init__(self):
        self.cuts = set()           # extra z lines (broken bricks)
        self.ylines = set()         # extra y lines (cuts that do not follow a course)
        self.removed = []           # (y0, y1, z0, z1, layers)

    def remove(self, row, z, layers=ALL, part="full"):
        """Removes a brick (or half of it: part 'south' / 'north') from the given layers."""
        z0, z1 = brick(row, z)
        mid = round((z0 + z1) / 2, 4)
        if part == "south":
            z1 = mid
        elif part == "north":
            z0 = mid
        if part != "full":
            self.cuts.add(mid)
        self.removed.append((ROW_Y[row], ROW_Y[row + 1], z0, z1, tuple(layers)))

    def remove_span(self, row, z0, z1):
        self.removed.append((ROW_Y[row], ROW_Y[row + 1], z0, z1, ALL))

    def remove_box(self, y0, y1, z0, z1):
        """Removes everything in a y-z box through the whole thickness (a cut that ignores the bricks)."""
        y0, y1 = max(0.0, y0), min(HEIGHT, y1)
        z0, z1 = max(-HALF_Z, z0), min(HALF_Z, z1)
        self.ylines.update((round(y0, 4), round(y1, 4)))
        self.cuts.update((round(z0, 4), round(z1, 4)))
        self.removed.append((y0, y1, z0, z1, ALL))

    def seat_posts(self):
        for z, end in ((POST_Z[0], -1), (POST_Z[1], +1)):
            inside = z - end * POST_INSIDE
            clear = z - end * POST_ROPE_CLEAR
            span = lambda c: (c, HALF_Z) if end > 0 else (-HALF_Z, c)
            self.remove_box(0.0, HEIGHT, *span(inside))
            for y0, y1 in POST_BANDS:
                self.remove_box(y0, y1, *span(clear))

    def crumble(self, end, extents):
        """Stepped corner: extents[i] is how far (m) row (top - i) is gone from the `end` (-1 south, +1 north).

        Each step is snapped to a mortar joint or, where noted with a negative value, to a broken half brick.
        Higher rows always lose at least as much as the rows under them, so no brick floats."""
        top = len(ROW_Y) - 2
        reach = HALF_Z * 2
        for i, extent in enumerate(extents):
            row = top - i
            target = end * (HALF_Z - abs(extent))
            z0, z1 = brick(row, target)
            if extent < 0:
                cut = round((z0 + z1) / 2, 4)
            else:
                cut = z0 if abs(target - z0) < abs(target - z1) else z1
            reach = min(HALF_Z - end * cut, reach)
            cut = round(end * (HALF_Z - reach), 4)
            self.cuts.add(cut)
            if end < 0:
                self.remove_span(row, -HALF_Z, cut)
            else:
                self.remove_span(row, cut, HALF_Z)


def design():
    w = Wall()
    # Corners: the north end (stairs side) is the more ruined one; negative = broken half brick at the step.
    w.crumble(-1, [2.9, 2.6, -1.4, 1.2, -0.4])
    w.crumble(+1, [5.3, 3.1, 2.8, -1.4, 0.6])
    # Eroded faces just under the steps.
    w.remove(3, -11.0, (WEST,)); w.remove(2, -11.4, (EAST,), "north"); w.remove(4, -9.5, (EAST,))
    w.remove(3, 10.6, (EAST,)); w.remove(2, 11.2, (WEST,), "south"); w.remove(4, 9.6, (WEST,)); w.remove(5, 8.6, (EAST,), "south")
    # Top edge notches in the middle.
    w.remove(7, -5.2); w.remove(6, -5.0, (WEST,), "north")
    w.remove(7, 1.3); w.remove(7, 2.3); w.remove(6, 1.9, ALL, "south"); w.remove(5, 1.6, (EAST,))
    w.remove(7, 4.2, ALL, "north"); w.remove(6, 4.5, (EAST,))
    # Missing face bricks, west (walk side).
    w.remove(5, -8.6, (WEST,)); w.remove(4, -8.1, (WEST,)); w.remove(5, -7.6, (WEST,), "north")
    w.remove(3, -2.5, (WEST,)); w.remove(6, -1.2, (WEST,)); w.remove(5, -0.8, (WEST,), "south")
    w.remove(2, 3.3, (WEST,)); w.remove(3, 3.8, (WEST,))
    w.remove(5, 7.0, (WEST,)); w.remove(6, 7.4, (WEST,))
    w.remove(1, -4.4, (WEST,), "south")
    # Missing face bricks, east (courtyard side).
    w.remove(6, -4.0, (EAST,)); w.remove(5, -3.6, (EAST,)); w.remove(5, -4.6, (EAST,), "south")
    w.remove(2, 0.6, (EAST,)); w.remove(3, -6.8, (EAST,))
    w.remove(4, 4.5, (EAST,)); w.remove(5, 4.9, (EAST,)); w.remove(4, 5.5, (EAST,), "north")
    w.remove(1, 7.9, (EAST,), "north")
    # Holes right through the wall.
    w.remove(4, 0.4); w.remove(3, 0.9, (WEST,)); w.remove(5, -6.2, ALL, "south")
    w.remove(3, -3.6); w.remove(4, -3.2, (EAST,)); w.remove(2, 6.6, ALL, "north")
    scatter(w, random.Random(1717))
    w.seat_posts()
    return w


def scatter(w, rng):
    """Seeded wear on both faces: clusters of 1-4 missing face bricks (some broken in half) and top notches."""
    for layer, count in ((WEST, 10), (EAST, 11)):
        for _ in range(count):
            row = rng.randint(1, 6)
            z = rng.uniform(-8.0, 8.0)
            for _ in range(rng.randint(1, 4)):
                part = rng.choice(("full", "full", "south", "north"))
                w.remove(row, z, (layer,), part)
                row = max(1, min(6, row + rng.choice((-1, 0, 0, 1))))
                z = max(-8.0, min(8.0, z + rng.uniform(-0.9, 0.9)))
    for _ in range(1):
        z = rng.uniform(-7.5, 7.5)
        w.remove(7, z, ALL, rng.choice(("full", "full", "south", "north")))
        if rng.random() < 0.5:
            w.remove(6, z + rng.uniform(-0.4, 0.4), rng.choice(((WEST,), (EAST,), ALL)), rng.choice(("full", "south", "north")))


def lattice_z(w):
    zs = {-HALF_Z, HALF_Z} | set(w.cuts)
    for row in range(len(ROW_Y) - 1):
        zs.update(joints(row))
    for _, _, z0, z1, _ in w.removed:
        zs.update((z0, z1))
    zs = sorted(round(z, 4) for z in zs)
    merged = [zs[0]]
    for z in zs[1:]:
        if z - merged[-1] > 0.01:
            merged.append(z)
    return merged


def to_blender(x, y, z):
    return Vector((-x, -z, y))


def build():
    w = design()
    zs = lattice_z(w)
    ys = sorted(set(ROW_Y) | w.ylines)
    nx, ny, nz = len(LAYER_X) - 1, len(ys) - 1, len(zs) - 1
    filled = [[[True] * nz for _ in range(ny)] for _ in range(nx)]
    for y0, y1, z0, z1, layers in w.removed:
        for j in range(ny):
            if not (ys[j] >= y0 - 0.005 and ys[j + 1] <= y1 + 0.005):
                continue
            for k in range(nz):
                if zs[k] >= z0 - 0.005 and zs[k + 1] <= z1 + 0.005:
                    for layer in layers:
                        filled[layer][j][k] = False

    def full(i, j, k):
        return 0 <= i < nx and 0 <= j < ny and 0 <= k < nz and filled[i][j][k]

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    verts = {}

    def vert(i, j, k):
        key = (i, j, k)
        if key not in verts:
            verts[key] = bm.verts.new(to_blender(LAYER_X[i], ys[j], zs[k]))
        return verts[key]

    def uv(normal, x, y, z):
        if normal[0] != 0:
            back = abs(x) < HALF_X - 0.001
            return (-z + (BACK_U_SHIFT if back else 0.0), y + UV_V_OFFSET)
        if normal[1] != 0:
            return (-z, x)
        return (x, y + UV_V_OFFSET)

    def roofed(i, j, k):
        """An empty cell with a brick somewhere above it sits in shadow."""
        return any(filled[i][jj][k] for jj in range(j + 1, ny))

    def quad(corners, normal, toward):
        face = bm.faces.new([vert(*c) for c in corners])
        i, j, k = toward
        face.material_index = 1 if (0 <= i < nx and 0 <= j < ny and 0 <= k < nz and roofed(i, j, k)) else 0
        face.normal_update()
        if face.normal.dot(to_blender(*normal)) < 0:
            face.normal_flip()
        for loop in face.loops:
            co = loop.vert.co
            x, y, z = -co.x, co.z, -co.y
            loop[uv_layer].uv = uv(normal, x, y, z)

    for i in range(nx):
        for j in range(ny):
            for k in range(nz):
                if not filled[i][j][k]:
                    continue
                if not full(i - 1, j, k):
                    quad([(i, j, k), (i, j, k + 1), (i, j + 1, k + 1), (i, j + 1, k)], (-1, 0, 0), (i - 1, j, k))
                if not full(i + 1, j, k):
                    quad([(i + 1, j, k), (i + 1, j, k + 1), (i + 1, j + 1, k + 1), (i + 1, j + 1, k)], (1, 0, 0), (i + 1, j, k))
                if not full(i, j - 1, k) and j > 0:
                    quad([(i, j, k), (i + 1, j, k), (i + 1, j, k + 1), (i, j, k + 1)], (0, -1, 0), (i, j - 1, k))
                if not full(i, j + 1, k):
                    quad([(i, j + 1, k), (i + 1, j + 1, k), (i + 1, j + 1, k + 1), (i, j + 1, k + 1)], (0, 1, 0), (i, j + 1, k))
                if not full(i, j, k - 1):
                    quad([(i, j, k), (i + 1, j, k), (i + 1, j + 1, k), (i, j + 1, k)], (0, 0, -1), (i, j, k - 1))
                if not full(i, j, k + 1):
                    quad([(i, j, k + 1), (i + 1, j, k + 1), (i + 1, j + 1, k + 1), (i, j + 1, k + 1)], (0, 0, 1), (i, j, k + 1))
    return bm


def finish(bm):
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj)
    mesh = bpy.data.meshes.new(NAME)
    bm.to_mesh(mesh)
    triangles = sum(len(f.verts) - 2 for f in bm.faces)
    bm.free()
    for name in MATERIALS:
        mesh.materials.append(bpy.data.materials.new(name))
    obj = bpy.data.objects.new(NAME, mesh)
    bpy.context.scene.collection.objects.link(obj)

    xs = [-v.co.x for v in mesh.vertices]
    ys = [v.co.z for v in mesh.vertices]
    zs = [-v.co.y for v in mesh.vertices]
    print("BOUNDS %s x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f" % (NAME, min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)))
    if min(xs) < -HALF_X - 1e-4 or max(xs) > HALF_X + 1e-4 or min(ys) < -1e-4 or max(ys) > HEIGHT + 1e-4 \
            or min(zs) < -HALF_Z - 1e-4 or max(zs) > HALF_Z + 1e-4:
        print("BOUNDS_VIOLATION", NAME)
        sys.exit(1)

    os.makedirs(GAME_DIR, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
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
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ART_DIR, NAME + ".blend"))
    print("MODEL_OK", NAME, "verts", len(mesh.vertices), "tris", triangles)


if __name__ == "__main__":
    finish(build())
