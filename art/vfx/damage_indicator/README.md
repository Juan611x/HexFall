# Damage indicator sprites

Generates the two small sprites of the directional damage indicator (the rune arc that points to where a hit came from). The glowing circumference itself is drawn by the `UI/DamageArc` shader, so its radius is a setting and the line never stretches or pixelates; only the tip and the runes are images.

| File | Role |
|---|---|
| `generate_damage_indicator.py` | Deterministic generator (Pillow): rounded-triangle tip and a row of rune glyphs, transparent RGBA with straight colour. The same seed and colors give the same images. |
| `requirements.txt` | Pinned dependency (`pillow`). |

## Rebuild

```sh
python -m venv .venv && .venv/Scripts/pip install -r art/vfx/damage_indicator/requirements.txt
.venv/Scripts/python art/vfx/damage_indicator/generate_damage_indicator.py game/Assets/_Project/VFX/DamageIndicator/Textures
```

Unity keeps its import settings (`.meta`: sprite pivot and the glyph slicing), so regenerating over the same paths keeps the material and prefab references.

## Parameters

| Option | Default | Meaning |
|---|---|---|
| `out_dir` (positional) | none | Folder the two PNGs are written to. |
| `--seed` | `11` | Rune layout seed. |
| `--core` | `ffe4e6` | Hex color of the bright stroke core. |
| `--glow` | `e11d48` | Hex color of the halo around the strokes. |
| `--glyphs` | `8` | Number of rune glyphs in the atlas. Changing it changes the atlas width, so re-slice it in Unity. |

## Output

- `T_DamageTip.png`: 96x96. The tip points up; its base centre is at 72 px from the top (sprite pivot `(0.5, 0.25)`), where it sits on the arc line.
- `T_DamageRunes.png`: 768x96, eight 96x96 cells with one upright glyph each (the glyph is 40 px tall, the rest of the cell is room for the bloom); sliced as `Rune_0`..`Rune_7`.

License: self-made.
