using UnityEngine;
using UnityEngine.UIElements;

namespace Sturm.Dashboard {

public enum Instrument { Heart, Spectrum, Level, Wave, Bands, Camera, Mask, Pose, Vu, Spectrogram, Spiral, HugeHug, Dove, Handshake, Smiley, Friends,
                         Cake, Lipstick, WineBottle, Rainbow, ThumbsUp, Music, ToyCar, Blocks, TeddyBear }

public static class InstrumentExtensions
{
    public static bool IsModel(this Instrument kind)
      => kind is Instrument.Heart or Instrument.Dove or Instrument.Handshake or Instrument.Smiley or Instrument.Friends
              or Instrument.Cake or Instrument.Lipstick or Instrument.WineBottle
              or Instrument.ToyCar or Instrument.Blocks or Instrument.TeddyBear
              or Instrument.Rainbow or Instrument.ThumbsUp or Instrument.Music;
}

public sealed class MonitorPlot : VisualElement
{
    readonly Instrument _kind;
    readonly HeartMonitor _monitor;
    internal PanelSet PanelSet { get; set; }
    readonly MonitorController _input;
    readonly Image _image;
    readonly bool _compact;
    readonly AudioHistoryPlots.PageTargets _history;
    Painter2D _pen;
    MeshGenerationContext _context;
    Color _ink, _grid;
    float _w, _h;
    float _hugLevel, _hugPhase;

    internal MonitorPlot(Instrument kind, DashboardController input, AudioHistoryPlots.PageTargets history)
        : this(kind, input, ScaleMode.ScaleAndCrop) => _history = history;

    public MonitorPlot(Instrument kind, MonitorController input, ScaleMode scaleMode = ScaleMode.ScaleAndCrop,
                       bool compact = false)
    {
        _kind = kind;
        _compact = compact;
        _input = input;
        if (kind.IsModel())
        {
            _monitor = input.CreateMonitor();
            SetModel(kind);
        }
        pickingMode = PickingMode.Ignore;
        AddToClassList("plot");
        var history = kind == Instrument.Spectrogram || kind == Instrument.Spiral;
        if (history || kind.IsModel() || kind == Instrument.Camera || kind == Instrument.Mask)
        {
            _image = new Image { scaleMode = history ? ScaleMode.StretchToFill : scaleMode,
                                 pickingMode = PickingMode.Ignore };
            _image.AddToClassList(history ? "history-image" : "dithered-image");
            if (kind == Instrument.Mask) _image.AddToClassList("person-matte");
            _image.StretchToParentSize();
            Add(_image);
        }
        else
            generateVisualContent += Draw;
    }

    internal void SetModel(Instrument kind)
      => _monitor.SetModel(_input.GetModel(kind), kind is Instrument.ToyCar or Instrument.TeddyBear);

    public void Refresh()
    {
        // Image's custom USS tint doesn't animate. Follow the plot's interpolated ink.
        if (_history != null && _image != null) _image.tintColor = resolvedStyle.color;
        if (_kind == Instrument.Spectrogram || _kind == Instrument.Spiral)
        {
            if (panel == null) return;
            var size = Vector2Int.RoundToInt(contentRect.size * scaledPixelsPerPoint);
            _image.image = _history.GetImage(_kind, size);
            return;
        }
        if (_kind == Instrument.HugeHug)
        {
            _hugLevel = _input.Audio.Channels > 0 ? Mathf.Clamp01(_input.BandLevels.x) : 0;
            // Integrate speed so a sudden bass hit doesn't skip part of the wave.
            _hugPhase = Mathf.Repeat(_hugPhase + 12 * _hugLevel * Time.deltaTime, 2 * Mathf.PI);
        }
        if (_image != null)
            _image.image = _kind switch
            {
                _ when _kind.IsModel() => _input.GetModelImage(_monitor),
                Instrument.Camera => _input.CameraImage,
                _ => _input.MaskImage
            };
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
            case Instrument.Spectrum: DrawSpectrum(); break;
            case Instrument.Wave: DrawWave(); break;
            case Instrument.Level: DrawMeters(false); break;
            case Instrument.Bands: DrawMeters(true); break;
            case Instrument.Vu: DrawVu(); break;
            case Instrument.Pose: DrawPose(); break;
            case Instrument.HugeHug: DrawBassText(); break;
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

    void Text(string value, float x, float y)
        => _context.DrawText(value, new Vector2(x, y), _compact ? 11 : 15, _ink, null);

    void DrawSpectrum()
    {
        var bins = _input.Audio.Spectrum;
        var count = _compact ? bins.Length / 2 : bins.Length;
        var step = _w / count;
        var bottom = _h - 15;
        Begin(_ink, Mathf.Max(1, step * 0.67f));
        for (var i = 0; i < count; i++)
        {
            var peak = _compact ? Mathf.Max(bins[2 * i], bins[2 * i + 1]) : bins[i];
            var x = (i + 0.5f) * step;
            Segment(new(x, bottom), new(x, bottom - 1 - peak * (bottom - 3)));
        }
        _pen.Stroke();
        Text("LOW", 1, bottom + 1);
        Text("HIGH", _w - (_compact ? 30 : 26), bottom + 1);
    }

    void DrawWave()
    {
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
        var bands = _input.BandLevels;
        var labels = filtered ? BandLabels : ChannelLabels;
        var left = filtered ? (_compact ? 31 : 33) : 18;
        var height = (_h - 16) / labels.Length;
        var step = (_w - left - 2) / 28;
        if (step <= 0 || height <= 1) return;
        for (var row = 0; row < labels.Length; row++)
        {
            var y = height * (row + 0.5f);
            Text(labels[row], 0, y - (_compact ? 7 : 6));
            var level = filtered ? bands[row] : _input.Audio.Levels[row];
            var active = Mathf.RoundToInt(level * 28);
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
        Text(filtered ? "0" : "−60", left, _h - 14);
        var rightInset = filtered ? (_compact ? 32 : 42) : (_compact ? 18 : 15);
        Text(filtered ? "100%" : "0", _w - rightInset, _h - 14);
    }

    // Each path is an open monoline stroke. The h ascender and the g
    // descender extend past the shared x-height to keep the lowercase forms clear.
    static readonly Vector2[] HStem = { new(0, 0), new(0, 3), new(0, 6) };
    static readonly Vector2[] HShoulder = { new(0, 3), new(1, 2), new(4, 2), new(5, 3), new(5, 6) };
    static readonly Vector2[] UStroke = { new(0, 2), new(0, 5), new(1, 6), new(4, 6), new(5, 5), new(5, 2) };
    static readonly Vector2[] GStroke = { new(5, 5), new(5, 2), new(1, 2), new(0, 3), new(0, 5), new(1, 6),
                                          new(4, 6), new(5, 5), new(5, 7), new(4, 8), new(1, 8) };
    static readonly Vector2[] EStroke = { new(0, 4), new(5, 4), new(5, 3), new(4, 2), new(1, 2),
                                          new(0, 3), new(0, 5), new(1, 6), new(5, 6) };

    static readonly Vector2[] WStroke = { new(0, 2), new(1, 6), new(2.5f, 4), new(4, 6), new(5, 2) };
    static readonly Vector2[] OStroke = { new(1, 2), new(4, 2), new(5, 3), new(5, 5), new(4, 6),
                                          new(1, 6), new(0, 5), new(0, 3), new(1, 2) };
    static readonly Vector2[] MStroke = { new(0, 6), new(0, 2), new(1.5f, 2), new(2.5f, 3), new(2.5f, 6) };
    static readonly Vector2[] MShoulder = { new(2.5f, 3), new(3.5f, 2), new(4, 2), new(5, 3), new(5, 6) };
    static readonly Vector2[] AStem = { new(5, 2), new(5, 4), new(5, 6) };
    static readonly Vector2[] NStroke = { new(0, 6), new(0, 2), new(0, 3), new(1, 2),
                                          new(4, 2), new(5, 3), new(5, 6) };
    static readonly Vector2[] SStroke = { new(5, 1), new(4, 0), new(1, 0), new(0, 1), new(0, 2),
                                          new(1, 3), new(4, 3), new(5, 4), new(5, 5), new(4, 6),
                                          new(1, 6), new(0, 5) };

    static readonly Vector2[] TStem = { new(2, 0), new(2, 2), new(2, 5), new(3, 6), new(5, 6) };
    static readonly Vector2[] TBar = { new(0, 2), new(2, 2), new(5, 2) };
    static readonly Vector2[] YStroke = { new(0, 2), new(2.5f, 6), new(1.5f, 8), new(0, 8) };
    static readonly Vector2[] YArm = { new(2.5f, 6), new(5, 2) };
    static readonly Vector2[] LStroke = { new(0, 0), new(0, 5), new(1, 6), new(2, 6) };
    static readonly Vector2[] IStroke = { new(0, 2), new(0, 6) };
    static readonly Vector2[] IDot = { new(0, 0), new(0, 0.7f) };
    static readonly Vector2[] CStroke = { new(5, 3), new(4, 2), new(1, 2), new(0, 3),
                                          new(0, 5), new(1, 6), new(4, 6), new(5, 5) };

    void DrawBassText()
    {
        var woman = PanelSet == PanelSet.Woman;
        var halfWidth = woman ? 16.5f : 13;
        var scale = Mathf.Min(_w / (woman ? 56 : 45), _h / 21);
        var center = new Vector2(_w, _h) * 0.5f;
        if (PanelSet == PanelSet.Toy) center.x = _w - 22.5f * scale;

        void Stroke(Vector2[] points, float x, float y)
        {
            for (var i = 0; i < points.Length; i++)
            {
                var p = points[i] + new Vector2(x, y);
                // A shared field keeps stroke junctions attached as the letters buckle.
                var dx = 1.45f * Mathf.Sin(0.48f * p.y + 0.21f * p.x + _hugPhase);
                var dy = 1.15f * Mathf.Sin(0.44f * p.x - 0.26f * p.y - _hugPhase);
                var point = center + scale * new Vector2(1.5f * (p.x - halfWidth + _hugLevel * dx), p.y - 9 + _hugLevel * dy);
                if (i == 0) _pen.MoveTo(point); else _pen.LineTo(point);
            }
        }

        Begin(_ink, scale * 0.36f);
        void Hug(float x, float y)
        {
            Stroke(HStem, x, y);
            Stroke(HShoulder, x, y);
            Stroke(UStroke, x + 7, y);
            Stroke(GStroke, x + 14, y);
        }
        if (PanelSet == PanelSet.Toy)
        {
            Stroke(TStem, 7, 0);
            Stroke(TBar, 7, 0);
            Stroke(OStroke, 14, 0);
            Stroke(YStroke, 21, 0);
            Stroke(YArm, 21, 0);
            Stroke(HStem, 0, 10);
            Stroke(HShoulder, 0, 10);
            Stroke(OStroke, 7, 10);
            Stroke(LStroke, 14, 10);
            Stroke(IStroke, 18, 10);
            Stroke(IDot, 18, 10);
            Stroke(CStroke, 21, 10);
        }
        else if (woman)
        {
            Stroke(WStroke, 0, 0);
            Stroke(OStroke, 7, 0);
            Stroke(MStroke, 14, 0);
            Stroke(MShoulder, 14, 0);
            Stroke(OStroke, 21, 0);
            Stroke(AStem, 21, 0);
            Stroke(NStroke, 28, 0);
            Stroke(SStroke, 28, 10);
        }
        else
        {
            Hug(0, 0);
            Stroke(EStroke, 21, 0);
            Hug(7, 10);
        }
        _pen.Stroke();
    }

    static Vector2 DialDirection(float t)
    {
        var a = Mathf.Lerp(-1.06f, 1.06f, t);
        return new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
    }

    void DrawVu()
    {
        var count = _input.Audio.Channels > 0 ? ChannelLabels.Length : 1;
        var width = _w / count;
        // On the small desktop the ticks and scale sit above the arc, and
        // the channel caption needs a full line below the needle pivot.
        var r = _compact ? Mathf.Min(width * 0.42f, _h - 32)
                         : Mathf.Min(width * 0.46f, (_h - 20) * 0.79f);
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
            if (r > (_compact ? 20 : 30))
            {
                var low = center + DialDirection(0.07f) * (r + 9);
                var zero = center + DialDirection(0.71f) * (r + 9);
                Text("−20", _compact ? Mathf.Max(ch * width, low.x - 10) : low.x - 6, low.y - (_compact ? 12 : 8));
                Text("0", zero.x - 2, zero.y - (_compact ? 12 : 9));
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
}

} // namespace Sturm.Dashboard
