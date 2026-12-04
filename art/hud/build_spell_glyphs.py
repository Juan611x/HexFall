"""Generate the HexFall HUD spell glyphs (stdlib only): 16x16 pixel PNGs for the kill feed.

Usage: python art/hud/build_spell_glyphs.py [output-dir]
The default output is game/Assets/_Project/UI/Hud/Glyphs (relative to the repository root).
Deterministic: the same script always writes the same bytes."""
import math
import os
import struct
import sys
import zlib

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(REPO, 'game', 'Assets', '_Project', 'UI', 'Hud', 'Glyphs')
os.makedirs(OUT, exist_ok=True)

OUTLINE = (26, 16, 51, 255)
CLEAR = (0, 0, 0, 0)


def hexc(h, a=255):
    h = h.lstrip('#')
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def write_png(path, px, w, h):
    raw = b''.join(b'\x00' + b''.join(struct.pack('4B', *px[y * w + x]) for x in range(w)) for y in range(h))

    def chunk(tag, data):
        c = struct.pack('>I', len(data)) + tag + data
        return c + struct.pack('>I', zlib.crc32(tag + data) & 0xffffffff)

    png = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0))
    png += chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b'')
    with open(path, 'wb') as f:
        f.write(png)


def glyph(name, shade, size=16):
    """shade(x, y) -> colour or None for each pixel centre; an outline is added around the shape."""
    grid = [[shade(x + 0.5, y + 0.5) for x in range(size)] for y in range(size)]
    px = []
    for y in range(size):
        for x in range(size):
            c = grid[y][x]
            if c is None:
                near = any(0 <= x + dx < size and 0 <= y + dy < size and grid[y + dy][x + dx] is not None
                           for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
                c = OUTLINE if near else CLEAR
            px.append(c)
    write_png(os.path.join(OUT, name + '.png'), px, size, size)
    preview = '\n'.join(''.join('#' if px[y * size + x] == OUTLINE else ('.' if px[y * size + x][3] == 0 else 'o')
                                for x in range(size)) for y in range(size))
    print(name)
    print(preview)


def arcane(x, y):
    dx, dy = abs(x - 8), abs(y - 8)
    v = math.sqrt(dx) + math.sqrt(dy)
    if v > 3.35:
        return None
    if v < 1.5:
        return hexc('#ecfffb')
    if v < 2.5:
        return hexc('#5eead4')
    return hexc('#0f9488')


def flame(x, y):
    # teardrop pointing up: circle at bottom blended into a tip, with a side lick.
    cx, cy, r = 8, 10.2, 4.6
    d = math.hypot(x - cx, y - cy)
    t = (cy - y) / 9.0
    inside = d < r or (y < cy and abs(x - cx - 1.2 * math.sin(y * 0.9)) < r * (1 - t) * 1.05 and y > 1)
    lick = math.hypot(x - 12.2, y - 6.5) < 1.6
    if not (inside or lick):
        return None
    core = math.hypot(x - 8, y - 11.2)
    if core < 2.2:
        return hexc('#fff3b0')
    if core < 3.6:
        return hexc('#ffb020')
    if lick or core > 5.2:
        return hexc('#b3260b')
    return hexc('#ff5412')


def rock(x, y):
    pts = [(3, 10), (5, 4), (10, 2.5), (14, 6), (14.5, 11), (10, 14.5), (4.5, 13.5)]
    inside = False
    j = len(pts) - 1
    for i in range(len(pts)):
        xi, yi = pts[i]
        xj, yj = pts[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            inside = not inside
        j = i
    if not inside:
        return None
    # facets: top-left lit, right mid, bottom dark, with a crack.
    if abs((y - 4) - 1.4 * (x - 6)) < 0.6 and 5 < x < 10:
        return hexc('#3d2814')
    if y < 7 and x < 10:
        return hexc('#e0b36e')
    if x > 10.5:
        return hexc('#8a5a24')
    if y > 11:
        return hexc('#6b4318')
    return hexc('#b8843f')


def drop(x, y):
    cx, cy, r = 8, 10, 4.8
    d = math.hypot(x - cx, y - cy)
    tip = y < cy and abs(x - cx) < r * (y - 1.2) / (cy - 1.2)
    if not (d < r or tip):
        return None
    if math.hypot(x - 6.3, y - 9.2) < 1.3:
        return hexc('#e6f2ff')
    if d > r - 1.2 and y > cy:
        return hexc('#1b3f9e')
    if x < 7.5:
        return hexc('#6fb0ff')
    return hexc('#2e80ff')


def skull(x, y):
    head = math.hypot(x - 8, y - 7) < 5.6
    jaw = 5 <= x <= 11 and 10 <= y <= 14
    if not (head or jaw):
        return None
    eye = math.hypot(x - 5.9, y - 8) < 1.45 or math.hypot(x - 10.1, y - 8) < 1.45
    nose = 7.5 <= x <= 8.5 and 10 <= y <= 11
    teeth = y > 13 and int(x) in (6, 8, 10)
    if eye or nose or teeth:
        return hexc('#1a1033')
    if x > 10 or y > 12:
        return hexc('#a39fc0')
    return hexc('#e9e4f5')


glyph('T_Glyph_Arcane', arcane)
glyph('T_Glyph_Fire', flame)
glyph('T_Glyph_Earth', rock)
glyph('T_Glyph_Water', drop)
glyph('T_Glyph_Skull', skull)

print('ok')
