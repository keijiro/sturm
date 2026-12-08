using Rvm.CoreML;
using Sturm.Common;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sturm.Words {

public sealed class WordsController : MonoBehaviour
{
    [SerializeField] Camera _camera = null;
    [SerializeField] InputSource _source = null;
    [SerializeField] MatteGenerator _matting = null;
    [SerializeField] AppView _controls = null;
    [SerializeField] Texture2D _atlas = null;
    [SerializeField, HideInInspector] Shader _shader = null;

    const int Segments = 32;
    const int WordCount = 225;
    Material _material;
    Texture _pendingFrame;
    RenderTexture _matte;

    void OnEnable()
    {
        _material = new Material(_shader);
        _material.SetTexture("_Atlas", _atlas);
        _material.SetInteger("_Segments", Segments);
        _source.Initialize();
        _source.ResetRequested += ResetInput;
        _controls.SourceSelected += _source.Select;
        _controls.SetSources(_source.SourceNames, _source.SelectedIndex);
        _controls.Initialize();
        _source.Select(_source.SelectedIndex);
    }

    void ResetInput()
    {
        _pendingFrame = null;
        _matte = null;
        _controls.SetCameraPreview(null);
        _matting.Reset();
    }

    void Update()
    {
        if (_source.TryGetFrame(out var frame))
        {
            _pendingFrame = frame;
            if (_source.IsCameraActive) _controls.SetCameraPreview(frame);
        }
        if (_pendingFrame != null && _matting.Process(_pendingFrame))
        {
            _pendingFrame = null;
            if (_matte == null) BindMatte();
        }
        _controls.SetStatus(_source.StatusMessage, _matting.LastError, _matting.InferenceTime);
    }

    void BindMatte()
    {
        // RVM reuses its output across source changes and video loops.
        // Keep the stage black until the first new inference writes its alpha.
        _matte = _matting.Output;
        var previous = RenderTexture.active;
        RenderTexture.active = _matte;
        GL.Clear(false, true, Color.clear);
        RenderTexture.active = previous;
        _material.SetTexture("_Matte", _matte);
    }

    void LateUpdate()
    {
        if (_matte == null) return;
        var draw = new RenderParams(_material)
        {
            camera = _camera,
            worldBounds = new Bounds(_camera.transform.position, Vector3.one * 300),
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false
        };
        Graphics.RenderPrimitives(draw, MeshTopology.Triangles, Segments * 6, WordCount);
    }

    void OnDisable()
    {
        if (_controls != null)
        {
            _controls.SourceSelected -= _source.Select;
            _controls.Release();
        }
        if (_source != null)
        {
            _source.ResetRequested -= ResetInput;
            _source.Release();
        }
        _pendingFrame = null;
        _matte = null;
        Destroy(_material);
    }
}

} // namespace Sturm.Words
