"""Extract the HUD skin textures from the Midjourney template image.

Produces the six `T_Hud_*.png` files used by the HUD (health bar frame + fill, portrait frame + backdrop,
shield charge icon, current-spell frame). The template image stays outside the repository. The crop coordinates below
are written for the 928x1296 image (the "1x" template). The script derives the scale S from the source size, so the
4x upscale (3712x5184) works too: every geometry constant is multiplied by S, the art is built at the source
resolution (the hand-built parts too) and each texture is then downsampled to EXPORT_SCALE times its 1x size, never
above the source scale (a 1x template reproduces the original 1x textures).

Needs Pillow, numpy and scipy, so run it from a virtual environment:

    python -m venv .venv
    .venv/bin/pip install pillow numpy scipy    # Windows: .venv\\Scripts\\pip
    .venv/bin/python -I art/hud/extract_hud_art.py <template.png> game/Assets/_Project/UI/Textures/Hud

Deterministic: the same template gives the same bytes. Unity import settings live in each PNG's `.meta`
(`PlayerHudSkinTests` pins them), so regenerating keeps them.
"""
import argparse
import os

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

TEMPLATE_SIZE = (928, 1296)
# Output size of each texture relative to its 1x extraction. The bar stays at 1.5x so it fits the 1024 default max
# texture size; the rest is 2x. Hud.uss boxes are on-screen px and do not change: only the texel density does.
EXPORT_SCALE = {"bar": 1.5, "fill": 1.5, "portrait": 2.0, "backdrop": 2.0, "shield": 2.0, "spell": 2.0}

# Health bar: crop of the template, and the red fill that sits inside the empty channel (all in 1x px).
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
    labels, _ = ndimage.label(dark)                          # 4-connected, like the old flood fill
    border = np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1]]))
    return np.isin(labels, border[border > 0])


def alpha_of(rgb, lo=5, hi=38):
    """Soft key of the black background; everything not connected to the border stays opaque."""
    key = np.clip((rgb.max(2) - lo) / (hi - lo), 0, 1)
    return np.where(outside(rgb), key, 1.0)


def unmatte(rgb, alpha):
    """Remove the black fringe of soft edges."""
    return np.where(alpha[..., None] > 0.02, np.clip(rgb / np.maximum(alpha[..., None], 1e-3), 0, 255), rgb)


def resize_float(arr, size):
    """Lanczos resize of a float HxW or HxWxC array to size = (width, height)."""
    if arr.ndim == 2:
        return np.asarray(Image.fromarray(arr.astype(np.float32), "F").resize(size, Image.LANCZOS))
    return np.dstack([resize_float(arr[..., c], size) for c in range(arr.shape[2])])


def export_size(size_1x, key, scale):
    """Pixel size of a texture whose 1x extraction measures size_1x."""
    factor = min(EXPORT_SCALE[key], scale)
    return int(size_1x[0] * factor + 0.5), int(size_1x[1] * factor + 0.5)


def save(rgb, alpha, path, size=None):
    """Unmatte at the working resolution, then downsample premultiplied so edges stay clean."""
    color = np.clip(unmatte(rgb, alpha), 0, 255).astype(np.float32)
    a = np.clip(alpha, 0, 1).astype(np.float32)
    if size is not None and size != (a.shape[1], a.shape[0]):
        premult = resize_float(color * a[..., None], size)
        a = np.clip(resize_float(a, size), 0, 1)
        color = np.where(a[..., None] > 0.002, premult / np.maximum(a[..., None], 1e-3), 0)
    color = np.clip(color, 0, 255).astype(np.uint8)
    Image.fromarray(np.dstack([color, (a * 255 + 0.5).astype(np.uint8)]), "RGBA").save(path)


def build_bar(a, out, s):
    x0, x1, y0, y1 = [v * s for v in BAR_BOX]
    rng = np.random.default_rng(3)
    bar = a[y0:y1, x0:x1].copy()

    def local(x):
        return x - x0

    # The template's left cap is damaged: mirror the right end onto it.
    right_start = 795 * s
    mirrored = a[y0:y1, right_start:x1][:, ::-1]
    left = (1158 - (BAR_BOX[1] - 1)) * s
    bar[:, local(left):local(left) + mirrored.shape[1]] = mirrored

    # The empty channel is synthesized by tiling a clean strip of the real empty part (rails + purple).
    strip = a[y0:y1, 800 * s:858 * s]
    strip_w = strip.shape[1]
    overlap = 16 * s
    blend = 12 * s
    m0, m1 = local(363 * s) - blend, local(right_start) + blend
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
    ramp[:blend] = np.linspace(0, 1, blend)
    ramp[-blend:] = np.linspace(1, 0, blend)
    bar[:, m0:m1] = mid * ramp[None, :, None] + bar[:, m0:m1] * (1 - ramp[None, :, None])
    size_1x = (BAR_BOX[1] - BAR_BOX[0], BAR_BOX[3] - BAR_BOX[2])
    save(bar, alpha_of(bar), os.path.join(out, "T_Hud_HealthBarFrame.png"), export_size(size_1x, "bar", s))

    fx0, fx1, fy0, fy1 = FILL_BOX
    fill_size = export_size((fx1 - fx0, fy1 - fy0), "fill", s)
    red = Image.fromarray(a[fy0 * s:fy1 * s, FILL_SOURCE_X[0] * s:FILL_SOURCE_X[1] * s].astype(np.uint8))
    red = red.resize(fill_size, Image.LANCZOS)
    opaque = np.full((fill_size[1], fill_size[0]), 255, np.uint8)
    Image.fromarray(np.dstack([np.asarray(red), opaque]), "RGBA").save(os.path.join(out, "T_Hud_HealthBarFill.png"))
    print("bar", size_1x, "->", export_size(size_1x, "bar", s), "fill at", fx0 - BAR_BOX[0], fy0 - BAR_BOX[2],
          "size", fill_size)


def fit_ring_center(portrait, s):
    """Centre of the cyan ring: the mean of its pixels, refined by a least-squares circle fit."""
    ring = (portrait[..., 2] > 140) & (portrait[..., 1] > 110) & (portrait[..., 0] < 120)
    ys, xs = np.where(ring)
    centre = np.array([xs.mean(), ys.mean()])
    ring = ring & (portrait[..., 2] > portrait[..., 0] + 40)
    ys, xs = np.where(ring)
    for _ in range(5):
        d = np.hypot(xs - centre[0], ys - centre[1])
        keep = np.abs(d - np.median(d)) < 12 * s
        x, y = xs[keep], ys[keep]
        design = np.c_[2 * x, 2 * y, np.ones(len(x))]
        cx, cy, c = np.linalg.lstsq(design, x ** 2 + y ** 2, rcond=None)[0]
        centre = np.array([cx, cy])
    return centre


def build_portrait(a, out, s):
    x0, y0, x1, y1 = [v * s for v in PORTRAIT_BOX]
    portrait = a[y0:y1, x0:x1].copy()
    centre = fit_ring_center(portrait, s)
    h, w = portrait.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    radius = np.hypot(xx - centre[0], yy - centre[1])
    hole_r = PORTRAIT_HOLE_RADIUS * s
    alpha = alpha_of(portrait)
    alpha[:80 * s, 244 * s:] = 0                           # stray art in the template's top-right corner
    hole = np.clip(radius - hole_r + 0.5, 0, 1)
    size_1x = (PORTRAIT_BOX[2] - PORTRAIT_BOX[0], PORTRAIT_BOX[3] - PORTRAIT_BOX[1])
    save(portrait, alpha * hole, os.path.join(out, "T_Hud_PortraitFrame.png"), export_size(size_1x, "portrait", s))

    # The backdrop crop is aligned to the 1x grid so it lands on the same spot of the frame as before.
    disc = np.clip(hole_r + 1.5 * s - radius, 0, 1)
    bx = int(centre[0] / s - PORTRAIT_HOLE_RADIUS - 2)
    by = int(centre[1] / s - PORTRAIT_HOLE_RADIUS - 2)
    size = int(2 * PORTRAIT_HOLE_RADIUS + 5)
    sl = (slice(by * s, (by + size) * s), slice(bx * s, (bx + size) * s))
    save(portrait[sl], disc[sl], os.path.join(out, "T_Hud_PortraitBackdrop.png"),
         export_size((size, size), "backdrop", s))
    print("portrait", size_1x, "hole centre (1x)", (centre / s).round(1), "radius", PORTRAIT_HOLE_RADIUS,
          "backdrop at", bx, by, "size", size)


def build_shield(a, out, s):
    ox, oy = [v * s for v in SHIELD_ORIGIN]
    sw, sh = [v * s for v in SHIELD_SIZE]
    ss = max(2, 8 // s)                                     # supersampling of the hand-traced outline
    mask = Image.new("L", (sw * ss, sh * ss), 0)
    ImageDraw.Draw(mask).polygon([(x * s * ss, y * s * ss) for x, y in SHIELD_OUTLINE], fill=255)
    mask = np.asarray(mask.resize((sw, sh), Image.LANCZOS)).astype(np.float32) / 255
    shield = a[oy:oy + sh, ox:ox + sw]
    key = np.clip((shield.max(2) - 5) / 33, 0, 1)
    rows = np.arange(sh)[:, None]
    alpha = mask * np.where((mask > 0.99) & (rows >= 17 * s), 1.0, key)
    # Tight box measured on the 1x-sized alpha (block mean), so it is the same box at every scale and the exported
    # size is an exact multiple of the 1x one.
    alpha_1x = alpha.reshape(SHIELD_SIZE[1], s, SHIELD_SIZE[0], s).mean(axis=(1, 3))
    ys, xs = np.where(alpha_1x > 0.01)
    x0, x1, y0, y1 = int(xs.min()), int(xs.max()) + 1, int(ys.min()), int(ys.max()) + 1
    sl = (slice(y0 * s, y1 * s), slice(x0 * s, x1 * s))
    save(shield[sl], alpha[sl], os.path.join(out, "T_Hud_ShieldCharge.png"),
         export_size((x1 - x0, y1 - y0), "shield", s))
    print("shield", (x1 - x0, y1 - y0))


def build_spell_frame(a, out, s):
    cx, cy = SPELL_FRAME_CENTRE
    half = SPELL_FRAME_HALF
    rim = SPELL_FRAME_RIM * s
    crop = a[(cy - half) * s:(cy + half + 1) * s, (cx - half) * s:(cx + half + 1) * s].copy()
    n = crop.shape[0]
    yy, xx = np.mgrid[0:n, 0:n]
    centre = (half + 0.5) * s                               # the centre of the middle 1x pixel
    dx, dy = xx + 0.5 - centre, yy + 0.5 - centre
    r = np.hypot(dx, dy)
    key = alpha_of(crop)
    disc = np.clip(rim + 0.5 - r, 0, 1)                     # the circle, with its dark interior kept
    alpha = disc.copy()
    left = dx <= 0
    alpha[left] = np.maximum(alpha[left], key[left])         # left half: the keyed background keeps the spikes
    vband = (np.abs(dx) <= 16 * s) & (r > rim - 4 * s)
    alpha[vband] = np.maximum(alpha[vband], key[vband])      # top and bottom spikes
    # The right spike is hidden by the template's attached rectangle: mirror the left one onto it.
    hband = (dx > 0) & (np.abs(dy) <= 18 * s) & (r > rim - 6 * s)
    mir = crop[:, ::-1]
    mkey = key[:, ::-1]
    w = mkey * hband
    crop = np.where(hband[..., None], mir * w[..., None] + crop * (1 - w[..., None]), crop)
    alpha = np.where(hband, np.maximum(disc, mkey), alpha)
    size_1x = (2 * half + 1, 2 * half + 1)
    save(crop, alpha, os.path.join(out, "T_Hud_SpellFrame.png"), export_size(size_1x, "spell", s))
    print("spell frame", size_1x, "rim", SPELL_FRAME_RIM)


def template_scale(size):
    """Integer scale of the source relative to the 928x1296 template."""
    s = size[0] // TEMPLATE_SIZE[0]
    if s < 1 or (TEMPLATE_SIZE[0] * s, TEMPLATE_SIZE[1] * s) != tuple(size):
        raise SystemExit("the template must be a whole multiple of %dx%d, got %dx%d" % (*TEMPLATE_SIZE, *size))
    return s


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("source", help="the Midjourney template image (928x1296, or a whole multiple of it)")
    parser.add_argument("output", help="folder to write the T_Hud_*.png files to")
    args = parser.parse_args()
    os.makedirs(args.output, exist_ok=True)
    image = Image.open(args.source).convert("RGB")
    s = template_scale(image.size)
    print("template", image.size, "scale", s)
    a = np.asarray(image).astype(np.float32)
    build_bar(a, args.output, s)
    build_portrait(a, args.output, s)
    build_shield(a, args.output, s)
    build_spell_frame(a, args.output, s)


if __name__ == "__main__":
    main()
