using Lasp;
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
    [SerializeField] AudioLevelTracker _low = null;
    [SerializeField] AudioLevelTracker _mid = null;
    [SerializeField] AudioLevelTracker _high = null;
    [SerializeField] Texture2D _atlas = null;
    [SerializeField, HideInInspector] Shader _shader = null;
    [SerializeField, HideInInspector] Shader _scanShader = null;
    [SerializeField, HideInInspector] Shader _particleShader = null;
    [SerializeField, HideInInspector] Shader _slitsShader = null;

    const float ScanDuration = 2;
    const int Segments = 32;
    const int WordCount = 225;
    const int ParticleCount = 360;
    readonly (float speed, float offset, int cycle, bool alive)[] _flights =
        new (float, float, int, bool)[ParticleCount];
    readonly float[] _particleTravel = new float[ParticleCount];
    Material _material;
    Material _scanMaterial;
    Material _particleMaterial;
    Material _slitsMaterial;
    Toggle _particles;
    Toggle _slits;
    double _scanStart;
    Texture _pendingFrame;
    RenderTexture _matte;

    void OnEnable()
    {
        var random = new System.Random(0);
        for (var i = 0; i < ParticleCount; i++)
            _flights[i] = (Mathf.Lerp(0.156f, 0.456f, (float)random.NextDouble()),
                           (float)random.NextDouble(), -1, false);
        _scanStart = double.NegativeInfinity;
        _slitsMaterial = new Material(_slitsShader);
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
        _particles = new Toggle { text = "Background Particles", value = true };
        _slits = new Toggle { text = "Audio Slits", value = true };
        var backgrounds = new VisualElement();
        backgrounds.Add(_particles);
        backgrounds.Add(_slits);
        _controls.Initialize(effectControls: backgrounds);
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
        _slitsMaterial.SetTexture("_Matte", _matte);
        _scanMaterial.SetTexture("_Matte", _matte);
    }

    bool UpdateParticleFlights()
    {
        var time = Time.timeSinceLevelLoad;
        var anyAlive = false;
        for (var i = 0; i < ParticleCount; i++)
        {
            ref var flight = ref _flights[i];
            var travel = time * flight.speed + flight.offset;
            var cycle = Mathf.FloorToInt(travel);
            // Latch emission at each birth so later cues cannot interrupt or revive a flight.
            if (cycle != flight.cycle)
            {
                flight.cycle = cycle;
                flight.alive = _particles.value;
            }
            _particleTravel[i] = flight.alive ? travel : -1;
            anyAlive |= flight.alive;
        }
        if (anyAlive) _particleMaterial.SetFloatArray("_ParticleTravel", _particleTravel);
        return anyAlive;
    }

    void LateUpdate()
    {
        var drawParticles = UpdateParticleFlights();
        var draw = new RenderParams(_material)
        {
            camera = _camera,
            worldBounds = new Bounds(_camera.transform.position, Vector3.one * 300),
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false
        };
        var bands = new Vector3(_low.normalizedLevel, _mid.normalizedLevel, _high.normalizedLevel);
        if (_slits.value && bands.sqrMagnitude > 0)
        {
            _slitsMaterial.SetVector("_Bands", bands);
            _slitsMaterial.SetFloat("_HasMatte", _matte != null ? 1 : 0);
            draw.material = _slitsMaterial;
            Graphics.RenderPrimitives(draw, MeshTopology.Triangles, 3);
        }

        if (_matte == null) return;
        draw.material = _material;
        Graphics.RenderPrimitives(draw, MeshTopology.Triangles, Segments * 6, WordCount);

        if (drawParticles)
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
        Destroy(_slitsMaterial);
        Destroy(_material);
        Destroy(_scanMaterial);
        Destroy(_particleMaterial);
    }
}

} // namespace Sturm.Words
