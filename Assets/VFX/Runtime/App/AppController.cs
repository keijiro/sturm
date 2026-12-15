using System.Linq;
using Rvm.CoreML;
using Sturm.Common;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UIElements;

namespace Sturm.Vfx
{

// Wires the input, matting, silhouette and particle effects together and
// handles the operator's controls.
public sealed class AppController : MonoBehaviour
{
    [SerializeField] InputSource _source = null;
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

        _view.SourceSelected += OnSourceSelected;
        _view.EffectSelected += SelectEffect;
        _view.SetSources(_source.SourceNames, _source.SelectedIndex);
        _view.SetEffects(_presets.Select(p => p.name).Append("Off").ToList());
        _rush = new Toggle { text = "Stardust Rush", value = false };
        _rushProgress = 0;
        _speedLines = new Toggle { text = "Horizontal Speed Lines", value = false };
        _speedLines.RegisterValueChangedCallback(e =>
        {
            if (_horizontalLines != null) _horizontalLines.SpawnLines = e.newValue;
        });
        _shootingStars = new Toggle { text = "Spawn Shooting Stars", value = false };
        _shootingStars.RegisterValueChangedCallback(e =>
        {
            if (_meteorEffect != null) _meteorEffect.SpawnMeteors = e.newValue;
        });
        _driftingDust = new Toggle { text = "Drifting Dust", value = true };
        _driftingDust.RegisterValueChangedCallback(e =>
        {
            if (_dustEffect != null) _dustEffect.enabled = e.newValue;
        });
        _fallingGlitter = new Toggle { text = "Falling Glitter", value = false };
        _fallingGlitter.RegisterValueChangedCallback(e =>
        {
            if (_glitterEffect != null) _glitterEffect.Emitting = e.newValue;
        });
        var controls = new VisualElement();
        controls.Add(_rush);
        controls.Add(_speedLines);
        controls.Add(_shootingStars);
        controls.Add(_driftingDust);
        controls.Add(_fallingGlitter);
        _view.Initialize(effectControls: controls);

        SelectEffect(_presets.Length);
        _source.Select(_source.SelectedIndex);
    }

    void OnDisable()
    {
        if (_view != null)
        {
            _view.SourceSelected -= OnSourceSelected;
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
        // Camera and video textures update in place, so a frame the generator
        // was too busy to accept is still current when retried.
        if (_source.TryGetFrame(out var frame))
        {
            _pendingFrame = frame;
            if (_source.IsCameraActive) _view.SetCameraPreview(frame);
        }
        if (_pendingFrame != null && _generator.Process(_pendingFrame))
            _pendingFrame = null;

        UpdateStardust(Time.deltaTime);
        UpdateRimLight();

        _view.SetStatus(_source.StatusMessage, _generator.LastError,
                        _generator.InferenceTime);
    }

    // Private members

    const int MatteWidth = 1280;
    const int MatteHeight = 720;

    RenderTexture _matte;
    Texture _pendingFrame;
    Toggle _rush;
    Toggle _speedLines;
    SpeedLines _horizontalLines;
    ParticleEffect _stardust;
    float _rushProgress;
    Toggle _fallingGlitter;
    ParticleEffect _glitterEffect;
    Toggle _shootingStars;
    Toggle _driftingDust;
    ParticleEffect _dustEffect;
    ParticleEffect _meteorEffect;
    EffectPreset _selectedPreset;

    // Rim light changes glide over about a second, in step with the particle
    // cross-fade.
    const float RimTransitionRate = 3;

    // Only the selected preset emits; the others fade out on their own (see
    // ParticleEffect.Emitting).
    void SelectEffect(int index)
    {
        var count = _presets.Length + 1;
        index = (index % count + count) % count;

        _selectedPreset = index < _presets.Length ? _presets[index] : null;
        var visible = _selectedPreset != null;
        _silhouette.enabled = visible;
        foreach (var preset in _presets)
        {
            // Off cuts even particles that are still fading from earlier presets.
            preset.gameObject.SetActive(visible);
            preset.Emitting = preset == _selectedPreset;
        }

        var layers = _selectedPreset != null
                   ? _selectedPreset.GetComponentsInChildren<ParticleEffect>()
                   : System.Array.Empty<ParticleEffect>();
        _stardust = layers.FirstOrDefault(e => e.RushProfile != null);
        _rush.style.display = _stardust != null ? DisplayStyle.Flex : DisplayStyle.None;
        UpdateStardust(0);

        _horizontalLines = _selectedPreset != null
                         ? _selectedPreset.GetComponentsInChildren<SpeedLines>().FirstOrDefault(l => l.Horizontal)
                         : null;
        _speedLines.style.display = _horizontalLines != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (_horizontalLines != null) _horizontalLines.SpawnLines = _speedLines.value;

        _dustEffect = layers.FirstOrDefault(e => e.Profile != null && e.Profile.Emitter == ParticleEmitter.Dust);
        _driftingDust.style.display = _dustEffect != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (_dustEffect != null) _dustEffect.enabled = _driftingDust.value;

        _meteorEffect = layers.FirstOrDefault(e => e.Profile != null && e.Profile.Emitter == ParticleEmitter.Meteors);
        _shootingStars.style.display = _meteorEffect != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (_meteorEffect != null) _meteorEffect.SpawnMeteors = _shootingStars.value;

        _glitterEffect = layers.FirstOrDefault(e => e.Profile != null && e.Profile.Emitter == ParticleEmitter.FallingGlitter);
        _fallingGlitter.style.display = _glitterEffect != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (_glitterEffect != null) _glitterEffect.Emitting = _fallingGlitter.value;

        _view.SetSelectedEffect(index);
    }

    void UpdateStardust(float dt)
    {
        if (_stardust == null) return;
        const float duration = 1;
        _rushProgress = Mathf.MoveTowards(_rushProgress, _rush.value ? 1 : 0, dt / duration);
        _stardust.Rush = Mathf.SmoothStep(0, 1, _rushProgress);
    }

    void UpdateRimLight()
    {
        var preset = _selectedPreset;
        if (preset == null) return;
        var t = 1 - Mathf.Exp(-RimTransitionRate * Time.deltaTime);
        _silhouette.Color = Color.Lerp(_silhouette.Color, preset.RimColor, t);
        _silhouette.Brightness = Mathf.Lerp(_silhouette.Brightness, preset.RimBrightness, t);
    }

    void OnSourceSelected(int index)
    {
        _source.Select(index);
        _view.SetSelectedSource(_source.SelectedIndex);
    }

    // Drop the previous source's preview as well as its matte, so neither
    // stays on screen while the new stream starts.
    void OnResetRequested()
    {
        _pendingFrame = null;
        _view.SetCameraPreview(null);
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
