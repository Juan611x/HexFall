"""Extract the HUD skin textures from the Midjourney template image.

Produces the six `T_Hud_*.png` files used by the HUD (health bar frame + fill, portrait frame + backdrop,
shield charge icon, current-spell frame). The template image stays outside the repository; the crop coordinates below are
specific to that 928x1296 image.

Needs Pillow and numpy, so run it from a virtual environment:

    python -m venv .venv
    .venv/bin/pip install pillow numpy          # Windows: .venv\\Scripts\\pip
    .venv/bin/python -I art/hud/extract_hud_art.py <template.png> game/Assets/_Project/UI/Textures/Hud

Deterministic: the same template gives the same bytes. Unity import settings live in each PNG's `.meta`
(`PlayerHudSkinTests` pins them), so regenerating keeps them.
"""
import argparse
import os

import numpy as np
from PIL import Image, ImageDraw

# Health bar: crop of the template, and the red fill that sits inside the empty channel.
BAR_BOX = (255, 904, 102, 152)          # x0, x1, y0, y1
FILL_BOX = (296, 866, 111, 140)
FILL_SOURCE_X = (297, 792)              # the red part of the template bar, stretched to the full channel
# Portrait: crop that holds the ring, and the radius of the hole the wizard shows through.
PORTRAIT_BOX = (12, 75, 264, 313)       # x0, y0, x1, y1
PORTRAIT_HOLE_RADIUS = 76.0
# Shield: top-left of the middle shield of the template row, its size and a hand-traced outline.
SHIELD_ORIGIN = (90, 412)
SHIELD_SIZE = (82, 93)
SHIELD_OUTLINE = [(9, 12), (14, 9), (25, 11), (33, 9), (40, 7), (47, 9), (56, 11), (66, 9), (72, 12), (73, 30),
                  (73, 52), (70, 62), (63, 72), (54, 80), (45, 87), (40, 89), (35, 87), (26, 80), (17, 72),
                  (11, 62), (8, 52), (8, 30)]
# Spell frame: the template's circle (centre, outer rim radius, half-size of the square crop -> 237x237).
SPELL_FRAME_CENTRE = (132, 671)
SPELL_FRAME_RIM = 96.5
SPELL_FRAME_HALF = 118


def outside(rgb, threshold=16):
    """Dark pixels connected to the image border (the black background around the art)."""
    dark = rgb.max(2) < threshold
    reach = np.zeros_like(dark)
    reach[0, :] = dark[0, :]
    reach[-1, :] = dark[-1, :]
    reach[:, 0] = dark[:, 0]
    reach[:, -1] = dark[:, -1]
    while True:
        grown = reach.copy()
        grown[1:] |= reach[:-1]
        grown[:-1] |= reach[1:]
        grown[:, 1:] |= reach[:, :-1]
        grown[:, :-1] |= reach[:, 1:]
        grown &= dark
        if (grown == reach).all():
            return reach
        reach = grown


def alpha_of(rgb, lo=5, hi=38):
    """Soft key of the black background; everything not connected to the border stays opaque."""
    key = np.clip((rgb.max(2) - lo) / (hi - lo), 0, 1)
    return np.where(outside(rgb), key, 1.0)


def unmatte(rgb, alpha):
    """Remove the black fringe of soft edges."""
    return np.where(alpha[..., None] > 0.02, np.clip(rgb / np.maximum(alpha[..., None], 1e-3), 0, 255), rgb)


def save(rgb, alpha, path):
    color = np.clip(unmatte(rgb, alpha), 0, 255).astype(np.uint8)
    Image.fromarray(np.dstack([color, (np.clip(alpha, 0, 1) * 255).astype(np.uint8)]), "RGBA").save(path)


def build_bar(a, out):
    x0, x1, y0, y1 = BAR_BOX
    rng = np.random.default_rng(3)
    bar = a[y0:y1, x0:x1].copy()

    def local(x):
        return x - x0

    # The template's left cap is damaged: mirror the right end onto it.
    right_start = 795
    mirrored = a[y0:y1, right_start:x1][:, ::-1]
    left = 1158 - (x1 - 1)
    bar[:, local(left):local(left) + mirrored.shape[1]] = mirrored

    # The empty channel is synthesized by tiling a clean strip of the real empty part (rails + purple).
    strip = a[y0:y1, 800:858]
    strip_w = strip.shape[1]
    overlap = 16
    m0, m1 = local(363) - 12, local(right_start) + 12
    mid_w = m1 - m0
    acc = np.zeros((y1 - y0, mid_w + strip_w, 3), np.float32)
    weight = np.zeros((1, mid_w + strip_w, 1), np.float32)
    x = 0
    while x < mid_w:
        piece = strip if rng.random() < 0.5 else strip[:, ::-1]
        w = np.ones(strip_w, np.float32)
        w[:overlap] = np.linspace(0.05, 1, overlap)
        w[-overlap:] = np.linspace(1, 0.05, overlap)
        acc[:, x:x + strip_w] += piece * w[None, :, None]
        weight[:, x:x + strip_w] += w[None, :, None]
        x += strip_w - overlap
    mid = acc[:, :mid_w] / weight[:, :mid_w]
    ramp = np.ones(mid_w, np.float32)
    ramp[:12] = np.linspace(0, 1, 12)
    ramp[-12:] = np.linspace(1, 0, 12)
    bar[:, m0:m1] = mid * ramp[None, :, None] + bar[:, m0:m1] * (1 - ramp[None, :, None])
    save(bar, alpha_of(bar), os.path.join(out, "T_Hud_HealthBarFrame.png"))

    fx0, fx1, fy0, fy1 = FILL_BOX
    red = Image.fromarray(a[fy0:fy1, FILL_SOURCE_X[0]:FILL_SOURCE_X[1]].astype(np.uint8))
    red = red.resize((fx1 - fx0, fy1 - fy0), Image.LANCZOS)
    opaque = np.full((fy1 - fy0, fx1 - fx0), 255, np.uint8)
    Image.fromarray(np.dstack([np.asarray(red), opaque]), "RGBA").save(os.path.join(out, "T_Hud_HealthBarFill.png"))
    print("bar", x1 - x0, y1 - y0, "fill at", fx0 - x0, fy0 - y0, "size", fx1 - fx0, fy1 - fy0)


def fit_ring_center(portrait):
    """Centre of the cyan ring: the mean of its pixels, refined by a least-squares circle fit."""
    ring = (portrait[..., 2] > 140) & (portrait[..., 1] > 110) & (portrait[..., 0] < 120)
    ys, xs = np.where(ring)
    centre = np.array([xs.mean(), ys.mean()])
    ring = ring & (portrait[..., 2] > portrait[..., 0] + 40)
    ys, xs = np.where(ring)
    for _ in range(5):
        d = np.hypot(xs - centre[0], ys - centre[1])
        keep = np.abs(d - np.median(d)) < 12
        x, y = xs[keep], ys[keep]
        design = np.c_[2 * x, 2 * y, np.ones(len(x))]
        cx, cy, c = np.linalg.lstsq(design, x ** 2 + y ** 2, rcond=None)[0]
        centre = np.array([cx, cy])
    return centre


def build_portrait(a, out):
    x0, y0, x1, y1 = PORTRAIT_BOX
    portrait = a[y0:y1, x0:x1].copy()
    centre = fit_ring_center(portrait)
    h, w = portrait.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    radius = np.hypot(xx - centre[0], yy - centre[1])
    hole_r = PORTRAIT_HOLE_RADIUS
    alpha = alpha_of(portrait)
    alpha[:80, 244:] = 0                                   # stray art in the template's top-right corner
    hole = np.clip(radius - hole_r + 0.5, 0, 1)
    save(portrait, alpha * hole, os.path.join(out, "T_Hud_PortraitFrame.png"))

    disc = np.clip(hole_r + 1.5 - radius, 0, 1)
    bx, by, size = int(centre[0] - hole_r - 2), int(centre[1] - hole_r - 2), int(2 * hole_r + 5)
    save(portrait[by:by + size, bx:bx + size], disc[by:by + size, bx:bx + size],
         os.path.join(out, "T_Hud_PortraitBackdrop.png"))
    print("portrait", w, h, "hole centre", centre.round(1), "radius", hole_r, "backdrop at", bx, by, "size", size)


def build_shield(a, out):
    ox, oy = SHIELD_ORIGIN
    sw, sh = SHIELD_SIZE
    scale = 8
    mask = Image.new("L", (sw * scale, sh * scale), 0)
    ImageDraw.Draw(mask).polygon([(x * scale, y * scale) for x, y in SHIELD_OUTLINE], fill=255)
    mask = np.asarray(mask.resize((sw, sh), Image.LANCZOS)).astype(np.float32) / 255
    shield = a[oy:oy + sh, ox:ox + sw]
    key = np.clip((shield.max(2) - 5) / 33, 0, 1)
    rows = np.arange(sh)[:, None]
    alpha = mask * np.where((mask > 0.99) & (rows >= 17), 1.0, key)
    ys, xs = np.where(alpha > 0.01)
    x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
    save(shield[y0:y1, x0:x1], alpha[y0:y1, x0:x1], os.path.join(out, "T_Hud_ShieldCharge.png"))


def build_spell_frame(a, out):
    cx, cy = SPELL_FRAME_CENTRE
    rim, half = SPELL_FRAME_RIM, SPELL_FRAME_HALF
    crop = a[cy - half:cy + half + 1, cx - half:cx + half + 1].copy()
    n = crop.shape[0]
    yy, xx = np.mgrid[0:n, 0:n]
    dx, dy = xx - half, yy - half
    r = np.hypot(dx, dy)
    key = alpha_of(crop)
    disc = np.clip(rim + 0.5 - r, 0, 1)                     # the circle, with its dark interior kept
    alpha = disc.copy()
    left = dx <= 0
    alpha[left] = np.maximum(alpha[left], key[left])         # left half: the keyed background keeps the spikes
    vband = (np.abs(dx) <= 16) & (r > rim - 4)
    alpha[vband] = np.maximum(alpha[vband], key[vband])      # top and bottom spikes
    # The right spike is hidden by the template's attached rectangle: mirror the left one onto it.
    hband = (dx > 0) & (np.abs(dy) <= 18) & (r > rim - 6)
    mir = crop[:, ::-1]
    mkey = key[:, ::-1]
    w = mkey * hband
    crop = np.where(hband[..., None], mir * w[..., None] + crop * (1 - w[..., None]), crop)
    alpha = np.where(hband, np.maximum(disc, mkey), alpha)
    save(crop, alpha, os.path.join(out, "T_Hud_SpellFrame.png"))
    print("spell frame", n, n, "rim", rim)


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("source", help="the Midjourney template image (928x1296)")
    parser.add_argument("output", help="folder to write the T_Hud_*.png files to")
    args = parser.parse_args()
    os.makedirs(args.output, exist_ok=True)
    a = np.asarray(Image.open(args.source).convert("RGB")).astype(np.float32)
    build_bar(a, args.output)
    build_portrait(a, args.output)
    build_shield(a, args.output)
    build_spell_frame(a, args.output)


if __name__ == "__main__":
    main()
