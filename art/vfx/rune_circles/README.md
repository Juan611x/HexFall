# Rune circle textures

Generates the glowing rune ring textures used by the rune circle shader (`SG_RuneCircle`). The orange one ships from the Flex Unit tutorial pack; the purple teleport circle, the white respawn circle and the white zone marker circle are generated here.

| File | Role |
|---|---|
| `generate_rune_circle.py` | Deterministic generator (Pillow): concentric rings, procedural runes and a glow, RGB on black. The same seed and colors give the same image. |
| `requirements.txt` | Pinned dependency (`pillow`). |

## Rebuild

```sh
python -m venv .venv && .venv/Scripts/pip install -r art/vfx/rune_circles/requirements.txt
.venv/Scripts/python art/vfx/rune_circles/generate_rune_circle.py game/Assets/_Project/VFX/RuneCircles/Textures/T_RuneCircle_Teleport.png --seed 7 --core f3e8ff --glow 9333ea --size 512 --fit 0.86
.venv/Scripts/python art/vfx/rune_circles/generate_rune_circle.py game/Assets/_Project/VFX/RuneCircles/Textures/T_RuneCircle_Respawn.png --seed 11 --core ffffff --glow e2e8f0 --size 512 --fit 0.86
.venv/Scripts/python art/vfx/rune_circles/generate_rune_circle.py game/Assets/_Project/VFX/RuneCircles/Textures/T_ZoneMarker_Circle.png --layout beacon --seed 23 --core ffffff --glow cbd5e1 --size 512 --fit 0.86
```

Unity keeps its import settings (`.meta`), so regenerating over the same path keeps the material references.

## Parameters

| Option | Default | Meaning |
|---|---|---|
| `out` (positional) | none | Output PNG path. |
| `--layout` | `heptagram` | Line art: `heptagram` (rings, runes and a heptagram, the rune circles) or `beacon` (triple ring, 32-rune band, dotted ring, 8 outward compass rays, interlaced squares and a hexagon core, the zone marker). |
| `--seed` | `7` | Rune layout seed. |
| `--core` | `f3e8ff` | Hex color of the bright stroke core. |
| `--glow` | `9333ea` | Hex color of the halo around the strokes. |
| `--size` | `512` | Square output size in pixels. |
| `--fit` | `0.86` | Fraction of the half-size the whole layout is scaled to fit in. The image also fades to black between 0.94 and 0.98 of the half-size and the outer 4 px are pure black, so the clamped texture never smears under the shader's UV distortion. |

## Output

`game/Assets/_Project/VFX/RuneCircles/Textures/T_RuneCircle_Teleport.png` (512x512, seed 7, core `#f3e8ff`, glow `#9333ea`), used by `M_RuneCircle_Teleport`.

`game/Assets/_Project/VFX/RuneCircles/Textures/T_RuneCircle_Respawn.png` (512x512, seed 11, core `#ffffff`, glow `#e2e8f0`), used by `M_RuneCircle_Respawn`.

`game/Assets/_Project/VFX/RuneCircles/Textures/T_ZoneMarker_Circle.png` (512x512, `--layout beacon`, seed 23, core `#ffffff`, glow `#cbd5e1`), the ground circle of the tutorial zone markers.

License: self-made, see `docs/ASSET_CREDITS.md`.
