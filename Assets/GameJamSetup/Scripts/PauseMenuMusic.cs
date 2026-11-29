using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Per-level music, controlled by the existing pause menu's music slider.</summary>
[DisallowMultipleComponent]
[AddComponentMenu("GameJam/Pause Menu Music")]
public sealed class PauseMenuMusic : MonoBehaviour
{
    [Tooltip("Drag this level's background music here. An empty field uses the menu theme's default track.")]
    public AudioClip bgm;
    [Tooltip("Play this level without background music, even if a default track exists.")]
    public bool silent;

    public static bool TryGetClip(Scene scene, out AudioClip clip)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (PauseMenuMusic settings in root.GetComponentsInChildren<PauseMenuMusic>(true))
            {
                if (!settings.enabled) continue;
                if (settings.silent || settings.bgm != null)
                {
                    clip = settings.silent ? null : settings.bgm;
                    return true;
                }
            }
        }
        clip = null;
        return false;
    }
}
