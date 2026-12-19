# VFX

The player starts in [VFX](../Assets/VFX/VFX.unity). Use the VFX button to return
to it from another scene. The scene uses RVM to isolate the performer and
emits GPU particles along the silhouette.

Use the input selector to choose a webcam.
The scene starts with Silhouette selected. In Ash, Ember and Plume, hold **Z**
to emit particles. Ember and Plume also accept **X** and **C** in any
combination. Other presets use **Z** and **X** to toggle the
[options](spec.md#operator-controls) shown.
When switching between presets, existing particles live out their lifetimes.

## Structure

`Assets/Common` contains camera input, operator UI, camera drift and shared
URP settings. The particle effect lives in `Assets/VFX`, with its scene,
profiles and rendering code. Its `Sturm.Vfx` assembly uses `Sturm.Common`.

```
InputSource ─▶ MatteGenerator (RVM) ─▶ Silhouette ─▶ ParticleEffect × N
 camera          RGB + matte           rim-lit plane    shared compute + render
                                       emission map
```

- **Silhouette** (`VFX/Runtime/Silhouette`) — Turns the matte into a rim-lit silhouette
  and draws it on a plane of height 1 centered at the origin. It also builds the
  emission map used for spawning particles (the matte, the outward normal of the
  contour, and how close each texel is to the contour).
- **ParticleEffect** (`VFX/Runtime/Particles`) — The GPU particle foundation shared by
  the VFX presets. Spawning, motion update, death and drawing are done by one compute
  shader and one render shader, and particle data never leaves the GPU. All
  differences in look and behavior are expressed as parameters of a
  `ParticleProfile` asset.
- **EffectPreset** (`VFX/Runtime/App`) — The unit of selection. It runs its child
  ParticleEffects together as layers (e.g. Prism = points + shapes) and
  sets the rim light color of the silhouette.
- **CameraDrift** (`Common/Camera`) — A camera that keeps looking at the origin
  while drifting slightly with noise.
- Light bloom is handled by URP's Bloom (`Assets/VFX/PostProcess.asset`).

See the [VFX specification](spec.md) for input and effect behavior.

## Adding a VFX preset

1. Create a profile with `Create > Sturm > VFX > Particle Profile` and tune its parameters.
2. Create a GameObject under `Effects` in the scene and add `EffectPreset` to it.
   Under it, place a child GameObject with `ParticleEffect` (set the Profile, and
   set Source to `Emitter`).
3. Register the preset in the Presets list of `AppController` on `App`.

## Rebuilding the scene

`AgentScripts/VFX/Build.cs` is a script that creates the initial profiles and builds
the scene. Run it through the Pipeline package.

```
unity command script run --file AgentScripts/VFX/Build.cs --entry Build.All --project-path <project>
```

It does not overwrite existing profiles, but it rebuilds `VFX.unity` except for
the camera and the UI, so any manual changes to the scene will be lost.
