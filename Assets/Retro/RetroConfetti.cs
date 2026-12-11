using UnityEngine;
using UnityEngine.UIElements;

namespace Sturm.Retro {

sealed class RetroConfetti : VisualElement
{
    public bool ColorMode { get; set; }

    static readonly Color32[] PaperColors =
    {
        new(242, 8, 132, 255), new(2, 171, 234, 255), new(251, 243, 5, 255),
        new(31, 183, 20, 255), new(255, 100, 3, 255), new(71, 0, 165, 255)
    };

    struct Piece
    {
        public Vector2 origin;
        public float age;
        public bool airborne;
        public float speed, phase, flutter, drift, length, width;
    }

    const float Lifetime = 1.5f;
    const float VerticalFlutter = 3;
    // Keep the paper pattern independent of the random window cues.
    readonly System.Random _random = new(2764);
    readonly Piece[] _pieces = new Piece[480];
    int _airborneCount;

    public RetroConfetti()
    {
        name = "confetti";
        pickingMode = PickingMode.Ignore;
        visible = false;

        // Stagger births across one lifetime so the desk fills and clears
        // gradually, even when every piece lives for the same duration.
        for (var i = 0; i < _pieces.Length; i++)
            _pieces[i].age = Lifetime * i / _pieces.Length;

        generateVisualContent += Draw;
    }

    float Sample() => (float)_random.NextDouble();

    Piece Spawn(float age) => new Piece
    {
        origin = new(Sample(), Sample()),
        age = age,
        airborne = true,
        speed = 19 + 21 * Sample(),
        phase = 2 * Mathf.PI * Sample(),
        flutter = 3 + 4 * Sample(),
        drift = 12 + 16 * Sample(),
        length = 2 + 2 * Sample(),
        width = 1 + Sample()
    };

    public void Advance(bool emitting, float deltaTime)
    {
        if (!emitting && _airborneCount == 0) return;
        var height = contentRect.height;
        if (!(height > 0)) return;

        _airborneCount = 0;
        for (var i = 0; i < _pieces.Length; i++)
        {
            ref var p = ref _pieces[i];
            p.age += deltaTime;
            if (p.age >= Lifetime)
            {
                p.age = Mathf.Repeat(p.age, Lifetime);
                p.airborne = false;
                if (emitting) p = Spawn(p.age);
            }
            if (p.airborne) _airborneCount++;
        }
        visible = _airborneCount > 0;
        if (visible) MarkDirtyRepaint();
    }

    void Draw(MeshGenerationContext context)
    {
        var size = contentRect.size;
        if (_airborneCount == 0 || !(size.x > 0 && size.y > 0)) return;
        var mesh = context.Allocate(_airborneCount * 4, _airborneCount * 6);
        ushort index = 0;
        for (var i = 0; i < _pieces.Length; i++)
        {
            ref var p = ref _pieces[i];
            if (!p.airborne) continue;
            var phase = p.phase + p.age * p.flutter;
            var sway = Mathf.Sin(phase * 0.6f);
            var roll = Mathf.Cos(phase);
            // Wrap outside the desktop so a whole piece clears the edge.
            var x = Mathf.Repeat(p.origin.x * (size.x + 12) + p.drift * sway, size.x + 12) - 6;
            // Allow a full lifetime of travel above the desk so older pieces
            // populate the top edge as densely as the middle.
            var spawnY = Mathf.Lerp(-Lifetime * p.speed - VerticalFlutter, size.y + VerticalFlutter, p.origin.y);
            var y = spawnY + p.age * p.speed + VerticalFlutter * Mathf.Sin(phase * 1.2f);
            var center = new Vector2(x, y);
            var angle = p.phase + 1.6f * sway;
            var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var scale = Mathf.Clamp01((Lifetime - p.age) / 0.2f);
            var along = axis * (p.length * scale);
            var across = new Vector2(-axis.y, axis.x) * (p.width * scale * Mathf.Abs(roll));
            Color32 color = roll > 0 ? Color.white : Color.black;
            if (ColorMode && roll > 0)
                color = PaperColors[i % PaperColors.Length];
            AddVertex(mesh, center - along - across, color);
            AddVertex(mesh, center + along - across, color);
            AddVertex(mesh, center + along + across, color);
            AddVertex(mesh, center - along + across, color);
            mesh.SetNextIndex(index);
            mesh.SetNextIndex((ushort)(index + 1));
            mesh.SetNextIndex((ushort)(index + 2));
            mesh.SetNextIndex(index);
            mesh.SetNextIndex((ushort)(index + 2));
            mesh.SetNextIndex((ushort)(index + 3));
            index += 4;
        }
    }

    static void AddVertex(MeshWriteData mesh, Vector2 point, Color32 color)
      => mesh.SetNextVertex(new Vertex { position = new(point.x, point.y, Vertex.nearZ), tint = color });
}

} // namespace Sturm.Retro
