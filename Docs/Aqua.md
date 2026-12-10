# Aqua

Use the scene buttons to switch to [Aqua](../Assets/Aqua/Aqua.unity). RVM isolates the
performer from the video feed. The scene composites the foreground onto white
paper and applies KinoAqua to render a watercolor portrait.

Use the input selector to choose a webcam or an MP4 from
`Assets/StreamingAssets`.

Flying Leaves, Snow and Wind all start off. Turn on Snow to add drifting snowfall
in front of and behind the performer. The two snow emitters share a prefab
so their motion stays consistent while the portrait is drawn between them.
The leaves and snow checkboxes control emission independently. Turning either off lets
particles already in flight finish their paths.

Turn on Wind to send blue-green strokes along wave-shaped paths in front of
and behind the performer. Occasionally the tip traces an inward spiral, with
the tail following it into the center. Turning Wind off hides the strokes
immediately.
