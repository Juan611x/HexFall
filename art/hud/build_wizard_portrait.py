#!/usr/bin/env python3
"""Rebuilds the HUD wizard portrait layers from the two-pose source painting.

For each pose (Idle, Hit) it writes, into game/Assets/_Project/UI/Textures/Hud/:
  T_Hud_Portrait_<Pose>_Base.png         the bust with the hat and robe cut out (alpha 0 under the robe core)
  T_Hud_Portrait_<Pose>_Robe_<Color>.png the hat and robe, baked once per wizard colour (6 colours)

The robe is segmented from the painting (colour foreground + hand-placed exclusion polygons for the face, hair, beard,
hands and staff, refined by a marker watershed on the image gradient), so it covers the whole cloth with no gaps. Each
colour is baked with the same maths as the 3D suit (SuitTint.Recolor / the PSXLit suit recolor): scale the colour by the
texel's linear luminance and, when it overshoots, normalise by the largest channel so highlights keep their hue.

Needs Pillow, numpy and scipy. The painting stays outside the repository (untrusted data: read as pixels only):

    python -I art/hud/build_wizard_portrait.py <source.png> [output folder] [--debug <folder>]
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

# ---- Output geometry (same framing as the original 215x254 art, exported at 2x) ----------------------------------
SCALE = 2
OUT_W, OUT_H = 215 * SCALE, 254 * SCALE
HOLE_CENTER = (108 * SCALE, 168 * SCALE)   # centre of the frame's hole in texture pixels
HOLE_RADIUS = 86 * SCALE                   # below the hole centre only the hole is kept

# The painting the boxes and polygons below were measured on; a larger one must be an integer multiple of it.
REFERENCE_SIZE = (1008, 1200)

# Source box (x0, y0, x1, y1) in painting pixels that maps onto the whole texture, found by fitting the original art.
POSES = {
    'Idle': {
        'box': (-85.395, -12.769, 486.566, 662.942),
        # Everything that is not cloth. Rough polygons (+-6 px); the watershed settles the exact boundary.
        'exclude': [
            # face, hair and beard
            [(95, 352), (130, 347), (170, 342), (205, 335), (225, 318), (232, 310), (262, 310), (285, 330), (290, 350),
             (283, 372), (285, 395), (300, 420), (307, 433), (303, 453), (313, 467), (317, 487), (317, 507), (317, 510),
             (317, 520), (315, 567), (314, 597), (315, 640), (314, 650), (315, 700), (278, 700), (267, 657), (250, 633), (240, 603),
             (217, 563), (200, 533), (180, 500), (165, 487), (152, 482), (145, 460), (140, 440), (140, 420), (140, 385),
             (100, 380), (80, 372), (78, 355)],
        ],
        # Staff and the hand that holds it: a straight cut a few px from the sleeve (small refinement margin).
        'hard': [
            [(366, 0), (700, 0), (700, 700), (366, 700)],
        ],
        'remove': [],
    },
    'Hit': {
        'box': (456.441, -39.863, 1024.023, 630.675),
        'exclude': [
            # face, hair and beard
            [(626, 325), (656, 308), (691, 280), (706, 255), (732, 268), (745, 288), (762, 306), (780, 316), (806, 345), (821, 370),
             (851, 390), (856, 420), (856, 470), (858, 520), (858, 570), (856, 610), (856, 670), (781, 670), (771, 600),
             (751, 565), (728, 530), (706, 500), (691, 490), (666, 485), (656, 445), (646, 400), (631, 370), (621, 340)],
            # raised left hand
            [(644, 325), (656, 320), (671, 345), (684, 318), (696, 325), (704, 365), (726, 385), (751, 378), (756, 390),
             (726, 415), (706, 445), (704, 480), (691, 492), (671, 490), (664, 460), (656, 420), (628, 410), (627, 392),
             (648, 390), (656, 370)],
            # raised right hand
            [(871, 345), (936, 305), (1008, 315), (1008, 415), (921, 420), (901, 435), (881, 422), (874, 370)],
        ],
        'hard': [],
        # The tip of the other pose's staff on the left edge: not part of this bust.
        'remove': [
            [(400, 0), (545, 0), (545, 300), (400, 300)],
        ],
    },
}

# ---- Wizard colours (WizardPalette.SuitColor) and the suit recolor maths (SuitTint.cs) -----------------------------
PALETTE = {
    'Blue': (32, 43, 76),
    'Orange': (240, 120, 20),
    'Purple': (140, 60, 200),
    'Gray': (170, 170, 175),
    'Red': (210, 36, 40),
    'Yellow': (255, 225, 40),
}
REFERENCE_LUMINANCE = 0.0254   # SuitTint.ReferenceLuminance
HIGHLIGHT_PERCENTILE = 97      # the robe's brightest 3% reach the full-value hue (no white clipping)
HIGHLIGHT_LEVEL = 0.85         # largest linear channel of that percentile; brighter texels clip to 1 keeping the hue


def srgb_to_linear(c):
    c = np.asarray(c, dtype=np.float64)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def linear_to_srgb(c):
    c = np.clip(np.asarray(c, dtype=np.float64), 0.0, 1.0)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def recolor(luminance, suit_linear):
    """SuitTint.Recolor: luminance is an array, suit_linear a linear RGB triple. Returns linear RGB (..., 3)."""
    ratio = luminance / REFERENCE_LUMINANCE
    rgb = np.asarray(suit_linear, dtype=np.float64)[None, :] * ratio[..., None]
    peak = rgb.max(axis=-1, keepdims=True)
    return rgb / np.maximum(1.0, peak)


def self_test():
    """Checks the port against the values SuitTintTests asserts."""
    blue = srgb_to_linear(np.array(PALETTE['Blue']) / 255.0)
    out = recolor(np.array([REFERENCE_LUMINANCE]), blue)[0]
    assert np.allclose(out, blue, atol=1e-4), 'reference luminance must return the match colour'
    red = srgb_to_linear(np.array(PALETTE['Red']) / 255.0)
    out = recolor(np.array([REFERENCE_LUMINANCE * 0.5]), red)[0]
    assert np.allclose(out, red * 0.5, atol=1e-4), 'a darker texel scales the colour down'
    yellow = srgb_to_linear(np.array(PALETTE['Yellow']) / 255.0)
    out = recolor(np.array([0.5]), yellow)[0]
    assert out.max() <= 1.0 + 1e-6 and out[2] < 0.3, 'a yellow highlight stays yellow'


# ---- Segmentation -------------------------------------------------------------------------------------------------
def work_canvas(src, box, margin=8):
    """The part of the painting the box covers (black where it falls outside), at native resolution."""
    x0, y0 = int(np.floor(box[0])) - margin, int(np.floor(box[1])) - margin
    x1, y1 = int(np.ceil(box[2])) + margin, int(np.ceil(box[3])) + margin
    canvas = Image.new('RGB', (x1 - x0, y1 - y0))
    canvas.paste(src, (-x0, -y0))
    return canvas, (x0, y0)


def polygon_mask(shape, polygons, origin):
    img = Image.new('L', (shape[1], shape[0]), 0)
    draw = ImageDraw.Draw(img)
    for poly in polygons:
        draw.polygon([(x - origin[0], y - origin[1]) for x, y in poly], fill=255)
    return np.array(img) > 0


def foreground(rgb):
    """Everything that is not the near-black background reachable from the border."""
    dark = rgb.max(axis=2) < 30
    labels, _ = ndimage.label(dark)
    border = np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1]]))
    background = np.isin(labels, border[border > 0])
    fg = ~background
    fg = ndimage.binary_opening(fg, iterations=1)
    return ndimage.binary_fill_holes(fg)


def remove_small(mask, min_area):
    labels, n = ndimage.label(mask)
    if n == 0:
        return mask
    areas = ndimage.sum(mask, labels, index=np.arange(1, n + 1))
    keep = np.zeros(n + 1, bool)
    keep[1:] = areas >= min_area
    return keep[labels]


def segment_robe(rgb, fg, excl, hard):
    """Cloth = foreground minus the exclusion shapes, with the boundary decided by a marker watershed."""
    gray = rgb.astype(np.float64) @ np.array([0.299, 0.587, 0.114])
    smooth = ndimage.gaussian_filter(gray, 1.0)
    grad = np.hypot(ndimage.sobel(smooth, 0), ndimage.sobel(smooth, 1))
    grad = np.clip(grad / grad.max() * 255 * 3, 0, 255).astype(np.uint8)

    sure_not = ndimage.binary_erosion(excl, iterations=6) | ndimage.binary_erosion(hard, iterations=2) | ~fg
    near_excl = ndimage.binary_dilation(excl, iterations=10) | ndimage.binary_dilation(hard, iterations=3)
    sure_robe = ndimage.binary_erosion(fg & ~near_excl, iterations=3)
    markers = np.zeros(gray.shape, np.int32)
    markers[sure_not] = 2
    markers[sure_robe] = 1
    labels = ndimage.watershed_ift(grad, markers)
    robe = (labels == 1) & fg
    robe = ndimage.binary_closing(robe, iterations=2)
    robe = ndimage.binary_opening(robe, iterations=1)
    robe = remove_small(robe, 600)
    # Holes: only small ones (a stray strand of hair over cloth); the beard never becomes an enclosed hole.
    holes = ndimage.binary_fill_holes(robe) & ~robe
    small = remove_small(holes, 1) & ~remove_small(holes, 900)
    robe |= small
    smooth_mask = ndimage.gaussian_filter(robe.astype(np.float64), 1.2)
    return smooth_mask > 0.5


# ---- Resampling and layers ----------------------------------------------------------------------------------------
def resample(arr, origin, box, k=1):
    """Resamples a float (H, W) array of the work canvas into the OUT_W x OUT_H texture.

    The canvas may be k times denser than the reference painting (origin and box stay in reference pixels)."""
    bx = tuple(k * v for v in (box[0] - origin[0], box[1] - origin[1], box[2] - origin[0], box[3] - origin[1]))
    img = Image.fromarray(arr.astype(np.float32), mode='F')
    out = img.resize((OUT_W, OUT_H), Image.LANCZOS, box=bx)
    return np.array(out, dtype=np.float64)


def fill_colours(rgb, fg):
    """Pushes the foreground colours outwards so resampling never blends in the black background."""
    _, idx = ndimage.distance_transform_edt(~fg, return_indices=True)
    return rgb[idx[0], idx[1]]


def circle_clip():
    """Alpha of the circle clip: above the hole centre everything stays, below it only the hole."""
    ys, xs = np.mgrid[0:OUT_H, 0:OUT_W].astype(np.float64) + 0.5
    dist = np.hypot(xs - HOLE_CENTER[0], ys - HOLE_CENTER[1])
    inside = np.clip(HOLE_RADIUS - dist + 0.5, 0.0, 1.0)
    return np.where(ys < HOLE_CENTER[1], 1.0, inside)


def build_pose(src, src_ref, k, pose, cfg, debug_dir):
    """src is the painting as given (k times the reference 1008x1200); src_ref is it at the reference size.

    The segmentation runs at the reference size (the polygons and morphology are tuned for it, and it is already finer
    than the 430x508 texture); the colours come from the full-resolution painting."""
    box = cfg['box']
    canvas, origin = work_canvas(src_ref, box)
    rgb = np.array(canvas)
    fg = foreground(rgb) & ~polygon_mask(rgb.shape[:2], cfg['remove'], origin)
    excl = polygon_mask(fg.shape, cfg['exclude'], origin)
    hard = polygon_mask(fg.shape, cfg['hard'], origin)
    robe = segment_robe(rgb, fg, excl, hard)
    if debug_dir:
        overlay = rgb.copy()
        tint = np.array([40, 110, 255], np.float64)
        overlay[robe] = (0.45 * rgb[robe] + 0.55 * tint).astype(np.uint8)
        overlay[robe ^ ndimage.binary_erosion(robe)] = (255, 0, 255)
        Image.fromarray(overlay).save(os.path.join(debug_dir, f'{pose}_mask_overlay.png'))

    fg_core = ndimage.binary_erosion(fg, iterations=1)
    if k == 1:
        rgb_full, fg_full = rgb, fg
    else:
        full = Image.new('RGB', (canvas.width * k, canvas.height * k))
        full.paste(src, (-origin[0] * k, -origin[1] * k))
        rgb_full = np.array(full)
        fg_img = Image.fromarray(fg.astype(np.float32), mode='F').resize(full.size, Image.BILINEAR)
        fg_full = np.array(fg_img) > 0.5
    colours = fill_colours(rgb_full, fg_full).astype(np.float64)
    channels = [resample(colours[..., i], origin, box, k) for i in range(3)]
    texture_rgb = np.clip(np.stack(channels, axis=-1), 0, 255)
    fg_alpha = np.clip(resample(fg_core.astype(np.float64), origin, box), 0, 1)
    robe_alpha = np.clip(resample(robe.astype(np.float64), origin, box), 0, 1) * fg_alpha
    clip = circle_clip()

    # Base: robe removed. The robe core (eroded ~1.5 texture px) is fully transparent; a thin darkened rim of the base
    # stays under the robe edge so no seam or hole shows and no white cloth bleeds through the partly transparent edge.
    core = ndimage.binary_erosion(robe_alpha > 0.5, iterations=3)
    core_soft = np.clip(ndimage.gaussian_filter(core.astype(np.float64), 0.8), 0, 1)
    base_alpha = fg_alpha * (1.0 - core_soft) * clip
    under_robe = np.clip(ndimage.gaussian_filter((robe_alpha > 0.02).astype(np.float64), 1.0) * 1.5, 0, 1)
    base_rgb = texture_rgb * (1.0 - 0.6 * under_robe[..., None])

    robe_final_alpha = robe_alpha * clip
    return base_rgb, base_alpha, texture_rgb, robe_final_alpha


def save_rgba(path, rgb, alpha):
    arr = np.dstack([np.clip(rgb, 0, 255), np.clip(alpha, 0, 1) * 255.0])
    Image.fromarray(np.round(arr).astype(np.uint8), 'RGBA').save(path, optimize=True)


def bake_colour(texture_rgb, robe_alpha, suit_srgb):
    lin = srgb_to_linear(texture_rgb / 255.0)
    lum = lin @ np.array([0.2126, 0.7152, 0.0722])
    suit = srgb_to_linear(np.array(suit_srgb) / 255.0)
    # One robe-wide scale per colour: the highlight percentile lands where the largest suit channel reaches
    # HIGHLIGHT_LEVEL, so the brightest cloth is a near full-value hue and the shading below it is kept (the 3D suit
    # has no such range problem because its texture is dark; this cloth is near white).
    robe_lum = lum[robe_alpha > 0.5]
    hi = np.percentile(robe_lum, HIGHLIGHT_PERCENTILE)
    k = (HIGHLIGHT_LEVEL * REFERENCE_LUMINANCE / suit.max()) / hi
    return np.round(linear_to_srgb(recolor(lum * k, suit)) * 255.0)


def main(argv):
    args = [a for a in argv[1:] if not a.startswith('--')]
    debug_dir = None
    if '--debug' in argv:
        debug_dir = argv[argv.index('--debug') + 1]
        args = [a for a in args if a != debug_dir]
        os.makedirs(debug_dir, exist_ok=True)
    if not args:
        print(__doc__)
        return 1
    here = os.path.dirname(os.path.abspath(__file__))
    out_dir = args[1] if len(args) > 1 else os.path.join(here, '..', '..', 'game', 'Assets', '_Project', 'UI', 'Textures', 'Hud')
    self_test()
    os.makedirs(out_dir, exist_ok=True)
    src = Image.open(args[0]).convert('RGB')
    k = round(src.width / REFERENCE_SIZE[0])
    if k < 1 or src.size != (REFERENCE_SIZE[0] * k, REFERENCE_SIZE[1] * k):
        raise SystemExit(f'the painting must be {REFERENCE_SIZE[0]}x{REFERENCE_SIZE[1]} or an integer multiple, got {src.size}')
    src_ref = src if k == 1 else src.resize(REFERENCE_SIZE, Image.LANCZOS)
    for pose, cfg in POSES.items():
        base_rgb, base_alpha, texture_rgb, robe_alpha = build_pose(src, src_ref, k, pose, cfg, debug_dir)
        save_rgba(os.path.join(out_dir, f'T_Hud_Portrait_{pose}_Base.png'), base_rgb, base_alpha)
        for name, suit in PALETTE.items():
            rgb = bake_colour(texture_rgb, robe_alpha, suit)
            save_rgba(os.path.join(out_dir, f'T_Hud_Portrait_{pose}_Robe_{name}.png'), rgb, robe_alpha)
        print('built', pose)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
