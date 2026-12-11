using UnityEngine;
using UnityEngine.Rendering;

namespace Sturm.Dashboard {

sealed class HeartMonitor
{
    public RenderTexture Image { get; }

    readonly Mesh _mesh;
    readonly Matrix4x4 _modelTransform;
    readonly Material _material;
    readonly Mesh _orbit;
    readonly Mesh _satellite;
    readonly MaterialPropertyBlock _satelliteSurface = new();
    readonly CommandBuffer _commands = new() { name = "Dashboard Heart" };

    int _renderedFrame = -1;

    static float Sway(float t, float channel)
      => Mathf.PerlinNoise(t, channel) * 2 - 1;

    static Vector3 OrbitPosition(float angle)
      => new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * 0.56f;

    static Mesh BuildOrbit()
    {
        const int segments = 96;
        var points = new Vector3[segments];
        var indices = new int[segments + 1];
        for (var i = 0; i < segments; i++)
        {
            points[i] = OrbitPosition(i * (2 * Mathf.PI / segments));
            indices[i] = i;
        }
        indices[segments] = 0;
        var mesh = new Mesh { name = "Heart Orbit", vertices = points };
        mesh.SetIndices(indices, MeshTopology.LineStrip, 0);
        return mesh;
    }

    public HeartMonitor(GameObject model, Shader shader)
    {
        var filter = model.GetComponentInChildren<MeshFilter>();
        _mesh = filter.sharedMesh;
        _modelTransform = filter.transform.localToWorldMatrix;
        var surface = filter.GetComponent<MeshRenderer>().sharedMaterial;
        _material = new Material(shader) { mainTexture = surface.mainTexture };
        _orbit = BuildOrbit();
        _satellite = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        _satelliteSurface.SetTexture("_MainTex", Texture2D.grayTexture);

        Image = new RenderTexture(192, 160, 16, RenderTextureFormat.ARGB32)
          { name = model.name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        const float halfHeight = 0.58f;
        var halfWidth = halfHeight * Image.width / Image.height;
        var projection = Matrix4x4.Ortho(-halfWidth, halfWidth, -halfHeight, halfHeight, -1, 1);
        _material.SetMatrix("_Projection", GL.GetGPUProjectionMatrix(projection, true));
    }

    public void Render(float time, float bass, bool color)
    {
        // Both Dashboard pages can show the same model during a transition.
        if (_renderedFrame == Time.frameCount) return;
        _renderedFrame = Time.frameCount;
        _material.SetFloat("_ShowColor", color ? 1 : 0);
        var t = time * 0.30f;
        const float spinDegreesPerSecond = 30;
        var rotation = Quaternion.Euler(12 + 30 * Sway(t, 1.7f),
                                        time * spinDegreesPerSecond + 18 + 68 * Sway(t, 7.3f),
                                        -9 + 22 * Sway(t, 13.1f));
        var pulse = Vector3.one * (0.80f * (1 + bass * 0.075f));
        var matrix = Matrix4x4.TRS(Vector3.zero, rotation, pulse) * _modelTransform;
        // Both draws share the orbital plane so the satellite follows the
        // visible line as its inclination and roll drift.
        var drift = time * 0.18f;
        var orbitTilt = Quaternion.AngleAxis(20 + 30 * Sway(drift, 19.5f), Vector3.forward) *
                        Quaternion.AngleAxis(64 + 23 * Sway(drift, 25.8f), Vector3.right);
        var satellite = Matrix4x4.TRS(orbitTilt * OrbitPosition(time * (2 * Mathf.PI / 5)),
                                      Quaternion.identity, Vector3.one * 0.080f);
        _commands.Clear();
        _commands.SetRenderTarget(Image);
        _commands.ClearRenderTarget(true, true, Color.clear);
        _commands.DrawMesh(_mesh, matrix, _material, 0, 0);
        _commands.DrawMesh(_orbit, Matrix4x4.Rotate(orbitTilt), _material, 0, 1);
        _commands.DrawMesh(_satellite, satellite, _material, 0, 0, _satelliteSurface);
        Graphics.ExecuteCommandBuffer(_commands);
    }

    public void Release()
    {
        _commands.Release();
        Object.Destroy(_orbit);
        Object.Destroy(Image);
        Object.Destroy(_material);
    }
}

} // namespace Sturm.Dashboard
