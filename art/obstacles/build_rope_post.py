"""Builds SM_RopePost: a thick upright log with two lashed rope bands, used to cover wall joints.

    0.75 x 2.9 x 0.75 m box (rope included), origin at the bottom centre.

    blender -b --factory-startup --python art/obstacles/build_rope_post.py

The bands keep a margin from the top and the bottom of the log (user sketch, 2026-12-17); each band is
a few separate, slightly tilted rope turns that hug the 8-sided log faces.
"""

import math
import os
import random
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

HEIGHT = 2.9
RADIUS = 0.32
ROPE_RADIUS = 0.024
TURNS = 5
PITCH = 0.052
TILT = 0.006                  # vertical wobble of each turn, so the lashing reads hand-tied
BAND_MARGINS = (0.24, 0.30)   # (bottom, top) gap between the log ends and the bands
SAMPLES = 32
SEED = 1717


def face_distance(angle, first_vertex_angle):
    """Distance from the log axis to the 8-sided bark surface in a horizontal direction."""
    sector = 2 * math.pi / kit.SIDES
    local = (angle - first_vertex_angle) % sector - sector / 2
    return RADIUS * math.cos(sector / 2) / math.cos(local)


def add_band(bm, rng, y_start, first_vertex_angle):
    for turn in range(TURNS):
        y = y_start + ROPE_RADIUS + turn * PITCH
        phase = rng.uniform(0, 2 * math.pi)
        points = []
        for i in range(SAMPLES):
            a = 2 * math.pi * i / SAMPLES
            d = face_distance(a, first_vertex_angle) + ROPE_RADIUS * 0.8
            bx, by = d * math.cos(a), d * math.sin(a)
            points.append((-bx, y + TILT * math.sin(a + phase), -by))   # Blender (x, y) -> Unity (-x, -z)
        kit.add_rope_loop(bm, points, ROPE_RADIUS, plane_normal=(0, 1, 0))


def build():
    rng = random.Random(SEED)
    roll = random.Random(SEED).uniform(0, 2 * math.pi)   # add_log draws its roll first from the same seed
    # A vertical log puts vertex t at Blender (-r sin t, r cos t): angle t + 90 degrees.
    first_vertex_angle = roll + math.pi / 2
    bm = kit.new_bmesh()
    kit.add_log(bm, (0.0, 0.0, 0.0), (0.0, HEIGHT, 0.0), RADIUS, rng)
    band_height = 2 * ROPE_RADIUS + (TURNS - 1) * PITCH
    add_band(bm, rng, BAND_MARGINS[0], first_vertex_angle)
    add_band(bm, rng, HEIGHT - BAND_MARGINS[1] - band_height, first_vertex_angle)
    box = (2 * (RADIUS + 2 * ROPE_RADIUS) + 0.02, HEIGHT, 2 * (RADIUS + 2 * ROPE_RADIUS) + 0.02)
    kit.finish("SM_RopePost", bm, box, tolerance=0.005)


bpy.ops.wm.read_factory_settings(use_empty=True)
build()
