# Live concert design

Sturm is being developed for a specific live concert. Design effects to suit
the mood of the songs and group them into Unity scenes. A scene will typically
serve several songs with a similar mood.

## Shared inputs

Scenes generally use live webcam video and audio input. RVM produces a
foreground mask from the webcam feed, and MoveNet estimates the performer's
pose from the same feed. Reuse the capture, masking and pose estimation
components across scenes as each effect requires.

## Video output

The final picture has a fixed resolution of 1920 × 1080 (Full HD). Each
scene renders into the shared `Assets/Common/UI/StagePicture.renderTexture`.
VFX, Aqua, [Words](Words.md) and Disco assign it to their stage camera.
Dashboard and Retro use
`StageSettings` to draw the final UI Toolkit panel into it. The
`Show Output` prefab presents that texture on both displays.

- The primary display shows a preview of the final picture alongside the
  operator controls.
- The secondary display shows only the final picture for the audience.

In Disco, the club camera first composites the RVM portrait over the 3D
dance floor in `Club.renderTexture` (1024 × 768). Its Forward+ renderer
handles the stage lights and the mirror ball’s baked reflections. The
stage camera sees only the Television layer, where the curved screen
samples that 4:3 picture.

## Live controls

Use buttons on the primary display for routine operations, including scene
changes and effect selection. Reserve keyboard bindings for cues that the
operator needs to trigger at a precise moment in the music. For example,
Dashboard uses the four arrow keys to cue directional layout transitions.

Particle controls govern emission. When a toggle switches off or the
operator releases a momentary control, existing particles remain visible
and finish their lifetimes naturally.

The **FTB** (Fade To Black) toggle at the bottom right fades both the
program preview and audience picture to black in 0.5 seconds. Turning it
off restores both pictures at the same speed. The input preview and
controls remain live, and FTB stays on across scene changes. Press **Space**
to toggle FTB in any scene.

The scene buttons follow the enabled scenes in Build Settings. A scene change
fades both pictures to black over 0.5 seconds, holds black while loading,
then fades in the new scene over 0.5 seconds unless FTB is on.
Include the `Show Output` prefab when adding a scene and connect its
`AppView` to the scene controller for input and effect selection.
