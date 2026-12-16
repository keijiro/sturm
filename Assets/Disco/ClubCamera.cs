using UnityEngine;

namespace Sturm.Disco {

static class ClubCamera
{
    const int ShotBeats = 16;
    public const int ShotCount = 5;
    public const int LoopBeats = 2 * ShotBeats;

    // The portrait quad fills the frustum at a fixed distance from the lens.
    // Move the camera through the room without changing its field of view.
    public static void Frame(Transform camera, int shot, float beat)
    {
        // A shot can stay on air indefinitely. Retrace the move instead
        // of jumping back to its starting point after sixteen beats.
        var t = Mathf.PingPong(beat / ShotBeats, 1);
        var booth = new Vector3(0, 2.1f, 0);
        Vector3 eye, target;

        switch (shot)
        {
            case 0: // Dolly in
                eye = new Vector3(0, 1.55f, Mathf.Lerp(-10, -6.2f, t));
                target = booth;
                break;

            case 1: // High slider, locked on the booth
                eye = new Vector3(Mathf.Lerp(-5, 5, t), 4.4f, -7);
                target = booth;
                break;

            case 2: // Pan from a fixed tripod
                eye = new Vector3(1.5f, 2.6f, -8.5f);
                target = new Vector3(Mathf.Lerp(3, -3, t), 2.4f, 0);
                break;

            case 3: // Crane up from the edge of the floor
                eye = new Vector3(4.4f, Mathf.Lerp(0.45f, 4.8f, t), -5);
                target = booth;
                break;

            default: // Low tracking arc
                var angle = Mathf.Lerp(-40, 40, t) * Mathf.Deg2Rad;
                eye = new Vector3(7 * Mathf.Sin(angle), 0.65f, -7 * Mathf.Cos(angle));
                target = booth;
                break;
        }

        camera.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
    }
}

} // namespace Sturm.Disco
