using UnityEngine;
using UnityEngine.UIElements;

namespace Sturm.Dashboard {

sealed class DashboardView
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Immutable panel legends.
    static readonly (string title, string unit)[] Legends =
    {
        ("HEART", "3D"), ("SPECTRUM", "LOG FFT"), ("INPUT LEVEL", "dBFS"),
        ("OSCILLOSCOPE", "CH 1"), ("FILTER BANK", "RMS"), ("VIDEO INPUT", "LUMA"),
        ("PERSON MATTE", "RVM"), ("POSE TRACK", "MOVENET"), ("VU METER", "VU"),
        ("SPECTROGRAM", "LOG FFT"), ("SPIRAL SCOPE", "CH 1")
    };

    // Both arrangements tile a 12 by 10 grid. The plot only sees its final
    // content rectangle, so a change of emphasis never changes its geometry.
    static readonly RectInt[][] Layouts =
    {
        new RectInt[] { new(0,0,3,4), new(0,4,4,3), new(8,4,2,3), new(4,4,4,3),
                        new(10,4,2,3), new(0,7,3,3), new(3,7,3,3), new(6,7,3,3),
                        new(9,7,3,3), new(3,0,5,4), new(8,0,4,4) },
        new RectInt[] { new(0,4,3,3), new(0,7,3,3), new(6,7,2,3), new(3,7,3,3),
                        new(8,7,2,3), new(0,0,5,4), new(5,0,3,4), new(8,0,4,4),
                        new(10,7,2,3), new(3,4,5,3), new(8,4,4,3) }
    };

    readonly VisualElement _stage, _grid;
    readonly MonitorPlot[] _plots = new MonitorPlot[Legends.Length];
    RectInt[] _cells = Layouts[0];
    Vector2Int _gridSize = new(12, 10);
    static readonly Vector2Int RandomGridSize = new(4, 3);

    public static RectInt[] GenerateLayout(System.Random random)
    {
        // Splitting occupied rectangles keeps every tile covered, even when
        // a single instrument spans several rows or columns.
        var cells = new RectInt[Legends.Length];
        cells[0] = new RectInt(Vector2Int.zero, RandomGridSize);
        var count = random.Next(3, cells.Length + 1);
        for (var i = 1; i < count; i++)
        {
            var largest = 0;
            for (var j = 1; j < i; j++)
                if (cells[j].width * cells[j].height > cells[largest].width * cells[largest].height)
                    largest = j;

            var cell = cells[largest];
            var rest = cell;
            if (cell.height == 1 || (cell.width > 1 && random.Next(2) == 0))
            {
                cell.width = random.Next(1, cell.width);
                rest.xMin = cell.xMax;
            }
            else
            {
                cell.height = random.Next(1, cell.height);
                rest.yMin = cell.yMax;
            }
            cells[largest] = cell;
            cells[i] = rest;
        }

        // Reshuffle only the instrument assignments so requiring a video
        // panel doesn't bias the panel count or the shape of the layout.
        do
        {
            for (var i = cells.Length - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (cells[i], cells[j]) = (cells[j], cells[i]);
            }
        }
        while (cells[(int)Instrument.Camera].width == 0 && cells[(int)Instrument.Mask].width == 0);
        return cells;
    }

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
            var cell = _cells[i];
            if (cell.width == 0) continue;
            var x = portrait ? cell.y / (float)_gridSize.y : cell.x / (float)_gridSize.x;
            var y = portrait ? cell.x / (float)_gridSize.x : cell.y / (float)_gridSize.y;
            var w = portrait ? cell.height / (float)_gridSize.y : cell.width / (float)_gridSize.x;
            var h = portrait ? cell.width / (float)_gridSize.x : cell.height / (float)_gridSize.y;
            var card = _plots[i].parent;
            card.EnableInClassList("compact", w * size.x < 160);
            var style = card.style;
            style.left = x * size.x + 3;
            style.top = y * size.y + 3;
            style.width = Mathf.Max(0, w * size.x - 6);
            style.height = Mathf.Max(0, h * size.y - 6);
        }
    }

    public void SetLook(int layout, RectInt[] randomCells, bool paper)
    {
        _cells = randomCells ?? Layouts[layout];
        _gridSize = randomCells != null ? RandomGridSize : new Vector2Int(12, 10);
        for (var i = 0; i < _plots.Length; i++)
            _plots[i].parent.style.display = _cells[i].width > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        _stage.EnableInClassList("paper", paper);
        Arrange(_grid.contentRect.size);
    }

    public void Refresh()
    {
        for (var i = 0; i < _plots.Length; i++)
            if (_cells[i].width > 0) _plots[i].Refresh();
    }
}

} // namespace Sturm.Dashboard
