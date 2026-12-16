"""Renders a 3/4 and a side Workbench preview of an obstacle .blend.

    blender -b <model>.blend --python art/obstacles/render_preview.py -- <output dir>
"""

import math
import os
import sys

import bpy
from mathutils import Vector

out_dir = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out_dir, exist_ok=True)
obj = next(o for o in bpy.data.objects if o.type == "MESH")
corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
center = sum(corners, Vector()) / 8
size = max((max(c[i] for c in corners) - min(c[i] for c in corners)) for i in range(3))

scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.render.resolution_x, scene.render.resolution_y = 1280, 800
shading = scene.display.shading
shading.light = "STUDIO"
shading.color_type = "TEXTURE"
shading.show_cavity = False
shading.show_object_outline = False
scene.world = bpy.data.worlds.new("w")
scene.world.color = (0.55, 0.62, 0.7)

cam_data = bpy.data.cameras.new("cam")
cam_data.type = "ORTHO"
cam_data.ortho_scale = size * 1.5
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam

views = {
    "three_quarter": (math.radians(62), math.radians(-35)),   # (elevation from vertical, azimuth)
    "side": (math.radians(90), math.radians(-90)),
    "front": (math.radians(90), math.radians(0)),
}
name = obj.name
for key, (tilt, azimuth) in views.items():
    direction = Vector((math.sin(tilt) * math.sin(azimuth), -math.sin(tilt) * math.cos(azimuth), math.cos(tilt)))
    cam.location = center + direction * size * 3
    cam.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(out_dir, "%s_%s.png" % (name, key))
    bpy.ops.render.render(write_still=True)
print("RENDER_OK", name)
