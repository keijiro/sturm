# VFX scene specification

The VFX scene turns a performer on stage into a particle-lit silhouette in real time.
The display and control layout follows the [live concert design](live-show.md).

Target: macOS (Metal) on Unity 6000.7. Matting runs RVM through Core ML
(`jp.keijiro.rvm-coreml`), which ties the project to Apple platforms.

## Input

- Sources are listed as every camera WebCamTexture reports, then every MP4
  under `StreamingAssets` (recursively, ordinal order). Duplicate camera names
  are numbered.
- The selected source is remembered by display name, so a source that comes
  back after a reboot or a re-plug is picked again even if its index moved.
- MP4 sources loop. Video has no audio output.
- A source that fails (camera denied or silent, missing or undecodable video)
  shows its reason in the status line and leaves camera-driven layers empty; it never
  falls back to another source on its own.

## Matting and reset

- The matte is a fixed 1280 × 720 texture regardless of input size.
- RVM is recurrent. Its state is discarded, and the matte cleared, whenever
  the image stream is discontinuous: on a source switch, when a video loops,
  and when a source fails. Clearing the matte hides the silhouette and stops
  emission until the new stream produces a matte.

## Effects

- An effect preset is one or more particle layers plus a rim light color and
  brightness for the silhouette.
- The scene starts with Off selected. Off immediately hides the silhouette and
  all particles. When switching between active presets, the old
  preset's particles live out their lifetimes while the new one starts, and the
  rim light glides to the new values over about a second.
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

| Input | Action |
| :-- | :-- |
| Scene button | Switch scene |
| Source dropdown | Switch input |
| Effect button | Select preset |
| Stardust Rush (Stardust) | Accelerate or slow the existing particles over one second. Speed lines lengthen in proportion to their speed. Off by default. |
| Horizontal Speed Lines (Constellation) | Send outlined, black-filled parallelograms from left to right. Each flies at a random tilt around the X axis and hides objects behind it. Switching off lets existing lines finish. Off by default. |
| Drifting Dust (Nebula, Gold) | Toggle the drifting particles. On by default. |
| Falling Glitter (Gold) | Start or stop a fall of gold, pale gold and silver particles. Depth of field softens the foreground and background. Off by default. |
| Spawn Shooting Stars (Nebula) | Allow new flights. Active flights and their trails finish naturally. |

The operator sees the final picture alongside the controls and a preview of
the active camera input.
The status line shows RVM inference time. An error replaces the inference time
with a dash and moves the message to the tooltip.

## Output

The picture is linear HDR. Light above one is meant to bloom, and the bloom is
URP's own (`Assets/VFX/PostProcess.asset`), not part of the effects.
