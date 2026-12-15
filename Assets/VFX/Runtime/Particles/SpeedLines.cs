using UnityEngine;
using UnityEngine.Rendering;

namespace Sturm.Vfx
{

[RequireComponent(typeof(ParticleEffect))]
public sealed class SpeedLines : MonoBehaviour
{
    [field:SerializeField, Range(1, 4096)]
    public int Count { get; set; } = 100;

    // Flights per second for the slowest lines
    [field:SerializeField, Min(0.1f)]
    public float Speed { get; set; } = 2.5f;

    [field:SerializeField, Range(0, 1)]
    public float Length { get; set; } = 0.64f;

    // Full width in pixels at 1080p
    [field:SerializeField, Min(0)]
    public float Width { get; set; } = 1.5f;

    [field:SerializeField, ColorUsage(false, true)]
    public Color Tint { get; set; } = new Color(0.8f, 0.9f, 1);

    [SerializeField, HideInInspector] Shader _shader = null;

    ParticleEffect _rush;
    Material _material;
    float _time;
    float _stopTime;

    void OnEnable()
    {
        _rush = GetComponent<ParticleEffect>();
        _time = 0;
        _stopTime = -1;
    }

    void OnDisable()
    {
        if (_material != null) Destroy(_material);
        _material = null;
    }

    void LateUpdate()
    {
        // On a preset change the Rush mix freezes. Let the last flights
        // finish but skip any line born after the cut.
        if (!_rush.Emitting && (_time - _stopTime >= 1 || _rush.IntensityScale <= 0)) return;
        _time += Time.deltaTime * Speed;
        if (_rush.Emitting) _stopTime = _time;
        if (_rush.IntensityScale <= 0 || _shader == null) return;

        if (_material == null)
            _material = new Material(_shader) { hideFlags = HideFlags.DontSave };

        _material.SetVector("_Flight", new Vector4(_time, _time - _stopTime, Length, Width));
        _material.SetVector("_Origin", _rush.Source.transform.position);
        _material.SetVector("_Direction", _rush.Profile.Gravity.normalized);
        _material.SetColor("_Tint", Tint.linear * _rush.IntensityScale);

        var rp = new RenderParams(_material)
        {
            worldBounds = new Bounds(Vector3.zero, Vector3.one * 1000),
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
            layer = gameObject.layer
        };
        Graphics.RenderPrimitives(rp, MeshTopology.Triangles, Count * 6);
    }
}

} // namespace Sturm.Vfx
