using System;
using System.Collections.Generic;
using Sturm.Common;
using Sturm.Dashboard;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

namespace Sturm.Retro {

public sealed class RetroController : MonitorController
{
    // Anchors span the space left after sizing a window, so even an anchor at
    // the far edge leaves the title and the resize box entirely on the desk.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    static readonly (Instrument kind, string title, string legend, Rect placement)[] Catalog =
    {
        (Instrument.Heart, "Heart", "Object viewer", new(.07f, .12f, .47f, .59f)),
        (Instrument.Dove, "Dove", "Object viewer", new(.82f, .12f, .47f, .59f)),
        (Instrument.Handshake, "Handshake", "Object viewer", new(.14f, .82f, .47f, .59f)),
        (Instrument.Smiley, "Smiley", "Object viewer", new(.82f, .82f, .47f, .59f)),
        (Instrument.Rainbow, "Rainbow", "Object viewer", new(.82f, .12f, .47f, .59f)),
        (Instrument.ThumbsUp, "Thumbs Up", "Object viewer", new(.14f, .82f, .47f, .59f)),
        (Instrument.Music, "Notes", "Object viewer", new(.48f, .42f, .47f, .59f)),
        (Instrument.Spectrum, "Spectrum Analyzer", "32 bands  /  Log frequency", new(.88f, .88f, .45f, .37f)),
        (Instrument.Level, "Input Levels", "Stereo  /  dBFS", new(.14f, .80f, .35f, .29f)),
        (Instrument.Wave, "Oscilloscope", "Channel 1  /  256 samples", new(.94f, .12f, .48f, .35f)),
        (Instrument.Bands, "Filter Bank", "Low, mid, high  /  %", new(.88f, .66f, .36f, .35f)),
        (Instrument.Camera, "Video Input", "Video digitizer", new(.045f, .5f, .56f, .66f)),
        (Instrument.Mask, "Silhouette", "Person matte  /  RVM", new(.82f, .46f, .37f, .55f)),
        (Instrument.Pose, "Motion Tracker", "17 landmarks  /  MoveNet", new(.47f, .22f, .41f, .57f)),
        (Instrument.Vu, "VU Meter", "Volume units", new(.95f, .5f, .35f, .40f))
    };

    [SerializeField] GameObject _dove = null;
    [SerializeField] GameObject _smiley = null;
    [SerializeField] GameObject _rainbow = null;
    [SerializeField] GameObject _thumbsUp = null;
    [SerializeField] GameObject _music = null;

    readonly List<RetroWindow> _windows = new();
    readonly List<RetroWindow> _open = new();
    readonly List<RetroWindow> _closed = new();
    VisualElement _desktop;
    VisualElement _driveIcon, _zoom;
    RetroWindow _zoomWindow;
    bool _opening;
    float _zoomStart;
    int _zoomStep;
    const int ZoomSteps = 8, ZoomOutlines = 3;
    const float ZoomStepTime = 0.04f;
    Label _clock, _driveLabel;
    readonly Queue<Instrument> _startupWindows = new();
    bool _started;
    int _minute;
    int _pendingCues;
    Toggle _dance, _confettiToggle;
    bool _colorMode;
    VisualElement _stage;
    protected override bool ColorModels => _colorMode;
    RetroConfetti _confetti;

    // One layout point is one desktop pixel, including Painter2D strokes.
    [SerializeField] Vector2Int _resolution = new(640, 360);

    [SerializeField] PanelRenderer _desktopRenderer = null;
    protected override PanelRenderer StageRenderer => _desktopRenderer;

    PanelSettings _desktopSettings;
    Image _display;
    RenderTexture _screen;

    protected override void OnEnable()
    {
        RegisterModel(Instrument.Dove, _dove);
        RegisterModel(Instrument.Smiley, _smiley);
        RegisterModel(Instrument.Rainbow, _rainbow);
        RegisterModel(Instrument.ThumbsUp, _thumbsUp);
        RegisterModel(Instrument.Music, _music);
        _desktopSettings = _desktopRenderer.panelSettings;
        ResizeScreen();
        GetComponent<PanelRenderer>().RegisterUIReloadCallback(BindDisplay);
        _dance = new Toggle { text = "Dance (X)" };
        _confettiToggle = new Toggle { text = "Confetti (C)" };
        EffectControls = new[]
        {
            AppView.ControlGroup("CUE", new Button(QueueWindow) { text = "Switch (Z)" }),
            AppView.ControlGroup("OPTIONS", _dance, _confettiToggle)
        };
        Controls.SetEffects(new[] { "Winta", "Brand New" }, "DESKTOP");
        Controls.EffectSelected += OpenDesktop;
        base.OnEnable();
    }

    void ResizeScreen()
    {
        var width = Mathf.Max(1, _resolution.x);
        var height = Mathf.Max(1, _resolution.y);
        if (_screen != null && _screen.width == width && _screen.height == height) return;

        var previous = _screen;
        _screen = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
        {
            name = "Retro Desktop",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        _screen.Create();
        _desktopSettings.targetTexture = _screen;
        if (_display != null) _display.image = _screen;
        if (previous != null) Destroy(previous);
    }

    void BindDisplay(PanelRenderer renderer, VisualElement root, int version)
    {
        _display = root?.Q<Image>("display");
        if (_display != null) _display.image = _screen;
    }

    protected override void OnDisable()
    {
        Controls.EffectSelected -= OpenDesktop;
        base.OnDisable();
        GetComponent<PanelRenderer>().UnregisterUIReloadCallback(BindDisplay);
        if (_display is { resourcesReleased: false }) _display.image = null;
        _display = null;
        if (_desktopSettings != null && _desktopSettings.targetTexture == _screen)
            _desktopSettings.targetTexture = null;
        _desktopSettings = null;
        Destroy(_screen);
        _screen = null;
    }

    protected override void BindView(VisualElement stage)
    {
        _stage = stage;
        _desktop = stage.Q("windows");
        _confetti = new RetroConfetti();
        SetColorMode(_colorMode);
        stage.Q("desktop").Insert(0, _confetti);
        _driveIcon = stage.Q(className: "disk-icon");
        _zoom = stage.Q("zoom");
        _zoom.generateVisualContent += DrawZoom;
        _clock = stage.Q<Label>("clock");
        _driveLabel = stage.Q<Label>("drive-label");
        _minute = -1;
        foreach (var (kind, title, legend, placement) in Catalog)
            _windows.Add(new RetroWindow(kind, title, legend, placement, this));

        _desktop.RegisterCallback<GeometryChangedEvent>(OnResize);
    }

    void SetColorMode(bool enabled)
    {
        _colorMode = enabled;
        _stage.EnableInClassList("color-mode", enabled);
        _confetti.ColorMode = enabled;
    }

    void Open(RetroWindow window, Vector2 offset)
    {
        // Track opening order for the next close cue. Only the visual tree
        // moves Video Input ahead of newer windows.
        _closed.Remove(window);
        _open.Add(window);
        var index = _desktop.childCount;
        if (index > 0)
        {
            var front = (RetroWindow)_desktop[index - 1];
            front.RemoveFromClassList("front");
            if (front.Kind == Instrument.Camera) index--;
        }
        _desktop.Insert(index, window);
        _desktop[_desktop.childCount - 1].AddToClassList("front");
        window.ResetDance();
        window.Offset = offset;
        window.Place(_desktop.contentRect.size);
    }

    void OnResize(GeometryChangedEvent evt)
    {
        foreach (var window in _open) window.Place(evt.newRect.size);
    }

    void BeginZoom(RetroWindow window, bool opening)
    {
        _zoomWindow = window;
        _opening = opening;
        _zoomStart = Time.unscaledTime;
        _zoomStep = -1;
        // A hidden window still participates in layout, so its outline lands
        // on the actual frame even if the desktop resizes during the zoom.
        window.visible = false;
    }

    void UpdateZoom()
    {
        var step = Mathf.FloorToInt((Time.unscaledTime - _zoomStart) / ZoomStepTime);
        if (step == _zoomStep) return;
        _zoomStep = step;
        if (step >= ZoomSteps + ZoomOutlines)
        {
            if (!_opening)
            {
                _zoomWindow.RemoveFromClassList("front");
                _zoomWindow.RemoveFromHierarchy();
                _open.Remove(_zoomWindow);
                _closed.Add(_zoomWindow);
                _desktop[_desktop.childCount - 1].AddToClassList("front");
            }
            _zoomWindow.visible = true;
            _zoomWindow = null;
        }
        _zoom.MarkDirtyRepaint();
    }

    void DrawZoom(MeshGenerationContext context)
    {
        if (_zoomWindow == null) return;
        var icon = _zoom.WorldToLocal(_driveIcon.worldBound);
        var window = _zoom.WorldToLocal(_zoomWindow.worldBound);
        var pen = context.painter2D;
        for (var i = 0; i < ZoomOutlines; i++)
        {
            var step = _zoomStep - i;
            if (step < 0 || step > ZoomSteps) continue;
            var t = (float)(_opening ? step : ZoomSteps - step) / ZoomSteps;
            var min = Vector2Int.RoundToInt(Vector2.Lerp(icon.min, window.min, t));
            var max = Vector2Int.RoundToInt(Vector2.Lerp(icon.max, window.max, t));
            pen.BeginPath();
            pen.MoveTo(new(min.x, min.y));
            pen.LineTo(new(max.x, min.y));
            pen.LineTo(new(max.x, max.y));
            pen.LineTo(new(min.x, max.y));
            pen.ClosePath();
            // The light edge keeps the hairline legible over dark instruments.
            pen.strokeColor = Color.white;
            pen.lineWidth = 3;
            pen.Stroke();
            pen.strokeColor = Color.black;
            pen.lineWidth = 1;
            pen.Stroke();
        }
    }

    protected override void RefreshView()
    {
        ResizeScreen();
        if (!_started) return;
        var keyboard = Keyboard.current;
        if (keyboard?.zKey.wasPressedThisFrame == true) QueueWindow();
        if (keyboard?.xKey.wasPressedThisFrame == true) _dance.value = !_dance.value;
        if (keyboard?.cKey.wasPressedThisFrame == true)
            _confettiToggle.value = !_confettiToggle.value;

        _confetti.Advance(_confettiToggle.value, Time.unscaledDeltaTime);
        var now = DateTime.Now;
        if (now.Minute != _minute)
        {
            _clock.text = now.ToString("HH:mm");
            _minute = now.Minute;
        }

        if (_zoomWindow != null) UpdateZoom();
        if (_zoomWindow == null && _startupWindows.Count > 0)
        {
            var kind = _startupWindows.Dequeue();
            var window = _closed.Find(w => w.Kind == kind);
            Open(window, Vector2.zero);
            BeginZoom(window, true);
        }
        else if (_zoomWindow == null && _pendingCues > 0)
        {
            _pendingCues--;
            SwitchWindow();
        }
        foreach (var window in _open)
        {
            window.UpdateDance(Time.unscaledTime, _dance.value && window.visible);
            window.Refresh();
        }
    }

    void QueueWindow()
    {
        if (_started) _pendingCues++;
    }

    void OpenDesktop(int index)
    {
        if (_desktop == null) return;

        // A new opening cue supersedes any window animation already in flight.
        _zoomWindow = null;
        _zoom.MarkDirtyRepaint();
        foreach (var window in _open)
        {
            window.visible = true;
            window.RemoveFromClassList("front");
            window.RemoveFromHierarchy();
        }
        _open.Clear();
        _closed.Clear();
        foreach (var window in _windows)
        {
            var available = window.Kind switch
            {
                Instrument.Dove or Instrument.Handshake => index == 0,
                Instrument.Rainbow or Instrument.ThumbsUp or Instrument.Music => index == 1,
                _ => true
            };
            if (available) _closed.Add(window);
        }
        _pendingCues = 0;
        _startupWindows.Clear();
        _startupWindows.Enqueue(Instrument.Camera);
        _startupWindows.Enqueue(Instrument.Vu);
        _driveLabel.text = index == 0 ? "winta hd" : "brand new";
        SetColorMode(index == 1);
        _stage.RemoveFromClassList("standby");
        _started = true;
    }

    void SwitchWindow()
    {
        if (_open.Count == 5)
        {
            BeginZoom(_open[0], false);
            return;
        }

        var window = _closed.Find(w => w.Kind == Instrument.Camera)
                  ?? _closed[Random.Range(0, _closed.Count)];
        Open(window, ChooseOffset(window));
        BeginZoom(window, true);
    }

    Vector2 ChooseOffset(RetroWindow window)
    {
        var size = _desktop.contentRect.size;
        // Video Input stays in front, so it can use the whole desk.
        if (window.Kind == Instrument.Camera)
            return new Vector2(Random.value, Random.value) - window.DefaultAnchor(size);

        var best = Random.insideUnitCircle * 0.28f;
        if (!(size.x > 0 && size.y > 0)) return best;

        // Give the usual neighborhood first chance, then sample farther
        // across the desk if the other instruments are already using it.
        var bestArea = float.PositiveInfinity;
        for (var i = 0; i < 16; i++)
        {
            var offset = i == 0 ? best : new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f));
            var frame = window.FrameAt(size, offset);
            var area = 0f;
            foreach (var other in _open)
            {
                var min = Vector2.Max(frame.min, other.Frame.min);
                var max = Vector2.Min(frame.max, other.Frame.max);
                area += Mathf.Max(0, max.x - min.x) * Mathf.Max(0, max.y - min.y);
            }
            if (area == 0) return offset;
            if (area < bestArea) (best, bestArea) = (offset, area);
        }
        return best;
    }

    protected override void ReleaseView()
    {
        // The panel can release its tree before the controller is disabled.
        if (_desktop is { resourcesReleased: false })
        {
            _zoom.generateVisualContent -= DrawZoom;
            _desktop.UnregisterCallback<GeometryChangedEvent>(OnResize);
            _desktop.Clear();
            _confetti.RemoveFromHierarchy();
        }
        _pendingCues = 0;
        _started = false;
        _startupWindows.Clear();
        _open.Clear();
        _closed.Clear();
        _windows.Clear();
        _confetti = null;
        _stage = _desktop = null;
        _zoom = _driveIcon = null;
        _zoomWindow = null;
        _clock = _driveLabel = null;
    }
}

} // namespace Sturm.Retro
