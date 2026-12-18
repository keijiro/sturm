# Aqua

Use the scene buttons to switch to [Aqua](../Assets/Aqua/Aqua.unity). RVM isolates the
performer from the video feed. The scene composites the foreground onto white
paper and applies KinoAqua to render a watercolor portrait.

Use the input selector to choose a webcam.

All effects start off. Use Leaves for green leaves, Petals for pink blossom
petals and Autumn for dry red leaves. The three can drift together or
independently.

Turn on Snow to add drifting snowfall
in front of and behind the performer. The two snow emitters share a prefab
so their motion stays consistent while the portrait is drawn between them.
Turn on Birds to send brown gulls diagonally toward the camera from right to
left. They grow larger as they approach and stay behind the performer.
The same Birds checkbox releases tumbling leaves that drift downward from left
to right, independently of Leaves. Turning an emission control off lets
anything already in flight finish its path.

Turn on Wind to send blue-green strokes along wave-shaped paths in front of
and behind the performer. Occasionally the tip traces an inward spiral, with
the tail following it into the center. Turning Wind off hides the strokes
immediately.
