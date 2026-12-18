using System.Linq;
using Rvm.CoreML;
using Sturm.Common;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Sturm.Vfx
{

// Wires the input, matting, silhouette and particle effects together and
// handles the operator's controls.
public sealed class AppController : MonoBehaviour
{
    [SerializeField] InputSource _source = null;
    [SerializeField] AudioBands _bands = null;
    [SerializeField] MatteGenerator _generator = null;
    [SerializeField] Silhouette _silhouette = null;
    [SerializeField] EffectPreset[] _presets = null;
    [SerializeField] AppView _view = null;

    // MonoBehaviour implementation

    void OnEnable()
    {
        // The generator writes into a texture owned here so that it is
        // cleared before the first matte arrives and can be cleared again on
        // every reset. The sRGB format keeps precision in the dark RGB.
        _matte = new RenderTexture(MatteWidth, MatteHeight, 0,
                                   GraphicsFormat.R8G8B8A8_SRGB)
        {
            name = "Matte",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        _matte.Create();
        ClearTexture(_matte);
        _generator.Output = _matte;
        _silhouette.Matte = _matte;

        _source.ResetRequested += OnResetRequested;
        _source.Initialize();

        _view.EffectSelected += SelectEffect;
        _view.SetEffects(_presets.Select(p => p.name).ToList());
        _rush = new Toggle { text = "Rush (Z)", value = false };
        _rushProgress = 0;
        _speedLines = new Toggle { text = "Lines (Z)", value = false };
        _speedLines.RegisterValueChangedCallback(e =>
        {
            if (_horizontalLines != null) _horizontalLines.SpawnLines = e.newValue;
        });
        _shootingStars = new Toggle { text = "Meteors (X)", value = false };
        _shootingStars.RegisterValueChangedCallback(e =>
        {
            if (_meteorEffect != null) _meteorEffect.SpawnMeteors = e.newValue;
        });
        _driftingDust = new Toggle { text = "Dust (Z)", value = true };
        _driftingDust.RegisterValueChangedCallback(e =>
        {
            if (_dustEffect != null) _dustEffect.enabled = e.newValue;
        });
        _fallingGlitter = new Toggle { text = "Glitter (X)", value = false };
        _fallingGlitter.RegisterValueChangedCallback(e =>
        {
            if (_glitterEffect != null) _glitterEffect.Emitting = e.newValue;
        });
        _particles = new Toggle { text = "Particles (Z)" };
        _particles.RegisterValueChangedCallback(OnLayerChanged);
        _sparkle = new Toggle { text = "Sparkle (X)" };
        _sparkle.RegisterValueChangedCallback(e =>
        {
            if (_selectedPreset.OptionalSparkle != null)
                _selectedPreset.OptionalSparkle.SparkleOn = e.newValue;
        });
        _smoke = new Toggle { text = "Smoke (X)" };
        _smoke.RegisterValueChangedCallback(OnLayerChanged);
        _grains = new Toggle { text = "Grains (C)" };
        _grains.RegisterValueChangedCallback(OnLayerChanged);
        _options = AppView.ControlGroup("OPTIONS", _rush, _speedLines, _driftingDust,
                                        _shootingStars, _fallingGlitter,
                                        _particles, _sparkle, _smoke, _grains);
        _view.Initialize(_source, _options);

        SelectEffect(System.Array.FindIndex(_presets, p => p.RimOnly));
        UpdateRimLight(1);
        _source.Select(_source.SelectedIndex);
    }

    void OnDisable()
    {
        if (_view != null)
        {
            _view.EffectSelected -= SelectEffect;
            _view.Release();
        }

        if (_source != null)
        {
            _source.ResetRequested -= OnResetRequested;
            _source.Release();
        }

        if (_generator != null && _generator.Output == _matte) _generator.Output = null;
        if (_silhouette != null) _silhouette.Matte = null;
        if (_matte != null)
        {
            _matte.Release();
            Destroy(_matte);
            _matte = null;
        }
        _pendingFrame = null;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard?.zKey.wasPressedThisFrame == true)
        {
            if (_stardust != null) _rush.value = !_rush.value;
            if (_horizontalLines != null) _speedLines.value = !_speedLines.value;
            if (_dustEffect != null) _driftingDust.value = !_driftingDust.value;
            if (_selectedPreset.OptionalParticles != null) _particles.value = !_particles.value;
        }
        if (keyboard?.xKey.wasPressedThisFrame == true)
        {
            if (_meteorEffect != null) _shootingStars.value = !_shootingStars.value;
            if (_glitterEffect != null) _fallingGlitter.value = !_fallingGlitter.value;
            if (_selectedPreset.OptionalSmoke != null) _smoke.value = !_smoke.value;
            if (_selectedPreset.OptionalSparkle != null) _sparkle.value = !_sparkle.value;
        }
        if (keyboard?.cKey.wasPressedThisFrame == true && _selectedPreset.OptionalGrains != null)
            _grains.value = !_grains.value;

        // Camera and video textures update in place, so a frame the generator
        // was too busy to accept is still current when retried.
        if (_source.TryGetFrame(out var frame)) _pendingFrame = frame;
        if (_pendingFrame != null && _generator.Process(_pendingFrame))
            _pendingFrame = null;

        UpdateStardust(Time.deltaTime);
        UpdateRimLight(1 - Mathf.Exp(-RimTransitionRate * Time.deltaTime));

        _view.SetStatus(_source.StatusMessage, _generator.LastError,
                        _generator.InferenceTime);
    }

    // Private members

    const int MatteWidth = 1280;
    const int MatteHeight = 720;

    RenderTexture _matte;
    Texture _pendingFrame;
    VisualElement _options;
    Toggle _rush;
    Toggle _speedLines;
    SpeedLines _horizontalLines;
    ParticleEffect _stardust;
    float _rushProgress;
    Toggle _fallingGlitter;
    ParticleEffect _glitterEffect;
    Toggle _shootingStars;
    Toggle _driftingDust;
    Toggle _particles;
    Toggle _sparkle;
    Toggle _smoke;
    Toggle _grains;
    ParticleEffect _dustEffect;
    ParticleEffect _meteorEffect;
    EffectPreset _selectedPreset;
    float _baseBrightness;

    // Rim light changes glide over about a second, in step with the particle
    // cross-fade.
    const float RimTransitionRate = 3;

    // Only the selected preset emits; the others fade out on their own (see
    // ParticleEffect.Emitting).
    void SelectEffect(int index)
    {
        var count = _presets.Length;
        index = (index % count + count) % count;

        _selectedPreset = _presets[index];
        foreach (var preset in _presets)
            preset.Emitting = preset == _selectedPreset;

        var hasOptions = false;
        void ShowOption(Toggle toggle, bool show)
        {
            toggle.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            hasOptions |= show;
        }

        var layers = _selectedPreset.GetComponentsInChildren<ParticleEffect>();
        _stardust = layers.FirstOrDefault(e => e.RushProfile != null);
        ShowOption(_rush, _stardust != null);
        UpdateStardust(0);

        _horizontalLines = _selectedPreset.GetComponentsInChildren<SpeedLines>()
                                          .FirstOrDefault(l => l.Horizontal);
        ShowOption(_speedLines, _horizontalLines != null);
        if (_horizontalLines != null) _horizontalLines.SpawnLines = _speedLines.value;

        _dustEffect = layers.FirstOrDefault(e => e.Profile != null && e.Profile.Emitter == ParticleEmitter.Dust);
        ShowOption(_driftingDust, _dustEffect != null);
        if (_dustEffect != null) _dustEffect.enabled = _driftingDust.value;

        _meteorEffect = layers.FirstOrDefault(e => e.Profile != null && e.Profile.Emitter == ParticleEmitter.Meteors);
        ShowOption(_shootingStars, _meteorEffect != null);
        if (_meteorEffect != null) _meteorEffect.SpawnMeteors = _shootingStars.value;

        _glitterEffect = layers.FirstOrDefault(e => e.Profile != null && e.Profile.Emitter == ParticleEmitter.FallingGlitter);
        ShowOption(_fallingGlitter, _glitterEffect != null);
        if (_glitterEffect != null) _glitterEffect.Emitting = _fallingGlitter.value;

        ShowOption(_particles, _selectedPreset.OptionalParticles != null);
        ShowOption(_sparkle, _selectedPreset.OptionalSparkle != null);
        if (_selectedPreset.OptionalSparkle != null)
            _sparkle.SetValueWithoutNotify(_selectedPreset.OptionalSparkle.SparkleOn);
        ShowOption(_smoke, _selectedPreset.OptionalSmoke != null);
        ShowOption(_grains, _selectedPreset.OptionalGrains != null);
        _particles.SetValueWithoutNotify(_selectedPreset.ParticlesOn);
        _smoke.SetValueWithoutNotify(_selectedPreset.SmokeOn);
        _grains.SetValueWithoutNotify(_selectedPreset.GrainsOn);

        _options.style.display = hasOptions ? DisplayStyle.Flex : DisplayStyle.None;
        _view.SetSelectedEffect(index);
    }

    void OnLayerChanged(ChangeEvent<bool> evt)
    {
        _selectedPreset.ParticlesOn = _particles.value;
        _selectedPreset.SmokeOn = _smoke.value;
        _selectedPreset.GrainsOn = _grains.value;
        _selectedPreset.ApplyLayers();
    }

    void UpdateStardust(float dt)
    {
        if (_stardust == null) return;
        const float duration = 1;
        _rushProgress = Mathf.MoveTowards(_rushProgress, _rush.value ? 1 : 0, dt / duration);
        _stardust.Rush = Mathf.SmoothStep(0, 1, _rushProgress);
    }

    void UpdateRimLight(float t)
    {
        var preset = _selectedPreset;
        _silhouette.Color = Color.Lerp(_silhouette.Color, preset.RimColor, t);
        _baseBrightness = Mathf.Lerp(_baseBrightness, preset.RimBrightness, t);
        _silhouette.RimOnlyWeight = Mathf.Lerp(_silhouette.RimOnlyWeight, preset.RimOnly ? 1 : 0, t);

        // Fade the audio response with the preset, but keep the tracker's
        // attack out of the much slower rim transition.
        var mid = _bands.Levels.y;
        _silhouette.Brightness = _baseBrightness + 2 * mid * _silhouette.RimOnlyWeight;
    }

    void OnResetRequested()
    {
        _pendingFrame = null;
        _generator.Reset();
        _silhouette.ResetHistory();
        ClearTexture(_matte);
    }

    static void ClearTexture(RenderTexture texture)
    {
        if (texture == null) return;
        var previous = RenderTexture.active;
        RenderTexture.active = texture;
        GL.Clear(false, true, Color.clear);
        RenderTexture.active = previous;
    }
}

} // namespace Sturm.Vfx
