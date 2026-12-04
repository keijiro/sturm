using UnityEngine;
using UnityEngine.UIElements;

namespace Sturm.Dashboard {

enum Instrument { Heart, Spectrum, Level, Wave, Bands, Camera, Mask, Pose, Vu }

sealed class DashboardView
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Immutable panel legends.
    static readonly (string title, string unit)[] Legends =
    {
        ("WIRE HEART", "3D"), ("SPECTRUM", "LOG FFT"), ("INPUT LEVEL", "dBFS"),
        ("OSCILLOSCOPE", "CH 1"), ("FILTER BANK", "RMS"), ("VIDEO INPUT", "LUMA"),
        ("PERSON MATTE", "RVM"), ("POSE TRACK", "MOVENET"), ("VU METER", "VU")
    };

    // Both arrangements tile a 12 by 8 grid. The plot only sees its final
    // content rectangle, so a change of emphasis never changes its geometry.
    static readonly RectInt[][] Layouts =
    {
        new RectInt[] { new(0,0,4,5), new(4,0,5,3), new(9,0,3,3), new(4,3,5,2),
                        new(9,3,3,2), new(0,5,3,3), new(3,5,3,3), new(6,5,3,3), new(9,5,3,3) },
        new RectInt[] { new(0,5,3,3), new(3,5,3,3), new(6,5,2,3), new(6,3,6,2),
                        new(10,5,2,3), new(0,0,6,5), new(6,0,3,3), new(9,0,3,3), new(8,5,2,3) }
    };

    readonly VisualElement _stage, _grid;
    readonly MonitorPlot[] _plots = new MonitorPlot[Legends.Length];
    int _layout;

    public DashboardView(VisualElement stage, DashboardController controller)
    {
        _stage = stage;
        _grid = stage.Q("instruments");
        _grid.Clear();
        for (var i = 0; i < Legends.Length; i++)
        {
            var card = new VisualElement();
            card.AddToClassList("instrument");
            card.generateVisualContent += DrawFrame;
            var legend = new VisualElement();
            legend.AddToClassList("legend");
            var title = new Label(Legends[i].title);
            title.AddToClassList("caption");
            var unit = new Label(Legends[i].unit);
            unit.AddToClassList("unit");
            var slashes = new VisualElement { pickingMode = PickingMode.Ignore };
            slashes.AddToClassList("slashes");
            slashes.generateVisualContent += DrawSlashes;
            legend.Add(title);
            legend.Add(unit);
            legend.Add(slashes);
            card.Add(legend);
            _plots[i] = new MonitorPlot((Instrument)i, controller);
            card.Add(_plots[i]);
            _grid.Add(card);
        }
        _grid.RegisterCallback<GeometryChangedEvent>(OnResize);
    }

    public void Release() => _grid.UnregisterCallback<GeometryChangedEvent>(OnResize);
    void OnResize(GeometryChangedEvent evt) => Arrange(evt.newRect.size);

    static void DrawSlashes(MeshGenerationContext context)
    {
        var element = context.visualElement;
        var rect = element.contentRect;
        var rise = rect.height - 2;
        var spacing = (rect.width - 2 - rise) / 2;
        var pen = context.painter2D;
        pen.strokeColor = element.resolvedStyle.color;
        pen.lineWidth = 1;
        pen.BeginPath();
        for (var i = 0; i < 3; i++)
        {
            var x = rect.xMin + 1 + i * spacing;
            pen.MoveTo(new(x, rect.yMax - 1));
            pen.LineTo(new(x + rise, rect.yMin + 1));
        }
        pen.Stroke();
    }

    static void DrawFrame(MeshGenerationContext context)
    {
        var card = context.visualElement;
        // Inset the stroke by half its width so it stays inside the card.
        const float inset = 0.5f;
        var right = card.layout.width - inset;
        var bottom = card.layout.height - inset;
        var limit = (Mathf.Min(right, bottom) - inset) * 0.5f;
        if (limit <= 0) return;
        var cut = Mathf.Min(12, limit);
        var radius = Mathf.Min(6, limit);

        var pen = context.painter2D;
        pen.strokeColor = card.resolvedStyle.borderTopColor;
        pen.lineWidth = 1;
        pen.BeginPath();
        pen.MoveTo(new(inset + cut, inset));
        pen.ArcTo(new(right, inset), new(right, bottom), radius);
        pen.LineTo(new(right, bottom - cut));
        pen.LineTo(new(right - cut, bottom));
        pen.ArcTo(new(inset, bottom), new(inset, inset), radius);
        pen.LineTo(new(inset, inset + cut));
        pen.ClosePath();
        pen.Stroke();
    }

    void Arrange(Vector2 size)
    {
        if (!(size.x > 0 && size.y > 0)) return;
        var portrait = size.y > size.x;
        for (var i = 0; i < _plots.Length; i++)
        {
            var cell = Layouts[_layout][i];
            var x = portrait ? cell.y / 8f : cell.x / 12f;
            var y = portrait ? cell.x / 12f : cell.y / 8f;
            var w = portrait ? cell.height / 8f : cell.width / 12f;
            var h = portrait ? cell.width / 12f : cell.height / 8f;
            var card = _plots[i].parent;
            card.EnableInClassList("compact", w * size.x < 160);
            var style = card.style;
            style.left = x * size.x + 3;
            style.top = y * size.y + 3;
            style.width = Mathf.Max(0, w * size.x - 6);
            style.height = Mathf.Max(0, h * size.y - 6);
        }
    }

    public void SetLook(int layout, bool paper)
    {
        _layout = layout;
        _stage.EnableInClassList("paper", paper);
        Arrange(_grid.contentRect.size);
    }

    public void Refresh()
    {
        foreach (var plot in _plots) plot.Refresh();
    }
}

} // namespace Sturm.Dashboard
