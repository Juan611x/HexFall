"""Generates the low-res surface-mark textures left by spell impacts.

T_BurnMark:   64x64. Charred blotch: near-black soot in RGB, a ragged noisy edge in alpha.
T_BurnEmbers: 64x64. White RGB, alpha = ember speckles scattered along the inner edge of the burn (drawn additive,
              tinted orange, over T_BurnMark).
T_DentMark:   64x64. Grey shading of a small crater (lit rim on the upper left, shadow on the lower right) with
              scratch lines dragged out to one side; alpha fades out at the edge.
T_MagicCrack: 64x64. White RGB, alpha = a branching crack with a soft glow halo (drawn additive, tinted with the
              spell colour).

Deterministic (fixed seed). Run headless from the repository root:

    blender -b --factory-startup --python art/vfx/impacts/generate_impact_marks.py -- \
        game/Assets/_Project/VFX/Impacts/Textures
"""

import math
import os
import sys

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
SEED = 13
N = 64


def resolve(p):
    return p if os.path.isabs(p) else os.path.join(ROOT, p)


def save(path, rgba):
    """rgba is (h, w, 4) float with row 0 at the top; Blender wants rows from the bottom."""
    h, w, _ = rgba.shape
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(np.ascontiguousarray(np.clip(rgba, 0, 1)[::-1]).ravel().astype(np.float32))
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()


def blur(a, passes=1):
    """Cheap 3x3 box blur, clamped at the borders."""
    for _ in range(passes):
        p = np.pad(a, 1, mode="edge")
        a = sum(p[1 + dy:1 + dy + a.shape[0], 1 + dx:1 + dx + a.shape[1]] for dy in (-1, 0, 1) for dx in (-1, 0, 1)) / 9.0
    return a


def value_noise(rng, cells):
    """Smooth noise in 0..1: a random grid upsampled bilinearly to N x N."""
    grid = rng.random((cells + 1, cells + 1))
    t = np.linspace(0, cells, N, endpoint=False)
    i = t.astype(int)
    f = t - i
    f = f * f * (3 - 2 * f)
    a = grid[i][:, i]
    b = grid[i][:, i + 1]
    c = grid[i + 1][:, i]
    d = grid[i + 1][:, i + 1]
    fx = f[None, :]
    fy = f[:, None]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def radius():
    c = (N - 1) / 2.0
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    return np.hypot(x - c, y - c) / (N / 2.0), x - c, y - c


def burn(rng):
    r, _, _ = radius()
    noise = 0.6 * value_noise(rng, 6) + 0.4 * value_noise(rng, 12)
    # Ragged edge: the radius the blotch reaches varies with the noise.
    edge = 0.55 + 0.35 * noise
    shape = np.clip((edge - r) / 0.18, 0, 1)
    soot = 0.05 + 0.10 * value_noise(rng, 16) * (r / edge).clip(0, 1)
    rgb = np.stack([soot * 1.15, soot * 0.95, soot * 0.8], axis=-1)
    alpha = (shape ** 0.8) * 0.92
    burn_rgba = np.concatenate([rgb, alpha[..., None]], axis=-1)

    # Embers: sparse bright pixels in a band just inside the edge, where the burn is still hot.
    band = np.clip(1 - np.abs((edge - 0.12) - r) / 0.12, 0, 1)
    sparks = (rng.random((N, N)) > 0.8).astype(np.float32) * band
    glow = np.clip(sparks + 0.5 * blur(sparks, 1), 0, 1)
    embers = np.concatenate([np.ones((N, N, 3)), glow[..., None]], axis=-1)
    return burn_rgba, embers


def dent(rng):
    r, dx, dy = radius()
    rim = 0.42
    # Crater depth profile: a bowl inside the rim, nothing outside.
    bowl = np.clip(1 - r / rim, 0, 1)
    # Fake light from the upper left. The bowl is concave, so the wall facing the light is the far (lower right) one
    # and the upper left wall falls in shadow; the opposite would read as a bump.
    lx, ly = 0.7, 0.7
    slope = (dx * lx + dy * ly) / (N / 2.0)
    shade = 0.45 - 0.35 * bowl + 0.9 * slope * (r < rim) * (1 - bowl)
    shade += 0.08 * (value_noise(rng, 16) - 0.5)
    alpha = np.clip((rim + 0.08 - r) / 0.12, 0, 1) * 0.9

    # Scratches dragged out from the crater toward +x, fanning slightly.
    scratch = np.zeros((N, N), dtype=np.float32)
    c = (N - 1) / 2.0
    for _ in range(7):
        ang = rng.uniform(-0.35, 0.35)
        start = rng.uniform(0.2, 0.4) * N / 2
        length = rng.uniform(0.45, 0.95) * N / 2
        off = rng.uniform(-0.25, 0.25) * N / 2
        steps = int(length * 2)
        for s in range(steps):
            t = start + s * 0.5
            px = c + t * math.cos(ang)
            py = c + off * (1 - s / steps) + t * math.sin(ang)
            ix, iy = int(round(px)), int(round(py))
            if 0 <= ix < N and 0 <= iy < N:
                scratch[iy, ix] = max(scratch[iy, ix], 1 - s / steps * 0.6)
    shade = np.where(scratch > 0, np.minimum(shade, 0.12), shade)
    alpha = np.maximum(alpha, scratch * 0.85)
    g = np.clip(shade, 0, 1)
    rgb = np.stack([g * 1.05, g, g * 0.92], axis=-1)
    return np.concatenate([rgb, alpha[..., None]], axis=-1)


def crack(rng):
    lines = np.zeros((N, N), dtype=np.float32)
    c = (N - 1) / 2.0

    def walk(x, y, ang, length, depth):
        for s in range(int(length)):
            ang += rng.uniform(-0.45, 0.45)
            x += math.cos(ang)
            y += math.sin(ang)
            ix, iy = int(round(x)), int(round(y))
            if not (1 <= ix < N - 1 and 1 <= iy < N - 1):
                return
            lines[iy, ix] = 1.0
            if depth < 2 and rng.random() < 0.06:
                walk(x, y, ang + rng.choice([-1, 1]) * rng.uniform(0.5, 1.1), length * 0.45, depth + 1)

    branches = 5
    for i in range(branches):
        ang = (i + rng.uniform(-0.3, 0.3)) * 2 * math.pi / branches
        walk(c, c, ang, rng.uniform(18, 28), 0)
    # Bright core where the orb struck, then a soft halo around every line.
    r, _, _ = radius()
    lines = np.maximum(lines, np.clip(1 - r / 0.12, 0, 1))
    halo = blur(lines, 2)
    alpha = np.clip(lines + 1.6 * halo, 0, 1)
    return np.concatenate([np.ones((N, N, 3)), alpha[..., None]], axis=-1)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = resolve(argv[0] if argv else "game/Assets/_Project/VFX/Impacts/Textures")
    os.makedirs(out, exist_ok=True)
    rng = np.random.default_rng(SEED)
    burn_rgba, embers = burn(rng)
    save(os.path.join(out, "T_BurnMark.png"), burn_rgba)
    save(os.path.join(out, "T_BurnEmbers.png"), embers)
    save(os.path.join(out, "T_DentMark.png"), dent(rng))
    save(os.path.join(out, "T_MagicCrack.png"), crack(rng))
    print("impact marks written to", out)


main()
