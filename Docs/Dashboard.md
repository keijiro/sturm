# Dashboard

Use the scene buttons to switch to [Dashboard](../Assets/Dashboard/Dashboard.unity).
Its instrument panels show the video feed, an RVM foreground mask, a MoveNet
Lightning skeleton, and audio plots including a spectrogram and spiral scope.

Dashboard starts with no panels and ignores arrow keys. Select a preset
under PANELS to bring the opening layout in from below, with the heart in a
1×1 panel at the top left. Select it again to replay the opening.

| Preset | Palette | Bass-reactive text | 3D models |
| --- | --- | --- | --- |
| Hug | Crimson | huge hug | Heart, handshake, two figures with their arms around each other's shoulders |
| Woman | Mulberry | woman S | Heart, slice of cake, lipstick, wine bottle |
| Toy | Gray | toyholic | Heart, toy car, building blocks, teddy bear |

Once the panels are on screen, press an arrow key to slide a new random
layout into view. Random panels span at most two rows and two columns.
Each layout includes Video Input, the preset's bass-reactive text and
exactly one 3D panel showing a model from that preset.

Use the palette buttons to switch the instruments and
halftone aura between Gray, Mulberry, Crimson, and Bubblegum.
Bubblegum uses rose pink halftone dots on a deep navy background, with white text and lines.

Use the input selector to choose a webcam or an MP4 from
`Assets/StreamingAssets`. Audio plots use the default LASP audio input even
when an MP4 supplies the video.
