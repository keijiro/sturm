using UnityEngine;

namespace Sturm.Disco {

public sealed class ClubAnimation : MonoBehaviour
{
    [SerializeField, Range(60, 180)] float _bpm = 120;
    [SerializeField] Transform _tiles = null;
    [SerializeField] Transform _spots = null;
    [SerializeField] Transform[] _heads = null;
    [SerializeField] Transform[] _speakers = null;
    [SerializeField] MeshRenderer _floor = null;

    Quaternion _tileRotation;
    Quaternion _spotRotation;
    Quaternion[] _headRotations;
    Vector3[] _speakerPositions;
    Vector3[] _speakerScales;
    MaterialPropertyBlock _properties;
    float _beat;
    int _floorPattern;

    void Awake()
    {
        _tileRotation = _tiles.localRotation;
        _spotRotation = _spots.localRotation;
        _headRotations = System.Array.ConvertAll(_heads, t => t.localRotation);
        _speakerPositions = System.Array.ConvertAll(_speakers, t => t.localPosition);
        _speakerScales = System.Array.ConvertAll(_speakers, t => t.localScale);
        _properties = new MaterialPropertyBlock();
    }

    void Update()
    {
        var previous = (int)_beat;
        _beat = (_beat + Time.deltaTime * _bpm / 60) % 32;
        if ((int)_beat != previous) ShuffleFloor();

        var phase = _beat * (2 * Mathf.PI);
        _tiles.localRotation = Quaternion.AngleAxis(_beat * 360 / 16, Vector3.up) * _tileRotation;

        // Roll the projected reflections around the light axis so the
        // pattern travels across the walls without swinging out of the room.
        _spots.localRotation = _spotRotation * Quaternion.AngleAxis(-_beat * 360 / 32, Vector3.forward);

        for (var i = 0; i < _heads.Length; i++)
        {
            // Each fixture carries both the light and its visible cone.
            var pan = 26 * Mathf.Sin(phase / 8 + i * Mathf.PI / 2);
            var tilt = 12 * Mathf.Sin(phase / 4 + i) - 6;
            _heads[i].localRotation = Quaternion.Euler(tilt, 0, pan) * _headRotations[i];
        }

        // Compress on the kick, then spring back with a smaller second bounce.
        var t = Mathf.Repeat(_beat + 0.1f, 1);
        var stretch = -0.2f * Mathf.Sin(t * 4 * Mathf.PI) * (1 - t) * (1 - t);
        var width = 1 / Mathf.Sqrt(1 + stretch);
        for (var i = 0; i < _speakers.Length; i++)
        {
            var scale = _speakerScales[i];
            _speakers[i].localScale = Vector3.Scale(scale, new Vector3(width, 1 + stretch, width));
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
