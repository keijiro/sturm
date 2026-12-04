using System;
using System.Globalization;
using MoveNet.CoreML;
using Rvm.CoreML;
using Sturm.Common;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Sturm.Dashboard {

public sealed class DashboardController : MonoBehaviour
{
    [SerializeField] InputSource _source = null;
    [SerializeField] MatteGenerator _matting = null;
    [SerializeField] PoseDetector _pose = null;
    [SerializeField] DashboardAudio _audio = null;
    [SerializeField] AppView _controls = null;
    [SerializeField, HideInInspector] Shader _monitorShader = null;

    public DashboardAudio Audio => _audio;
    public PoseDetector Pose => _pose;
    public bool HasPose => _frame != null && _pose.OutputVersion > _poseFloor;
    public float FrameAspect => _frame != null ? (float)_frame.width / _frame.height : 1;
    public RenderTexture CameraImage => _frame != null ? _cameraImage : null;
    public RenderTexture MaskImage => _frame != null ? _maskImage : null;

    static readonly string[] LayoutNames = { "Signal", "Performer" };
    static readonly int MaskProperty = Shader.PropertyToID("_Mask");

    PanelRenderer _renderer;
    DashboardView _view;
    Material _material;
    Texture _frame;
    RenderTexture _cameraImage, _maskImage;
    bool _pendingMatte, _pendingPose, _paper;
    ulong _poseFloor;
    int _layout;
    long _lastSecond = -1;

    void OnEnable()
    {
        _material = new Material(_monitorShader);
        _renderer = _controls.GetComponent<PanelRenderer>();
        _renderer.RegisterUIReloadCallback(OnUIReload);
        _source.Initialize();
        _source.ResetRequested += ResetInput;
        _controls.SourceSelected += _source.Select;
        _controls.EffectSelected += SelectLayout;
        _controls.SetSources(_source.SourceNames, _source.SelectedIndex);
        _controls.SetEffects(LayoutNames);
        _controls.Initialize();
        _controls.SetVisible(false);
        SelectLayout(_layout);
        _source.Select(_source.SelectedIndex);
    }

    void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
    {
        var stage = root?.Q("stage");
        if (stage == null) return;
        _view?.Release();
        _view = new DashboardView(stage, this);
        _view.SetLook(_layout, _paper);
        _lastSecond = -1;
    }

    void SelectLayout(int index)
    {
        _layout = (index + LayoutNames.Length) % LayoutNames.Length;
        _view?.SetLook(_layout, _paper);
        _controls.SetSelectedEffect(_layout);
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
            BlitMonitor(_frame, ref _cameraImage, false);
        }
        if (_pendingMatte && _matting.Process(_frame)) _pendingMatte = false;
        if (_pendingPose && _pose.Process(_frame))
        {
            // A result submitted before the reset may still complete. Only
            // expose joints once the first accepted new frame has returned.
            if (_poseFloor == ulong.MaxValue) _poseFloor = _pose.OutputVersion;
            _pendingPose = false;
        }
        if (_frame != null && _matting.Output != null)
            BlitMonitor(_matting.Output, ref _maskImage, true);

        var kb = Keyboard.current;
        if (kb != null)
        {
            StageScenes.HandleKeyboard(kb);
            if (kb.tabKey.wasPressedThisFrame) _controls.ToggleVisible();
            if (kb.leftArrowKey.wasPressedThisFrame) SelectLayout(_layout - 1);
            if (kb.rightArrowKey.wasPressedThisFrame) SelectLayout(_layout + 1);
            if (kb.digit1Key.wasPressedThisFrame) SelectLayout(0);
            if (kb.digit2Key.wasPressedThisFrame) SelectLayout(1);
            if (kb.pKey.wasPressedThisFrame)
            {
                _paper = !_paper;
                _view?.SetLook(_layout, _paper);
            }
        }
        _controls.SetStatus(_source.StatusMessage, _matting.LastError ?? _pose.LastError ?? _audio.Error,
                            _matting.InferenceTime);
        if (_view == null) return;
        var now = DateTime.Now;
        var second = now.Ticks / TimeSpan.TicksPerSecond;
        if (second != _lastSecond)
        {
            _view.SetClock(now.ToString("yyyy.MM.dd", CultureInfo.InvariantCulture),
                           now.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
            _lastSecond = second;
        }
        _view.Refresh();
    }

    void BlitMonitor(Texture source, ref RenderTexture target, bool mask)
    {
        const int height = 96;
        var width = Mathf.Clamp(Mathf.RoundToInt((float)source.width / source.height * height), 1, 1024);
        if (target == null || target.width != width)
        {
            Destroy(target);
            target = new RenderTexture(width, height, 0) { filterMode = FilterMode.Point };
        }
        _material.SetFloat(MaskProperty, mask ? 1 : 0);
        Graphics.Blit(source, target, _material);
    }

    void OnDisable()
    {
        if (_renderer != null) _renderer.UnregisterUIReloadCallback(OnUIReload);
        if (_controls != null)
        {
            _controls.EffectSelected -= SelectLayout;
            _controls.SourceSelected -= _source.Select;
            _controls.Release();
        }
        if (_source != null)
        {
            _source.ResetRequested -= ResetInput;
            _source.Release();
        }
        _view?.Release();
        _view = null;
        _frame = null;
        Destroy(_cameraImage);
        Destroy(_maskImage);
        Destroy(_material);
    }
}

} // namespace Sturm.Dashboard
