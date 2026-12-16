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

    // Discard downstream state when switching cameras or losing the stream.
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
        StopAllCoroutines();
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

        _selectedIndex = index;
        PlayerPrefs.SetString(PreferenceKey, _sourceNames[index]);
        PlayerPrefs.Save();
        Release();
        ResetRequested?.Invoke();
        StartCoroutine(RunCamera(_devices[index].name));
    }

    // Returns a frame only when the source has produced a new one.
    public bool TryGetFrame(out Texture texture)
    {
        texture = null;
        if (_webcam == null || !_webcam.isPlaying || !_webcam.didUpdateThisFrame ||
            _webcam.width <= 16 || _webcam.height <= 16)
            return false;

        if (!_receiving)
        {
            _receiving = true;
            StatusMessage = $"Camera ready · {_devices[_selectedIndex].name}";
        }
        _deadline = Time.realtimeSinceStartupAsDouble + FrameTimeout;

        // Share the oriented frame with the console to avoid a second blit.
        texture = _webcam.videoVerticallyMirrored ? GetOrientedInput(_webcam) : _webcam;
        FrameReady?.Invoke(texture);
        return true;
    }

    // Private members

    const double FrameTimeout = 5;
    const double RetryDelay = 5;
    const int RequestedCameraWidth = 1280;
    const int RequestedCameraHeight = 720;
    const int RequestedCameraFrameRate = 30;
    const string PreferenceKey = "Sturm.SelectedSource";

    WebCamDevice[] _devices;
    List<string> _sourceNames;
    WebCamTexture _webcam;
    RenderTexture _orientedInput;
    int _selectedIndex = -1;
    bool _receiving;
    double _deadline;

    IEnumerator RunCamera(string deviceName)
    {
        StatusMessage = $"Switching to {_sourceNames[_selectedIndex]}…";
        if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
            yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
        if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
        {
            StatusMessage = "Camera access was denied.";
            yield break;
        }

        while (true)
        {
            // Unity can fall back to the default camera for an unknown name.
            // Never put another camera on stage while waiting for a re-plug.
            if (!Array.Exists(WebCamTexture.devices, device => device.name == deviceName))
                StatusMessage = $"Waiting for camera · {deviceName}";
            else if (StartCamera(deviceName))
            {
                // isPlaying and the dimensions can survive a stalled stream.
                // Only a frame delivered to the scene extends the deadline.
                _deadline = Time.realtimeSinceStartupAsDouble + FrameTimeout;
                while (Time.realtimeSinceStartupAsDouble < _deadline)
                    yield return null;

                StatusMessage = $"No camera frames · Retrying {deviceName}…";
                StopCurrentSource();
                ResetRequested?.Invoke();
            }

            var retryAt = Time.realtimeSinceStartupAsDouble + RetryDelay;
            while (Time.realtimeSinceStartupAsDouble < retryAt)
                yield return null;
        }
    }

    bool StartCamera(string deviceName)
    {
        try
        {
            _webcam = new WebCamTexture(deviceName, RequestedCameraWidth,
                                        RequestedCameraHeight, RequestedCameraFrameRate);
            _webcam.Play();
            return true;
        }
        catch (Exception e)
        {
            StopCurrentSource();
            StatusMessage = $"Camera could not start: {e.Message}";
            return false;
        }
    }

    // A scene unload may destroy the input before its controller releases it.
    void OnDestroy() => StopCurrentSource();

    void StopCurrentSource()
    {
        if (_webcam != null)
        {
            if (_webcam.isPlaying) _webcam.Stop();
            Destroy(_webcam);
            _webcam = null;
        }
        ReleaseOrientedInput();
        _receiving = false;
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
}

} // namespace Sturm.Common
