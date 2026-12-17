"""Builds SM_LogRoof: the plank roof of the tutorial crouch gallery (3.0 x 0.4 x 4.0 m).

Small cross logs touch both parapets at the bottom; rough-hewn slabs cut from logs lie on top.

    blender -b --factory-startup --python art/obstacles/build_log_roof.py
"""

import os
import random
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

BOX = (3.0, 0.4, 4.0)
BEAM_Z = (-1.7, -0.85, 0.0, 0.85, 1.7)
BEAM_RADIUS = 0.09
SLABS = 9
GAP = 0.07
SLAB_SEGMENTS = 6
SLAB_WOBBLE = 0.03


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rng = random.Random(1302)
    bm = kit.new_bmesh()
    half_x, half_z = BOX[0] / 2, BOX[2] / 2

    # Cross logs run the full width so both ends touch the parapets.
    for z in BEAM_Z:
        radius = BEAM_RADIUS * rng.uniform(0.92, 1.03)
        y = radius + 0.006
        kit.add_log(bm, (-half_x, y + rng.uniform(-0.004, 0.004), z), (half_x, y + rng.uniform(-0.004, 0.004), z), radius, rng)

    # Slabs side by side along x, each running the length of the gallery.
    widths = [rng.uniform(0.28, 0.4) for _ in range(SLABS)]
    scale = (BOX[0] - GAP * (SLABS - 1)) / sum(widths)
    x = -half_x
    for index, width in enumerate(widths):
        width *= scale
        bottom = rng.uniform(0.17, 0.185)
        top = min(bottom + rng.uniform(0.14, 0.2), BOX[1] - 0.012)
        z0 = -half_z + rng.uniform(0.0, 0.05)
        z1 = half_z - rng.uniform(0.0, 0.05)
        materials = {}
        if index == 0:
            materials["-x"] = kit.BARK
        if index == SLABS - 1:
            materials["+x"] = kit.BARK
        kit.add_slab(bm, (x, bottom, z0), (x + width, top, z1), rng, SLAB_SEGMENTS, SLAB_WOBBLE, materials, clamp_x=(-half_x, half_x))
        x += width + GAP

    kit.finish("SM_LogRoof", bm, BOX)


main()
