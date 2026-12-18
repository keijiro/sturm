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
    [SerializeField] AudioBands _bands = null;
    [SerializeField] Texture2D _atlas = null;
    [SerializeField, HideInInspector] Shader _shader = null;
    [SerializeField, HideInInspector] Shader _scanShader = null;
    [SerializeField, HideInInspector] Shader _particleShader = null;
    [SerializeField, HideInInspector] Shader _slitsShader = null;

    const float ScanDuration = 2;
    const int Segments = 32;
    const int WordCount = 170;
    const int ParticleCount = 360;
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Fixed atlas ranges and tints.
    static readonly (string name, int first, int count, Color tint)[] WordGroups =
    {
        ("Rainbow", 0, 30, Color.white),
        ("Spiral", 59, 29, new Color32(184, 228, 255, 255)),
        ("Mori1", 30, 16, Color.white),
        ("Mori2", 46, 13, Color.red),
        ("Off", 0, 0, Color.white)
    };
    int _wordGroup;
    readonly (float speed, float offset, int cycle, int cell)[] _words =
        new (float, float, int, int)[WordCount];
    readonly Vector4[] _wordData = new Vector4[WordCount];
    readonly (float speed, float offset, int cycle, bool alive)[] _flights =
        new (float, float, int, bool)[ParticleCount];
    readonly Vector4[] _particleTravel = new Vector4[ParticleCount];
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
        for (var i = 0; i < WordCount; i++)
            _words[i] = (1f / Mathf.Lerp(2f, 4f, (float)random.NextDouble()),
                         (float)random.NextDouble(), -1, -1);
        _scanStart = double.NegativeInfinity;
        _slitsMaterial = new Material(_slitsShader);
        _particleMaterial = new Material(_particleShader);
        _scanMaterial = new Material(_scanShader);
        _material = new Material(_shader);
        _material.SetTexture("_Atlas", _atlas);
        _material.SetInteger("_Segments", Segments);
        _source.Initialize();
        _source.ResetRequested += ResetInput;
        _controls.SetEffects(System.Array.ConvertAll(WordGroups, g => g.name), "WORDS");
        _controls.EffectSelected += SelectWordGroup;
        SelectWordGroup(WordGroups.Length - 1); // Off
        _particles = new Toggle { text = "Particles (C)", value = false };
        _slits = new Toggle { text = "Slits (X)", value = false };
        var scan = new Button(TriggerScan) { text = "Scan (Z)" };
        _controls.Initialize(_source, AppView.ControlGroup("CUE", scan),
                             AppView.ControlGroup("OPTIONS", _slits, _particles));
        _source.Select(_source.SelectedIndex);
    }

    void ResetInput()
    {
        _pendingFrame = null;
        _matte = null;
        _matting.Reset();
    }

    void SelectWordGroup(int index)
    {
        _wordGroup = index;
        var tint = WordGroups[index].tint;
        _material.SetColor("_Tint", tint);
        _particleMaterial.SetColor("_Tint", tint);
        _slitsMaterial.SetColor("_Tint", tint);
        _scanMaterial.SetColor("_Tint", tint);
        _controls.SetSelectedEffect(index);
    }

    void TriggerScan() => _scanStart = Time.unscaledTimeAsDouble;

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard?.zKey.wasPressedThisFrame == true) TriggerScan();
        if (keyboard?.xKey.wasPressedThisFrame == true) _slits.value = !_slits.value;
        if (keyboard?.cKey.wasPressedThisFrame == true) _particles.value = !_particles.value;

        if (_source.TryGetFrame(out var frame)) _pendingFrame = frame;
        if (_pendingFrame != null && _matting.Process(_pendingFrame))
        {
            _pendingFrame = null;
            if (_matte == null) BindMatte();
        }
        _controls.SetStatus(_source.StatusMessage, _matting.LastError, _matting.InferenceTime);
    }

    void BindMatte()
    {
        // RVM reuses its output across camera changes.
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

    bool UpdateWordFlights()
    {
        var time = Time.timeSinceLevelLoadAsDouble;
        var group = WordGroups[_wordGroup];
        var anyAlive = false;
        for (var i = 0; i < WordCount; i++)
        {
            ref var flight = ref _words[i];
            var travel = time * flight.speed + flight.offset;
            var cycle = (int)travel;
            // Keep the atlas cell for the whole approach, including its fade at the camera.
            if (cycle != flight.cycle)
            {
                flight.cycle = cycle;
                flight.cell = group.count == 0 ? -1 : group.first + i % group.count;
                // Rebase only at the invisible end of a flight. Wrapping the
                // clock mid-turn would tear the strip across the stage.
                _wordData[i].z = (float)(((cycle - (double)flight.offset) / flight.speed) % 128);
            }
            _wordData[i].x = (float)(travel - cycle);
            _wordData[i].y = flight.cell;
            _wordData[i].w = (float)((travel - cycle) / flight.speed);
            anyAlive |= flight.cell >= 0;
        }
        if (anyAlive) _material.SetVectorArray("_WordData", _wordData);
        return anyAlive;
    }

    bool UpdateParticleFlights()
    {
        var time = Time.timeSinceLevelLoadAsDouble;
        var anyAlive = false;
        for (var i = 0; i < ParticleCount; i++)
        {
            ref var flight = ref _flights[i];
            var travel = time * flight.speed + flight.offset;
            var cycle = (int)travel;
            // Latch emission at each birth so later cues cannot interrupt or revive a flight.
            if (cycle != flight.cycle)
            {
                flight.cycle = cycle;
                flight.alive = _particles.value;
            }
            _particleTravel[i] = new Vector4(flight.alive ? (float)(travel - cycle) : -1, cycle, 0, 0);
            anyAlive |= flight.alive;
        }
        if (anyAlive) _particleMaterial.SetVectorArray("_ParticleTravel", _particleTravel);
        return anyAlive;
    }

    void LateUpdate()
    {
        var drawWords = UpdateWordFlights();
        var drawParticles = UpdateParticleFlights();
        var draw = new RenderParams(_material)
        {
            camera = _camera,
            worldBounds = new Bounds(_camera.transform.position, Vector3.one * 300),
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false
        };
        var bands = _bands.Levels;
        if (_slits.value && bands.sqrMagnitude > 0)
        {
            var time = Time.timeAsDouble;
            var row = time * 2.1;
            _slitsMaterial.SetInteger("_Row", (int)row);
            _slitsMaterial.SetVector("_Phase", new Vector2((float)(row % 1), (float)(time * 4 % 1)));
            _slitsMaterial.SetVector("_Bands", bands);
            _slitsMaterial.SetFloat("_HasMatte", _matte != null ? 1 : 0);
            draw.material = _slitsMaterial;
            Graphics.RenderPrimitives(draw, MeshTopology.Triangles, 3);
        }

        if (_matte == null) return;
        if (drawWords)
        {
            draw.material = _material;
            Graphics.RenderPrimitives(draw, MeshTopology.Triangles, Segments * 6, WordCount);
        }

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
            _controls.EffectSelected -= SelectWordGroup;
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
