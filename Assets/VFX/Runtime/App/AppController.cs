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
        _driftingDust = new Toggle { value = true };
        _driftingDust.RegisterValueChangedCallback(e =>
        {
            if (_dustEffect != null) _dustEffect.Emitting = e.newValue;
        });
        _fallingGlitter = new Toggle { text = "Glitter (X)", value = false };
        _fallingGlitter.RegisterValueChangedCallback(e =>
        {
            if (_glitterEffect != null) _glitterEffect.Emitting = e.newValue;
        });
        _particles = new LayerButton("Particles (Z)");
        _smoke = new LayerButton("Smoke (X)");
        _grains = new LayerButton("Grains (C)");
        _options = AppView.ControlGroup("OPTIONS", _rush, _speedLines, _driftingDust,
                                        _shootingStars, _fallingGlitter,
                                        _particles.Button, _smoke.Button, _grains.Button);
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
        }
        if (keyboard?.xKey.wasPressedThisFrame == true)
        {
            if (_meteorEffect != null) _shootingStars.value = !_shootingStars.value;
            if (_glitterEffect != null) _fallingGlitter.value = !_fallingGlitter.value;
        }
        if (_dustEffect != null && keyboard?[_dustKey].wasPressedThisFrame == true)
            _driftingDust.value = !_driftingDust.value;
        UpdateLayers(keyboard);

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
    Key _dustKey;
    LayerButton _particles;
    LayerButton _smoke;
    LayerButton _grains;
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
        void ShowOption(VisualElement control, bool show)
        {
            control.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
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

        _dustEffect = _selectedPreset.OptionalDust;
        _dustKey = _stardust != null ? Key.X : Key.Z;
        _driftingDust.text = $"Dust ({_dustKey})";
        ShowOption(_driftingDust, _dustEffect != null);
        if (_dustEffect != null) _dustEffect.Emitting = _driftingDust.value;

        _meteorEffect = layers.FirstOrDefault(e => e.Profile != null && e.Profile.Emitter == ParticleEmitter.Meteors);
        ShowOption(_shootingStars, _meteorEffect != null);
        if (_meteorEffect != null) _meteorEffect.SpawnMeteors = _shootingStars.value;

        _glitterEffect = layers.FirstOrDefault(e => e.Profile != null && e.Profile.Emitter == ParticleEmitter.FallingGlitter);
        ShowOption(_fallingGlitter, _glitterEffect != null);
        if (_glitterEffect != null) _glitterEffect.Emitting = _fallingGlitter.value;

        ShowOption(_particles.Button, _selectedPreset.OptionalParticles != null);
        ShowOption(_smoke.Button, _selectedPreset.OptionalSmoke != null);
        ShowOption(_grains.Button, _selectedPreset.OptionalGrains != null);
        ReleaseLayers();
        UpdateLayers(Keyboard.current);

        _options.style.display = hasOptions ? DisplayStyle.Flex : DisplayStyle.None;
        _view.SetSelectedEffect(index);
    }

    // Button captures its pointer until release, even outside its bounds.
    // Keep that hold independent of the key so either can outlast the other.
    sealed class LayerButton
    {
        public readonly Button Button;
        int _pointer = -1;

        public LayerButton(string label)
        {
            Button = new Button { text = label, focusable = false };
            Button.RegisterCallback<PointerCaptureEvent>(e => _pointer = e.pointerId);
            Button.RegisterCallback<PointerCaptureOutEvent>(e => _pointer = -1);
        }

        public void Release()
        {
            if (_pointer >= 0) Button.ReleasePointer(_pointer);
            _pointer = -1;
            Button.RemoveFromClassList("held");
        }

        public void Update(ParticleEffect effect, bool key)
        {
            if (effect == null) return;
            effect.Emitting = key || _pointer >= 0;
            Button.EnableInClassList("held", effect.Emitting);
        }
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && _particles != null) ReleaseLayers();
    }

    void ReleaseLayers()
    {
        _particles.Release();
        _smoke.Release();
        _grains.Release();
    }

    void UpdateLayers(Keyboard keyboard)
    {
        _particles.Update(_selectedPreset.OptionalParticles, keyboard?.zKey.isPressed == true);
        _smoke.Update(_selectedPreset.OptionalSmoke, keyboard?.xKey.isPressed == true);
        _grains.Update(_selectedPreset.OptionalGrains, keyboard?.cKey.isPressed == true);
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
