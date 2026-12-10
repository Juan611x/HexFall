"""Generates the sprites of the directional damage indicator (transparent RGBA, unpremultiplied colour).

The glowing circumference of the indicator is NOT an image: a UI shader draws it so its radius can change without
stretching or pixelating the line. This script draws the two small sprites that sit on top of it:

  * T_DamageTip.png   - the rounded triangle at the tip (hairline inner triangle and a dot), pointing up, with its
                        base centre at the bottom third of the image (that point is the sprite pivot).
  * T_DamageRunes.png - a row of small rune glyphs, one per cell, each glyph upright.

Same recipe as art/vfx/rune_circles/generate_rune_circle.py: supersampled strokes, a near-white core over a wide
coloured bloom. Deterministic: the same seed and colours give the same images.

Usage: python generate_damage_indicator.py OUT_DIR [--seed N] [--core RRGGBB] [--glow RRGGBB] [--glyphs N]
"""
import argparse
import math
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageFilter

SS = 4  # supersampling factor

TIP_SIZE = 96
TIP_BASE_Y = 72  # base centre of the tip, in pixels from the top (pivot = 72 / 96 from the top = 0.25 from the bottom)
CELL = 96  # one rune cell is square
GLYPH_HEIGHT = 40  # height of a rune glyph inside its cell; the rest is room for the bloom


def hex_rgb(value):
    value = value.lstrip("#")
    return tuple(int(value[i:i + 2], 16) for i in (0, 2, 4))


def rune(draw, cx, cy, height, rng, width):
    """A small procedural rune: a spine plus two or three strokes between the corners of a 2x3 grid."""
    pts = [(x, y) for y in (-1.0, 0.0, 1.0) for x in (-0.5, 0.5)]

    def place(p):
        return (cx + p[0] * height * 0.5, cy + p[1] * height * 0.5)

    spine = rng.choice([(0, 4), (1, 5)])
    draw.line([place(pts[spine[0]]), place(pts[spine[1]])], fill=255, width=width)
    used = set()
    for _ in range(rng.randint(2, 3)):
        a, b = rng.sample(range(6), 2)
        if (a, b) in used or (b, a) in used:
            continue
        used.add((a, b))
        draw.line([place(pts[a]), place(pts[b])], fill=255, width=width)


def rounded_triangle(cx, base_y, apex_y, half_width, radius):
    """Outline points of an upward triangle (base at base_y, apex at apex_y) with rounded corners."""
    corners = [(cx - half_width, base_y), (cx, apex_y), (cx + half_width, base_y)]
    pts = []
    for i in range(3):
        p0, p1, p2 = corners[i - 1], corners[i], corners[(i + 1) % 3]
        v0 = (p0[0] - p1[0], p0[1] - p1[1])
        v2 = (p2[0] - p1[0], p2[1] - p1[1])
        l0, l2 = math.hypot(*v0), math.hypot(*v2)
        a = (p1[0] + v0[0] / l0 * radius, p1[1] + v0[1] / l0 * radius)
        b = (p1[0] + v2[0] / l2 * radius, p1[1] + v2[1] / l2 * radius)
        for k in range(9):  # quadratic bezier a -> p1 -> b
            t = k / 8
            pts.append(((1 - t) ** 2 * a[0] + 2 * (1 - t) * t * p1[0] + t * t * b[0],
                        (1 - t) ** 2 * a[1] + 2 * (1 - t) * t * p1[1] + t * t * b[1]))
    return pts


def tip_mask():
    big = TIP_SIZE * SS
    img = Image.new("L", (big, big), 0)
    d = ImageDraw.Draw(img)
    c = big / 2
    s = SS
    base = TIP_BASE_Y * s
    thick, thin = int(3 * s), max(1, int(1.2 * s))

    # Same proportions as the arc mockup (512 px reference): outer triangle 38 px tall and 30 px wide at the base.
    outer = rounded_triangle(c, base, base - 38 * s, 15 * s, 8 * s)
    d.line(outer + [outer[0]], fill=255, width=thick, joint="curve")
    inner = rounded_triangle(c, base - 6 * s, base - 28 * s, 8.3 * s, 4 * s)
    d.line(inner + [inner[0]], fill=255, width=thin, joint="curve")
    r = 2.5 * s
    dot = (c, base - 12 * s)
    d.ellipse([dot[0] - r, dot[1] - r, dot[0] + r, dot[1] + r], fill=255)
    return img.resize((TIP_SIZE, TIP_SIZE), Image.LANCZOS)


def runes_mask(seed, count):
    big_cell = CELL * SS
    img = Image.new("L", (big_cell * count, big_cell), 0)
    d = ImageDraw.Draw(img)
    rng = random.Random(seed)
    width = max(1, int(3 * SS))
    for i in range(count):
        rune(d, i * big_cell + big_cell / 2, big_cell / 2, GLYPH_HEIGHT * SS, rng, width)
    return img.resize((CELL * count, CELL), Image.LANCZOS)


def colorize(mask, core, glow, blur_scale):
    """Near-white core over a wide coloured bloom; RGBA with straight (unpremultiplied) colour."""
    wide = mask.filter(ImageFilter.GaussianBlur(4.6 * blur_scale))
    near = mask.filter(ImageFilter.GaussianBlur(1.3 * blur_scale))
    bloom = ImageChops.add(wide.point(lambda v: min(255, v * 1.6)), near.point(lambda v: min(255, v * 1.5)))
    glow_rgb = Image.merge("RGB", [bloom.point(lambda v, k=k: v * k // 255) for k in glow])
    core_rgb = Image.merge("RGB", [mask.point(lambda v, k=k: v * k // 255) for k in core])
    rgb = ImageChops.screen(glow_rgb, core_rgb)
    alpha = ImageChops.lighter(bloom, mask)
    r, g, b = rgb.split()
    a = alpha.load()

    def unpremultiply(channel):
        px = channel.load()
        for y in range(channel.height):
            for x in range(channel.width):
                al = a[x, y]
                px[x, y] = min(255, px[x, y] * 255 // al) if al else 0
        return channel

    return Image.merge("RGBA", [unpremultiply(r), unpremultiply(g), unpremultiply(b), alpha])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("out_dir")
    ap.add_argument("--seed", type=int, default=11)
    ap.add_argument("--core", default="ffe4e6")
    ap.add_argument("--glow", default="e11d48")
    ap.add_argument("--glyphs", type=int, default=8)
    args = ap.parse_args()

    core, glow = hex_rgb(args.core), hex_rgb(args.glow)
    os.makedirs(args.out_dir, exist_ok=True)
    # The tip is drawn at the arc mockup's 512 px reference scale; the glyphs are drawn 2.5x larger (a 40 px glyph
    # stands for a 16 px one), so their bloom is 2.5x wider.
    colorize(tip_mask(), core, glow, 1.0).save(os.path.join(args.out_dir, "T_DamageTip.png"), optimize=True)
    colorize(runes_mask(args.seed, args.glyphs), core, glow, 2.5).save(os.path.join(args.out_dir, "T_DamageRunes.png"), optimize=True)


if __name__ == "__main__":
    main()
