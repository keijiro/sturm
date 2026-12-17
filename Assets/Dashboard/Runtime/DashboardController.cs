using Sturm.Common;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Sturm.Dashboard {

enum PanelSet { Hug, Woman, Toy }

public sealed class DashboardController : MonitorController
{
    float ScrollDuration => _set == PanelSet.Woman ? 0.582f : 0.825f;

    [SerializeField, HideInInspector] Shader _audioPlotShader = null;

    [SerializeField] GameObject _friends = null;
    [SerializeField] GameObject _cake = null, _lipstick = null, _wineBottle = null;
    [SerializeField] GameObject _toyCar = null, _blocks = null, _teddyBear = null;

    readonly Instrument[] _hugModels = { Instrument.Heart, Instrument.Handshake, Instrument.Friends };

    readonly Instrument[] _womanModels =
      { Instrument.Heart, Instrument.Cake, Instrument.Lipstick, Instrument.WineBottle };

    readonly Instrument[] _toyModels =
      { Instrument.Heart, Instrument.ToyCar, Instrument.Blocks, Instrument.TeddyBear };

    AudioHistoryPlots _audioPlots;

    VisualElement _stage;
    DashboardView _current, _next;
    readonly System.Collections.Generic.Queue<Vector2> _directions = new();
    readonly System.Random _random = new();
    RectInt[] _layout;
    Instrument _model;
    PanelSet _set;
    PanelSet? _opening;
    Vector2 _direction;
    double _scrollStart;
    readonly string[] _palettes = { "Crimson", "Gray", "Mulberry", "Candy" };
    int _palette = 1; // Start in Gray.

    protected override void OnEnable()
    {
        RegisterModel(Instrument.Friends, _friends);
        RegisterModel(Instrument.Cake, _cake);
        RegisterModel(Instrument.Lipstick, _lipstick);
        RegisterModel(Instrument.WineBottle, _wineBottle);
        RegisterModel(Instrument.ToyCar, _toyCar);
        RegisterModel(Instrument.Blocks, _blocks);
        RegisterModel(Instrument.TeddyBear, _teddyBear);
        _audioPlots = new AudioHistoryPlots(_audioPlotShader, Audio);
        Audio.WaveReceived += _audioPlots.AppendWave;
        _layout = null;
        _opening = null;
        Button PanelButton(PanelSet set) => new Button(() => SelectSet(set)) { text = set.ToString() };
        EffectControls = new[]
        {
            AppView.ControlGroup("PANELS", PanelButton(PanelSet.Hug),
                                 PanelButton(PanelSet.Toy), PanelButton(PanelSet.Woman))
        };
        var labels = System.Array.ConvertAll(_palettes, name => name switch
        {
            "Mulberry" => name + " (Z)",
            "Candy" => name + " (X)",
            _ => name
        });
        Controls.SetEffects(labels, "PALETTE", controlsFirst: true);
        Controls.EffectSelected += SelectPalette;
        Controls.SetSelectedEffect(_palette);
        base.OnEnable();
    }

    protected override void BindView(VisualElement stage)
    {
        _stage = stage;
        var viewport = stage.Q("instruments");
        _current = new DashboardView(viewport, this);
        _next = new DashboardView(viewport, this);
        if (_layout != null) _current.SetLayout(_layout, _model, _set);
        _current.SetVisible(_layout != null);
        _next.SetVisible(false);
        _stage.AddToClassList(_palettes[_palette]);
    }

    protected override void RefreshView()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.zKey.wasPressedThisFrame) SelectPalette(System.Array.IndexOf(_palettes, "Mulberry"));
        if (kb.xKey.wasPressedThisFrame) SelectPalette(System.Array.IndexOf(_palettes, "Candy"));

        if (_current == null || !_current.HasLayout) return;
        // The next page enters from the arrow's edge. UI Toolkit's Y axis points down.
        if (kb.upArrowKey.wasPressedThisFrame) _directions.Enqueue(Vector2.up);
        if (kb.downArrowKey.wasPressedThisFrame) _directions.Enqueue(Vector2.down);
        if (kb.leftArrowKey.wasPressedThisFrame) _directions.Enqueue(Vector2.right);
        if (kb.rightArrowKey.wasPressedThisFrame) _directions.Enqueue(Vector2.left);
    }

    void SelectSet(PanelSet set)
    {
        var palette = set switch
        {
            PanelSet.Woman => "Mulberry",
            PanelSet.Toy => "Gray",
            _ => "Crimson"
        };
        SelectPalette(System.Array.IndexOf(_palettes, palette));
        _directions.Clear();
        _opening = set;
    }

    void SelectPalette(int index)
    {
        _stage?.RemoveFromClassList(_palettes[_palette]);
        _palette = index;
        _stage?.AddToClassList(_palettes[index]);
        Controls.SetSelectedEffect(index);
    }

    void LateUpdate()
    {
        var now = Time.unscaledTimeAsDouble;
        if (_current != null) UpdateScroll(now);
        _audioPlots.Render(Audio, now, _current?.History, _direction != Vector2.zero ? _next.History : null);
    }

    void UpdateScroll(double now)
    {
        if (_direction == Vector2.zero && (_opening.HasValue || _directions.Count > 0))
        {
            if (_opening is PanelSet set)
            {
                _set = set;
                _opening = null;
                _direction = Vector2.down;
                _layout = DashboardView.CreateInitialLayout();
                _model = Instrument.Heart;
            }
            else
            {
                _direction = _directions.Dequeue();
                _layout = DashboardView.GenerateLayout(_random);
                var models = _set switch
                {
                    PanelSet.Woman => _womanModels,
                    PanelSet.Toy => _toyModels,
                    _ => _hugModels
                };
                _model = models[_random.Next(models.Length)];
            }
            _scrollStart = now;
            _next.SetLayout(_layout, _model, _set);
            _next.SetVisible(true);
        }

        if (_direction != Vector2.zero)
        {
            var t = Mathf.Clamp01((float)((now - _scrollStart) / ScrollDuration));
            // Quintic smootherstep also brings acceleration to zero at both ends.
            var progress = t * t * t * (t * (6 * t - 15) + 10);
            _current.Move(_direction * progress);
            _next.Move(_direction * (progress - 1));
            if (t < 1)
            {
                _next.Refresh();
                _current.Refresh();
                return;
            }
            _current.SetVisible(false);
            (_current, _next) = (_next, _current);
            _direction = Vector2.zero;
        }
        _current.Refresh();
    }

    protected override void ReleaseView()
    {
        _directions.Clear();
        _direction = Vector2.zero;
        _current?.Release();
        _next?.Release();
        _current = _next = null;
        _stage = null;
    }

    protected override void OnDisable()
    {
        Controls.EffectSelected -= SelectPalette;
        base.OnDisable();
        Audio.WaveReceived -= _audioPlots.AppendWave;
        _audioPlots.Release();
    }
}

} // namespace Sturm.Dashboard
