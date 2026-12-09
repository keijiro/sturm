using Sturm.Dashboard;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sturm.Retro {

sealed class RetroWindow : VisualElement
{
    public Instrument Kind { get; }
    public Vector2 Offset { get; set; }
    public Rect Frame { get; private set; }

    readonly Rect _placement;
    readonly MonitorPlot _plot;
    readonly MonitorController _input;
    readonly Label _status;
    readonly string _legend;

    float? _nextHop;
    bool _hopping;
    float _hopStart, _hopDuration;
    int _hopFrom, _hopTo, _hopHeight;

    public RetroWindow(Instrument kind, string title, string legend, Rect placement, MonitorController input)
    {
        (Kind, _legend, _placement, _input) = (kind, legend, placement, input);
        AddToClassList("window");
        AddPart(this, "shadow");
        var frame = AddPart(this, "frame");
        var bar = AddPart(frame, "title-bar");
        var stripes = AddPart(bar, "stripes");
        for (var i = 0; i < 6; i++) AddPart(stripes, "stripe");
        var caption = new Label(title);
        caption.AddToClassList("window-title");
        bar.Add(caption);

        var fit = kind.IsModel() ? ScaleMode.ScaleToFit : ScaleMode.ScaleAndCrop;
        _plot = new MonitorPlot(kind, input, fit, compact: true);
        if (kind is Instrument.Wave or Instrument.Pose or Instrument.Spectrum)
            _plot.AddToClassList("graticule");
        if (kind.IsModel() || kind is Instrument.Camera or Instrument.Mask)
            _plot.AddToClassList("picture");
        frame.Add(_plot);
        var strip = AddPart(frame, "status-strip");
        _status = new Label(legend);
        strip.Add(_status);
        AddPart(strip, "grip");
    }

    static VisualElement AddPart(VisualElement parent, string styleClass)
    {
        var element = new VisualElement();
        element.AddToClassList(styleClass);
        parent.Add(element);
        return element;
    }

    public Vector2 DefaultAnchor(Vector2 size)
      => size.y > size.x ? new Vector2(_placement.y, _placement.x) : _placement.position;

    public Rect FrameAt(Vector2 size, Vector2 offset)
    {
        var portrait = size.y > size.x;
        var desk = new Vector2(size.x - Mathf.Min(82, size.x * 0.12f), size.y);
        var w = Mathf.Min(desk.x, Mathf.Max(180, desk.x * _placement.width * (portrait ? 1.65f : 1)));
        // Reserve a row for each meter and its scale inside the window chrome.
        var minHeight = Kind switch
        {
            Instrument.Level => 116,
            Instrument.Bands => 132,
            Instrument.Vu => 136,
            _ => 100
        };
        var h = Mathf.Min(desk.y, Mathf.Max(minHeight, desk.y * _placement.height * (portrait ? 0.73f : 1)));
        var anchor = DefaultAnchor(size);
        var x = Mathf.Lerp(0, desk.x - w, anchor.x + offset.x);
        var y = Mathf.Lerp(0, desk.y - h, anchor.y + offset.y);
        return new Rect(Mathf.Round(x), Mathf.Round(y), Mathf.Round(w), Mathf.Round(h));
    }

    public void Place(Vector2 size)
    {
        if (!(size.x > 0 && size.y > 0)) return;
        Frame = FrameAt(size, Offset);
        style.width = Frame.width;
        style.height = Frame.height;
        style.left = Frame.x;
        style.top = Frame.y;
    }

    public void ResetDance()
    {
        _nextHop = null;
        _hopping = false;
        _hopTo = 0;
        style.translate = Translate.None();
    }

    public void UpdateDance(float now, bool enabled)
    {
        if (!_hopping)
        {
            if (!enabled)
            {
                _nextHop = null;
                return;
            }

            // Start each window at a different point in the beat.
            _nextHop ??= now + Random.Range(0f, 0.5f);
            if (now < _nextHop.Value) return;
            // A step spans one beat at roughly 120 BPM, including the rest
            // after landing. Each window varies its own takeoff interval.
            _nextHop = now + Random.Range(0.45f, 0.55f);
            _hopStart = now;
            _hopDuration = Random.Range(0.23f, 0.36f);
            _hopHeight = Random.Range(4, 10);
            _hopFrom = _hopTo;
            var right = _hopFrom == 0 ? Random.value < 0.5f : _hopFrom < 0;
            _hopTo = Random.Range(3, 9) * (right ? 1 : -1);
            _hopping = true;
        }

        var t = Mathf.Clamp01((now - _hopStart) / _hopDuration);
        var x = Mathf.Round(Mathf.Lerp(_hopFrom, _hopTo, t));
        var y = Mathf.Round(-4 * _hopHeight * t * (1 - t));
        style.translate = new Translate(x, y);
        if (t >= 1) _hopping = false;
    }

    public void Refresh()
    {
        var status = Kind switch
        {
            Instrument.Camera or Instrument.Mask when _input.CameraImage == null => "Waiting for video",
            Instrument.Pose when !_input.HasPose => "Waiting for tracking",
            Instrument.Camera or Instrument.Mask or Instrument.Pose => _legend,
            _ when Kind.IsModel() => _legend,
            _ when _input.Audio.Channels == 0 => "Waiting for audio",
            _ => _legend
        };
        if (_status.text != status) _status.text = status;
        _plot.Refresh();
    }
}

} // namespace Sturm.Retro
