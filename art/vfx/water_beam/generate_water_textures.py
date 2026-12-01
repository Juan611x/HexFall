"""Generates the low-res water textures used by the Water spell beam and its end splash.

T_WaterStreaks: 64x64, tileable in both axes. Thin, slightly wavy streaks that run along V (the beam axis), white RGB
with the shape in alpha, a few bright highlight streaks over a mostly transparent background.
T_WaterDrops: 64x16, a flipbook of four 16x16 frames (round drop, elongated drop, small cluster, splash fleck),
white RGB with the shape in alpha and a brighter rim pixel. Deterministic (fixed seed).

Run headless from the repository root:

    blender -b --factory-startup --python art/vfx/water_beam/generate_water_textures.py -- \
        game/Assets/_Project/VFX/WaterBeam/Textures

Output:
    <out dir>/T_WaterStreaks.png  (64x64 RGBA)
    <out dir>/T_WaterDrops.png    (64x16 RGBA, 4 frames of 16 px)
"""

import os
import sys

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
SEED = 7
STREAK_SIZE = 64
DROP_CELL = 16


def resolve(p):
    return p if os.path.isabs(p) else os.path.join(ROOT, p)


def save(path, rgba):
    """rgba is (h, w, 4) float with row 0 at the top; Blender wants rows from the bottom."""
    h, w, _ = rgba.shape
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(np.ascontiguousarray(rgba[::-1]).ravel().astype(np.float32))
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()


def streaks(rng):
    n = STREAK_SIZE
    y = np.arange(n, dtype=np.float32)[:, None]  # along the beam (V)
    x = np.arange(n, dtype=np.float32)[None, :]  # around (U)
    alpha = np.zeros((n, n), dtype=np.float32)
    # Evenly spread columns with a little jitter; integer wave counts keep the wobble tileable along V.
    count = 11
    for i in range(count):
        cx = (i + rng.uniform(0.15, 0.85)) * n / count
        width = rng.choice([0.55, 0.8, 1.1, 1.6])
        strength = rng.uniform(0.35, 0.8)
        waves = int(rng.integers(1, 4))
        amp = rng.uniform(0.4, 1.4)
        phase = rng.uniform(0, 2 * np.pi)
        # Brightness also breathes along the streak so it reads as flowing, not as a rod.
        bwaves = int(rng.integers(1, 3))
        bphase = rng.uniform(0, 2 * np.pi)
        centre = cx + amp * np.sin(2 * np.pi * waves * y / n + phase)
        d = np.abs(((x - centre + n / 2) % n) - n / 2)  # wrapped distance in U
        line = np.clip(1.0 - d / width, 0.0, 1.0)
        breathe = 0.55 + 0.45 * np.sin(2 * np.pi * bwaves * y / n + bphase)
        alpha = np.maximum(alpha, line * strength * breathe)
    # A few bright highlight streaks.
    for _ in range(3):
        cx = rng.uniform(0, n)
        waves = int(rng.integers(1, 3))
        phase = rng.uniform(0, 2 * np.pi)
        centre = cx + 0.8 * np.sin(2 * np.pi * waves * y / n + phase)
        d = np.abs(((x - centre + n / 2) % n) - n / 2)
        gate = np.clip(np.sin(2 * np.pi * (y / n * 2 + rng.uniform(0, 1))) * 2.0, 0.0, 1.0)
        alpha = np.maximum(alpha, np.clip(1.0 - d / 0.7, 0.0, 1.0) * gate)
    alpha = alpha * 0.9 + rng.uniform(0.0, 0.08, (n, n)).astype(np.float32) * (alpha < 0.05)
    rgba = np.ones((n, n, 4), dtype=np.float32)
    rgba[..., 3] = np.clip(alpha, 0.0, 1.0)
    return rgba


def drops():
    c = DROP_CELL
    sheet = np.ones((c, c * 4, 4), dtype=np.float32)
    sheet[..., 3] = 0.0
    yy, xx = np.mgrid[0:c, 0:c].astype(np.float32)

    def blob(cx, cy, rx, ry, a=1.0):
        d = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
        body = np.clip(1.15 - d, 0.0, 1.0)
        body = np.where(body > 0.0, np.maximum(body, 0.55), 0.0) * a
        rim = ((d > 0.55) & (d <= 1.15)).astype(np.float32)
        return np.clip(body + rim * 0.45 * a, 0.0, 1.0)

    frames = []
    frames.append(blob(7.5, 7.5, 4.6, 4.6))                                   # round drop
    frames.append(np.maximum(blob(7.5, 7.5, 2.6, 6.2), 0.0))                  # elongated drop
    cluster = np.zeros((c, c), dtype=np.float32)
    for cx, cy, r in [(5.0, 5.5, 2.8), (10.5, 6.5, 2.2), (7.5, 11.0, 2.0), (11.5, 11.5, 1.2)]:
        cluster = np.maximum(cluster, blob(cx, cy, r, r))
    frames.append(cluster)                                                     # small cluster
    fleck = np.maximum(blob(7.5, 7.5, 1.6, 1.6), blob(3.0, 4.0, 1.0, 1.0) * 0.8)
    fleck = np.maximum(fleck, blob(12.0, 10.5, 1.2, 1.2) * 0.8)
    fleck = np.maximum(fleck, blob(11.5, 3.5, 0.9, 0.9) * 0.7)
    frames.append(fleck)                                                       # splash fleck
    for i, f in enumerate(frames):
        sheet[:, i * c:(i + 1) * c, 3] = f
    return sheet


argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if len(argv) != 1:
    sys.exit("usage: ... -- <output dir>")
out_dir = resolve(argv[0])
os.makedirs(out_dir, exist_ok=True)

rng = np.random.default_rng(SEED)
for name, rgba in (("T_WaterStreaks.png", streaks(rng)), ("T_WaterDrops.png", drops())):
    path = os.path.join(out_dir, name)
    save(path, rgba)
    a = rgba[..., 3]
    print(f"{name}: {rgba.shape[1]}x{rgba.shape[0]} alpha min={a.min():.2f} mean={a.mean():.2f} max={a.max():.2f} "
          f"transparent(<0.15)={(a < 0.15).mean():.0%}")
