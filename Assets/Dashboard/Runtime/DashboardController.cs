using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Sturm.Dashboard {

public sealed class DashboardController : MonitorController
{
    const float ScrollDuration = 0.825f;

    [SerializeField, HideInInspector] Shader _audioPlotShader = null;

    [SerializeField] GameObject _friends = null;
    readonly Instrument[] _models = { Instrument.Heart, Instrument.Handshake, Instrument.Friends };

    AudioHistoryPlots _audioPlots;

    VisualElement _stage;
    DashboardView _current, _next;
    readonly System.Collections.Generic.Queue<Vector2> _directions = new();
    readonly System.Random _random = new();
    RectInt[] _layout;
    Instrument _model;
    Vector2 _direction;
    double _scrollStart;
    readonly string[] _palettes = { "Gray", "Violet", "Wine", "Sky" };
    int _palette;

    protected override void OnEnable()
    {
        RegisterModel(Instrument.Friends, _friends);
        _audioPlots = new AudioHistoryPlots(_audioPlotShader, Audio);
        Audio.WaveReceived += _audioPlots.AppendWave;
        _layout = DashboardView.CreateInitialLayout();
        _model = Instrument.Heart;
        Controls.SetEffects(_palettes, "PALETTE");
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
        _current.SetLayout(_layout, _model);
        _next.SetVisible(false);
        _stage.AddToClassList(_palettes[_palette]);
    }

    protected override void RefreshView()
    {
        var kb = Keyboard.current;
        if (kb == null || _current == null) return;
        // The next page enters from the arrow's edge. UI Toolkit's Y axis points down.
        if (kb.upArrowKey.wasPressedThisFrame) _directions.Enqueue(Vector2.up);
        if (kb.downArrowKey.wasPressedThisFrame) _directions.Enqueue(Vector2.down);
        if (kb.leftArrowKey.wasPressedThisFrame) _directions.Enqueue(Vector2.right);
        if (kb.rightArrowKey.wasPressedThisFrame) _directions.Enqueue(Vector2.left);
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
        if (_direction == Vector2.zero && _directions.Count > 0)
        {
            _direction = _directions.Dequeue();
            _scrollStart = now;
            _layout = DashboardView.GenerateLayout(_random);
            _model = _models[_random.Next(_models.Length)];
            _next.SetLayout(_layout, _model);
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
