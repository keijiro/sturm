# Words

Select **Words** on the operator panel and choose a webcam or a rehearsal
MP4 as the video input. RVM tracks the performer so the flying words
appear only inside their silhouette. The stage camera sends the animation
to the shared operator preview and audience display.
See the [Words scene](../Assets/Words/Words.unity) and the
[live concert output layout](live-show.md#video-output).

Word emission starts **Off**. Select **Rainbow**, **Mori1**, **Mori2** or **Spiral**
to emit words from that group. Switching groups or selecting **Off** lets
words already in flight finish their paths. **Mori2** turns all stage effects red and
**Spiral** gives them a bluish white tint with a hint of green, including words already in flight.
**Off**, **Rainbow** and **Mori1** use white.

Press **Halftone Scan** or **Space** to sweep a monochrome halftone of
the performer up the silhouette. The band clears behind itself and leaves
the stage after two seconds. Trigger it again to restart at the bottom.

Small particles drift toward the camera at different speeds across
the black background. The performer occludes them throughout the scan.
Turn on **Background Particles** on the operator panel to start emission.
Turning it off lets particles already in flight finish their paths.

**Audio Slits** adds moving slits behind the performer. The low, mid
and high bands of the default LASP input light up progressively coarser
patterns, including when a rehearsal MP4 supplies the picture. The effect
starts enabled and can be toggled independently of the particles.

Each word bends and twists like a short ribbon as it approaches the
camera. The letters follow
one another around turns while other words cross their path in different
directions. The scene supports up to 170 simultaneous flights,
with Times for English and Hiragino Mincho ProN for Japanese.

## Adjusting the effect

Tune the three LASP Audio Level Trackers on the shared
[Audio Bands prefab](../Assets/Common/Input/Audio%20Bands.prefab). These
settings also drive Heart and Filter Bank in Dashboard and Retro.

To change the density, update `WordCount` in
[WordsController.cs](../Assets/Words/WordsController.cs) and the matching
`_WordData` array size in the shader. To tune the
maximum speed of a word's center across the picture, edit `MaxSpeed` in
[WordFlight.shader](../Assets/Words/WordFlight.shader). The shader measures
speed in half-heights of the stage per second.

## Updating the words or typefaces

Edit the word lists or font selections in
[bake_atlas.py](../AgentScripts/Words/bake_atlas.py). From the project root
on a Mac with Python 3, Pillow and the selected fonts installed, run

```sh
python3 AgentScripts/Words/bake_atlas.py
```

The script rebuilds [WordAtlas.png](../Assets/Words/WordAtlas.png) in place.
Unity imports this 4096 × 8192 texture for playback. Replacing a word in its
existing cell only requires rebuilding the atlas. If group sizes change,
update the cell ranges in `WordsController.WordGroups`. The UV calculation in
`VertWord` assumes four columns by thirty-two rows.
