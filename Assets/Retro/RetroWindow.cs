using Sturm.Dashboard;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sturm.Retro {

sealed class RetroWindow : VisualElement
{
    public Instrument Kind { get; }
    public Vector2 Offset { get; set; }

    readonly Rect _placement;
    readonly MonitorPlot _plot;
    readonly MonitorController _input;
    readonly Label _status;
    readonly string _legend;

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

        var fit = kind == Instrument.Heart ? ScaleMode.ScaleToFit : ScaleMode.ScaleAndCrop;
        _plot = new MonitorPlot(kind, input, fit, compact: true);
        if (kind is Instrument.Wave or Instrument.Pose or Instrument.Spectrum)
            _plot.AddToClassList("graticule");
        if (kind is Instrument.Heart or Instrument.Camera or Instrument.Mask)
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

    public void Place(Vector2 size)
    {
        if (!(size.x > 0 && size.y > 0)) return;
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
        var anchor = portrait ? new Vector2(_placement.y, _placement.x) : _placement.position;
        style.width = Mathf.Round(w);
        style.height = Mathf.Round(h);
        style.left = Mathf.Round(Mathf.Lerp(0, desk.x - w, anchor.x + Offset.x));
        style.top = Mathf.Round(Mathf.Lerp(0, desk.y - h, anchor.y + Offset.y));
    }

    public void Refresh()
    {
        var status = Kind switch
        {
            Instrument.Camera or Instrument.Mask when _input.CameraImage == null => "Waiting for video",
            Instrument.Pose when !_input.HasPose => "Waiting for tracking",
            Instrument.Heart or Instrument.Camera or Instrument.Mask or Instrument.Pose => _legend,
            _ when _input.Audio.Channels == 0 => "Waiting for audio",
            _ => _legend
        };
        if (_status.text != status) _status.text = status;
        _plot.Refresh();
    }
}

} // namespace Sturm.Retro
