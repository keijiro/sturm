using Sturm.Common;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sturm.Words {

public sealed class WordsController : MonoBehaviour
{
    [SerializeField] Camera _camera = null;
    [SerializeField] AppView _controls = null;
    [SerializeField] Texture2D _atlas = null;
    [SerializeField, HideInInspector] Shader _shader = null;

    const int Segments = 32;
    const int WordCount = 225;
    Material _material;

    void OnEnable()
    {
        _material = new Material(_shader);
        _material.SetTexture("_Atlas", _atlas);
        _material.SetInteger("_Segments", Segments);
        _controls.Initialize(showVideoInput: false);
    }

    void LateUpdate()
    {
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
        _controls.Release();
        Destroy(_material);
    }
}

} // namespace Sturm.Words
