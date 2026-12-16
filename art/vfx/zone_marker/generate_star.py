"""Generate the 4-point sparkle star used by the zone marker's silver star particles.

Deterministic (no randomness). White on black so it works with additive particles.

Usage: python generate_star.py [--size 128] [--out PATH]
"""
import argparse
import math
from pathlib import Path

from PIL import Image

DEFAULT_OUT = Path(__file__).resolve().parents[3] / "game/Assets/_Project/VFX/RuneCircles/Textures/T_ZoneMarker_Star.png"


def star_value(x, y, half):
    """Brightness 0..1 at offset (x, y) in pixels from the centre."""
    u, v = x / half, y / half
    r = math.hypot(u, v)
    core = math.exp(-(r / 0.10) ** 2) + 0.35 * math.exp(-(r / 0.25) ** 2)
    # Thin spikes along the axes, tapering with distance; faint diagonal ones.
    h = math.exp(-(v / 0.035) ** 2) * max(0.0, 1.0 - abs(u)) ** 2
    vt = math.exp(-(u / 0.035) ** 2) * max(0.0, 1.0 - abs(v)) ** 2
    d1 = math.exp(-(((u - v) / 1.414) / 0.03) ** 2) * max(0.0, 1.0 - r / 0.45) ** 2
    d2 = math.exp(-(((u + v) / 1.414) / 0.03) ** 2) * max(0.0, 1.0 - r / 0.45) ** 2
    value = core + h + vt + 0.25 * (d1 + d2)
    edge = max(0.0, min(1.0, (1.0 - max(abs(u), abs(v))) / 0.06))  # fully black at the border
    return min(1.0, value) * edge


def build(size):
    half = size / 2.0
    image = Image.new("RGB", (size, size))
    px = image.load()
    for j in range(size):
        for i in range(size):
            g = int(round(star_value(i + 0.5 - half, j + 0.5 - half, half) * 255))
            px[i, j] = (g, g, g)
    return image


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--size", type=int, default=128)
    parser.add_argument("--out", type=Path, default=DEFAULT_OUT)
    args = parser.parse_args()
    args.out.parent.mkdir(parents=True, exist_ok=True)
    build(args.size).save(args.out)
    print(f"wrote {args.out}")


if __name__ == "__main__":
    main()
