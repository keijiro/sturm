using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sturm.Dashboard {

sealed class AudioHistoryPlots
{
    const int RowCount = 48;
    const int RowsPerSecond = 27;
    const int WaveCount = 16384;
    const int WaveSampleStep = 2;

    readonly GraphicsBuffer _spectrum, _rowLags, _wave;
    readonly int[] _lags = new int[RowCount];
    readonly NativeArray<float> _waveUpload;
    readonly Material _material;
    readonly CommandBuffer _commands = new() { name = "Dashboard Audio History" };
    // View the longer FFT history more from the side so its depth can use
    // the width of a landscape card. Frame both ends at full signal level.
    readonly PlotTarget _spectrogram = new("Dashboard Spectrogram", new(2.70f, 1.17f), Quaternion.Euler(12, -39, 0));
    readonly PlotTarget _spiral = new("Dashboard Spiral Scope", new(1.44f, 0.98f), Quaternion.Euler(30, -14, 0));
    int _waveHead, _waveLength, _nextSample;
    long _lastTick = -1;

    public AudioHistoryPlots(Shader shader, DashboardAudio audio)
    {
        _spectrum = new GraphicsBuffer(GraphicsBuffer.Target.Structured, RowCount * audio.Spectrum.Length, sizeof(float));
        _rowLags = new GraphicsBuffer(GraphicsBuffer.Target.Structured, RowCount, sizeof(int));
        _wave = new GraphicsBuffer(GraphicsBuffer.Target.Structured, WaveCount, sizeof(float));
        _waveUpload = new NativeArray<float>(WaveCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
        _material = new Material(shader);
        _material.SetBuffer("_Spectrum", _spectrum);
        _material.SetBuffer("_RowLags", _rowLags);
        _material.SetBuffer("_Wave", _wave);
        _material.SetInteger("_BinCount", audio.Spectrum.Length);
        _material.SetInteger("_RowCount", RowCount);
        _material.SetInteger("_WaveCount", WaveCount);
    }

    public RenderTexture GetImage(Instrument kind, Vector2Int pixels)
      => (kind == Instrument.Spectrogram ? _spectrogram : _spiral).Resize(pixels);

    public void SetPaper(bool paper) => _material.SetFloat("_Paper", paper ? 1 : 0);

    public unsafe void AppendWave(NativeSlice<float> samples, float gain)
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
        // The LASP channel can already be strided inside interleaved audio.
        // Gather only the retained samples before uploading the new ring span.
        UnsafeUtility.MemCpyStride(_waveUpload.GetUnsafePtr(), sizeof(float),
                                   samples.Slice(start).GetUnsafeReadOnlyPtr(),
                                   samples.Stride * WaveSampleStep, sizeof(float), count);
        var first = Mathf.Min(count, WaveCount - _waveHead);
        _wave.SetData(_waveUpload, 0, _waveHead, first);
        if (first < count) _wave.SetData(_waveUpload, first, 0, count - first);
        _waveHead = (_waveHead + count) % WaveCount;
        _waveLength = Mathf.Min(_waveLength + count, WaveCount);
        _material.SetFloat("_WaveGain", gain);
    }

    public void Render(DashboardAudio audio, double time)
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

        if (audio.Channels == 0) _waveLength = _nextSample = 0;
        _material.SetInteger("_WaveWriteIndex", _waveHead);
        _material.SetInteger("_WaveLength", _waveLength);

        _commands.Clear();
        _spectrogram.Draw(_commands, _material, 0, (bins - 1) * (RowCount - 1));
        _spiral.Draw(_commands, _material, 1, WaveCount - 1);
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
        _spectrogram.Release();
        _spiral.Release();
    }

    sealed class PlotTarget
    {
        readonly string _name;
        readonly Vector2 _halfSize;
        readonly Matrix4x4 _view;
        readonly MaterialPropertyBlock _properties = new();
        RenderTexture _image;

        public PlotTarget(string name, Vector2 halfSize, Quaternion rotation)
        {
            _name = name;
            _halfSize = halfSize;
            _view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.Rotate(Quaternion.Inverse(rotation));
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
            var desc = new RenderTextureDescriptor(pixels.x, pixels.y, RenderTextureFormat.ARGB32, 16)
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
