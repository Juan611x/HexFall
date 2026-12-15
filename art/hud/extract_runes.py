"""Extract the four element runes (`T_Glyph_{Fire,Earth,Water,Air}.png`) from the 2x2 runes sheet.

The sheet is a Midjourney image of four glowing runes on black (fire top-left, earth top-right, water bottom-left,
air bottom-right). The black background becomes alpha (alpha follows the brightest channel, colour is divided by it so
the glow keeps its hue), each rune is cropped to a square around its bright pixels and downsampled from the full
resolution sheet, premultiplied so the glow edges stay clean. The sheet stays outside the repository; the shipped runes
come from the 3712x5184 upscale. Needs Pillow and numpy:

    .venv/bin/python -I art/hud/extract_runes.py <runes.png> game/Assets/_Project/UI/Hud/Glyphs [--size 256]

Deterministic. `GlyphImportTests` pins the size and the import settings (kept in each PNG's `.meta`).
"""
import argparse
import os

import numpy as np
from PIL import Image

QUADRANTS = {"Fire": (0, 0), "Earth": (1, 0), "Water": (0, 1), "Air": (1, 1)}   # (column, row) of the 2x2 sheet
BRIGHT = 40          # max channel that counts as part of the rune when measuring its bounds
FLOOR = 4            # max channel below this is sensor noise: fully transparent
FILL = 252 / 256     # the rune's longest side covers this much of the output square (the former framing)


def resize_float(arr, size):
    return np.dstack([np.asarray(Image.fromarray(arr[..., c].astype(np.float32), "F").resize(size, Image.LANCZOS))
                      for c in range(arr.shape[2])])


def extract(sheet, column, row, size):
    h, w = sheet.shape[0] // 2, sheet.shape[1] // 2
    quad = sheet[row * h:(row + 1) * h, column * w:(column + 1) * w].astype(np.float32)
    peak = quad.max(2)
    ys, xs = np.where(peak > BRIGHT)
    cx, cy = (xs.min() + xs.max() + 1) / 2, (ys.min() + ys.max() + 1) / 2
    side = int(round(max(xs.max() - xs.min() + 1, ys.max() - ys.min() + 1) / FILL))
    x0, y0 = int(round(cx - side / 2)), int(round(cy - side / 2))
    pad = max(0, -x0, -y0, x0 + side - w, y0 + side - h)
    quad = np.pad(quad, ((pad, pad), (pad, pad), (0, 0)))
    crop = quad[y0 + pad:y0 + pad + side, x0 + pad:x0 + pad + side]
    peak = crop.max(2, keepdims=True)
    alpha = np.clip((peak - FLOOR) / (255 - FLOOR), 0, 1)
    color = crop / np.maximum(peak / 255, 1e-3)                # full-brightness hue of the glow
    premult = resize_float(color * alpha, (size, size))
    alpha = np.clip(resize_float(alpha, (size, size)), 0, 1)
    color = np.where(alpha > 0.002, premult / np.maximum(alpha, 1e-3), 0)
    rgba = np.dstack([np.clip(color, 0, 255), alpha * 255]) + 0.5
    return Image.fromarray(np.clip(rgba, 0, 255).astype(np.uint8), "RGBA"), (side, int(cx), int(cy))


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("source", help="the 2x2 runes sheet")
    parser.add_argument("output", help="folder to write the T_Glyph_*.png files to")
    parser.add_argument("--size", type=int, default=256, help="output size in px (square)")
    args = parser.parse_args()
    os.makedirs(args.output, exist_ok=True)
    sheet = np.asarray(Image.open(args.source).convert("RGB"))
    for name, (column, row) in QUADRANTS.items():
        image, info = extract(sheet, column, row, args.size)
        image.save(os.path.join(args.output, "T_Glyph_%s.png" % name))
        print(name, "crop side", info[0], "centre", info[1:], "->", args.size)


if __name__ == "__main__":
    main()
