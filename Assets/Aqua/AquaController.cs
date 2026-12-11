using Rvm.CoreML;
using Sturm.Common;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sturm.Aqua {

public sealed class AquaController : MonoBehaviour
{
    [SerializeField] InputSource _source = null;
    [SerializeField] MatteGenerator _matting = null;
    [SerializeField] MeshRenderer _portrait = null;
    [SerializeField] AppView _controls = null;

    [SerializeField] MeshRenderer _wind = null;
    [SerializeField] ParticleSystem _leaves = null;
    [SerializeField] ParticleSystem _snow = null;
    [SerializeField] ParticleSystem _distantSnow = null;
    [SerializeField] ParticleSystem _birds = null;
    [SerializeField] ParticleSystem _birdLeaves = null;

    Texture _pendingFrame;
    MaterialPropertyBlock _properties;

    void OnEnable()
    {
        _portrait.enabled = false;
        _properties = new MaterialPropertyBlock();
        _source.Initialize();
        _source.ResetRequested += ResetInput;
        _controls.SourceSelected += _source.Select;
        _controls.SetSources(_source.SourceNames, _source.SelectedIndex);
        var effects = new VisualElement();
        effects.Add(EmissionToggle("Leaves", _leaves));
        effects.Add(EmissionToggle("Snow", _snow, _distantSnow));
        var wind = new Toggle { text = "Wind", value = _wind.enabled };
        wind.RegisterValueChangedCallback(evt => _wind.enabled = evt.newValue);
        effects.Add(wind);
        effects.Add(EmissionToggle("Birds", _birds, _birdLeaves));
        _controls.Initialize(effectControls: effects);
        _source.Select(_source.SelectedIndex);
    }

    static Toggle EmissionToggle(string label, params ParticleSystem[] systems)
    {
        var toggle = new Toggle { text = label, value = systems[0].emission.enabled };
        toggle.RegisterValueChangedCallback(evt =>
        {
            foreach (var particles in systems)
            {
                var emission = particles.emission;
                emission.enabled = evt.newValue;
            }
        });
        return toggle;
    }

    void ResetInput()
    {
        _pendingFrame = null;
        _matting.Reset();
        // RVM keeps its output across resets. Clear the previous portrait
        // before submitting the first frame of the next source or loop.
        _portrait.enabled = false;
        if (_matting.Output == null) return;
        var previous = RenderTexture.active;
        RenderTexture.active = _matting.Output;
        GL.Clear(false, true, Color.clear);
        RenderTexture.active = previous;
    }

    void Update()
    {
        if (_source.TryGetFrame(out var frame)) _pendingFrame = frame;
        if (_pendingFrame != null && _matting.Process(_pendingFrame))
        {
            _pendingFrame = null;
            if (!_portrait.enabled)
            {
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
        _pendingFrame = null;
    }
}

} // namespace Sturm.Aqua
