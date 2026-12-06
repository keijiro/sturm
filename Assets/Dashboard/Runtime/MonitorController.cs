using MoveNet.CoreML;
using Rvm.CoreML;
using Sturm.Common;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Sturm.Dashboard {

public abstract class MonitorController : MonoBehaviour
{
    [SerializeField] InputSource _source = null;
    [SerializeField] MatteGenerator _matting = null;
    [SerializeField] PoseDetector _pose = null;
    [SerializeField] DashboardAudio _audio = null;
    [SerializeField] AppView _controls = null;

    [SerializeField] GameObject _heartModel = null;
    [SerializeField, HideInInspector] Shader _heartShader = null;

    public RenderTexture HeartImage => _heart.Image;
    public DashboardAudio Audio => _audio;
    public PoseDetector Pose => _pose;
    public bool HasPose => _frame != null && _pose.OutputVersion > _poseFloor;
    public float FrameAspect => _frame != null ? (float)_frame.width / _frame.height : 1;
    public Texture CameraImage => _frame;
    public RenderTexture MaskImage => _frame != null ? _matting.Output : null;

    protected virtual PanelRenderer StageRenderer => _controls.GetComponent<PanelRenderer>();
    protected AppView Controls => _controls;

    protected abstract void BindView(VisualElement stage);
    protected abstract void RefreshView(Keyboard keyboard);
    protected abstract void ReleaseView();

    HeartMonitor _heart;
    PanelRenderer _renderer;
    Texture _frame;
    bool _pendingMatte, _pendingPose;
    ulong _poseFloor;

    protected virtual void OnEnable()
    {
        _heart = new HeartMonitor(_heartModel, _heartShader);
        _renderer = StageRenderer;
        _renderer.RegisterUIReloadCallback(OnUIReload);
        _source.Initialize();
        _source.ResetRequested += ResetInput;
        _controls.SourceSelected += _source.Select;
        _controls.SetSources(_source.SourceNames, _source.SelectedIndex);
        _controls.Initialize();
        _controls.SetVisible(false);
        _source.Select(_source.SelectedIndex);
    }

    void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
    {
        var stage = root?.Q("stage");
        if (stage == null) return;
        ReleaseView();
        BindView(stage);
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

        var kb = Keyboard.current;
        if (kb != null)
        {
            StageScenes.HandleKeyboard(kb);
            if (kb.tabKey.wasPressedThisFrame) _controls.ToggleVisible();
        }
        _controls.SetStatus(_source.StatusMessage, _matting.LastError ?? _pose.LastError ?? _audio.Error,
                            _matting.InferenceTime);
        _heart.Render(Time.time, _audio.Bands[0]);
        RefreshView(kb);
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
        ReleaseView();
        _frame = null;
        _heart.Release();
    }
}

} // namespace Sturm.Dashboard
