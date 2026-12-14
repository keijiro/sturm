using UnityEngine;
using UnityEngine.UIElements;

namespace Sturm.Dashboard {

sealed class DashboardView
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Immutable panel legends.
    static readonly (string title, string unit)[] Legends =
    {
        ("HEART", "3D"), ("SPECTRUM", "LOG FFT"), ("INPUT LEVEL", "dBFS"),
        ("OSCILLOSCOPE", "CH 1"), ("FILTER BANK", "%"), ("VIDEO INPUT", "LUMA"),
        ("PERSON MATTE", "RVM"), ("POSE TRACK", "MOVENET"), ("VU METER", "VU"),
        ("SPECTROGRAM", "LOG FFT"), ("SPIRAL SCOPE", "CH 1"), ("HUGE HUG", "LOW")
    };

    public AudioHistoryPlots.PageTargets History { get; } = new();

    readonly VisualElement _grid;
    readonly MonitorPlot[] _plots = new MonitorPlot[Legends.Length];
    readonly VisualElement[] _slashes = new VisualElement[Legends.Length];
    readonly Label _modelTitle, _textTitle;
    public bool HasLayout => _cells != null;
    RectInt[] _cells;
    static readonly Vector2Int GridSize = new(4, 3);

    public static RectInt[] CreateInitialLayout()
    {
        var cells = new RectInt[Legends.Length];
        cells[(int)Instrument.Heart] = new(0, 0, 1, 1);
        cells[(int)Instrument.Wave] = new(1, 0, 1, 1);
        cells[(int)Instrument.Mask] = new(2, 0, 1, 1);
        cells[(int)Instrument.Camera] = new(3, 0, 1, 2);
        cells[(int)Instrument.Level] = new(0, 1, 1, 1);
        cells[(int)Instrument.Bands] = new(1, 1, 1, 1);
        cells[(int)Instrument.Pose] = new(2, 1, 1, 1);
        cells[(int)Instrument.Spectrum] = new(0, 2, 2, 1);
        cells[(int)Instrument.Vu] = new(2, 2, 1, 1);
        cells[(int)Instrument.HugeHug] = new(3, 2, 1, 1);
        return cells;
    }

    public static RectInt[] GenerateLayout(System.Random random)
    {
        var cells = new RectInt[Legends.Length];
        // Covering the four corners takes four distinct panels at the 2×2 limit.
        var count = random.Next(4, cells.Length + 1);
        do
        {
            SplitGrid(random, cells, count);
        }
        while (System.Array.Exists(cells, NeedsSplit));

        // Reshuffle only the assignments so required panels do not bias
        // the panel count or the shape of the layout.
        do
        {
            for (var i = cells.Length - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (cells[i], cells[j]) = (cells[j], cells[i]);
            }
        }
        while (cells[(int)Instrument.Heart].width == 0 ||
               cells[(int)Instrument.HugeHug].width == 0 ||
               cells[(int)Instrument.Camera].width == 0);
        return cells;
    }

    // Portrait transposes the same layout on resize. Check both orientations
    // so a single row can never span more than half the visible columns.
    static bool NeedsSplit(RectInt cell)
      => cell.width > 2 || cell.height > 2
      || (cell.height == 1 && cell.width * 2 > GridSize.x)
      || (cell.width == 1 && cell.height * 2 > GridSize.y);

    static void SplitGrid(System.Random random, RectInt[] cells, int count)
    {
        cells[0] = new RectInt(Vector2Int.zero, GridSize);
        for (var i = 1; i < count; i++)
        {
            // Give oversized panels the remaining cuts before subdividing smaller ones.
            var index = System.Array.FindIndex(cells, 0, i, NeedsSplit);
            if (index < 0)
            {
                index = 0;
                for (var j = 1; j < i; j++)
                    if (cells[j].width * cells[j].height > cells[index].width * cells[index].height)
                        index = j;
            }

            var cell = cells[index];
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
            cells[index] = cell;
            cells[i] = rest;
        }
    }

    public DashboardView(VisualElement viewport, DashboardController controller)
    {
        _grid = new VisualElement { usageHints = UsageHints.DynamicTransform };
        _grid.StretchToParentSize();
        viewport.Add(_grid);
        for (var i = 0; i < Legends.Length; i++)
        {
            var card = new VisualElement();
            card.AddToClassList("instrument");
            card.generateVisualContent += DrawFrame;
            var legend = new VisualElement();
            legend.AddToClassList("legend");
            var title = new Label(Legends[i].title);
            if (i == (int)Instrument.Heart) _modelTitle = title;
            if (i == (int)Instrument.HugeHug) _textTitle = title;
            title.AddToClassList("caption");
            var unit = new Label(Legends[i].unit);
            unit.AddToClassList("unit");
            var slashes = new VisualElement { pickingMode = PickingMode.Ignore };
            slashes.AddToClassList("slashes");
            slashes.generateVisualContent += DrawSlashes;
            _slashes[i] = slashes;
            legend.Add(title);
            legend.Add(unit);
            legend.Add(slashes);
            card.Add(legend);
            _plots[i] = new MonitorPlot((Instrument)i, controller, History);
            card.Add(_plots[i]);
            _grid.Add(card);
        }
        _grid.RegisterCallback<GeometryChangedEvent>(OnResize);
    }

    public void Release()
    {
        _grid.UnregisterCallback<GeometryChangedEvent>(OnResize);
        _grid.RemoveFromHierarchy();
        History.Release();
    }

    public void SetVisible(bool visible)
    {
        _grid.style.visibility = visible ? Visibility.Visible : Visibility.Hidden;
        if (!visible) History.Release();
    }

    public void Move(Vector2 offset) => _grid.style.translate =
        new Translate(Length.Percent(100 * offset.x), Length.Percent(100 * offset.y));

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
        if (_cells == null || !(size.x > 0 && size.y > 0)) return;
        var portrait = size.y > size.x;
        for (var i = 0; i < _plots.Length; i++)
        {
            var cell = _cells[i];
            if (cell.width == 0) continue;
            var x = portrait ? cell.y / (float)GridSize.y : cell.x / (float)GridSize.x;
            var y = portrait ? cell.x / (float)GridSize.x : cell.y / (float)GridSize.y;
            var w = portrait ? cell.height / (float)GridSize.y : cell.width / (float)GridSize.x;
            var h = portrait ? cell.width / (float)GridSize.x : cell.height / (float)GridSize.y;
            var card = _plots[i].parent;
            card.EnableInClassList("compact", w * size.x < 160);
            var style = card.style;
            style.left = x * size.x + 3;
            style.top = y * size.y + 3;
            style.width = Mathf.Max(0, w * size.x - 6);
            style.height = Mathf.Max(0, h * size.y - 6);
        }
    }

    public void SetLayout(RectInt[] cells, Instrument model, PanelSet set)
    {
        _plots[(int)Instrument.Heart].SetModel(model);
        _modelTitle.text = model switch
        {
            Instrument.Handshake => "HANDSHAKE",
            Instrument.Friends => "FRIENDS",
            Instrument.Cake => "CAKE",
            Instrument.Lipstick => "LIPSTICK",
            Instrument.WineBottle => "WINE BOTTLE",
            Instrument.ToyCar => "TOY CAR",
            Instrument.Blocks => "BLOCKS",
            Instrument.TeddyBear => "TEDDY BEAR",
            _ => Legends[(int)Instrument.Heart].title
        };
        _plots[(int)Instrument.HugeHug].PanelSet = set;
        _textTitle.text = set switch
        {
            PanelSet.Woman => "WOMAN S",
            PanelSet.Toy => "TOYHOLIC",
            _ => Legends[(int)Instrument.HugeHug].title
        };
        _cells = cells;
        for (var i = 0; i < _plots.Length; i++)
            _plots[i].parent.style.display = cells[i].width > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        Arrange(_grid.contentRect.size);
    }

    public void Refresh()
    {
        if (!HasLayout) return;
        for (var i = 0; i < _plots.Length; i++)
        {
            if (_cells[i].width == 0) continue;
            // Both custom strokes sample their animated palette colors when they draw.
            _plots[i].parent.MarkDirtyRepaint();
            _slashes[i].MarkDirtyRepaint();
            _plots[i].Refresh();
        }
    }
}

} // namespace Sturm.Dashboard
