# HexFall HUD art

Pixel glyphs for the kill feed (arcane, fire, earth, water, skull). 16x16 PNGs, drawn procedurally with the Python standard library only (no dependencies).

| File | Role |
|---|---|
| `build_spell_glyphs.py` | Generates the five `T_Glyph_*.png` files. Deterministic: same script, same bytes. |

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
