"""Generate a glowing rune circle texture (RGB, black background) for the rune circle shader.

Deterministic: the same seed and colors always give the same image.
Usage: python generate_rune_circle.py OUT.png [--layout heptagram|beacon] [--seed N] [--core RRGGBB] [--glow RRGGBB] [--size 512] [--fit 0.86]
The layout is scaled to fit inside --fit of the half-size and the image fades to pure black toward the edge,
because the shader distorts UVs over a clamped texture and any bright border pixel would smear outward.
Shipped texture: game/Assets/_Project/VFX/RuneCircles/Textures/T_RuneCircle_Teleport.png (--seed 7 --core f3e8ff --glow 9333ea --size 512 --fit 0.86).
Zone marker texture: game/Assets/_Project/VFX/RuneCircles/Textures/T_ZoneMarker_Circle.png (--layout beacon --seed 23 --core ffffff --glow cbd5e1 --size 512 --fit 0.86).
"""
import argparse
import math
import random

from PIL import Image, ImageChops, ImageDraw, ImageFilter

SS = 4  # supersampling factor
FADE_START, FADE_END = 0.94, 0.98  # radial fade to black, as fractions of the half-size
BLACK_BORDER = 4  # outermost pixels forced to pure black


def hex_rgb(value):
    value = value.lstrip("#")
    return tuple(int(value[i:i + 2], 16) for i in (0, 2, 4))


def polar(c, r, a):
    return (c + r * math.cos(a), c + r * math.sin(a))


def ring(draw, c, r, w):
    draw.ellipse([c - r, c - r, c + r, c + r], outline=255, width=max(1, int(w)))


def rune(draw, cx, cy, h, angle, rng, w):
    """A procedural glyph: 2-4 strokes between points of a 2x3 grid, rotated to face the centre."""
    pts = [(x, y) for y in (-1.0, 0.0, 1.0) for x in (-0.5, 0.5)]
    strokes = rng.randint(2, 4)
    used = set()
    ca, sa = math.cos(angle), math.sin(angle)

    def tr(p):
        x, y = p[0] * h * 0.5, p[1] * h * 0.5
        return (cx + x * ca - y * sa, cy + x * sa + y * ca)

    # a spine keeps every rune readable as one symbol
    spine = rng.choice([(0, 4), (1, 5)])
    draw.line([tr(pts[spine[0]]), tr(pts[spine[1]])], fill=255, width=w)
    for _ in range(strokes):
        a, b = rng.sample(range(6), 2)
        if (a, b) in used or (b, a) in used:
            continue
        used.add((a, b))
        draw.line([tr(pts[a]), tr(pts[b])], fill=255, width=w)
    if rng.random() < 0.35:
        p = tr(pts[rng.randrange(6)])
        r = h * 0.12
        draw.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], outline=255, width=w)


def rune_band(draw, c, r, count, h, rng, w):
    for i in range(count):
        a = 2 * math.pi * i / count
        x, y = polar(c, r, a)
        rune(draw, x, y, h, a + math.pi / 2, rng, w)


def star(draw, c, r, n, step, rot, w):
    pts = [polar(c, r, rot + 2 * math.pi * i / n) for i in range(n)]
    for i in range(n):
        draw.line([pts[i], pts[(i + step) % n]], fill=255, width=w)
    return pts


def polygon(draw, c, r, n, rot, w):
    pts = [polar(c, r, rot + 2 * math.pi * i / n) for i in range(n)]
    draw.line(pts + [pts[0]], fill=255, width=w, joint="curve")


def line_mask(size, seed, fit=0.86):
    big = size * SS
    c = big / 2
    s = big / 512.0 * fit  # layout is authored for 512 px, outer ring at radius 246 of 256
    img = Image.new("L", (big, big), 0)
    d = ImageDraw.Draw(img)
    rng = random.Random(seed)
    thick, mid, thin = int(5 * s), int(3 * s), int(2 * s)

    # outer frame: double ring with a rune band between
    ring(d, c, 246 * s, thick)
    ring(d, c, 238 * s, thin)
    rune_band(d, c, 222 * s, 40, 18 * s, rng, thin)
    ring(d, c, 205 * s, mid)

    # heptagram with orbs on its points
    rot = -math.pi / 2
    tips = star(d, c, 205 * s, 7, 3, rot, mid)
    polygon(d, c, 205 * s, 7, rot, thin)
    for p in tips:
        r = 16 * s
        d.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=0, outline=255, width=mid)
        rune(d, p[0], p[1], 14 * s, rng.random() * math.pi, rng, thin)

    # inner band: clear the star lines first so the inner rings read cleanly
    r = 118 * s
    d.ellipse([c - r, c - r, c + r, c + r], fill=0)
    ring(d, c, 118 * s, mid)
    rune_band(d, c, 104 * s, 20, 14 * s, rng, thin)
    ring(d, c, 90 * s, thin)

    # core: hexagon (HexFall) inside a hexagram, centre dot
    star(d, c, 76 * s, 6, 2, rot, thin)
    polygon(d, c, 44 * s, 6, rot, mid)
    ring(d, c, 20 * s, thin)
    r = 7 * s
    d.ellipse([c - r, c - r, c + r, c + r], fill=255)

    # short ticks on the outer ring
    for i in range(72):
        a = 2 * math.pi * i / 72
        d.line([polar(c, 246 * s, a), polar(c, (252 if i % 6 == 0 else 249) * s, a)], fill=255, width=thin)
    return img.resize((size, size), Image.LANCZOS)


def beacon_mask(size, seed, fit=0.86):
    """Zone marker layout: triple ring, rune band, dotted ring, outward compass rays, interlaced squares, hexagon core."""
    big = size * SS
    c = big / 2
    s = big / 512.0 * fit
    img = Image.new("L", (big, big), 0)
    d = ImageDraw.Draw(img)
    rng = random.Random(seed)
    thick, mid, thin = int(5 * s), int(3 * s), int(2 * s)
    up = -math.pi / 2

    # outer frame: triple ring, rune band, dotted ring
    ring(d, c, 246 * s, thick)
    ring(d, c, 240 * s, thin)
    rune_band(d, c, 226 * s, 32, 16 * s, rng, thin)
    ring(d, c, 211 * s, mid)
    for i in range(48):
        a = 2 * math.pi * i / 48
        x, y = polar(c, 203 * s, a)
        r = (3.5 if i % 6 == 0 else 2) * s
        d.ellipse([x - r, y - r, x + r, y + r], fill=255)

    # compass: 8 rays pointing outward (cardinal ones longer)
    for i in range(8):
        a = up + i * math.pi / 4
        length = 195 if i % 2 == 0 else 150
        w = 15 if i % 2 == 0 else 10
        tip = polar(c, length * s, a)
        left = polar(c, 60 * s, a - w / 60)
        right = polar(c, 60 * s, a + w / 60)
        d.polygon([tip, left, polar(c, 40 * s, a), right], outline=255, width=mid if i % 2 == 0 else thin)
        d.line([polar(c, 62 * s, a), polar(c, (length - 14) * s, a)], fill=255, width=thin)

    # two interlaced squares and a ring through their corners
    polygon(d, c, 140 * s, 4, up, thin)
    polygon(d, c, 140 * s, 4, up + math.pi / 4, thin)
    ring(d, c, 140 * s, thin)
    # runes in the gaps between rays
    for i in range(8):
        a = up + math.pi / 8 + i * math.pi / 4
        x, y = polar(c, 172 * s, a)
        rune(d, x, y, 15 * s, a, rng, thin)

    # core: clear, double ring, hexagon (HexFall), centre dot
    r = 58 * s
    d.ellipse([c - r, c - r, c + r, c + r], fill=0)
    ring(d, c, 58 * s, mid)
    ring(d, c, 50 * s, thin)
    polygon(d, c, 38 * s, 6, up, mid)
    ring(d, c, 18 * s, thin)
    r = 7 * s
    d.ellipse([c - r, c - r, c + r, c + r], fill=255)
    return img.resize((size, size), Image.LANCZOS)


LAYOUTS = {"heptagram": line_mask, "beacon": beacon_mask}


def colorize(mask, core, glow):
    """Core lines tinted toward white over a wide coloured bloom, on black."""
    wide = mask.filter(ImageFilter.GaussianBlur(mask.width / 40))
    near = mask.filter(ImageFilter.GaussianBlur(mask.width / 200))
    bloom = ImageChops.add(wide.point(lambda v: min(255, v * 2.2)), near.point(lambda v: min(255, v * 1.4)))
    out = Image.new("RGB", mask.size, (0, 0, 0))
    glow_layer = Image.merge("RGB", [bloom.point(lambda v, k=k: v * k // 255) for k in glow])
    core_layer = Image.merge("RGB", [mask.point(lambda v, k=k: v * k // 255) for k in core])
    out = ImageChops.add(out, glow_layer)
    return ImageChops.screen(out, core_layer)


def edge_fade(img):
    """Fade radially to black between FADE_START and FADE_END of the half-size, then force a black border."""
    size = img.width
    half = size / 2.0
    px = img.load()
    for y in range(size):
        for x in range(size):
            r = math.hypot(x + 0.5 - half, y + 0.5 - half) / half
            if x < BLACK_BORDER or y < BLACK_BORDER or x >= size - BLACK_BORDER or y >= size - BLACK_BORDER or r >= FADE_END:
                k = 0.0
            elif r > FADE_START:
                t = (r - FADE_START) / (FADE_END - FADE_START)
                k = 1.0 - t * t * (3 - 2 * t)
            else:
                continue
            c = px[x, y]
            px[x, y] = (int(c[0] * k), int(c[1] * k), int(c[2] * k))
    return img


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("--layout", choices=sorted(LAYOUTS), default="heptagram", help="line art layout")
    ap.add_argument("--seed", type=int, default=7)
    ap.add_argument("--core", default="f3e8ff")
    ap.add_argument("--glow", default="9333ea")
    ap.add_argument("--size", type=int, default=512)
    ap.add_argument("--fit", type=float, default=0.86, help="fraction of the half-size the layout is scaled to fit in")
    args = ap.parse_args()
    mask = LAYOUTS[args.layout](args.size, args.seed, args.fit)
    edge_fade(colorize(mask, hex_rgb(args.core), hex_rgb(args.glow))).save(args.out, optimize=True)


if __name__ == "__main__":
    main()
