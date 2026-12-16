using Rvm.CoreML;
using Sturm.Common;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Sturm.Disco {

public sealed class DiscoController : MonoBehaviour
{
    [SerializeField] InputSource _source = null;
    [SerializeField] MatteGenerator _matting = null;
    [SerializeField] MeshRenderer _portrait = null;
    [SerializeField] AppView _controls = null;
    [SerializeField] CameraDrift _stageCamera = null;
    [SerializeField] ParticleSystem _confetti = null;

    Texture _pendingFrame;
    MaterialPropertyBlock _properties;
    ClubAnimation _club;
    Toggle _confettiToggle;

    void OnEnable()
    {
        _portrait.enabled = false;
        _properties = new MaterialPropertyBlock();
        _source.Initialize();
        _source.ResetRequested += ResetInput;
        _stageCamera.Cut();
        _club = GetComponent<ClubAnimation>();
        var cut = new Button(CutCamera) { text = "Camera Cut (Z)" };
        _confettiToggle = new Toggle
        {
            text = "Confetti (X)",
            value = _confetti.emission.enabled
        };
        _confettiToggle.RegisterValueChangedCallback(evt =>
        {
            var emission = _confetti.emission;
            emission.enabled = evt.newValue;
        });
        _controls.Initialize(_source, AppView.ControlGroup("OPTIONS", cut, _confettiToggle));
        _source.Select(_source.SelectedIndex);
    }

    void CutCamera()
    {
        _stageCamera.Cut(5.5f);
        _club.CutCamera();
    }

    void ResetInput()
    {
        _pendingFrame = null;
        _matting.Reset();
        // RVM keeps its output across resets. Clear the previous portrait
        // before submitting the first frame of the next camera.
        _portrait.enabled = false;
        if (_matting.Output == null) return;
        var previous = RenderTexture.active;
        RenderTexture.active = _matting.Output;
        GL.Clear(false, true, Color.clear);
        RenderTexture.active = previous;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard?.zKey.wasPressedThisFrame == true) CutCamera();
        if (keyboard?.xKey.wasPressedThisFrame == true)
            _confettiToggle.value = !_confettiToggle.value;

        if (_source.TryGetFrame(out var frame)) _pendingFrame = frame;
        if (_pendingFrame != null && _matting.Process(_pendingFrame))
        {
            _pendingFrame = null;
            if (!_portrait.enabled)
            {
                // Fill the tube without stretching cameras of different aspects.
                var output = _matting.Output;
                var aspect = (float)output.width / output.height;
                var height = Mathf.Max(1, (4f / 3) / aspect);
                _portrait.transform.localScale = new Vector3(height * aspect, height, 1);
                _properties.SetTexture("_BaseMap", _matting.Output);
                _portrait.SetPropertyBlock(_properties);
                _portrait.enabled = true;
            }
        }

        _controls.SetStatus(_source.StatusMessage, _matting.LastError, _matting.InferenceTime);
    }

    void OnDisable()
    {
        if (_portrait != null) _portrait.enabled = false;
        if (_controls != null) _controls.Release();
        if (_source != null)
        {
            _source.ResetRequested -= ResetInput;
            _source.Release();
        }
        _pendingFrame = null;
    }
}

} // namespace Sturm.Disco
