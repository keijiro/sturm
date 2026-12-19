# VFX scene specification

The VFX scene turns a performer on stage into a particle-lit silhouette in real time.
The display and control layout follows the [live concert design](live-show.md).

Target: macOS (Metal) on Unity 6000.7. Matting runs RVM through Core ML
(`jp.keijiro.rvm-coreml`), which ties the project to Apple platforms.

## Input

- The selector lists all cameras reported by `WebCamTexture.devices`.
  Duplicate camera names are numbered.
- The selected source is remembered by display name, so a source that comes
  back after a reboot or a re-plug is picked again even if its index moved.
- The status tooltip reports camera errors. If access is denied, the
  operator must grant permission before selecting the camera again.
- After five seconds without a usable frame, the scene clears its camera
  layers. It retries the selected device by name after five seconds and
  keeps retrying until frames resume or the operator switches sources.
  Camera-independent effects continue throughout.

## Matting and reset

- The matte is a fixed 1280 × 720 texture regardless of input size.
- Switching cameras or failing to start a camera resets RVM’s recurrent
  state and clears the matte. The silhouette stays hidden and emission
  stops until the new stream produces a matte.

## Effects

- The scene starts with Silhouette selected. A few specks of dust drift
  toward the viewer, tinted to match the very pale blue rim. The rim
  brightens with the midrange level from the shared Audio Bands prefab.
- Each particle preset combines one or more layers with a rim color and
  brightness. On every change, including a return to Silhouette, the old
  preset stops emitting and its particles live out their lifetimes. The rim
  light glides to the new values over about a second.
- Stardust pairs its silhouette particles with a denser layer of dust
  that moves toward the viewer twice as fast as Nebula’s. Rush leaves
  the dust speed unchanged.
- Nebula combines the camera-driven grains with brief shooting stars that
  appear across the frame and follow parallel paths toward the lower right.
  The trails glow blue-white and emit even without a camera image. A sparse
  layer of dust also drifts toward the viewer through a gentle noise field,
  independently of the image input.
- Gold pairs Nebula’s grain motion and drifting dust with a golden rim light.
  The camera controls grain brightness as the particles shimmer from gold
  through champagne to amber. Shooting stars are exclusive to Nebula.
- Plume trails smoke up and to the right from a cyan silhouette. Blue and
  violet wisps rise above streaks of gold and red. Fine grains follow the
  smoke while larger sparks scatter beyond it.
- Ember’s smoke rises from both sides of the orange silhouette. Bright
  grains cast a warm glow around the sparks as they flare.
- Effect selection wraps around at both ends.
- Adding a look should need only a new `ParticleProfile` asset and a preset in
  the scene, never new shader code.

## Operator controls

In Ash, Ember and Plume, hold **Z** for Particles. Ember and Plume also
support **X** for Smoke and **C** for Grains. Hold any combination of keys
or press and hold the corresponding OPTIONS buttons. Each layer emits
while either input is held. Releasing both lets existing particles finish.

In Stardust, **Z** toggles Rush and **X** toggles Dust. **Z** toggles
Lines in Prism and Dust in Silhouette. Nebula and Gold always emit dust.
**X** toggles Meteors in Nebula and Glitter in Gold.

| Input | Action |
| :-- | :-- |
| Scene button | Switch scene |
| Source dropdown | Switch input |
| Effect button | Select preset |
| Rush (Stardust) | Accelerate or slow the silhouette particles over one second. Speed lines lengthen in proportion to their speed. Off by default. |
| Lines (Prism) | Send outlined, black-filled parallelograms from left to right. Each flies at a random tilt around the X axis and hides objects behind it. Switching off lets existing lines finish. Off by default. |
| Dust (Stardust, Silhouette) | Toggle dust emission. Existing particles drift away when switched off. On by default. |
| Particles (Ash) | Hold to emit ash. Sparkle stays on throughout each particle’s lifetime. |
| Particles (Ember, Plume) | Hold to emit larger sparks. |
| Smoke (Ember, Plume) | Hold to emit smoke from the silhouette. |
| Grains (Ember, Plume) | Hold to emit fine particles around the sparks. |
| Glitter (Gold) | Start or stop a fall of gold, pale gold and silver particles. Depth of field softens the foreground and background. Off by default. |
| Meteors (Nebula) | Allow new flights. Active flights and their trails finish naturally. |

The operator sees the final picture alongside the controls and a preview of
the selected camera.
The status line shows RVM inference time. An error replaces the inference time
with a dash and moves the message to the tooltip.

## Output

The picture is linear HDR. Light above one is meant to bloom, and the bloom is
URP's own (`Assets/VFX/PostProcess.asset`), not part of the effects.
