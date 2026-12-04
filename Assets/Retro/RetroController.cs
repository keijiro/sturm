using System;
using System.Collections.Generic;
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
        (Instrument.Spectrum, "Spectrum Analyzer", "64 bands  /  Log frequency", new(.88f, .88f, .45f, .37f)),
        (Instrument.Level, "Input Levels", "Stereo  /  dBFS", new(.14f, .80f, .35f, .29f)),
        (Instrument.Wave, "Oscilloscope", "Channel 1  /  256 samples", new(.94f, .12f, .48f, .35f)),
        (Instrument.Bands, "Filter Bank", "Low, mid, high  /  RMS", new(.88f, .66f, .36f, .35f)),
        (Instrument.Camera, "Video Input", "Video digitizer  /  Luma", new(.10f, .64f, .49f, .55f)),
        (Instrument.Mask, "Silhouette", "Person matte  /  RVM", new(.82f, .46f, .37f, .55f)),
        (Instrument.Pose, "Motion Tracker", "17 landmarks  /  MoveNet", new(.47f, .22f, .41f, .57f)),
        (Instrument.Vu, "VU Meter", "Volume units", new(.23f, .95f, .35f, .34f))
    };

    readonly List<RetroWindow> _open = new();
    readonly List<RetroWindow> _closed = new();
    VisualElement _desktop;
    Label _clock;
    int _minute;
    float _nextChange;

    protected override void BindView(VisualElement stage)
    {
        _desktop = stage.Q("windows");
        _clock = stage.Q<Label>("clock");
        _minute = -1;
        foreach (var (kind, title, legend, placement) in Catalog)
            _closed.Add(new RetroWindow(kind, title, legend, placement, this));

        foreach (var kind in new[] { Instrument.Heart, Instrument.Spectrum, Instrument.Vu, Instrument.Wave })
            Open(_closed.Find(w => w.Kind == kind), Vector2.zero);

        _desktop.RegisterCallback<GeometryChangedEvent>(OnResize);
        _nextChange = Time.unscaledTime + 4;
    }

    void Open(RetroWindow window, Vector2 offset)
    {
        if (_open.Count > 0) _open[^1].RemoveFromClassList("front");
        _closed.Remove(window);
        _open.Add(window);
        _desktop.Add(window);
        window.AddToClassList("front");
        window.Offset = offset;
        window.Place(_desktop.contentRect.size);
    }

    void OnResize(GeometryChangedEvent evt)
    {
        foreach (var window in _open) window.Place(evt.newRect.size);
    }

    protected override void RefreshView(Keyboard keyboard)
    {
        if (_desktop == null) return;
        var now = DateTime.Now;
        if (now.Minute != _minute)
        {
            _clock.text = now.ToString("HH:mm");
            _minute = now.Minute;
        }

        if (Time.unscaledTime >= _nextChange)
        {
            // Keep enough instruments visible for the stage picture to read,
            // and leave enough exposed desktop for each new arrival to register.
            if (_open.Count <= 3 || (_open.Count < 6 && Random.value < 0.5f))
                Open(_closed[Random.Range(0, _closed.Count)], Random.insideUnitCircle * 0.28f);
            else
            {
                var window = _open[Random.Range(0, _open.Count)];
                window.RemoveFromHierarchy();
                _open.Remove(window);
                _closed.Add(window);
                _open[^1].AddToClassList("front");
            }
            _nextChange = Time.unscaledTime + Random.Range(1.8f, 4.4f);
        }
        foreach (var window in _open) window.Refresh();
    }

    protected override void ReleaseView()
    {
        if (_desktop != null)
        {
            _desktop.UnregisterCallback<GeometryChangedEvent>(OnResize);
            _desktop.Clear();
        }
        _open.Clear();
        _closed.Clear();
        _desktop = null;
        _clock = null;
    }
}

} // namespace Sturm.Retro
