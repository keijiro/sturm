using UnityEngine;
using UnityEngine.UIElements;

namespace Sturm.Dashboard {

sealed class MonitorPlot : VisualElement
{
    readonly Instrument _kind;
    readonly DashboardController _input;
    readonly Image _image;
    Painter2D _pen;
    MeshGenerationContext _context;
    Color _ink, _grid;
    float _w, _h;

    public MonitorPlot(Instrument kind, DashboardController input)
    {
        _kind = kind;
        _input = input;
        pickingMode = PickingMode.Ignore;
        AddToClassList("plot");
        if (kind == Instrument.Camera || kind == Instrument.Mask)
        {
            _image = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            _image.StretchToParentSize();
            Add(_image);
        }
        generateVisualContent += Draw;
    }

    public void Refresh()
    {
        if (_image != null)
            _image.image = _kind == Instrument.Camera ? _input.CameraImage : _input.MaskImage;
        MarkDirtyRepaint();
    }

    void Draw(MeshGenerationContext context)
    {
        _w = contentRect.width;
        _h = contentRect.height;
        if (!(_w > 1 && _h > 1)) return;
        _context = context;
        _pen = context.painter2D;
        _ink = resolvedStyle.color;
        _grid = new Color(_ink.r, _ink.g, _ink.b, 0.13f);
        switch (_kind)
        {
            case Instrument.Heart: DrawHeart(); break;
            case Instrument.Spectrum: DrawSpectrum(); break;
            case Instrument.Wave: DrawWave(); break;
            case Instrument.Level: DrawMeters(false); break;
            case Instrument.Bands: DrawMeters(true); break;
            case Instrument.Vu: DrawVu(); break;
            case Instrument.Pose: DrawPose(); break;
            default: Grid(8, 4); break;
        }
        _pen = null;
        _context = null;
    }

    void Begin(Color color, float width = 1)
    {
        _pen.BeginPath();
        _pen.strokeColor = color;
        _pen.lineWidth = width;
    }

    void Segment(Vector2 a, Vector2 b)
    {
        _pen.MoveTo(a);
        _pen.LineTo(b);
    }

    void Grid(int columns, int rows)
    {
        Begin(_grid, 0.65f);
        for (var i = 0; i <= columns; i++)
            Segment(new(_w * i / columns, 0), new(_w * i / columns, _h));
        for (var i = 0; i <= rows; i++)
            Segment(new(0, _h * i / rows), new(_w, _h * i / rows));
        _pen.Stroke();
    }

    void Text(string value, float x, float y, float size = 15)
        => _context.DrawText(value, new Vector2(x, y), size, _ink, null);

    void DrawSpectrum()
    {
        Grid(8, 4);
        var bins = _input.Audio.Spectrum;
        var step = _w / bins.Length;
        var bottom = _h - 15;
        Begin(_ink, Mathf.Max(1, step * 0.67f));
        for (var i = 0; i < bins.Length; i++)
        {
            var x = (i + 0.5f) * step;
            Segment(new(x, bottom), new(x, bottom - 1 - bins[i] * (bottom - 3)));
        }
        _pen.Stroke();
        Text("LOW", 1, bottom + 1);
        Text("HIGH", _w - 26, bottom + 1);
    }

    void DrawWave()
    {
        Grid(12, 4);
        var wave = _input.Audio.Wave;
        Begin(_ink, 1.4f);
        for (var i = 0; i < wave.Length; i++)
        {
            var y = Mathf.Clamp(wave[i], -1, 1);
            var p = new Vector2(i * _w / (wave.Length - 1), (0.5f - 0.47f * y) * _h);
            if (i == 0) _pen.MoveTo(p); else _pen.LineTo(p);
        }
        _pen.Stroke();
    }

    static readonly string[] ChannelLabels = { "L", "R" };
    static readonly string[] BandLabels = { "LOW", "MID", "HIGH" };

    void DrawMeters(bool filtered)
    {
        var values = filtered ? _input.Audio.Bands : _input.Audio.Levels;
        var labels = filtered ? BandLabels : ChannelLabels;
        var left = filtered ? 33 : 18;
        var height = (_h - 16) / values.Length;
        var step = (_w - left - 2) / 28;
        if (step <= 0 || height <= 1) return;
        for (var row = 0; row < values.Length; row++)
        {
            var y = height * (row + 0.5f);
            Text(labels[row], 0, y - 6);
            var active = Mathf.RoundToInt(values[row] * 28);
            for (var layer = 0; layer < 2; layer++)
            {
                Begin(layer == 0 ? _grid : _ink, Mathf.Max(0.75f, step * 0.72f));
                for (var i = layer == 0 ? active : 0; i < (layer == 0 ? 28 : active); i++)
                {
                    var x = left + (i + 0.5f) * step;
                    Segment(new(x, y - height * 0.22f), new(x, y + height * 0.22f));
                }
                _pen.Stroke();
            }
        }
        Text(filtered ? "−66" : "−60", left, _h - 14);
        Text(filtered ? "−6" : "0", _w - 15, _h - 14);
    }

    static Vector2 DialDirection(float t)
    {
        var a = Mathf.Lerp(-1.06f, 1.06f, t);
        return new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
    }

    void DrawVu()
    {
        var count = _input.Audio.Channels == 2 ? 2 : 1;
        var width = _w / count;
        var r = Mathf.Min(width * 0.46f, (_h - 20) * 0.79f);
        if (r < 2) return;
        for (var ch = 0; ch < count; ch++)
        {
            var center = new Vector2((ch + 0.5f) * width, (_h + r) * 0.5f);
            Begin(_ink);
            for (var i = 0; i <= 32; i++)
            {
                var point = center + DialDirection(i / 32f) * r;
                if (i == 0) _pen.MoveTo(point); else _pen.LineTo(point);
            }
            for (var i = 0; i <= 12; i++)
            {
                var d = DialDirection(i / 12f);
                Segment(center + d * r, center + d * (r + (i % 3 == 0 ? 5 : 2)));
            }
            _pen.Stroke();
            if (r > 30)
            {
                var low = center + DialDirection(0.07f) * (r + 9);
                var zero = center + DialDirection(0.71f) * (r + 9);
                Text("−20", low.x - 6, low.y - 8);
                Text("0", zero.x - 2, zero.y - 9);
            }
            Begin(_ink, 2);
            Segment(center, center + DialDirection(_input.Audio.Needles[ch]) * (r - 2));
            _pen.Stroke();
            Text(count == 1 ? "VU" : ChannelLabels[ch], center.x - 6, center.y + 1);
        }
    }

    static readonly (int a, int b)[] Bones =
    {
        (0,1), (0,2), (1,3), (2,4), (5,6), (5,7), (7,9), (6,8), (8,10),
        (5,11), (6,12), (11,12), (11,13), (13,15), (12,14), (14,16)
    };

    void DrawPose()
    {
        Grid(8, 4);
        if (!_input.HasPose) return;
        var points = _input.Pose.Keypoints;
        var h = Mathf.Min(_h, _w / _input.FrameAspect);
        var w = h * _input.FrameAspect;
        Vector2 Project(Vector2 uv) => new((_w - w) * 0.5f + uv.x * w,
                                           (_h - h) * 0.5f + (1 - uv.y) * h);
        const float threshold = 0.25f;
        Begin(_ink, 1.6f);
        foreach (var (a, b) in Bones)
            if (points[a].Confidence >= threshold && points[b].Confidence >= threshold)
                Segment(Project(points[a].Position), Project(points[b].Position));
        _pen.Stroke();
        Begin(_ink, 3.5f);
        foreach (var joint in points)
            if (joint.Confidence >= threshold)
            {
                var p = Project(joint.Position);
                Segment(p - Vector2.right * 1.7f, p + Vector2.right * 1.7f);
            }
        _pen.Stroke();
    }

    // Each section across the width is an ellipse in depth. Its top follows
    // the two lobes and its bottom tapers to the point, so the wire spacing
    // stays regular through the cleft as the model rotates.
    const int Meridians = 32, Parallels = 24;
    static readonly Vector3[,] Heart = BuildHeart();

    static Vector3[,] BuildHeart()
    {
        var mesh = new Vector3[Parallels + 1, Meridians + 1];
        for (var j = 0; j <= Parallels; j++)
        {
            var u = (j / (float)Parallels - 0.5f) * Mathf.PI;
            var x = Mathf.Sin(u);
            var ax = Mathf.Abs(x);
            var height = Mathf.Cos(u);
            var top = height * (0.42f + 0.78f * (1 - Mathf.Exp(-5 * ax)));
            var bottom = -height * (1 - 0.78f * ax);
            for (var i = 0; i <= Meridians; i++)
            {
                var v = i * 2 * Mathf.PI / Meridians;
                var y = Mathf.Lerp(bottom, top, 0.5f + 0.5f * Mathf.Cos(v)) + 0.2f * ax;
                mesh[j,i] = new(x, y, 0.46f * height * Mathf.Sin(v));
            }
        }
        return mesh;
    }

    void DrawHeart()
    {
        var time = Time.time;
        var center = new Vector2(_w * 0.5f, _h * 0.52f);
        var radius = Mathf.Min(_w * 0.40f, _h * 0.41f);
        var rotation = Quaternion.Euler(12, 18 + 22 * Mathf.Sin(time * 0.35f), -9);
        var pulse = 1 + _input.Audio.Bands[0] * 0.075f;
        Begin(_grid);
        for (var i = 0; i <= 72; i++)
        {
            var a = i * Mathf.PI / 36;
            var orbit = new Vector2(1.19f * Mathf.Cos(a), 0.24f * Mathf.Sin(a) - 0.18f * Mathf.Cos(a));
            var p = center + radius * orbit;
            if (i == 0) _pen.MoveTo(p); else _pen.LineTo(p);
        }
        _pen.Stroke();

        Vector2 Project(int j, int i)
        {
            var v = rotation * Heart[j,i];
            return center + new Vector2(v.x, -v.y) * (radius * pulse / (1 - 0.13f * v.z));
        }
        // Attenuate the far side so that the lattice still reads as a volume
        // when its front and back meridians cross in projection.
        var depth = Quaternion.Inverse(rotation) * Vector3.forward;
        for (var side = 0; side < 2; side++)
        {
            Begin(side == 0 ? _grid : _ink, side == 0 ? 0.75f : 1.05f);
            for (var j = 0; j <= Parallels; j++)
            for (var i = 0; i < Meridians; i++)
            {
                if ((Vector3.Dot(Heart[j,i], depth) > 0) != (side == 1)) continue;
                if (j > 0 && j < Parallels && j % 2 == 0)
                    Segment(Project(j, i), Project(j, i + 1));
                if (i % 2 == 0 && j < Parallels)
                    Segment(Project(j, i), Project(j + 1, i));
            }
            _pen.Stroke();
        }
    }
}

} // namespace Sturm.Dashboard
