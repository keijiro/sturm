using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sturm.Common
{

// Adapted from RvmInputSource in unity-rvm-coreml.
public sealed class InputSource : MonoBehaviour
{
    // Public members

    // Discard downstream state when switching cameras or when startup fails.
    public event Action ResetRequested;
    public event Action<Texture> FrameReady;

    public IReadOnlyList<string> SourceNames => _sourceNames;
    public int SelectedIndex => _selectedIndex;
    public string StatusMessage { get; private set; }

    public void Initialize()
    {
        if (_devices != null) return;

        _devices = WebCamTexture.devices;
        _sourceNames = new List<string>(_devices.Length);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var device in _devices)
        {
            var baseName = $"Camera · {device.name}";
            counts.TryGetValue(baseName, out var count);
            counts[baseName] = ++count;
            _sourceNames.Add(count == 1 ? baseName : $"{baseName} ({count})");
        }

        var saved = PlayerPrefs.GetString(PreferenceKey);
        _selectedIndex = _sourceNames.IndexOf(saved);
        if (_selectedIndex < 0 && _devices.Length > 0) _selectedIndex = 0;
    }

    public void Release()
    {
        _generation++;
        StopAllCoroutines();
        _switchCoroutine = null;
        StopCurrentSource();
    }

    public void Select(int index)
    {
        if (index < 0 || index >= _devices.Length)
        {
            _selectedIndex = -1;
            StatusMessage = "No camera was found.";
            return;
        }
        if (index == _currentIndex && _switchCoroutine == null) return;

        _selectedIndex = index;
        PlayerPrefs.SetString(PreferenceKey, _sourceNames[index]);
        PlayerPrefs.Save();
        if (_switchCoroutine != null) StopCoroutine(_switchCoroutine);
        _switchCoroutine = StartCoroutine(SwitchSource(index));
    }

    // Returns a frame only when the source has produced a new one.
    public bool TryGetFrame(out Texture texture)
    {
        texture = null;
        if (_webcam == null || !_webcam.isPlaying || !_webcam.didUpdateThisFrame ||
            _webcam.width <= 16 || _webcam.height <= 16)
            return false;

        // Share the oriented frame with the console to avoid a second blit.
        texture = _webcam.videoVerticallyMirrored ? GetOrientedInput(_webcam) : _webcam;
        FrameReady?.Invoke(texture);
        return true;
    }

    // Private members

    const float CameraStartTimeout = 5;
    const int RequestedCameraWidth = 1280;
    const int RequestedCameraHeight = 720;
    const int RequestedCameraFrameRate = 30;
    const string PreferenceKey = "Sturm.SelectedSource";

    WebCamDevice[] _devices;
    List<string> _sourceNames;
    WebCamTexture _webcam;
    RenderTexture _orientedInput;
    Coroutine _switchCoroutine;
    int _selectedIndex = -1;
    int _currentIndex = -1;
    int _generation;

    IEnumerator SwitchSource(int index)
    {
        var generation = ++_generation;
        StopCurrentSource();
        StatusMessage = $"Switching to {_sourceNames[index]}…";

        ResetRequested?.Invoke();
        _currentIndex = index;

        yield return StartCamera(_devices[index].name, generation);
        if (generation == _generation) _switchCoroutine = null;
    }

    IEnumerator StartCamera(string deviceName, int generation)
    {
        if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
            yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
        if (generation != _generation) yield break;
        if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
        {
            SetSourceError("Camera access was denied.");
            yield break;
        }

        try
        {
            _webcam = new WebCamTexture(deviceName, RequestedCameraWidth,
                                        RequestedCameraHeight, RequestedCameraFrameRate);
            _webcam.Play();
        }
        catch (Exception e)
        {
            _webcam = null;
            SetSourceError($"Camera could not start: {e.Message}");
            yield break;
        }

        var deadline = Time.realtimeSinceStartup + CameraStartTimeout;
        while (generation == _generation && _webcam.isPlaying &&
               (_webcam.width <= 16 || _webcam.height <= 16) &&
               Time.realtimeSinceStartup < deadline)
            yield return null;
        if (generation != _generation) yield break;
        if (!_webcam.isPlaying || _webcam.width <= 16 || _webcam.height <= 16)
        {
            _webcam.Stop();
            _webcam = null;
            SetSourceError($"Camera did not produce frames: {deviceName}.");
            yield break;
        }

        StatusMessage = $"Camera ready · {deviceName}";
    }

    // A scene unload may destroy the input before its controller releases it.
    void OnDestroy() => StopCurrentSource();

    void StopCurrentSource()
    {
        if (_webcam != null)
        {
            _webcam.Stop();
            Destroy(_webcam);
            _webcam = null;
        }
        ReleaseOrientedInput();

        _currentIndex = -1;
    }

    Texture GetOrientedInput(Texture source)
    {
        if (_orientedInput == null || _orientedInput.width != source.width ||
            _orientedInput.height != source.height)
        {
            ReleaseOrientedInput();
            _orientedInput = new RenderTexture(source.width, source.height, 0,
                                               RenderTextureFormat.ARGB32,
                                               RenderTextureReadWrite.sRGB)
            {
                name = "Oriented Camera Input",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _orientedInput.Create();
        }

        Graphics.Blit(source, _orientedInput, new Vector2(1, -1), new Vector2(0, 1));
        return _orientedInput;
    }

    void ReleaseOrientedInput()
    {
        if (_orientedInput == null) return;
        _orientedInput.Release();
        Destroy(_orientedInput);
        _orientedInput = null;
    }

    void SetSourceError(string message)
    {
        ResetRequested?.Invoke();
        StatusMessage = message;
    }
}

} // namespace Sturm.Common
