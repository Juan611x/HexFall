"""Builds the two rope-tied woodpiles of the tutorial climb obstacles.

    SM_Woodpile_Block: 3.0 x 1.5 x 2.0 m, the climb-up block.
    SM_Woodpile_Wall:  3.0 x 1.5 x 0.4 m, the climb-over wall.

    blender -b --factory-startup --python art/obstacles/build_woodpiles.py
"""

import math
import os
import random
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

ROPE_RADIUS = 0.0175


def hex_rows(width, height, columns, rows, radius_ratio=0.97):
    """Hex-packed layout: even rows hold `columns` logs, odd rows `columns - 1` nestled between them."""
    pitch = (width - 0.0) / (columns - 1 + radius_ratio)
    radius = pitch * radius_ratio / 2
    start = -width / 2 + radius
    row_z, row_y = [], []
    step = (height - 2 * radius - 0.02) / (rows - 1)
    for r in range(rows):
        if r % 2 == 0:
            row_z.append([start + i * pitch for i in range(columns)])
        else:
            row_z.append([start + (i + 0.5) * pitch for i in range(columns - 1)])
        row_y.append(radius + 0.012 + r * step)
    return row_z, row_y, radius


def bands(bm, xs, height, half_z, corner):
    for x in xs:
        pts = kit.rounded_rect_yz(x, ROPE_RADIUS, height - ROPE_RADIUS, -half_z + ROPE_RADIUS, half_z - ROPE_RADIUS, corner)
        kit.add_rope_loop(bm, pts, ROPE_RADIUS)


def build_block():
    box = (3.0, 1.5, 2.0)
    rng = random.Random(1303)
    bm = kit.new_bmesh()
    row_z, row_y, radius = hex_rows(box[2], box[1], 8, 7)
    kit.add_pile(bm, rng, row_z, row_y, radius, box[0] / 2, 0.06, box[1])
    bands(bm, (-1.0, 0.0, 1.0), box[1], box[2] / 2, 0.12)
    kit.add_knot(bm, (0.0, box[1] - 0.036, 0.35), 0.032, rng)
    kit.finish("SM_Woodpile_Block", bm, box, tolerance=0.005)


def build_wall():
    box = (3.0, 1.5, 0.4)
    rng = random.Random(1304)
    bm = kit.new_bmesh()
    radius = 0.095
    rows = 9
    step = (box[1] - 2 * radius - 0.02) / (rows - 1)
    row_z = [[-0.09, 0.09] if r % 2 == 0 else [0.0] for r in range(rows)]
    row_y = [radius + 0.012 + r * step for r in range(rows)]
    # Logs stop short of the stakes at both ends.
    kit.add_pile(bm, rng, row_z, row_y, radius, 1.42, 0.04, box[1])
    for sign in (-1, 1):
        height = rng.uniform(1.38, 1.45)
        kit.add_log(bm, (sign * 1.455, 0.0, 0.0), (sign * 1.455, height, 0.0), 0.04, rng, sides=6)
    bands(bm, (-0.9, 0.0, 0.9), box[1], box[2] / 2, 0.06)
    kit.add_knot(bm, (0.9, box[1] - 0.034, 0.0), 0.03, rng)
    kit.finish("SM_Woodpile_Wall", bm, box, tolerance=0.01)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    build_block()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    build_wall()


main()
