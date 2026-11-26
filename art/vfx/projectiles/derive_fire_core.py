"""Derives the hot inner fireball texture from the PS1 fire spritesheet.

Takes the bright flame body of a few frames (a 96x96 crop centred slightly below each cell centre), composites it
over a deep red-orange so no transparent or black gaps remain, averages the frames and box-filters the result to
64x64. The output is opaque and deterministic. The spritesheet is 3072x2816 on a 12 x 11 grid of 256 px cells;
row 0 is the TOP of the image, while Blender image pixels start at the bottom-left.

Run headless from the repository root:

    blender -b --factory-startup --python art/vfx/projectiles/derive_fire_core.py -- \
        "game/Assets/ThirdParty/Limphands/PS1Fire/Fire Spritesheet.png" game/Assets/_Project/VFX/Projectiles/Textures

Output:
    <out dir>/T_FireCore.png  (64x64, opaque RGB, 8-bit)
"""

import os
import sys

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
CELL = 256
COLS, ROWS = 12, 11
CROP = 96
OUT_SIZE = 64
FRAMES = ((3, 2), (3, 6), (6, 4), (9, 8))  # (column, row counted from the top)
BACKDROP = np.array([140.0, 30.0, 0.0], dtype=np.float32) / 255.0


def resolve(p):
    return p if os.path.isabs(p) else os.path.join(ROOT, p)


argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if len(argv) != 2:
    sys.exit("usage: ... -- <Fire Spritesheet.png> <output dir>")
src, out_dir = resolve(argv[0]), resolve(argv[1])
os.makedirs(out_dir, exist_ok=True)

img = bpy.data.images.load(src)
w, h = img.size
assert (w, h) == (COLS * CELL, ROWS * CELL), (w, h)
px = np.empty(w * h * 4, dtype=np.float32)
img.pixels.foreach_get(px)
px = px.reshape(h, w, 4)[::-1]  # flip so row 0 is the top of the image


def crop_frame(col, row):
    cx = col * CELL + CELL // 2
    cy = row * CELL + CELL // 2 + 24  # slightly below the cell centre, where the flame body is
    x0, y0 = cx - CROP // 2, cy - CROP // 2
    tile = px[y0:y0 + CROP, x0:x0 + CROP]
    rgb, a = tile[..., :3], tile[..., 3:4]
    a = a * np.clip(rgb.max(axis=2, keepdims=True) * 4.0, 0.0, 1.0)  # near-black source pixels count as holes
    comp = rgb * a + BACKDROP * (1.0 - a)
    # 96 -> 64 is not an integer ratio: repeat x2 to 192, then 3x3 box mean down to 64
    up = np.repeat(np.repeat(comp, 2, axis=0), 2, axis=1)
    return up.reshape(OUT_SIZE, 3, OUT_SIZE, 3, 3).mean(axis=(1, 3))


out = np.clip(np.mean([crop_frame(c, r) for c, r in FRAMES], axis=0), 0.0, 1.0).astype(np.float32)

res = np.concatenate([out, np.ones((OUT_SIZE, OUT_SIZE, 1), dtype=np.float32)], axis=2)
dst = bpy.data.images.new("T_FireCore", OUT_SIZE, OUT_SIZE, alpha=False, float_buffer=False)
dst.colorspace_settings.name = "sRGB"
dst.pixels.foreach_set(res[::-1].ravel())
dst.filepath_raw = os.path.join(out_dir, "T_FireCore.png")
dst.file_format = "PNG"
dst.save()

b = np.round(out * 255.0)
print("T_FireCore.png %dx%d min=%s max=%s mean=%s" % (OUT_SIZE, OUT_SIZE, b.min(axis=(0, 1)), b.max(axis=(0, 1)), np.round(b.mean(axis=(0, 1)), 1)))
