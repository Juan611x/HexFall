"""Builds SM_LogWall: the stacked log wall that closes the tutorial wall walk (3.0 x 2.6 x 0.5 m).

Run headless from the repository root:

    blender -b --factory-startup --python art/obstacles/build_log_wall.py
"""

import os
import random
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

BOX = (3.0, 2.6, 0.5)
ROWS = 7
LOG_RADIUS = 0.2
POST_RADIUS = 0.06
POST_X = 1.2


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rng = random.Random(1301)
    bm = kit.new_bmesh()

    # Seven horizontal logs; each row sits a little into the one below (log cabin wall).
    step = (BOX[1] - 2 * LOG_RADIUS - 0.03) / (ROWS - 1)
    row_y = [LOG_RADIUS + i * step for i in range(ROWS)]
    row_z = [[rng.uniform(-0.02, 0.02)] for _ in range(ROWS)]
    kit.add_pile(bm, rng, row_z, row_y, LOG_RADIUS, BOX[0] / 2, 0.1, BOX[1])

    # Thin vertical posts pinned to both faces near each end hold the stack.
    for x in (-POST_X, POST_X):
        for face in (-1, 1):
            z = face * (BOX[2] / 2 - POST_RADIUS)
            height = rng.uniform(2.38, 2.5)
            kit.add_log(bm, (x + rng.uniform(-0.02, 0.02), 0.0, z), (x, height, z), POST_RADIUS * rng.uniform(0.9, 1.0), rng, sides=10)

    kit.finish("SM_LogWall", bm, BOX)


main()
