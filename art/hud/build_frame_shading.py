"""Bakes the shading layers of the two HUD ring frames from the frames' own alpha.

For the portrait ring and the spell indicator ring it writes three textures each into
game/Assets/_Project/UI/Textures/Hud/ (or the folder given as the first argument):

  T_Hud_<Ring>Shadow.png       soft drop shadow, padded beyond the frame so the blur is not clipped
  T_Hud_<Ring>InnerShadow.png  dark ring fading inward from the hole edge, heavier on the upper-left
  T_Hud_<Ring>Highlight.png    warm specular arc on the upper-left of the metal rim, masked to the metal

Light comes from the upper left. Only alpha varies: every texel of a layer shares one colour so mipmaps never
bleed a wrong colour. Needs Pillow, numpy and scipy; the output is deterministic.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[2]
HUD = ROOT / "game/Assets/_Project/UI/Textures/Hud"

SHADOW_PAD = 20            # source px added on every side of a shadow texture
SHADOW_COLOR = (6, 3, 14)
INNER_COLOR = (4, 2, 10)
LIGHT_COLOR = (255, 238, 200)
LIGHT_DIR = np.array([-1.0, -1.0]) / np.sqrt(2.0)   # towards the light, in image axes (x right, y down)


def load(name):
    return np.array(Image.open(HUD / name).convert("RGBA")).astype(np.float64)


def save(path, color, alpha):
    h, w = alpha.shape
    out = np.zeros((h, w, 4), np.uint8)
    out[..., :3] = color
    out[..., 3] = np.clip(np.rint(alpha * 255.0), 0, 255).astype(np.uint8)
    Image.fromarray(out, "RGBA").save(path)


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def drop_shadow(silhouette, sigma, dy):
    """Blur the filled silhouette, shifted down by dy source px, on a canvas padded by SHADOW_PAD."""
    p = SHADOW_PAD
    canvas = np.pad(silhouette, p)
    canvas = ndimage.shift(canvas, (dy, 0), order=1, mode="constant")
    return np.clip(ndimage.gaussian_filter(canvas, sigma) * 1.15, 0.0, 1.0)


def inner_shadow(hole, depth):
    """Alpha inside the hole: fades from the edge inward over `depth` px, stronger on the light side."""
    h, w = hole.shape
    d = ndimage.distance_transform_edt(hole)               # distance to the metal
    ys, xs = np.nonzero(hole)
    cx, cy = xs.mean(), ys.mean()
    yy, xx = np.mgrid[0:h, 0:w]
    nx, ny = (xx + 0.5 - cx), (yy + 0.5 - cy)
    r = np.hypot(nx, ny) + 1e-6
    facing = (nx * LIGHT_DIR[0] + ny * LIGHT_DIR[1]) / r  # 1 at the upper-left edge
    strength = 0.55 + 0.45 * np.clip(facing, -1.0, 1.0) * 0.5 + 0.2 * np.clip(facing, 0.0, 1.0)
    falloff = np.clip(1.0 - d / depth, 0.0, 1.0) ** 2
    edge = smoothstep(0.0, 1.5, d)                          # soft contact with the metal, no hard seam
    return np.clip(1.1 * strength * falloff * edge, 0.0, 0.9) * hole


def highlight(metal, silhouette, lum, rim_px):
    """Specular arc: upper-left angular lobe, hugging the outer rim, modulated by the metal's own luminance."""
    h, w = metal.shape
    ys, xs = np.nonzero(silhouette)
    cx, cy = xs.mean(), ys.mean()
    yy, xx = np.mgrid[0:h, 0:w]
    nx, ny = (xx + 0.5 - cx), (yy + 0.5 - cy)
    r = np.hypot(nx, ny) + 1e-6
    cos = (nx * LIGHT_DIR[0] + ny * LIGHT_DIR[1]) / r
    lobe = smoothstep(0.1, 0.9, cos) ** 1.2
    d_out = ndimage.distance_transform_edt(silhouette)       # distance to the outer edge
    band = np.exp(-((d_out - rim_px) / (rim_px * 1.5)) ** 2)  # peak a little inside the outer edge
    lumw = 0.45 + 0.55 * np.clip((lum - 0.25) / 0.6, 0.0, 1.0)
    return np.clip(0.85 * lobe * band * lumw, 0.0, 1.0) * ndimage.gaussian_filter(metal.astype(float), 0.7)


def spell_disc(rgba):
    """The dark navy disc inside the gold ring: centre and radius from the ring's inner gold edge."""
    h, w = rgba.shape[:2]
    cx, cy = w / 2.0, h / 2.0
    lum = rgba[..., :3].mean(axis=2)
    pts = []
    for a in np.linspace(0, 2 * np.pi, 360, endpoint=False):
        for r in np.arange(40, 95, 0.25):
            x, y = cx + r * np.cos(a), cy + r * np.sin(a)
            if lum[int(y), int(x)] > 45:       # first gold texel walking outward
                pts.append((x, y, r))
                break
    pts = np.array(pts)
    # Least-squares circle through the edge points.
    A = np.c_[2 * pts[:, 0], 2 * pts[:, 1], np.ones(len(pts))]
    b = pts[:, 0] ** 2 + pts[:, 1] ** 2
    sol = np.linalg.lstsq(A, b, rcond=None)[0]
    ox, oy = sol[0], sol[1]
    return ox, oy, np.sqrt(sol[2] + ox * ox + oy * oy)


def disc_mask(shape, cx, cy, radius):
    yy, xx = np.mgrid[0:shape[0], 0:shape[1]]
    return np.clip(radius - np.hypot(xx + 0.5 - cx, yy + 0.5 - cy) + 0.5, 0.0, 1.0)


def build_portrait():
    f = load("T_Hud_PortraitFrame.png")
    alpha = f[..., 3] / 255.0
    solid = alpha >= 0.8
    filled = ndimage.binary_fill_holes(solid)
    hole_mask = filled & ~solid
    labels, _ = ndimage.label(hole_mask)
    hole = labels == labels[labels.shape[0] // 2, labels.shape[1] // 2]   # the hole, not stray pixels
    hole = ndimage.binary_dilation(hole, iterations=1)                    # tuck 1 px under the metal
    lum = f[..., :3].mean(axis=2) / 255.0
    save(HUD / "T_Hud_PortraitShadow.png", SHADOW_COLOR, drop_shadow(filled.astype(float), 4.0, 4.5))
    save(HUD / "T_Hud_PortraitInnerShadow.png", INNER_COLOR, inner_shadow(hole, 76 * 0.16))
    save(HUD / "T_Hud_PortraitHighlight.png", LIGHT_COLOR, highlight(solid & ~hole, filled, lum, 6.0))


def build_spell():
    f = load("T_Hud_SpellFrame.png")
    alpha = f[..., 3] / 255.0
    cx, cy, radius = spell_disc(f)
    radius -= 1.5                                    # keep the shadow off the gold edge
    print("spell disc centre (%.1f, %.1f) radius %.1f" % (cx, cy, radius))
    solid = alpha >= 0.8
    disc = disc_mask(alpha.shape, cx, cy, radius)
    hole = disc > 0.5
    lum = f[..., :3].mean(axis=2) / 255.0
    inner = inner_shadow(hole, radius * 0.16) * disc          # strictly inside the disc: the frame is drawn below
    save(HUD / "T_Hud_SpellShadow.png", SHADOW_COLOR, drop_shadow(solid.astype(float), 4.0, 5.5))
    save(HUD / "T_Hud_SpellInnerShadow.png", INNER_COLOR, inner)
    save(HUD / "T_Hud_SpellHighlight.png", LIGHT_COLOR, highlight(solid & ~hole, solid, lum, 6.0))


if __name__ == "__main__":
    if len(sys.argv) > 1:
        HUD = Path(sys.argv[1])
    build_portrait()
    build_spell()
