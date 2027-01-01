using UnityEngine;

/// <summary>
/// NO STUTTER AT THE FIRST SIGHT: the first time the graphics card draws something new (blood, the bolt of the taser, the joker in the torch light)
/// the driver has to translate its shader, and the picture stops for a moment - always in the worst moment.
/// The list Resources/Warm/TLC_Shaders (written by "Tools/Last Corridor/Graphics: write down the shaders in use" after playing through the game)
/// is worked off behind the loading screen instead, a few at a time. Once per start of the game.
/// </summary>
public static class ShaderWarm
{
    private const float PerFrame = 0.02f;         // seconds of work in one frame: the loading screen keeps moving
    private const float Longest = 9f;             // a very slow PC: better a small stutter later than a long wait

    private static ShaderVariantCollection list;
    private static bool finished;
    private static float spent;

    /// <summary>0 ... 1</summary>
    public static float Done => finished || list == null || list.variantCount == 0 ? 1f : Mathf.Clamp01((float)list.warmedUpVariantCount / list.variantCount);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { list = null; finished = false; spent = 0f; }

    /// <summary>Call once a frame while loading. True when everything is ready.</summary>
    public static bool Step()
    {
        if (finished) return true;
        if (Application.isEditor) { finished = true; return true; }      // the editor makes its shaders when it needs them
        if (list == null)
        {
            list = Resources.Load<ShaderVariantCollection>("Warm/TLC_Shaders");
            if (list == null) { finished = true; return true; }
            return false;
        }
        float start = Time.realtimeSinceStartup;
        bool all = false;
        while (!all && Time.realtimeSinceStartup - start < PerFrame) all = list.WarmUpProgressively(1);
        spent += Time.realtimeSinceStartup - start;
        if (all || spent > Longest)
        {
            finished = true;
            Debug.Log("[TLC] " + list.warmedUpVariantCount + " of " + list.variantCount + " shaders prepared in " + spent.ToString("0.0") + " s");
        }
        return finished;
    }
}
