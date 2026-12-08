using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Sturm.Common
{

[RequireComponent(typeof(PanelRenderer))]
public sealed class AppView : MonoBehaviour
{
    [SerializeField] RenderTexture _picture = null;
    [SerializeField] PanelRenderer _audience = null;

    // Public members

    public event Action<int> SourceSelected;
    public event Action<int> EffectSelected;

    public void Initialize(bool showVideoInput = true, VisualElement effectControls = null)
    {
        _effectControls = effectControls;
        _showVideoInput = showVideoInput;
        if (Display.displays.Length > 1 && !Display.displays[1].active)
            Display.displays[1].Activate();
        _audience.RegisterUIReloadCallback(BindAudience);
        _uiVersion = -1;
        _panelRenderer = GetComponent<PanelRenderer>();
        _panelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    public void Release()
    {
        if (_audience != null) _audience.UnregisterUIReloadCallback(BindAudience);
        if (_panelRenderer != null)
            _panelRenderer.UnregisterUIReloadCallback(OnUIReload);
        _panelRenderer = null;
        SetCameraPreview(null);
        UnbindUI();
    }

    public void SetSources(IReadOnlyList<string> names, int selected)
    {
        _sourceChoices.Clear();
        if (names != null) _sourceChoices.AddRange(names);
        _sourceIndex = selected;
        BindDropdown(_sourceDropdown, _sourceChoices, _sourceIndex, OnSourceChanged);
    }

    public void SetEffects(IReadOnlyList<string> names, string label = "EFFECT")
    {
        _effectLabel = label;
        _effectChoices.Clear();
        if (names != null) _effectChoices.AddRange(names);
        BindEffects();
    }

    public void SetSelectedSource(int index)
    {
        _sourceIndex = index;
        SetDropdownValue(_sourceDropdown, _sourceChoices, index);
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

    public void SetCameraPreview(Texture frame)
    {
        // The source updates the texture in place. Keep its binding until
        // the texture changes or the source resets.
        if (_cameraFrame == frame) return;
        _cameraFrame = frame;
        RefreshCameraPreview();
    }

    // Private members

    readonly List<string> _sourceChoices = new();
    readonly List<string> _effectChoices = new();
    PanelRenderer _panelRenderer;
    VisualElement _root;
    string _effectLabel;
    VisualElement _effectControls;
    Image _cameraPreview;
    Texture _cameraFrame;
    DropdownField _sourceDropdown;
    Label _statusLabel;
    bool _showVideoInput;
    int _uiVersion = -1;
    int _sourceIndex = -1;
    int _effectIndex = -1;
    string _status;
    string _error;
    double _inferenceTime;

    void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
    {
        if (root == null || version == _uiVersion) return;
        _uiVersion = version;

        UnbindUI();
        _root = root;
        root.Q<Image>("picture").image = _picture;
        var scenes = root.Q("scenes");
        scenes.Clear();
        for (var i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            var index = i;
            var path = SceneUtility.GetScenePathByBuildIndex(i);
            var button = new Button(() => SceneManager.LoadScene(index))
              { text = Path.GetFileNameWithoutExtension(path) };
            button.SetEnabled(i != SceneManager.GetActiveScene().buildIndex);
            scenes.Add(button);
        }
        root.Q("videoSection").style.display = _showVideoInput ? DisplayStyle.Flex : DisplayStyle.None;
        _cameraPreview = root.Q<Image>("cameraPreview");
        _sourceDropdown = root.Q<DropdownField>("sourceDropdown");
        _statusLabel = root.Q<Label>("statusLabel");

        BindDropdown(_sourceDropdown, _sourceChoices, _sourceIndex, OnSourceChanged);
        BindEffects();
        RefreshCameraPreview();
        RefreshStatus();
    }

    void BindAudience(PanelRenderer renderer, VisualElement root, int version)
    {
        if (root?.Q<Image>("picture") is Image image) image.image = _picture;
    }

    void BindEffects()
    {
        if (_root == null) return;
        var section = _root.Q("effectSection");
        section.style.display = _effectChoices.Count > 0 || _effectControls != null
                              ? DisplayStyle.Flex : DisplayStyle.None;
        if (_effectControls != null) section.Add(_effectControls);
        _root.Q<Label>("effectLabel").text = _effectLabel;
        var effects = _root.Q("effects");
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
        _effectControls?.RemoveFromHierarchy();
        _sourceDropdown?.UnregisterValueChangedCallback(OnSourceChanged);
        _root?.Q("scenes")?.Clear();
        _root?.Q("effects")?.Clear();
        _root = null;
        _cameraPreview = null;
        _sourceDropdown = null;
        _statusLabel = null;
    }

    static void BindDropdown(DropdownField dropdown, List<string> choices, int index,
                             EventCallback<ChangeEvent<string>> callback)
    {
        if (dropdown == null) return;
        dropdown.UnregisterValueChangedCallback(callback);
        dropdown.choices = new List<string>(choices);
        dropdown.SetEnabled(choices.Count > 0);
        SetDropdownValue(dropdown, choices, index);
        dropdown.RegisterValueChangedCallback(callback);
    }

    static void SetDropdownValue(DropdownField dropdown, List<string> choices, int index)
    {
        if (dropdown == null) return;
        var valid = index >= 0 && index < choices.Count;
        dropdown.SetValueWithoutNotify(valid ? choices[index] : string.Empty);
    }

    void OnSourceChanged(ChangeEvent<string> change)
    {
        _sourceIndex = _sourceDropdown.index;
        SourceSelected?.Invoke(_sourceIndex);
    }

    void RefreshCameraPreview()
    {
        if (_cameraPreview == null) return;
        _cameraPreview.image = _cameraFrame;
        _cameraPreview.style.display = _cameraFrame != null ? DisplayStyle.Flex : DisplayStyle.None;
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
