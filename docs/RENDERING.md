# Rendering

HexFall targets a PlayStation 1 look (see DD-003). Three layers produce it.

## Pipeline

1. **Low-resolution render**: both URP assets (`PC_RPAsset`, `Mobile_RPAsset`) render at scale 0.5 with Point upscaling and no MSAA, so pixels stay hard-edged.
2. **`HexFall/PSX Lit`** (object shader): vertex snapping, affine texture mapping, per-vertex lighting.
3. **`HexFall/PSX Post`** (full-screen pass): color depth reduction and ordered dithering, run by a `FullScreenPassRendererFeature` on `PC_Renderer` and `Mobile_Renderer` (injection point: after post-processing). It runs on the low-resolution target before the upscale, so one dither cell equals one rendered pixel. The menu UI is composited into this pass too (see below).

## PSX Lit parameters (per material)

| Property | Default | Effect |
|---|---|---|
| `_SnapResolution` | 320, 180 | Virtual grid that clip-space vertices snap to. Lower = more wobble. |
| `_AffineStrength` | 0.6 | 0 = perspective-correct UVs, 1 = fully affine (texture swimming on large quads). |
| `_BaseMap` / `_BaseColor` | - | Albedo texture and tint. |
| `_EmissionColor` (HDR) | black | Added after lighting; unaffected by lights. |
| `_Cull` | Back | Face culling mode. |
| `_AlphaClip` (toggle, keyword `_ALPHATEST_ON`) | Off | Discards texels whose base alpha (`_BaseMap` x `_BaseColor`) is below `_Cutoff`, in the lit, shadow and depth passes. Foliage cards use it together with `_Cull` = Off. |
| `_Cutoff` | 0.5 | Alpha threshold used when `_AlphaClip` is on. |

Lighting is Gouraud: ambient (SH), main light and additional lights are evaluated per vertex. Only the main light shadow is sampled per pixel. Because lights are per vertex, point/spot lights only show on a surface as far as its mesh density allows. WebGL 2 compatible; no extra keywords beyond URP's lighting set.

## PSX Terrain (`M_Terrain_PSX`)

`HexFall/PSX Terrain` gives a Unity Terrain the PSX Lit look: vertex snapping, affine UVs, per-vertex lighting and fog, with shadow and depth passes. It blends up to four terrain layers by the splat map: `_Control` (RGBA weights, normalised) and `_Splat0`..`_Splat3` with their `_SplatN_ST` tiling, which the Terrain fills at runtime from its `TerrainLayer`s. `_SnapResolution` and `_AffineStrength` behave as in PSX Lit. No normal maps, height blending or more than four layers (paint extra layers and the first four are used).

Requirement: the Terrain must have **Draw Instanced off** (Terrain settings, Basic Terrain). The shader has no terrain instancing support, so with instancing on, the terrain would not receive its geometry and splat data correctly. Assign `M_Terrain_PSX` as the Terrain's material (Custom material).

## Fog

Fog is Unity's distance fog (linear by default, set from `EnvironmentProfile`) plus an optional ground fog layer. Both PSX shaders share `Rendering/Shaders/PSXFog.hlsl`. The distance part still comes from the per-vertex fog factor and is mixed last, so far away everything fades to the fog color; with the layer off the result is identical to the old fog. `EnvironmentApplier` publishes the layer's settings as global shader values.

The ground layer is exponential height fog computed per pixel: density is `heightFogDensity` at `heightFogBase` and halves every `0.69/heightFogFalloff` metres above it, with no cutoff, so it fades out smoothly instead of ending on a line. The shader raymarches the camera-to-pixel ray through the layer: the ray is clipped to the part under the layer top (where density drops below ~2%, `3.9/heightFogFalloff` m above the base), and 8 fixed steps accumulate density times the noise sampled at each step. Sampling the noise through the volume, not only at the surface, is what makes banks read as 3D with parallax instead of a pattern on the floor. Each pixel offsets its sample positions with interleaved gradient noise (from the screen position) to hide the stepping. The fog depends on world height, so it follows hills. It has its own color, thickens with view distance, is capped by `heightFogMaxOpacity`, and is the only part modulated by the noise. Cost: 8 steps x 2 noise octaves per PSX Lit/Terrain pixel while the layer is on; density 0 skips it.

| Profile field | Global | Default | Effect |
|---|---|---|---|
| `heightFogDensity` | `_HexFogHeightDensity` | 0 (off) | Ground layer thickness per metre of view distance. |
| `heightFogColor` | `_HexFogHeightColor` | (0.6, 0.65, 0.72) | Color of the ground layer (independent from `fogColor`). |
| `heightFogBase` | `_HexFogHeightBase` | 0 | World height (y) with full thickness. |
| `heightFogFalloff` | `_HexFogHeightFalloff` | 0.5 | Exponential rate per metre: density halves every 0.69/falloff m (0.5 = 1.4 m). Higher = a thinner, lower layer. |
| `heightFogMaxOpacity` | `_HexFogHeightMaxOpacity` | 1 (no cap) | Most the layer can cover a pixel (0..1). |
| `noiseScale` | `_HexFogNoiseScale` | 0.1 | Noise frequency in 1/m (0.1 = banks about 10 m wide). |
| `noiseStrength` | `_HexFogNoiseStrength` | 0 (off) | 0 = uniform layer, 1 = banks can clear completely. |
| `windVelocity` | `_HexFogWind` | (0.3, 0, 0.1) | Drift of the banks in m/s. |

The noise is two octaves of procedural 3D value noise in world space (no texture), scrolled by the wind over time (a small vertical wind component makes the banks roll). Turning fog off in the profile still disables all of it.

## PSX Post parameters (`M_PSXPost`)

| Property | Default | Effect |
|---|---|---|
| `_ColorLevels` | 32 | Levels per channel (32 is roughly 15-bit color). Lower = coarser banding. |
| `_DitherStrength` | 0.75 | 4x4 Bayer dither amplitude in color steps (0 = hard banding). |
| `_Saturation` | 1 | Saturation multiplier applied before quantization. |

## UI composite (optional, off by default)

UI Toolkit normally draws as a screen overlay after the camera, outside the post pass, and that is the default: crisp text at native resolution, original 15/16 px small texts and the scanline overlay. The PSX look on the UI (pixel grid, color depth, dither) is a code toggle on `PsxUiTarget` (on the `MenuUI` object):

- `SetPsxUiEnabled(bool)` / `PsxUiEnabled` switch it at runtime (serialized field `psxUiEnabled`, default `false`). The decision (render to texture, root USS class, shader flag) is a pure function, `PsxUiPresentation.Resolve`, unit-tested.
- Off: no `targetTexture`, no custom screen-to-panel function, `_PSXUIEnabled` = 0, no render texture allocated.
- On: the panel settings (instantiated at runtime) render the panel into a `RenderTexture` sized like the URP render target, `screen size x renderScale` (truncated, same as URP). It is rebuilt when the screen size or render scale changes and cleared every frame. The texture is published as global `_PSXUITex` plus `_PSXUIEnabled` (1). `HexFall/PSX Post` alpha-composites it (premultiplied), point-sampled, before saturation, quantization and dither. The root element gets the `hf-psx-ui` USS class: small texts (labels, hints, links, divider) grow to 18 px so they stay legible at half render scale, and the scanline overlay is hidden because the dither already provides the grain.
- Input in On mode: `PanelSettings.SetScreenToPanelSpaceFunction` uses `ScreenToPanelMapper` (pure, unit-tested). UI Toolkit passes pointer positions already flipped to a top-left origin, so the mapper only scales screen size to texture size and returns NaN outside the screen. It must not flip Y again.
- Layout scales from the 1280x720 reference with match = height (panel settings), so UI size follows screen height and width only changes the available room; screens are flex layouts (capped columns, vertical centering, scroll fallback), not absolute coordinates.

## Menu wizard cast

Any pointer press on a `Button` or keyboard/gamepad submit in the menu panel fires the wizard `Cast` trigger (`MenuClickCastReaction` -> `IWizardAnimator` -> `AnimatorWizardAnimator`, wired in `MenuBootstrap`). The AnyState -> `Spell1` transition allows self transition, so each press restarts the cast.

The cast listens to `PointerDownEvent` (trickle-down on the panel root), not `ClickEvent`: a button that navigates removes itself from the tree on pointer-up, and UI Toolkit then never raises the click for it, so the Log in button (and any other navigating button) would not cast.

## Material usage

| Shader | Materials |
|---|---|
| PSX Terrain | `M_Terrain_PSX` |
| PSX Lit | `M_Wizard`, `M_WizardStaff`, `M_ArenaFloor`, `M_ArenaStone`, `M_ArenaRune` |
| URP Unlit (additive) | Moonbeam materials (banded by PSX Post only) |

New 3D materials should use `HexFall/PSX Lit`.
