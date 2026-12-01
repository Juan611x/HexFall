"""Derives the low-res dust flipbook used by the rock projectile's aura and trail particles.

The Smoke Sprite Sheet (ohyhei, CC0) is 1280x1280: a 5 x 5 grid of 256 px cells holding 21 frames of a puff that
grows and fades (the last 4 cells are empty). Unity's max-size import would land at 1024 (non-integer 204.8 px
cells), so this script box-filters each 4x4 block instead (alpha-premultiplied, so the transparent background does
not darken the puff edges), giving 320x320 with exact 64 px cells on the same 5 x 5 grid. Alpha is normalised so
the densest puff is opaque. Deterministic.

Run headless from the repository root:

    blender -b --factory-startup --python art/vfx/projectiles/derive_smoke_sheet.py -- \
        game/Assets/ThirdParty/OpenGameArt/SmokeSpriteSheet/smoke_sheet.png game/Assets/_Project/VFX/Projectiles/Textures

Output:
    <out dir>/T_DustSheet.png  (320x320 RGBA, 5 x 5 cells of 64 px, 21 frames used)
"""

import os
import sys

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
COLS, ROWS = 5, 5
SRC_CELL, OUT_CELL = 256, 64
FACTOR = SRC_CELL // OUT_CELL


def resolve(p):
    return p if os.path.isabs(p) else os.path.join(ROOT, p)


argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if len(argv) != 2:
    sys.exit("usage: ... -- <smoke_sheet.png> <output dir>")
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
# The source peaks at about 0.56 alpha, too faint for dust read at PSX resolution: normalise so the densest puff
# is opaque (relative fades between frames are kept).
alpha = alpha / max(float(alpha.max()), 1e-6)
out = np.clip(np.concatenate([colour, alpha], axis=2), 0.0, 1.0).astype(np.float32)

dst = bpy.data.images.new("T_DustSheet", ow, oh, alpha=True, float_buffer=False)
dst.colorspace_settings.name = "sRGB"
dst.pixels.foreach_set(out.ravel())
dst.filepath_raw = os.path.join(out_dir, "T_DustSheet.png")
dst.file_format = "PNG"
dst.save()

assert (ow, oh) == (COLS * OUT_CELL, ROWS * OUT_CELL), (ow, oh)
print("T_DustSheet.png %dx%d, %dx%d cells of %d px, max alpha %.2f"
      % (ow, oh, COLS, ROWS, OUT_CELL, float(alpha.max())))
