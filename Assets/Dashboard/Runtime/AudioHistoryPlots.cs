using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sturm.Dashboard {

sealed class AudioHistoryPlots
{
    // Keep just over a second of spectrum history at 60 rows per second.
    const int RowCount = 64;
    const int RowsPerSecond = 60;
    const int WaveCount = 32768;
    const int WaveSampleStep = 2;
    const float NominalTurnsPerSample = 80f / (WaveCount - 1);

    readonly GraphicsBuffer _spectrum, _rowLags, _wave;
    readonly int[] _lags = new int[RowCount];
    NativeArray<Vector2> _waveUpload;
    readonly Material _material;
    readonly CommandBuffer _commands = new() { name = "Dashboard Audio History" };
    int _waveHead, _waveLength, _nextSample;
    int _energySamples;
    double _energy;
    float _gain = 1, _targetGain = 1;
    long _lastTick = -1;

    public AudioHistoryPlots(Shader shader, DashboardAudio audio)
    {
        _spectrum = new GraphicsBuffer(GraphicsBuffer.Target.Structured, RowCount * audio.Spectrum.Length, sizeof(float));
        _rowLags = new GraphicsBuffer(GraphicsBuffer.Target.Structured, RowCount, sizeof(int));
        _wave = new GraphicsBuffer(GraphicsBuffer.Target.Structured, WaveCount, 2 * sizeof(float));
        _waveUpload = new NativeArray<Vector2>(WaveCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
        _material = new Material(shader);
        _material.SetBuffer("_Spectrum", _spectrum);
        _material.SetBuffer("_RowLags", _rowLags);
        _material.SetBuffer("_Wave", _wave);
        _material.SetInteger("_BinCount", audio.Spectrum.Length);
        _material.SetInteger("_RowCount", RowCount);
        _material.SetInteger("_WaveCount", WaveCount);
        _material.SetFloat("_NominalTurnsPerSample", NominalTurnsPerSample);
    }

    public void SetPaper(bool paper) => _material.SetFloat("_Paper", paper ? 1 : 0);

    public void AppendWave(NativeSlice<float> samples, int sampleRate)
    {
        // Keep the sampling phase across LASP blocks, even when a short
        // block ends before the next retained sample.
        var start = _nextSample;
        if (samples.Length <= start)
        {
            _nextSample -= samples.Length;
            return;
        }
        var available = 1 + (samples.Length - 1 - start) / WaveSampleStep;
        _nextSample = start + available * WaveSampleStep - samples.Length;
        var count = Mathf.Min(available, WaveCount);
        start += (available - count) * WaveSampleStep;
        // Each frame ends at the same angle. Store each sample's phase with
        // its amplitude so later frames move peaks outward along a fixed ray.
        var turns = Mathf.Max(1, Mathf.RoundToInt(available * NominalTurnsPerSample));
        var turnsPerSample = (float)turns / available;
        // Measure a second of the displayed signal before choosing a new
        // gain. A two-second time constant lets individual beats keep their
        // dynamics. Bake the gain into new points so older turns stay put.
        var window = Mathf.Max(1, sampleRate / WaveSampleStep);
        var follow = (float)(1 - System.Math.Exp(-0.5 / window));
        for (var i = 0; i < count; i++)
        {
            var sample = samples[start + i * WaveSampleStep];
            _gain += (_targetGain - _gain) * follow;
            var level = Mathf.Clamp(sample * _gain, -1, 1);
            _waveUpload[i] = new Vector2(level, (count - 1 - i) * turnsPerSample);

            _energy += sample * sample;
            if (++_energySamples >= window)
            {
                // Aim for 0.25 RMS to leave room for peaks. Limit the lift
                // to 4x so ambience during a rest stays near the baseline.
                var rms = Mathf.Sqrt((float)(_energy / _energySamples));
                _targetGain = 0.25f / Mathf.Max(0.0625f, rms);
                _energy = 0;
                _energySamples = 0;
            }
        }
        var first = Mathf.Min(count, WaveCount - _waveHead);
        _wave.SetData(_waveUpload, 0, _waveHead, first);
        if (first < count) _wave.SetData(_waveUpload, first, 0, count - first);
        _waveHead = (_waveHead + count) % WaveCount;
        _waveLength = Mathf.Min(_waveLength + count, WaveCount);
    }

    public void Render(DashboardAudio audio, double time, PageTargets current, PageTargets incoming)
    {
        var bins = audio.Spectrum.Length;
        var tick = (long)(time * RowsPerSecond);
        var elapsed = tick - _lastTick;
        var row = (int)(tick % RowCount);
        if (elapsed != 0)
        {
            // For a missed tick, point back to the preceding FFT. The shader
            // checks its age before reading a slot that may have wrapped.
            if (_lastTick < 0 || elapsed >= RowCount)
                System.Array.Fill(_lags, RowCount);
            else
                for (var i = 1; i < elapsed; i++)
                    _lags[(int)((_lastTick + i) % RowCount)] = i;
            _lags[row] = 0;
            _rowLags.SetData(_lags);
            _lastTick = tick;
        }
        _spectrum.SetData(audio.Spectrum, 0, row * bins, bins);
        _material.SetInteger("_NewestRow", row);

        if (audio.Channels == 0)
        {
            _waveLength = _nextSample = _energySamples = 0;
            _energy = 0;
            _gain = _targetGain = 1;
        }
        _material.SetInteger("_WaveWriteIndex", _waveHead);
        _material.SetInteger("_WaveLength", _waveLength);

        _commands.Clear();
        current?.Draw(_commands, _material, bins);
        incoming?.Draw(_commands, _material, bins);
        Graphics.ExecuteCommandBuffer(_commands);
    }

    public void Release()
    {
        _commands.Release();
        _spectrum.Dispose();
        _rowLags.Dispose();
        _wave.Dispose();
        _waveUpload.Dispose();
        Object.Destroy(_material);
    }

    // Both pages read the same live history during a scroll, but each card
    // needs a projection and pixel size fitted to its own rectangle.
    public sealed class PageTargets
    {
        // View the FFT history from the side so its depth can use
        // the width of a landscape card. Frame both ends at full signal level.
        readonly PlotTarget _spectrogram = new("Dashboard Spectrogram", new(2.70f, 1.17f), Quaternion.Euler(12, -39, 0));
        // Frame the spiral halfway between silence and a full-scale peak.
        readonly PlotTarget _spiral = new("Dashboard Spiral Scope", new(2.44f, 1.34f), Quaternion.Euler(20, -14, 0), 0.5f);

        public RenderTexture GetImage(Instrument kind, Vector2Int pixels)
          => (kind == Instrument.Spectrogram ? _spectrogram : _spiral).Resize(pixels);

        public void Draw(CommandBuffer commands, Material material, int bins)
        {
            _spectrogram.Draw(commands, material, 0, (bins - 1) * RowCount);
            _spiral.Draw(commands, material, 1, WaveCount - 1);
        }

        public void Release()
        {
            _spectrogram.Release();
            _spiral.Release();
        }
    }

    sealed class PlotTarget
    {
        readonly string _name;
        readonly Vector2 _halfSize;
        readonly Matrix4x4 _view;
        readonly MaterialPropertyBlock _properties = new();
        RenderTexture _image;

        public PlotTarget(string name, Vector2 halfSize, Quaternion rotation, float centerHeight = 0)
        {
            _name = name;
            _halfSize = halfSize;
            _view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.Rotate(Quaternion.Inverse(rotation))
                  * Matrix4x4.Translate(Vector3.down * centerHeight);
        }

        public RenderTexture Resize(Vector2Int pixels)
        {
            if (pixels.x < 1 || pixels.y < 1)
            {
                Release();
                return null;
            }
            if (_image != null && _image.width == pixels.x && _image.height == pixels.y) return _image;

            Release();
            // Both histories fade below one 8-bit alpha step before they expire.
            var desc = new RenderTextureDescriptor(pixels.x, pixels.y, RenderTextureFormat.ARGBHalf, 16)
              { msaaSamples = 4 };
            desc.msaaSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc);
            _image = new RenderTexture(desc) { name = _name, wrapMode = TextureWrapMode.Clamp };
            var aspect = (float)pixels.x / pixels.y;
            var h = Mathf.Max(_halfSize.y, _halfSize.x / aspect);
            var w = h * aspect;
            var ortho = Matrix4x4.Ortho(-w, w, -h, h, -4, 4);
            _properties.SetMatrix("_PlotProjection", GL.GetGPUProjectionMatrix(ortho, true) * _view);
            _properties.SetVector("_PixelSize", new Vector4(2f / pixels.x, 2f / pixels.y, 0, 0));
            return _image;
        }

        public void Draw(CommandBuffer commands, Material material, int pass, int quads)
        {
            if (_image == null) return;
            commands.SetRenderTarget(_image);
            // The UI supplies ink color. White at zero coverage also keeps
            // multisample resolves from leaving a dark fringe in paper mode.
            commands.ClearRenderTarget(true, true, new Color(1, 1, 1, 0));
            commands.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, quads * 6, 1, _properties);
        }

        public void Release()
        {
            Object.Destroy(_image);
            _image = null;
        }
    }
}

} // namespace Sturm.Dashboard
