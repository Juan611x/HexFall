"""Builds SK_WoodAutomaton: the training dummy as a wooden automaton powered by a chest orb.

The Quaternius UAL mannequin (`UAL1_Standard.fbx`) is imported only for its armature, which is kept
untouched (same bones, names and T-pose rest), so the model stays a valid Unity Humanoid and the
dummy's animator keeps working. The mannequin mesh is dropped and replaced with rigid low-poly
pieces, each weighted 100 % to one bone, like a jointed puppet:

    wood   - torso plates, head, limb segments, hands and feet (the mannequin's yellow areas)
    metal  - toothed gears at every limb joint, the waist and the neck (the purple areas)
    glow   - the magic orb in the chest centre, the veins that carry its energy along the body
             (the head is faceless)

Positions are taken from the bones in Blender world space (front is +Y, up is +Z); the mesh is
moved into the armature's space before export.

Run headless from the repository root (the preview folder is optional):

    blender -b --factory-startup --python art/dummy/build_wood_automaton.py -- <preview-dir>

Output:
    game/Assets/_Project/Art/Characters/TrainingDummy/SK_WoodAutomaton.fbx
    art/dummy/WoodAutomaton.blend
    <preview-dir>/automaton_{front,three_quarter,closeup_*,posed}.png
"""

import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SOURCE = os.path.join(ROOT, "game", "Assets", "ThirdParty", "Quaternius", "UniversalAnimationLibrary", "UAL1_Standard.fbx")
OUT_DIR = os.path.join(ROOT, "game", "Assets", "_Project", "Art", "Characters", "TrainingDummy")
OUT_FILE = os.path.join(OUT_DIR, "SK_WoodAutomaton.fbx")
BLEND_FILE = os.path.join(ROOT, "art", "dummy", "WoodAutomaton.blend")
MODEL = "SK_WoodAutomaton"

WOOD, METAL, GLOW = range(3)
MATERIALS = (
    ("M_Automaton_Wood", (0.50, 0.31, 0.16, 1.0)),
    ("M_Automaton_Metal", (0.40, 0.41, 0.45, 1.0)),
    ("M_Automaton_Glow", (0.35, 0.90, 1.00, 1.0)),
)
FRONT = Vector((0.0, 1.0, 0.0))
UP = Vector((0.0, 0.0, 1.0))
SIDE = Vector((1.0, 0.0, 0.0))
UV_TILE = 0.5
OCT = math.cos(math.pi / 8)      # apothem / radius of an octagon


class Builder:
    """Accumulates rigid pieces in one bmesh; every vertex is weighted 1.0 to a single bone."""

    def __init__(self, arm):
        self.arm = arm
        self.bm = bmesh.new()
        self.deform = self.bm.verts.layers.deform.verify()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.groups = []

    def head(self, bone):
        return self.arm.matrix_world @ self.arm.data.bones[bone].head_local

    def tail(self, bone):
        return self.arm.matrix_world @ self.arm.data.bones[bone].tail_local

    def _group(self, bone):
        if bone not in self.groups:
            self.groups.append(bone)
        return self.groups.index(bone)

    def _verts(self, points, bone):
        group = self._group(bone)
        verts = []
        for point in points:
            vert = self.bm.verts.new(point)
            vert[self.deform][group] = 1.0
            verts.append(vert)
        return verts

    def _face(self, verts, material):
        face = self.bm.faces.new(verts)
        face.material_index = material
        return face

    @staticmethod
    def _frame(axis, front):
        axis = axis.normalized()
        u = front - axis * front.dot(axis)
        if u.length < 1e-6:
            u = SIDE - axis * SIDE.dot(axis)
        u.normalize()
        return axis, u, axis.cross(u)

    def prism(self, p0, p1, r0, r1, bone, material, sides=8, front=FRONT):
        """Capped prism from p0 to p1; r0/r1 are (front, side) radii; one flat faces `front`."""
        p0, p1 = Vector(p0), Vector(p1)
        _, u, v = self._frame(p1 - p0, front)
        angles = [math.pi / sides + 2 * math.pi * k / sides for k in range(sides)]
        rings = []
        for centre, (rf, rs) in ((p0, r0), (p1, r1)):
            points = [centre + u * (rf * math.cos(a)) + v * (rs * math.sin(a)) for a in angles]
            rings.append(self._verts(points, bone))
        a, b = rings
        for k in range(sides):
            n = (k + 1) % sides
            self._face((a[k], a[n], b[n], b[k]), material)
        self._face(list(reversed(a)), material)
        self._face(b, material)

    def loft(self, sections, bone, material, sides=10, front=FRONT, start_pole=None, end_pole=None, floor=None):
        """Rounded piece through oval cross-sections.

        sections: [(centre, front radius, side radius), ...] along the piece; the frame comes from the
        first-to-last centre direction. start_pole / end_pole close an end with a point (a rounded tip)
        instead of a flat cap. floor clamps every vertex to z >= floor (a flat sole).
        """
        def clamp(p):
            return Vector((p.x, p.y, max(p.z, floor))) if floor is not None else p

        centres = [Vector(c) for c, _, _ in sections]
        _, u, v = self._frame(centres[-1] - centres[0], front)
        angles = [math.pi / sides + 2 * math.pi * k / sides for k in range(sides)]
        rings = []
        for centre, (_, rf, rs) in zip(centres, sections):
            points = [clamp(centre + u * (rf * math.cos(a)) + v * (rs * math.sin(a))) for a in angles]
            rings.append(self._verts(points, bone))
        for a, b in zip(rings, rings[1:]):
            for k in range(sides):
                n = (k + 1) % sides
                self._face((a[k], a[n], b[n], b[k]), material)
        for ring, pole, flip in ((rings[0], start_pole, True), (rings[-1], end_pole, False)):
            if pole is None:
                self._face(list(reversed(ring)) if flip else ring, material)
                continue
            tip = self._verts([clamp(Vector(pole))], bone)[0]
            for k in range(sides):
                n = (k + 1) % sides
                self._face((ring[n], ring[k], tip) if flip else (ring[k], ring[n], tip), material)

    def box(self, p0, p1, half_front, half_side, bone, material, front=FRONT):
        s = 1 / math.cos(math.pi / 4)
        self.prism(p0, p1, (half_front * s, half_side * s), (half_front * s, half_side * s), bone, material, 4, front)

    def gear(self, centre, axis, r_out, r_in, thick, teeth, bone, hub=True, material=METAL):
        """Toothed ring around `axis`; with `hub` an axle pin fills the hole and sticks out."""
        centre = Vector(centre)
        axis, u, v = self._frame(Vector(axis), UP if abs(Vector(axis).normalized().dot(UP)) < 0.9 else FRONT)
        root = r_out * 0.80
        outline = []
        pitch = 2 * math.pi / teeth
        for i in range(teeth):
            t = i * pitch
            outline += [(t, root), (t + 0.15 * pitch, r_out), (t + 0.45 * pitch, r_out), (t + 0.60 * pitch, root)]
        layers = []
        for offset in (-thick / 2, thick / 2):
            base = centre + axis * offset
            outer = [base + u * (r * math.cos(a)) + v * (r * math.sin(a)) for a, r in outline]
            inner = [base + u * (r_in * math.cos(a)) + v * (r_in * math.sin(a)) for a, _ in outline]
            layers.append((self._verts(outer, bone), self._verts(inner, bone)))
        (back_out, back_in), (front_out, front_in) = layers
        count = len(outline)
        for k in range(count):
            n = (k + 1) % count
            self._face((front_out[k], front_out[n], front_in[n], front_in[k]), material)
            self._face((back_out[n], back_out[k], back_in[k], back_in[n]), material)
            self._face((back_out[k], back_out[n], front_out[n], front_out[k]), material)
            self._face((back_in[n], back_in[k], front_in[k], front_in[n]), material)
        if hub:
            pin = thick / 2 + 0.008
            self.prism(centre - axis * pin, centre + axis * pin, (r_in, r_in), (r_in, r_in), bone, material)

    def sphere(self, centre, radius, bone, material):
        result = bmesh.ops.create_icosphere(self.bm, subdivisions=2, radius=radius,
                                            matrix=Matrix.Translation(Vector(centre)), calc_uvs=False)
        group = self._group(bone)
        faces = set()
        for vert in result["verts"]:
            vert[self.deform][group] = 1.0
            faces.update(vert.link_faces)
        for face in faces:
            face.material_index = material

    def strip(self, p0, p1, normal, width, bone, thick=0.006, material=GLOW):
        """Thin glowing band lying on a surface whose outward normal is `normal`."""
        lift = Vector(normal).normalized() * (thick / 2)
        self.box(Vector(p0) + lift, Vector(p1) + lift, thick / 2, width / 2, bone, material, front=Vector(normal))

    def limb(self, a, b, gap_a, gap_b, r_a, r_b, bone):
        """Octagonal wooden segment between two joints with a glowing vein along its front flat."""
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        p0, p1 = a + d * gap_a, b - d * gap_b
        self.prism(p0, p1, (r_a, r_a), (r_b, r_b), bone, WOOD)
        _, u, _ = self._frame(d, FRONT)
        q0 = p0.lerp(p1, 0.18) + u * (OCT * (r_a + (r_b - r_a) * 0.18))
        q1 = p0.lerp(p1, 0.82) + u * (OCT * (r_a + (r_b - r_a) * 0.82))
        self.strip(q0, q1, u, 0.014, bone)

    def finish_uvs(self):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        self.bm.normal_update()
        for face in self.bm.faces:
            n = face.normal
            axis = max(range(3), key=lambda i: abs(n[i]))
            a, b = [i for i in range(3) if i != axis]
            for loop in face.loops:
                co = loop.vert.co
                loop[self.uv].uv = (co[a] / UV_TILE, co[b] / UV_TILE)


TORSO_Y = -0.01


def torso_front(z, z0, z1, rf0, rf1):
    rf = rf0 + (rf1 - rf0) * (z - z0) / (z1 - z0)
    return TORSO_Y + rf * OCT


def build_torso(b):
    y = TORSO_Y
    b.prism((0, y, 0.875), (0, y, 1.035), (0.10, 0.15), (0.105, 0.155), "pelvis", WOOD)
    b.gear((0, y, 1.055), UP, 0.13, 0.05, 0.035, 16, "spine_01")
    b.prism((0, y, 1.075), (0, y, 1.195), (0.09, 0.125), (0.10, 0.145), "spine_01", WOOD)
    b.prism((0, y, 1.205), (0, y, 1.315), (0.105, 0.155), (0.118, 0.185), "spine_02", WOOD)
    b.prism((0, y, 1.32), (0, y, 1.495), (0.122, 0.195), (0.11, 0.17), "spine_03", WOOD)

    # The orb sits half sunk in the chest, framed by a toothed ring; veins run down from it.
    orb_z = 1.40
    orb_y = torso_front(orb_z, 1.32, 1.495, 0.122, 0.11)
    b.sphere((0, orb_y, orb_z), 0.058, "spine_03", GLOW)
    b.gear((0, orb_y + 0.008, orb_z), FRONT, 0.088, 0.06, 0.04, 12, "spine_03", hub=False)
    # (plate bottom, plate top, front radius at bottom, at top, bone); the vein keeps a 0.01 margin.
    for z0, z1, rf0, rf1, bone in ((1.205, 1.315, 0.105, 0.118, "spine_02"), (1.075, 1.195, 0.09, 0.10, "spine_01")):
        lo, hi = z0 + 0.01, z1 - 0.01
        p0 = Vector((0, torso_front(lo, z0, z1, rf0, rf1), lo))
        p1 = Vector((0, torso_front(hi, z0, z1, rf0, rf1), hi))
        b.strip(p0, p1, FRONT, 0.018, bone)


def build_head(b):
    neck = b.head("neck_01")
    b.prism((0, neck.y, 1.48), (0, neck.y, 1.595), (0.035, 0.035), (0.032, 0.032), "neck_01", METAL)
    b.gear((0, neck.y, 1.525), UP, 0.065, 0.035, 0.03, 12, "neck_01", hub=False)

    # A rounded, egg-like head: narrow jaw, widest at the eyes, domed crown closed by a pole.
    y = b.head("Head").y
    profile = ((1.585, 0.072, 0.068), (1.605, 0.088, 0.083), (1.635, 0.098, 0.092), (1.67, 0.103, 0.097),
               (1.705, 0.104, 0.098), (1.74, 0.099, 0.093), (1.77, 0.088, 0.083), (1.793, 0.068, 0.064),
               (1.808, 0.040, 0.038))
    b.loft([((0, y, z), rf, rs) for z, rf, rs in profile], "Head", WOOD, sides=14, end_pole=(0, y, 1.816))
    b.gear((0, y, 1.815), UP, 0.05, 0.015, 0.03, 8, "Head")
    for x in (-0.101, 0.101):
        b.gear((x, y, 1.69), SIDE, 0.04, 0.012, 0.02, 8, "Head")
    # Faceless by design (user, 2026-12-17): no eyes or mouth, like a carved training mannequin.


def build_arm(b, s):
    shoulder, elbow, wrist = b.head(f"upperarm_{s}"), b.head(f"lowerarm_{s}"), b.head(f"hand_{s}")
    out = (elbow - shoulder).normalized()
    b.gear(shoulder + out * 0.02, out, 0.08, 0.028, 0.05, 10, f"upperarm_{s}")
    b.limb(shoulder, elbow, 0.05, 0.035, 0.052, 0.046, f"upperarm_{s}")
    b.gear(elbow, FRONT, 0.06, 0.02, 0.06, 9, f"lowerarm_{s}")
    b.limb(elbow, wrist, 0.035, 0.03, 0.046, 0.04, f"lowerarm_{s}")
    b.gear(wrist, FRONT, 0.042, 0.014, 0.05, 8, f"hand_{s}")

    hand_dir = (b.tail(f"hand_{s}") - wrist).normalized()
    palm_y = (b.head(f"index_01_{s}").y + b.head(f"pinky_01_{s}").y) / 2
    palm_axis = Vector((wrist.x, palm_y, wrist.z))
    # Palm: oval sections, wide across the fingers and thin through the hand, rounded at both ends.
    palm = ((0.022, 0.028, 0.016), (0.04, 0.040, 0.021), (0.075, 0.046, 0.023), (0.105, 0.045, 0.021),
            (0.118, 0.038, 0.016))
    b.loft([(palm_axis + hand_dir * t, rf, rs) for t, rf, rs in palm], f"hand_{s}", WOOD, sides=10)

    # Fingers: one tapered octagonal phalanx per bone; the last one ends in a rounded tip.
    for finger, radius in (("index", 0.0105), ("middle", 0.011), ("ring", 0.0103), ("pinky", 0.0095), ("thumb", 0.0125)):
        bones = [f"{finger}_0{i}_{s}" for i in (1, 2, 3)]
        for i, bone in enumerate(bones):
            start = b.head(bone)
            end = b.tail(bone) if i < 2 else b.tail(f"{finger}_04_leaf_{s}")
            d = (end - start).normalized()
            r0, r1 = radius * (1 - 0.08 * i), radius * (1 - 0.08 * (i + 1))
            p0 = start + d * 0.0025
            if i < 2:
                b.loft([(p0, r0, r0), (end - d * 0.0025, r1, r1)], bone, WOOD, sides=8)
            else:
                body = end - d * (r1 * 0.8)
                b.loft([(p0, r0, r0), (body, r1, r1)], bone, WOOD, sides=8, end_pole=end)


def build_leg(b, s):
    hip, knee, ankle = b.head(f"thigh_{s}"), b.head(f"calf_{s}"), b.head(f"foot_{s}")
    b.gear((hip.x, hip.y, 0.87), SIDE, 0.07, 0.025, 0.09, 10, f"thigh_{s}")
    b.limb(hip, knee, 0.13, 0.035, 0.07, 0.056, f"thigh_{s}")
    b.gear(knee, SIDE, 0.058, 0.02, 0.08, 10, f"calf_{s}")
    b.limb(knee, ankle, 0.035, 0.04, 0.055, 0.044, f"calf_{s}")
    b.gear(ankle, SIDE, 0.042, 0.015, 0.07, 8, f"foot_{s}")
    # Boot-like foot with a flat sole: (y, centre height, vertical radius, side radius).
    x = ankle.x
    foot = ((-0.075, 0.036, 0.036, 0.036), (-0.055, 0.046, 0.046, 0.046), (-0.02, 0.052, 0.052, 0.050),
            (0.03, 0.050, 0.050, 0.051), (0.09, 0.040, 0.040, 0.052), (0.185, 0.031, 0.031, 0.050))
    b.loft([((x, y, z), rf, rs) for y, z, rf, rs in foot], f"foot_{s}", WOOD, sides=12, front=UP,
           start_pole=(x, -0.092, 0.032), floor=0.0)
    toe = ((0.19, 0.029, 0.029, 0.049), (0.225, 0.027, 0.027, 0.048), (0.252, 0.023, 0.023, 0.042))
    b.loft([((x, y, z), rf, rs) for y, z, rf, rs in toe], f"ball_{s}", WOOD, sides=12, front=UP,
           end_pole=(x, 0.272, 0.018), floor=0.0)


def make_object(b):
    b.finish_uvs()
    b.bm.transform(b.arm.matrix_world.inverted())
    mesh = bpy.data.meshes.new(MODEL)
    b.bm.to_mesh(mesh)
    triangles = sum(len(f.verts) - 2 for f in b.bm.faces)
    b.bm.free()
    for name, colour in MATERIALS:
        material = bpy.data.materials.new(name)
        material.use_nodes = True
        bsdf = material.node_tree.nodes["Principled BSDF"]
        bsdf.inputs["Base Color"].default_value = colour
        bsdf.inputs["Roughness"].default_value = 1.0
        material.diffuse_color = colour
        mesh.materials.append(material)

    obj = bpy.data.objects.new(MODEL, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = b.arm
    for bone in b.groups:
        obj.vertex_groups.new(name=bone)
    obj.modifiers.new("Armature", "ARMATURE").object = b.arm

    world = [b.arm.matrix_world @ v.co for v in mesh.vertices]
    lo = [min(p[i] for p in world) for i in range(3)]
    hi = [max(p[i] for p in world) for i in range(3)]
    print("BOUNDS min=(%.3f, %.3f, %.3f) max=(%.3f, %.3f, %.3f)" % (*lo, *hi))
    print("MODEL_OK", MODEL, "verts", len(mesh.vertices), "tris", triangles, "bones", len(b.groups))
    return obj


def reset_pose(arm):
    if arm.animation_data:
        arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()


def export(arm, obj):
    reset_pose(arm)
    os.makedirs(OUT_DIR, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=OUT_FILE,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        add_leaf_bones=False,
        bake_anim=False,
        mesh_smooth_type="OFF",
        path_mode="STRIP",
    )
    print("Exported", OUT_FILE)


def render_previews(arm, folder):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_cavity = True
    scene.render.resolution_x, scene.render.resolution_y = 900, 1100
    scene.render.film_transparent = False
    camera = bpy.data.objects.new("PreviewCamera", bpy.data.cameras.new("PreviewCamera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    target = Vector((0.0, 0.0, 0.92))

    def shot(name, position, look_at=target, lens=50):
        camera.location = position
        camera.data.lens = lens
        camera.rotation_euler = (Vector(look_at) - Vector(position)).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(folder, f"automaton_{name}.png")
        bpy.ops.render.render(write_still=True)
        print("Preview", scene.render.filepath)

    os.makedirs(folder, exist_ok=True)
    reset_pose(arm)
    shot("front", (0.0, 4.2, 1.0))
    shot("three_quarter", (2.6, 3.2, 1.5))
    shot("closeup_head", (0.45, 0.75, 1.78), (0.0, 0.0, 1.69), lens=60)
    shot("closeup_hand", (0.62, 0.45, 1.62), (0.82, -0.07, 1.43), lens=60)
    shot("closeup_foot", (0.45, 0.65, 0.25), (0.09, 0.08, 0.05), lens=60)

    names = [a.name for a in bpy.data.actions]
    print("ACTIONS", names)
    pick = next((n for n in names if "Punch" in n), None) or next((n for n in names if "Walk" in n), names[0])
    action = bpy.data.actions[pick]
    data = arm.animation_data or arm.animation_data_create()
    data.action = action
    if getattr(action, "slots", None):
        data.action_slot = action.slots[0]
    start, end = action.frame_range
    scene.frame_set(int(start + (end - start) * 0.4))
    shot("posed", (2.2, 3.4, 1.3))
    print("Posed with", pick)
    reset_pose(arm)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SOURCE)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for obj in [o for o in bpy.data.objects if o.type != "ARMATURE"]:
        bpy.data.objects.remove(obj, do_unlink=True)
    reset_pose(arm)

    b = Builder(arm)
    build_torso(b)
    build_head(b)
    for side in ("l", "r"):
        build_arm(b, side)
        build_leg(b, side)
    obj = make_object(b)

    export(arm, obj)
    if argv:
        render_previews(arm, argv[0])
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_FILE)


if __name__ == "__main__":
    main()
