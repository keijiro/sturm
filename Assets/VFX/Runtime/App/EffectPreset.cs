using UnityEngine;

namespace Sturm.Vfx
{

// A selectable look: the ParticleEffects under this GameObject run together
// as layers (fine dust plus outlined shapes, for example), and the silhouette
// they share takes this preset's rim light.
public sealed class EffectPreset : MonoBehaviour
{
    // Public properties

    [field:SerializeField]
    public bool RimOnly { get; set; }

    [field:SerializeField]
    public ParticleEffect OptionalParticles { get; set; }

    [field:SerializeField]
    public ParticleEffect OptionalSparkle { get; set; }

    [field:SerializeField]
    public ParticleEffect OptionalSmoke { get; set; }

    [field:SerializeField]
    public ParticleEffect OptionalGrains { get; set; }

    // Keep the operator's choices when another preset takes over emission.
    [field:SerializeField]
    public bool ParticlesOn { get; set; } = true;

    [field:SerializeField]
    public bool SmokeOn { get; set; }

    [field:SerializeField]
    public bool GrainsOn { get; set; }

    // The rim glides toward these values before audio modulation.
    [field:SerializeField, ColorUsage(false)]
    public Color RimColor { get; set; } = new Color32(0x8a, 0xb2, 0xcc, 0xff);

    [field:SerializeField, Range(0, 8)]
    public float RimBrightness { get; set; } = 1.5f;

    // Public members

    public bool Emitting
    {
        set
        {
            foreach (var effect in GetComponentsInChildren<ParticleEffect>())
                effect.Emitting = value;
            if (value) ApplyLayers();
        }
    }

    public void ApplyLayers()
    {
        if (OptionalParticles != null) OptionalParticles.Emitting = ParticlesOn;
        if (OptionalSmoke != null) OptionalSmoke.Emitting = SmokeOn;
        if (OptionalGrains != null) OptionalGrains.Emitting = GrainsOn;
    }
}

} // namespace Sturm.Vfx
