using Sturm.Common;
using UnityEngine;

namespace Sturm.Disco {

public sealed class ClubAnimation : MonoBehaviour
{
    [SerializeField, Range(60, 180)] float _bpm = 120;
    [SerializeField] AudioBands _bands = null;
    [SerializeField] Transform _clubCamera = null;
    [SerializeField] Transform _tiles = null;
    [SerializeField] Transform _spots = null;
    [SerializeField] Transform[] _heads = null;
    [SerializeField] Transform[] _speakers = null;
    [SerializeField] MeshRenderer _floor = null;
    [SerializeField] MeshRenderer _tube = null;

    Quaternion _tileRotation;
    Quaternion _spotRotation;
    (Quaternion rotation, Light spot, float intensity, MeshRenderer beam, float brightness)[] _fixtures;
    MaterialPropertyBlock _beamProperties;
    MaterialPropertyBlock _tubeProperties;
    float _lowPhase, _midPhase;
    Vector3[] _speakerPositions;
    Vector3[] _speakerScales;
    MaterialPropertyBlock _properties;
    float _beat;
    int _shot;
    float _shotBeat;
    int _floorPattern;

    public void CutCamera()
    {
        _shot = (_shot + 1) % ClubCamera.ShotCount;
        _shotBeat = 0;
    }

    void Awake()
    {
        _tileRotation = _tiles.localRotation;
        _spotRotation = _spots.localRotation;
        _fixtures = System.Array.ConvertAll(_heads, head =>
        {
            var spot = head.GetComponentInChildren<Light>();
            var beam = head.Find("Beam").GetComponent<MeshRenderer>();
            return (head.localRotation, spot, spot.intensity, beam, beam.sharedMaterial.GetFloat("_Intensity"));
        });
        _beamProperties = new MaterialPropertyBlock();
        _tubeProperties = new MaterialPropertyBlock();
        _speakerPositions = System.Array.ConvertAll(_speakers, t => t.localPosition);
        _speakerScales = System.Array.ConvertAll(_speakers, t => t.localScale);
        _properties = new MaterialPropertyBlock();
    }

    void Update()
    {
        var previous = (int)_beat;
        var beats = Time.deltaTime * _bpm / 60;
        _beat = (_beat + beats) % 32;
        _shotBeat = (_shotBeat + beats) % ClubCamera.LoopBeats;
        if ((int)_beat != previous) ShuffleFloor();

        var phase = _beat * (2 * Mathf.PI);
        _tiles.localRotation = Quaternion.AngleAxis(_beat * 360 / 16, Vector3.up) * _tileRotation;

        // Roll the projected reflections around the light axis so the
        // pattern travels across the walls without swinging out of the room.
        _spots.localRotation = _spotRotation * Quaternion.AngleAxis(-_beat * 360 / 32, Vector3.forward);

        var levels = _bands.Levels;
        var gain = 1 + 3 * levels.z;
        for (var i = 0; i < _heads.Length; i++)
        {
            var fixture = _fixtures[i];
            var pan = 26 * Mathf.Sin(phase / 8 + i * Mathf.PI / 2);
            var tilt = 12 * Mathf.Sin(phase / 4 + i) - 6;
            _heads[i].localRotation = Quaternion.Euler(tilt, 0, pan) * fixture.rotation;

            // The visible cone is additive geometry, independent of the light.
            fixture.spot.intensity = fixture.intensity * gain;
            _beamProperties.SetFloat("_Intensity", fixture.brightness * gain);
            fixture.beam.SetPropertyBlock(_beamProperties);
        }

        AnimateSpeakers(levels.x, levels.y);
        _tubeProperties.SetFloat("_Interference", levels.y);
        _tube.SetPropertyBlock(_tubeProperties);
    }

    void LateUpdate() => ClubCamera.Frame(_clubCamera, _shot, _shotBeat);

    void AnimateSpeakers(float low, float mid)
    {
        // Integrate each band separately so a change in level alters the
        // speed without jumping to a different point in the oscillation.
        _lowPhase = Mathf.Repeat(_lowPhase + 12 * low * Time.deltaTime, 2 * Mathf.PI);
        _midPhase = Mathf.Repeat(_midPhase + 18 * mid * Time.deltaTime, 2 * Mathf.PI);
        var stretch = 0.3f * low * Mathf.Sin(_lowPhase);
        var width = 1 + 0.225f * mid * Mathf.Sin(_midPhase);
        for (var i = 0; i < _speakers.Length; i++)
        {
            var scale = _speakerScales[i];
            _speakers[i].localScale = Vector3.Scale(scale, new Vector3(width, 1 + stretch, 1));
            // The cabinet pivot is halfway up its unit-height mesh.
            _speakers[i].localPosition = _speakerPositions[i] + Vector3.up * (scale.y * stretch / 2);
        }
    }

    void ShuffleFloor()
    {
        // URP Lit shares the base UVs with emission. Offset the repeating
        // mosaic by whole tiles so the grout stays put as the colors change.
        const int columns = 14, rows = 16;
        _floorPattern = (_floorPattern + Random.Range(1, columns * rows)) % (columns * rows);
        var x = (float)(_floorPattern % columns) / columns;
        var y = (float)(_floorPattern / columns) / rows;
        _properties.SetVector("_BaseMap_ST", new Vector4(1, 1, x, y));
        _floor.SetPropertyBlock(_properties);
    }
}

} // namespace Sturm.Disco
