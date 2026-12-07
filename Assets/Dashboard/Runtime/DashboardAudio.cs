using System;
using Lasp;
using Unity.Collections;
using UnityEngine;

namespace Sturm.Dashboard {

// Check the device before LASP's FFT update. The analyzer owns its buffers
// while enabled and needs a live stream once a spectrum has been requested.
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(SpectrumAnalyzer))]
public sealed class DashboardAudio : MonoBehaviour
{
    public readonly float[] Levels = new float[2];
    public readonly float[] Needles = new float[2];
    public readonly float[] Bands = new float[3];
    public readonly float[] Spectrum = new float[64];
    public readonly float[] Wave = new float[256];
    internal event Action<NativeSlice<float>> WaveReceived;
    public int Channels { get; private set; }
    public string Error { get; private set; }

    SpectrumAnalyzer _analyzer;
    InputStream _stream;
    float _retryAt;

    void OnEnable()
    {
        _analyzer = GetComponent<SpectrumAnalyzer>();
        _analyzer.enabled = false;
        _retryAt = 0;
    }

    void Update()
    {
        if (_stream == null && Time.unscaledTime < _retryAt) return;
        try
        {
            if (_stream == null || !_stream.IsValid)
                _stream = AudioSystem.GetDefaultInputStream();

            if (_stream == null)
            {
                Disconnect("No audio input");
                return;
            }

            var samples = _stream.InterleavedDataSpan;
            var stride = _stream.ChannelCount;
            Channels = Mathf.Min(2, stride);
            Error = null;
            _analyzer.enabled = stride > 0;
            var frames = stride > 0 ? samples.Length / stride : 0;
            for (var ch = 0; ch < Levels.Length; ch++)
            {
                if (ch == 1 && Channels == 1)
                {
                    Levels[1] = Levels[0];
                    Needles[1] = Needles[0];
                    continue;
                }
                var db = frames > 0 ? _stream.GetChannelLevel(ch) : -80;
                Levels[ch] = Mathf.InverseLerp(-60, 0, db);
                // The needle integrates more slowly than the segment meter.
                var target = Mathf.Clamp01(Mathf.Pow(10, (db + 15) / 20));
                Needles[ch] = Mathf.Lerp(Needles[ch], target, 1 - Mathf.Exp(-Time.deltaTime * 8));
            }
            for (var i = 0; i < Bands.Length; i++)
            {
                var db = frames > 0 ? _stream.GetChannelLevel(0, (FilterType)(i + 1)) : -80;
                Bands[i] = Mathf.InverseLerp(-66, -6, db);
            }
            // Keep quiet passages legible on the oscilloscope. The spiral
            // records raw samples so each peak keeps its original height.
            var gain = Mathf.Pow(10, Mathf.Lerp(40, -6, Levels[0]) / 20);
            for (var i = 0; i < Wave.Length; i++)
                Wave[i] = frames > 0 ? gain * samples[(i * (frames - 1) / (Wave.Length - 1)) * stride] : 0;
            if (frames > 0) WaveReceived?.Invoke(_stream.GetChannelDataSlice(0));
        }
        catch (InvalidOperationException e)
        {
            Disconnect(e.Message);
        }
    }

    void LateUpdate()
    {
        if (!_analyzer.enabled) return;
        var bins = _analyzer.logSpectrumSpan;
        for (var i = 0; i < Spectrum.Length; i++)
            Spectrum[i] = Mathf.Clamp01(bins[i * bins.Length / Spectrum.Length]);
    }

    void Disconnect(string error)
    {
        Error = error;
        _retryAt = Time.unscaledTime + 1;
        _stream = null;
        Channels = 0;
        _analyzer.enabled = false;
        Array.Clear(Levels, 0, Levels.Length);
        Array.Clear(Needles, 0, Needles.Length);
        Array.Clear(Bands, 0, Bands.Length);
        Array.Clear(Wave, 0, Wave.Length);
        Array.Clear(Spectrum, 0, Spectrum.Length);
    }

    void OnDisable() => Disconnect(null);
}

} // namespace Sturm.Dashboard
