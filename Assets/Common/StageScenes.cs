using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Sturm.Common {

public static class StageScenes
{
    public static void HandleKeyboard(Keyboard keyboard)
    {
        var scene = keyboard.f1Key.wasPressedThisFrame ? "VFX" :
                    keyboard.f2Key.wasPressedThisFrame ? "Dashboard" :
                    keyboard.f3Key.wasPressedThisFrame ? "Retro" : null;
        if (scene != null && SceneManager.GetActiveScene().name != scene)
            SceneManager.LoadScene(scene);
    }
}

} // namespace Sturm.Common
