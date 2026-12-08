# Words

Select **Words** on the operator panel and choose a webcam or a rehearsal
MP4 as the video input. RVM tracks the performer so the flying words
appear only inside their silhouette. The stage camera sends the animation
to the shared operator preview and audience display.
See the [Words scene](../Assets/Words/Words.unity) and the
[live concert output layout](live-show.md#video-output).

Press **Halftone Scan** or **Space** to sweep a monochrome halftone of
the performer up the silhouette. The band clears behind itself and leaves
the stage after two seconds. Trigger it again to restart at the bottom.

Small white particles drift toward the camera at different speeds across
the black background. The performer occludes them throughout the scan.
Use **Background Particles** on the operator panel to stop or resume emission.
Particles already in flight finish their paths. Emission starts enabled.

**Audio Slits** adds moving white slits behind the performer. The low, mid
and high bands of the default LASP input light up progressively coarser
patterns, including when a rehearsal MP4 supplies the picture. The effect
starts enabled and can be toggled independently of the particles.

Each word bends and
twists like a short ribbon as it approaches the camera. The letters follow
one another around turns while other words cross their path in different
directions. The scene draws 225 instances from a vocabulary of 30 words,
with Times for English and Hiragino Mincho ProN for Japanese.

## Adjusting the effect

To tune the audio response, select the Words GameObject and adjust its
three LASP Audio Level Trackers (Low Pass, Band Pass and High Pass).

To change the density, edit `WordCount` in
[WordsController.cs](../Assets/Words/WordsController.cs). To tune the
maximum speed of a word's center across the picture, edit `MaxSpeed` in
[WordFlight.shader](../Assets/Words/WordFlight.shader). The shader measures
speed in half-heights of the stage per second.

## Updating the words or typefaces

Edit the `words` list or font selections in
[bake_atlas.py](../AgentScripts/Words/bake_atlas.py). From the project root
on a Mac with Python 3, Pillow and the selected fonts installed, run

```sh
python3 AgentScripts/Words/bake_atlas.py
```

The script rebuilds [WordAtlas.png](../Assets/Words/WordAtlas.png) in place.
Unity imports this 4096 × 2048 texture for playback. Replacing a word in its
existing cell only requires rebuilding the atlas. If the vocabulary grows
or shrinks, also update the word count used for cell selection in
`VertWord`. Its UV calculation must match the atlas grid, currently four
columns by eight rows.
