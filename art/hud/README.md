# HexFall HUD art

Pixel glyphs for the kill feed (arcane, fire, earth, water, skull). 16x16 PNGs, drawn procedurally with the Python standard library only (no dependencies).

| File | Role |
|---|---|
| `build_spell_glyphs.py` | Generates the five `T_Glyph_*.png` files. Deterministic: same script, same bytes. |
| `extract_hud_art.py` | Extracts the six `T_Hud_*.png` HUD textures (player cluster and current-spell frame) from the Midjourney template. Deterministic. |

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

`extract_hud_art.py` cuts the health bar frame and fill, the portrait frame and backdrop, the shield icon and the current-spell frame out of the AI-generated template image into `game/Assets/_Project/UI/Textures/Hud/`. The template stays outside the repository; the crop coordinates are specific to that 928x1296 image. The script needs Pillow and numpy, so run it from a virtual environment:

```sh
python -m venv .venv
.venv/bin/pip install pillow numpy        # Windows: .venv\Scripts\pip
.venv/bin/python -I art/hud/extract_hud_art.py <template.png> game/Assets/_Project/UI/Textures/Hud
```

The template only had a partly filled bar, so the script mirrors its right cap onto the damaged left one and tiles the real empty part of the channel to synthesize the empty bar. Regenerating keeps the `.meta` import settings (`PlayerHudSkinTests` pins them). `Hud.uss` places the textures at 0.5x (bar) and 0.55x (portrait and spell frame) of their source size, then scales the whole player cluster and the spell indicator by 0.8.

The spell frame is the template's circle on its own (237x237, its dark interior kept, no attached rectangle). The template's rectangle hides the circle's right spike, so the script mirrors the left spike onto it. The indicator sits in the bottom-right corner of the screen as its own element, not inside the cluster; its 60 px authored glyph (a 16 px pixel glyph at 3x after the 0.8 scale) is `hudGlyph` of the active spell, arcane for the Base spell.

## Ring shading layers (baked from the frames)

`build_frame_shading.py` derives three layers per ring from the frame's own alpha, so the rings read as physical pieces instead of flat images. Light comes from the upper left. Needs Pillow, numpy and scipy (same venv as above):

```sh
.venv/bin/pip install scipy
.venv/bin/python -I art/hud/build_frame_shading.py [output folder]
```

| Texture | What it is |
| --- | --- |
| `T_Hud_PortraitShadow` / `T_Hud_SpellShadow` | Blurred silhouette shifted down, padded by 20 source px on every side (so 11 px authored hang outside the frame). Drawn first. |
| `T_Hud_PortraitInnerShadow` / `T_Hud_SpellInnerShadow` | Dark ring fading inward from the hole edge (about 16% of the radius), heavier on the upper left. The spell disc radius is measured from the gold edge. |
| `T_Hud_PortraitHighlight` / `T_Hud_SpellHighlight` | Warm arc on the upper-left outer rim, masked to the metal and modulated by its luminance. |

Layer order, bottom to top: portrait = shadow, backdrop, inner shadow, frame, highlight, bust; spell = shadow, frame, inner shadow, highlight, glyph. Each layer's strength is its `opacity` in `Hud.uss` (shadow 0.55, inner shadow 0.9, highlight 0.8), so tuning needs no regeneration. The script writes deterministic output and `PlayerHudSkinTests` pins the import settings of the new PNGs.
