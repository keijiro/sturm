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
    readonly Label _date, _clock;
    readonly MonitorPlot[] _plots = new MonitorPlot[Legends.Length];
    int _layout;

    public DashboardView(VisualElement stage, DashboardController controller)
    {
        _stage = stage;
        _date = stage.Q<Label>("date");
        _clock = stage.Q<Label>("clock");
        _grid = stage.Q("instruments");
        _grid.Clear();
        for (var i = 0; i < Legends.Length; i++)
        {
            var card = new VisualElement();
            card.AddToClassList("instrument");
            var legend = new VisualElement();
            legend.AddToClassList("legend");
            var title = new Label(Legends[i].title);
            title.AddToClassList("caption");
            var unit = new Label(Legends[i].unit);
            unit.AddToClassList("unit");
            legend.Add(title);
            legend.Add(unit);
            card.Add(legend);
            _plots[i] = new MonitorPlot((Instrument)i, controller);
            card.Add(_plots[i]);
            _grid.Add(card);
        }
        _grid.RegisterCallback<GeometryChangedEvent>(OnResize);
    }

    public void Release() => _grid.UnregisterCallback<GeometryChangedEvent>(OnResize);
    void OnResize(GeometryChangedEvent evt) => Arrange(evt.newRect.size);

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
            card.EnableInClassList("compact", w * size.x < 135);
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

    public void SetClock(string date, string time) => (_date.text, _clock.text) = (date, time);

    public void Refresh()
    {
        foreach (var plot in _plots) plot.Refresh();
    }
}

} // namespace Sturm.Dashboard
