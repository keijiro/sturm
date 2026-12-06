# Sturm

A prototype of real-time visual effects for live concerts.

## Running

Open the project in Unity `6000.7.0b11` on macOS 13 or later with Metal.
Play `Assets/VFX/VFX.unity` for particles, `Assets/Dashboard/Dashboard.unity`
for the audio / visual monitor, `Assets/Retro/Retro.unity` for the Classic
Macintosh desktop, or `Assets/Aqua/Aqua.unity` for a watercolor portrait. The player starts in VFX.

Choose the input source from the dropdown at the bottom left of the screen. Besides
the camera (WebCamTexture), any MP4 files under `Assets/StreamingAssets` are listed
as test sources.

| Key | Action |
| :-- | :-- |
| `F1` / `F2` / `F3` / `F4` | Switch to VFX / Dashboard / Retro / Aqua |
| `1`–`9` | Select a VFX preset |
| Arrow keys | Slide a new random dashboard layout in from the indicated edge |
| `P` | Invert the dashboard palette |
| `←` / `→` | Previous / next VFX preset |
| `Tab` | Toggle the overlay UI |

In VFX, particles from the previous preset live out their lifetimes during a switch.

Dashboard starts with the overlay hidden. Press `Tab` to change the video source.
The audio panels use the LASP default input, including when an MP4
is selected for video. The mask uses RVM and the skeleton uses MoveNet Lightning.

![Dashboard instruments](Docs/Dashboard.png)

Retro opens and closes instrument windows automatically. It uses the same audio
and video inputs as Dashboard. Press `Tab` to show the source selector.

![Retro desktop with live instrument windows](Docs/Retro.png)

Aqua composites the RVM foreground over white paper and applies KinoAqua to the
result. Press `Tab` to show the source selector.

## Structure

`Assets/Common` contains the input sources, operator UI, camera drift and shared
URP settings. The particle effect lives in `Assets/VFX`, with its scene,
profiles and rendering code. Its `Sturm.Vfx` assembly uses `Sturm.Common`.

```
InputSource ─▶ MatteGenerator (RVM) ─▶ Silhouette ─▶ ParticleEffect × N
 camera/MP4      RGB + matte           rim-lit plane    shared compute + render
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
  ParticleEffects together as layers (e.g. Constellation = points + shapes) and
  sets the rim light color of the silhouette.
- **CameraDrift** (`Common/Camera`) — A camera that keeps looking at the origin
  while drifting slightly with noise.
- Light bloom is handled by URP's Bloom (`Assets/VFX/PostProcess.asset`).

The specification, cross-file rules and maps to the design notes in the code
are under `Docs/`.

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
