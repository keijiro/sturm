using Rvm.CoreML;
using Sturm.Common;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Sturm.Words {

public sealed class WordsController : MonoBehaviour
{
    [SerializeField] Camera _camera = null;
    [SerializeField] InputSource _source = null;
    [SerializeField] MatteGenerator _matting = null;
    [SerializeField] AppView _controls = null;
    [SerializeField] Texture2D _atlas = null;
    [SerializeField, HideInInspector] Shader _shader = null;
    [SerializeField, HideInInspector] Shader _scanShader = null;
    [SerializeField, HideInInspector] Shader _particleShader = null;

    const float ScanDuration = 2;
    const int Segments = 32;
    const int WordCount = 225;
    const int ParticleCount = 360;
    Material _material;
    Material _scanMaterial;
    Material _particleMaterial;
    Toggle _particles;
    double _scanStart;
    Texture _pendingFrame;
    RenderTexture _matte;

    void OnEnable()
    {
        _scanStart = double.NegativeInfinity;
        _particleMaterial = new Material(_particleShader);
        _scanMaterial = new Material(_scanShader);
        _material = new Material(_shader);
        _material.SetTexture("_Atlas", _atlas);
        _material.SetInteger("_Segments", Segments);
        _source.Initialize();
        _source.ResetRequested += ResetInput;
        _controls.SourceSelected += _source.Select;
        _controls.SetSources(_source.SourceNames, _source.SelectedIndex);
        _controls.SetEffects(new[] { "Halftone Scan (Space)" }, "CUE");
        _controls.EffectSelected += OnCueSelected;
        _particles = new Toggle { text = "Background Particles", value = true, focusable = false };
        _controls.Initialize(effectToggle: _particles);
        _source.Select(_source.SelectedIndex);
    }

    void ResetInput()
    {
        _pendingFrame = null;
        _matte = null;
        _controls.SetCameraPreview(null);
        _matting.Reset();
    }

    void OnCueSelected(int index) => TriggerScan();

    void TriggerScan() => _scanStart = Time.unscaledTimeAsDouble;

    void Update()
    {
        if (Keyboard.current?.spaceKey.wasPressedThisFrame == true) TriggerScan();
        if (_source.TryGetFrame(out var frame))
        {
            _pendingFrame = frame;
            if (_source.IsCameraActive) _controls.SetCameraPreview(frame);
        }
        if (_pendingFrame != null && _matting.Process(_pendingFrame))
        {
            _pendingFrame = null;
            if (_matte == null) BindMatte();
        }
        _controls.SetStatus(_source.StatusMessage, _matting.LastError, _matting.InferenceTime);
    }

    void BindMatte()
    {
        // RVM reuses its output across source changes and video loops.
        // Clear the old silhouette until the first new inference writes its alpha.
        _matte = _matting.Output;
        var previous = RenderTexture.active;
        RenderTexture.active = _matte;
        GL.Clear(false, true, Color.clear);
        RenderTexture.active = previous;
        _material.SetTexture("_Matte", _matte);
        _particleMaterial.SetTexture("_Matte", _matte);
        _scanMaterial.SetTexture("_Matte", _matte);
    }

    void LateUpdate()
    {
        if (_matte == null) return;
        var draw = new RenderParams(_material)
        {
            camera = _camera,
            worldBounds = new Bounds(_camera.transform.position, Vector3.one * 300),
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false
        };
        Graphics.RenderPrimitives(draw, MeshTopology.Triangles, Segments * 6, WordCount);

        if (_particles.value)
        {
            draw.material = _particleMaterial;
            Graphics.RenderPrimitives(draw, MeshTopology.Triangles, 6, ParticleCount);
        }

        var progress = (float)((Time.unscaledTimeAsDouble - _scanStart) / ScanDuration);
        if (progress >= 1) return;
        _scanMaterial.SetFloat("_Progress", progress);
        draw.material = _scanMaterial;
        Graphics.RenderPrimitives(draw, MeshTopology.Triangles, 3);
    }

    void OnDisable()
    {
        if (_controls != null)
        {
            _controls.SourceSelected -= _source.Select;
            _controls.EffectSelected -= OnCueSelected;
            _controls.Release();
        }
        if (_source != null)
        {
            _source.ResetRequested -= ResetInput;
            _source.Release();
        }
        _pendingFrame = null;
        _matte = null;
        Destroy(_material);
        Destroy(_scanMaterial);
        Destroy(_particleMaterial);
    }
}

} // namespace Sturm.Words
