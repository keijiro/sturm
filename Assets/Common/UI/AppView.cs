using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Sturm.Common
{

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // ResetTransition handles Play Mode entry.
[RequireComponent(typeof(PanelRenderer))]
public sealed class AppView : MonoBehaviour
{
    [SerializeField] RenderTexture _picture = null;
    [SerializeField] PanelRenderer _audience = null;
    [SerializeField] Camera _audienceCamera = null;

    // Public members

    public event Action<int> EffectSelected;

    public static VisualElement ControlGroup(string title, params VisualElement[] controls)
    {
        var group = new VisualElement();
        var label = new Label(title);
        label.AddToClassList("caption");
        group.Add(label);
        var grid = new VisualElement();
        grid.AddToClassList("control-grid");
        foreach (var control in controls) grid.Add(control);
        group.Add(grid);
        return group;
    }

    public void Initialize(InputSource source, params VisualElement[] effectControls)
    {
        if (_arrivingScene >= 0 && _arrivingScene == gameObject.scene.buildIndex)
        {
            _arrivingScene = -1;
            _transitioning = true;
            _sceneBlack = true;
            SetPictureTint(0);
            StartCoroutine(FadeIn());
        }
        else if (_fadeToBlack) SetPictureTint(0);

        _effectControls = effectControls;
        _source = source;
        _source.FrameReady += SetPreview;
        _source.ResetRequested += ClearPreview;

        // URP needs a camera on the audience display to draw the overlay
        // even though the panel supplies the entire picture.
        var target = _audienceCamera.targetDisplay;
        if (target < Display.displays.Length)
        {
            var display = Display.displays[target];
            if (!display.active) display.Activate();
            _audienceCamera.enabled = true;
        }

        _audience.RegisterUIReloadCallback(BindAudience);
        _uiVersion = -1;
        _panelRenderer = GetComponent<PanelRenderer>();
        _panelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    public void Release()
    {
        StopAllCoroutines();
        _transitioning = false;
        _sceneBlack = false;
        _pictureTint = Color.white;
        _audiencePicture = null;
        if (_audience != null) _audience.UnregisterUIReloadCallback(BindAudience);
        if (_panelRenderer != null)
            _panelRenderer.UnregisterUIReloadCallback(OnUIReload);
        _panelRenderer = null;
        if (_source != null)
        {
            _source.FrameReady -= SetPreview;
            _source.ResetRequested -= ClearPreview;
        }
        _source = null;
        ClearPreview();
        UnbindUI();
    }

    public void SetEffects(IReadOnlyList<string> names, string label = "EFFECT", bool controlsFirst = false)
    {
        _effectLabel = label;
        _controlsFirst = controlsFirst;
        _effectChoices.Clear();
        if (names != null) _effectChoices.AddRange(names);
        BindEffects();
    }

    public void SetSelectedEffect(int index)
    {
        _effectIndex = index;
        RefreshEffectSelection();
    }

    public void SetStatus(string status, string error, double inferenceTime)
    {
        (_status, _error, _inferenceTime) = (status, error, inferenceTime);
        RefreshStatus();
    }

    // Private members

    InputSource _source;
    readonly List<string> _effectChoices = new();
    PanelRenderer _panelRenderer;
    VisualElement _root;
    string _effectLabel;
    bool _controlsFirst;
    VisualElement[] _effectControls = Array.Empty<VisualElement>();
    Image _inputPreview;
    Texture _inputFrame;
    DropdownField _sourceDropdown;
    Label _statusLabel;
    int _uiVersion = -1;
    int _effectIndex = -1;
    string _status;
    string _error;
    double _inferenceTime;

    const float FadeDuration = 0.5f;
    // Each scene owns its AppView. Hand the fade-in to the destination
    // so opening a scene directly still shows the picture immediately.
    static int _arrivingScene = -1;
    static bool _fadeToBlack;
    Toggle _ftb;
    bool _transitioning;
    bool _sceneBlack;
    Color _pictureTint = Color.white;
    Image _previewPicture;
    Image _audiencePicture;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetTransition()
    {
        _arrivingScene = -1;
        _fadeToBlack = false;
    }

    // Both cues drive one ramp so reversing a fade or changing scenes
    // midway never resets the picture to full brightness.
    float TargetBrightness => _sceneBlack || _fadeToBlack ? 0 : 1;

    void Update()
    {
        if (_ftb != null && Keyboard.current?.spaceKey.wasPressedThisFrame == true)
            _ftb.value = !_ftb.value;

        var brightness = _pictureTint.r;
        if (brightness == TargetBrightness) return;
        SetPictureTint(Mathf.MoveTowards(brightness, TargetBrightness,
                                        Time.unscaledDeltaTime / FadeDuration));
    }

    void OnFadeToBlackChanged(ChangeEvent<bool> change) => _fadeToBlack = change.newValue;

    void SwitchScene(int index)
    {
        if (_transitioning) return;
        _transitioning = true;
        _root.Q("scenes").SetEnabled(false);
        StartCoroutine(FadeOutAndLoad(index));
    }

    IEnumerator FadeOutAndLoad(int index)
    {
        _sceneBlack = true;
        while (_pictureTint.r > 0) yield return null;
        _arrivingScene = index;
        SceneManager.LoadSceneAsync(index);
    }

    IEnumerator FadeIn()
    {
        // Let the new scene finish its first frame at black before timing the fade.
        yield return null;
        _sceneBlack = false;
        while (_pictureTint.r != TargetBrightness) yield return null;
        _transitioning = false;
        _root?.Q("scenes")?.SetEnabled(true);
    }

    void SetPictureTint(float value)
    {
        _pictureTint = new Color(value, value, value, 1);
        if (_previewPicture != null) _previewPicture.tintColor = _pictureTint;
        if (_audiencePicture != null) _audiencePicture.tintColor = _pictureTint;
    }

    void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
    {
        if (root == null || version == _uiVersion) return;
        _uiVersion = version;

        UnbindUI();
        _root = root;
        BindFrameRate(root.Q<Label>("frameRate"));
        _previewPicture = root.Q<Image>("picture");
        _previewPicture.image = _picture;
        _previewPicture.tintColor = _pictureTint;
        _ftb = root.Q<Toggle>("ftb");
        _ftb.SetValueWithoutNotify(_fadeToBlack);
        _ftb.RegisterValueChangedCallback(OnFadeToBlackChanged);
        var scenes = root.Q("scenes");
        scenes.Clear();
        scenes.SetEnabled(!_transitioning);
        for (var i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            var index = i;
            var path = SceneUtility.GetScenePathByBuildIndex(i);
            var button = new Button(() => SwitchScene(index))
              { text = Path.GetFileNameWithoutExtension(path) };
            button.SetEnabled(i != SceneManager.GetActiveScene().buildIndex);
            scenes.Add(button);
        }
        _inputPreview = root.Q<Image>("cameraPreview");
        _sourceDropdown = root.Q<DropdownField>("sourceDropdown");
        _statusLabel = root.Q<Label>("statusLabel");

        var names = _source.SourceNames;
        _sourceDropdown.choices = new List<string>(names);
        _sourceDropdown.SetEnabled(names.Count > 0);
        _sourceDropdown.SetValueWithoutNotify
          (_source.SelectedIndex < 0 ? string.Empty : names[_source.SelectedIndex]);
        _sourceDropdown.RegisterValueChangedCallback(OnSourceChanged);
        BindEffects();
        _inputPreview.image = _inputFrame;
        RefreshStatus();
    }

    static void BindFrameRate(Label label)
    {
        var frame = Time.frameCount;
        var time = Time.unscaledTimeAsDouble;
        label.schedule.Execute(() =>
        {
            var now = Time.unscaledTimeAsDouble;
            var elapsed = now - time;
            if (elapsed <= 0) return;

            label.text = $"{(Time.frameCount - frame) / elapsed:F1} FPS";
            frame = Time.frameCount;
            time = now;
        }).Every(500).StartingIn(500);
    }

    void BindAudience(PanelRenderer renderer, VisualElement root, int version)
    {
        _audiencePicture = root?.Q<Image>("picture");
        if (_audiencePicture == null) return;
        _audiencePicture.image = _picture;
        _audiencePicture.tintColor = _pictureTint;
    }

    void BindEffects()
    {
        if (_root == null) return;
        var section = _root.Q("effectSection");
        var hasEffects = _effectChoices.Count > 0;
        section.style.display = hasEffects || _effectControls.Length > 0
                              ? DisplayStyle.Flex : DisplayStyle.None;
        foreach (var group in _effectControls) section.Add(group);
        var label = section.Q<Label>("effectLabel");
        label.text = _effectLabel;
        var effects = section.Q("effects");
        if (_controlsFirst)
        {
            label.BringToFront();
            effects.BringToFront();
        }
        label.style.display = effects.style.display = hasEffects ? DisplayStyle.Flex : DisplayStyle.None;
        effects.Clear();
        for (var i = 0; i < _effectChoices.Count; i++)
        {
            var index = i;
            effects.Add(new Button(() => EffectSelected?.Invoke(index)) { text = _effectChoices[i] });
        }
        RefreshEffectSelection();
        DisableFocus(_root);
    }

    // The keyboard belongs to timed cues, so nothing on the console may take
    // focus: a focused control would answer Space, Enter and the arrow keys
    // as well. With no focusable element, navigation events find no target,
    // and a click no longer leaves a selection behind.
    static void DisableFocus(VisualElement root)
      => root.Query<VisualElement>().ForEach(e => e.focusable = false);

    void RefreshEffectSelection()
    {
        var effects = _root?.Q("effects");
        if (effects == null) return;
        for (var i = 0; i < effects.childCount; i++)
            effects[i].SetEnabled(i != _effectIndex);
    }

    void UnbindUI()
    {
        foreach (var group in _effectControls) group.RemoveFromHierarchy();
        _ftb?.UnregisterValueChangedCallback(OnFadeToBlackChanged);
        _ftb = null;
        _sourceDropdown?.UnregisterValueChangedCallback(OnSourceChanged);
        _root?.Q("scenes")?.Clear();
        _root?.Q("effects")?.Clear();
        _root = null;
        _previewPicture = null;
        _inputPreview = null;
        _sourceDropdown = null;
        _statusLabel = null;
    }

    void OnSourceChanged(ChangeEvent<string> change) => _source.Select(_sourceDropdown.index);

    void ClearPreview() => SetPreview(null);

    void SetPreview(Texture frame)
    {
        // Both sources update their textures in place between switches.
        if (ReferenceEquals(_inputFrame, frame)) return;
        _inputFrame = frame;
        if (_inputPreview != null) _inputPreview.image = frame;
    }

    void RefreshStatus()
    {
        if (_statusLabel == null) return;
        var hasError = !string.IsNullOrEmpty(_error);
        _statusLabel.tooltip = hasError ? _error : _status;
        var inference = !hasError && _inferenceTime > 0 ? $"{_inferenceTime:F1} ms" : "—";
        _statusLabel.text = $"RVM {inference}";
    }
}

} // namespace Sturm.Common
