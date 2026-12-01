"""Derives the low-res fire flipbook used by the fire projectile's aura and trail particles.

The PS1 Fire spritesheet is 3072x2816: 132 frames on a 12 x 11 grid of 256 px cells. Unity's max-size import can
only reach 1024x939, which leaves non-integer 85.33 px cells, so the flipbook frames would land between texels.
This script box-filters each 4x4 block instead (alpha-premultiplied, so the transparent background does not darken
the flame edges), giving 768x704 with exact 64 px cells on the same 12 x 11 grid. Deterministic.

Run headless from the repository root:

    blender -b --factory-startup --python art/vfx/projectiles/derive_fire_sheet.py -- \
        "game/Assets/ThirdParty/Limphands/PS1Fire/Fire Spritesheet.png" game/Assets/_Project/VFX/Projectiles/Textures

Output:
    <out dir>/T_FireSheet.png      (768x704 RGBA, 12 x 11 frames of 64 px)
    <out dir>/T_FireSheetGrey.png  (the same flames as luminance only, for the colour-graded trail)
"""

import os
import sys

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
COLS, ROWS = 12, 11
SRC_CELL, OUT_CELL = 256, 64
FACTOR = SRC_CELL // OUT_CELL


def resolve(p):
    return p if os.path.isabs(p) else os.path.join(ROOT, p)


argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if len(argv) != 2:
    sys.exit("usage: ... -- <Fire Spritesheet.png> <output dir>")
src, out_dir = resolve(argv[0]), resolve(argv[1])
os.makedirs(out_dir, exist_ok=True)

img = bpy.data.images.load(src)
w, h = img.size
assert (w, h) == (COLS * SRC_CELL, ROWS * SRC_CELL), (w, h)
px = np.empty(w * h * 4, dtype=np.float32)
img.pixels.foreach_get(px)
px = px.reshape(h, w, 4)  # Blender rows start at the bottom; a uniform box filter does not care

rgb, a = px[..., :3], px[..., 3:4]
premul = np.concatenate([rgb * a, a], axis=2)
ow, oh = w // FACTOR, h // FACTOR
blocks = premul.reshape(oh, FACTOR, ow, FACTOR, 4).mean(axis=(1, 3))
alpha = blocks[..., 3:4]
colour = np.where(alpha > 1e-6, blocks[..., :3] / np.maximum(alpha, 1e-6), 0.0)
out = np.clip(np.concatenate([colour, alpha], axis=2), 0.0, 1.0).astype(np.float32)

dst = bpy.data.images.new("T_FireSheet", ow, oh, alpha=True, float_buffer=False)
dst.colorspace_settings.name = "sRGB"
dst.pixels.foreach_set(out.ravel())
dst.filepath_raw = os.path.join(out_dir, "T_FireSheet.png")
dst.file_format = "PNG"
dst.save()

assert (ow, oh) == (COLS * OUT_CELL, ROWS * OUT_CELL), (ow, oh)
print("T_FireSheet.png %dx%d, %dx%d frames of %d px, opaque texels %.1f%%"
      % (ow, oh, COLS, ROWS, OUT_CELL, 100.0 * float((alpha > 0.5).mean())))

# Grey copy for the trail: the same flames and alpha with no hue (Rec. 709 luminance, normalised so the brightest
# texel is white), so the particles' colour over lifetime fully sets red -> orange -> yellow.
lum = (colour * np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)).sum(axis=2, keepdims=True)
lum = lum / max(float(lum.max()), 1e-6)
grey = np.clip(np.concatenate([lum, lum, lum, alpha], axis=2), 0.0, 1.0).astype(np.float32)
gdst = bpy.data.images.new("T_FireSheetGrey", ow, oh, alpha=True, float_buffer=False)
gdst.colorspace_settings.name = "sRGB"
gdst.pixels.foreach_set(grey.ravel())
gdst.filepath_raw = os.path.join(out_dir, "T_FireSheetGrey.png")
gdst.file_format = "PNG"
gdst.save()
print("T_FireSheetGrey.png %dx%d (luminance only)" % (ow, oh))
