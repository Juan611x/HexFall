"""Builds SM_TowerSupports: four thick upright logs that prop the tutorial tower roof against the wall.

Local frame (Unity axes): origin = centre of the top of the 8 x 8 m tower shaft, where the roof soffit sits.
One log stands against the middle of each wall face, partly sunk into the masonry, from a short horizontal
log corbel driven into the wall up to the soffit; rope bands lash it near both ends (like SM_RopePost).

    blender -b --factory-startup --python art/obstacles/build_tower_supports.py
"""

import math
import os
import random
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import log_kit as kit  # noqa: E402

HALF_WALL = 4.0          # the shaft is 8 x 8 m
POST_RADIUS = 0.35
POST_SINK = 0.3          # fraction of the post radius buried in the wall, so it visibly bears on it
POST_HEIGHT = 6.0        # from the top of the corbel up to the soffit
CORBEL_RADIUS = 0.26
CORBEL_DEPTH = 0.45      # how far the corbel runs into the masonry
CORBEL_REACH = 0.12      # how far it sticks out past the outer side of the post
ROPE_RADIUS = 0.026
TURNS = 4
PITCH = 0.056
TILT = 0.006
BAND_MARGINS = (0.35, 0.4)   # (bottom, top) gap between the post ends and the bands
SAMPLES = 16          # seen from 20+ m below: a light rope keeps the four posts cheap
SEED = 2412


def face_distance(angle, first_vertex_angle):
    """Distance from the post axis to its 8-sided bark surface in a horizontal direction."""
    sector = 2 * math.pi / kit.SIDES
    local = (angle - first_vertex_angle) % sector - sector / 2
    return POST_RADIUS * math.cos(sector / 2) / math.cos(local)


def add_band(bm, rng, centre, y_start, first_vertex_angle):
    cx, cz = centre
    for turn in range(TURNS):
        y = y_start + ROPE_RADIUS + turn * PITCH
        phase = rng.uniform(0, 2 * math.pi)
        points = []
        for i in range(SAMPLES):
            a = 2 * math.pi * i / SAMPLES
            d = face_distance(a, first_vertex_angle) + ROPE_RADIUS * 0.8
            bx, by = d * math.cos(a), d * math.sin(a)
            points.append((cx - bx, y + TILT * math.sin(a + phase), cz - by))   # Blender (x, y) -> Unity (-x, -z)
        kit.add_rope_loop(bm, points, ROPE_RADIUS, sides=5, plane_normal=(0, 1, 0))


def build():
    rng = random.Random(SEED)
    bm = kit.new_bmesh()
    offset = HALF_WALL + POST_RADIUS * (1 - 2 * POST_SINK)
    bottom = -POST_HEIGHT
    band_height = 2 * ROPE_RADIUS + (TURNS - 1) * PITCH
    for nx, nz in ((1, 0), (0, 1), (-1, 0), (0, -1)):
        centre = (nx * offset, nz * offset)
        # Corbel: a short log along the face normal, under the post.
        inner, outer = HALF_WALL - CORBEL_DEPTH, offset + POST_RADIUS + CORBEL_REACH
        y = bottom - CORBEL_RADIUS * 0.9
        kit.add_log(bm, (nx * inner, y, nz * inner), (nx * outer, y, nz * outer), CORBEL_RADIUS, rng)
        # add_log draws its roll first: peek at it so the rope hugs the post faces.
        state = rng.getstate()
        roll = rng.uniform(0, 2 * math.pi)
        rng.setstate(state)
        kit.add_log(bm, (centre[0], bottom, centre[1]), (centre[0], 0.0, centre[1]), POST_RADIUS, rng)
        first_vertex_angle = roll + math.pi / 2   # a vertical log puts vertex t at Blender angle t + 90 deg
        add_band(bm, rng, centre, bottom + BAND_MARGINS[0], first_vertex_angle)
        add_band(bm, rng, centre, -BAND_MARGINS[1] - band_height, first_vertex_angle)

    reach = offset + POST_RADIUS + CORBEL_REACH + 0.1
    limits = ((-reach, bottom - 2 * CORBEL_RADIUS, -reach), (reach, 0.0, reach))
    kit.finish("SM_TowerSupports", bm, (0, 0, 0), tolerance=0.005, limits=limits)


bpy.ops.wm.read_factory_settings(use_empty=True)
build()
