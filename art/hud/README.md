# HexFall HUD art

Pixel glyphs for the kill feed (arcane, fire, earth, water, skull). 16x16 PNGs, drawn procedurally with the Python standard library only (no dependencies).

| File | Role |
|---|---|
| `build_spell_glyphs.py` | Generates the five `T_Glyph_*.png` files. Deterministic: same script, same bytes. |
| `extract_hud_art.py` | Extracts the five `T_Hud_*.png` player cluster textures from the Midjourney template. Deterministic. |

## Rebuild

```sh
python art/hud/build_spell_glyphs.py
```

Writes to `game/Assets/_Project/UI/Hud/Glyphs/` (pass another folder as the first argument to write elsewhere) and prints an ASCII preview of each glyph.

The Unity import settings live in each PNG's `.meta` (point filter, no mipmaps, no compression, sRGB, alpha is transparency); regenerating keeps them. `GlyphImportTests` pins them. The HUD draws a glyph at 2x (32 px) without blur.

## Adding a glyph

1. Add a `shade(x, y)` function and a `glyph('T_Glyph_<Name>', shade)` call. `shade` returns a colour for a pixel centre or `None`; the 1 px outline is added around the shape.
2. Run the script, let Unity import the PNG, and copy the import settings of an existing glyph.
3. Assign it to the spell's `hudGlyph` field (the kill feed reads it from the `SpellDefinition`, never by name).

## Player cluster skin (extracted from the template)

`extract_hud_art.py` cuts the health bar frame and fill, the portrait frame and backdrop, and the shield icon out of the AI-generated template image into `game/Assets/_Project/UI/Textures/Hud/`. The template stays outside the repository; the crop coordinates are specific to that 928x1296 image. The script needs Pillow and numpy, so run it from a virtual environment:

```sh
python -m venv .venv
.venv/bin/pip install pillow numpy        # Windows: .venv\Scripts\pip
.venv/bin/python -I art/hud/extract_hud_art.py <template.png> game/Assets/_Project/UI/Textures/Hud
```

The template only had a partly filled bar, so the script mirrors its right cap onto the damaged left one and tiles the real empty part of the channel to synthesize the empty bar. Regenerating keeps the `.meta` import settings (`PlayerHudSkinTests` pins them). `Hud.uss` places the textures at 0.5x (bar) and 0.55x (portrait) of their source size.
