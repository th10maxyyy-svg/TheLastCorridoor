using UnityEngine;

/// <summary>
/// Soft interface sounds (hover, click, panel opening, pop-up). They are heard while the game is paused and follow the
/// Master Volume setting.
/// </summary>
public static class UISound
{
    private static AudioSource src;
    private static float lastHover, lastOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { src = null; lastHover = lastOpen = -1f; }

    private static void Play(AudioClip c, float volume)
    {
        if (src == null)
        {
            GameObject g = new GameObject("TLC_UISound");
            Object.DontDestroyOnLoad(g);
            src = g.AddComponent<AudioSource>();
            src.spatialBlend = 0f; src.playOnAwake = false; src.priority = 10;
            src.ignoreListenerPause = true;
        }
        src.PlayOneShot(c, volume);
    }

    public static void Hover()
    {
        if (Time.unscaledTime - lastHover < 0.04f) return;
        lastHover = Time.unscaledTime;
        Play(ProcAudio.UiTick, 0.22f);
    }

    public static void Click() { Play(ProcAudio.UiKnock, 0.5f); }

    public static void Open()
    {
        if (Time.unscaledTime - lastOpen < 0.1f) return;
        lastOpen = Time.unscaledTime;
        Play(ProcAudio.UiSlide, 0.22f);
    }

    public static void Notify() { Play(ProcAudio.UiBell, 0.3f); }
}
