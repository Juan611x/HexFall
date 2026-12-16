# Zone marker star texture

`generate_star.py` draws `T_ZoneMarker_Star.png` (128x128, white on black): a soft core glow, thin tapering
horizontal and vertical spikes and faint diagonal ones. Fully black at the border so additive particles show no quad edges.
Deterministic: running it twice gives identical bytes.

```
pip install -r requirements.txt
python generate_star.py
```

Output: `game/Assets/_Project/VFX/RuneCircles/Textures/T_ZoneMarker_Star.png`, used by `M_ZoneMarker_Star` on the `SilverStars`
particles of `ZoneMarker.prefab`. License: self-made, see `docs/ASSET_CREDITS.md`.
