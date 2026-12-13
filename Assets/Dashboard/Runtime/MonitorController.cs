using System.Collections.Generic;
using MoveNet.CoreML;
using Rvm.CoreML;
using Sturm.Common;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sturm.Dashboard {

public abstract class MonitorController : MonoBehaviour
{
    [SerializeField] InputSource _source = null;
    [SerializeField] MatteGenerator _matting = null;
    [SerializeField] PoseDetector _pose = null;
    [SerializeField] AudioBands _bands = null;
    [SerializeField] DashboardAudio _audio = null;
    [SerializeField] AppView _controls = null;

    [SerializeField] GameObject _heartModel = null;
    [SerializeField] GameObject _handshake = null;
    [SerializeField, HideInInspector] Shader _heartShader = null;

    protected virtual bool ColorModels => false;

    // During a Dashboard transition two panels can show the same mesh
    // with different rotations, so each needs its own render target.
    internal HeartMonitor CreateMonitor()
    {
        var monitor = new HeartMonitor(_heartShader);
        _monitors.Add(monitor);
        return monitor;
    }

    internal GameObject GetModel(Instrument kind) => _models[kind];

    internal RenderTexture GetModelImage(HeartMonitor monitor)
    {
        monitor.Render(Time.time, BandLevels.x, ColorModels);
        return monitor.Image;
    }

    public Vector3 BandLevels => _bands.Levels;
    public DashboardAudio Audio => _audio;
    public PoseDetector Pose => _pose;
    public bool HasPose => _frame != null && _pose.OutputVersion > _poseFloor;
    public float FrameAspect => _frame != null ? (float)_frame.width / _frame.height : 1;
    public Texture CameraImage => _frame;
    public RenderTexture MaskImage => _frame != null ? _matting.Output : null;

    protected virtual PanelRenderer StageRenderer => GetComponent<PanelRenderer>();
    protected virtual VisualElement EffectControls => null;
    protected AppView Controls => _controls;

    protected abstract void BindView(VisualElement stage);
    protected abstract void RefreshView();
    protected abstract void ReleaseView();

    protected void RegisterModel(Instrument kind, GameObject model)
      => _models.Add(kind, model);

    readonly Dictionary<Instrument, GameObject> _models = new();
    readonly List<HeartMonitor> _monitors = new();
    PanelRenderer _renderer;
    Texture _frame;
    bool _pendingMatte, _pendingPose;
    ulong _poseFloor;

    protected virtual void OnEnable()
    {
        RegisterModel(Instrument.Heart, _heartModel);
        RegisterModel(Instrument.Handshake, _handshake);
        _renderer = StageRenderer;
        _renderer.RegisterUIReloadCallback(OnUIReload);
        _source.Initialize();
        _source.ResetRequested += ResetInput;
        _controls.SourceSelected += _source.Select;
        _controls.SetSources(_source.SourceNames, _source.SelectedIndex);
        _controls.Initialize(effectControls: EffectControls);
        _source.Select(_source.SelectedIndex);
    }

    void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
    {
        var stage = root?.Q("stage");
        if (stage == null) return;
        ReleaseMonitors();
        BindView(stage);
    }

    void ReleaseMonitors()
    {
        ReleaseView();
        foreach (var monitor in _monitors) monitor.Release();
        _monitors.Clear();
    }

    void ResetInput()
    {
        _frame = null;
        _pendingMatte = _pendingPose = false;
        _poseFloor = ulong.MaxValue;
        _pose.ResetTracking();
        _matting.Reset();
        // Reset invalidates pending RVM work, but its output texture still
        // contains the last person's mask until the next result arrives.
        var previous = RenderTexture.active;
        if (_matting.Output != null)
        {
            RenderTexture.active = _matting.Output;
            GL.Clear(false, true, Color.clear);
        }
        RenderTexture.active = previous;
    }

    void Update()
    {
        if (_source.TryGetFrame(out var frame))
        {
            _frame = frame;
            _pendingMatte = _pendingPose = true;
        }
        if (_pendingMatte && _matting.Process(_frame)) _pendingMatte = false;
        if (_pendingPose && _pose.Process(_frame))
        {
            // A result submitted before the reset may still complete. Only
            // expose joints once the first accepted new frame has returned.
            if (_poseFloor == ulong.MaxValue) _poseFloor = _pose.OutputVersion;
            _pendingPose = false;
        }

        _controls.SetStatus(_source.StatusMessage, _matting.LastError ?? _pose.LastError ?? _audio.Error,
                            _matting.InferenceTime);
        RefreshView();
    }

    protected virtual void OnDisable()
    {
        if (_renderer != null) _renderer.UnregisterUIReloadCallback(OnUIReload);
        if (_controls != null)
        {
            _controls.SourceSelected -= _source.Select;
            _controls.Release();
        }
        if (_source != null)
        {
            _source.ResetRequested -= ResetInput;
            _source.Release();
        }
        ReleaseMonitors();
        _frame = null;
        _models.Clear();
    }
}

} // namespace Sturm.Dashboard
