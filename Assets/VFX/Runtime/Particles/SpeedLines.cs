using UnityEngine;
using UnityEngine.Rendering;

namespace Sturm.Vfx
{

[RequireComponent(typeof(ParticleEffect))]
public sealed class SpeedLines : MonoBehaviour
{
    [field:SerializeField]
    public bool Horizontal { get; set; }

    public bool SpawnLines { get; set; }

    [field:SerializeField, Range(1, 4096)]
    public int Count { get; set; } = 100;

    // Flights per second for the slowest lines
    [field:SerializeField, Min(0.1f)]
    public float Speed { get; set; } = 2.5f;

    // Longest trail at full speed, as a fraction of the flight distance
    [field:SerializeField, Min(0)]
    public float Length { get; set; } = 0.64f;

    // Height of a horizontal quad in world units, before rotation
    [field:SerializeField, Min(0)]
    public float Height { get; set; } = 0.01f;

    // Stroke width in pixels at 1080p
    [field:SerializeField, Min(0)]
    public float Width { get; set; } = 1.5f;

    // Only Rush has an independent tint. Prism follows the rim light.
    [field:SerializeField, ColorUsage(false, true)]
    public Color Tint { get; set; } = new Color(0.8f, 0.9f, 1);

    [SerializeField, HideInInspector] Shader _shader = null;

    ParticleEffect _effect;
    Material _material;
    double _time;
    double _stopTime;

    void OnEnable()
    {
        _effect = GetComponent<ParticleEffect>();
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
        // On a preset change the Rush speed freezes. Let the last flights
        // finish but skip any line born after the cut.
        var rush = Horizontal ? 1 : _effect.Rush;
        var emitting = _effect.Emitting && (!Horizontal || SpawnLines);
        if (rush <= 0 || _shader == null || (!Horizontal && _effect.RushProfile == null)) return;
        if (!emitting && _time - _stopTime >= 1) return;
        _time += Time.deltaTime * Speed * rush;
        if (emitting) _stopTime = _time;

        if (_material == null)
            _material = new Material(_shader) { hideFlags = HideFlags.DontSave };

        var block = (int)(_time / 256);
        _material.SetInteger("_FlightBlock", block);
        _material.SetVector("_Flight", new Vector4((float)(_time - block * 256.0),
                                                    (float)(_time - _stopTime), Length, Width));
        var source = _effect.Source;
        _material.SetVector("_Origin", source.transform.position);
        _material.SetMatrix("_WorldToEmitter", source.transform.worldToLocalMatrix);
        _material.SetTexture("_Matte", source.Matte);
        _material.SetFloat("_MatteAspect", source.Matte != null ? source.Aspect : 0);
        // Draw the solid quads before the additive particles and silhouette
        // so both can use the same depth test against them.
        _material.renderQueue = Horizontal ? (int)RenderQueue.Geometry : (int)RenderQueue.Transparent;
        _material.SetInt("_ZWrite", Horizontal ? 1 : 0);
        _material.SetFloat("_Horizontal", Horizontal ? 1 : 0);
        _material.SetFloat("_Height", Height);
        _material.SetVector("_Direction", Horizontal ? Vector3.right : _effect.RushProfile.Gravity.normalized);
        _material.SetFloat("_Rush", rush);
        _material.SetVector("_Tint", Horizontal ? _effect.LightHue() : (Vector4)Tint.linear);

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
