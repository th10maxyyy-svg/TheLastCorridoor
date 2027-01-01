using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SUBTITLES for spoken lines. Shown at the bottom of the screen by TLCHud (TLC_UI / Subtitles).
/// Lines are matched by the AUDIO CLIP NAME and read from Assets/Resources/Subtitles.txt, one per line:
///     ClipName | Text on screen | seconds (optional)
/// To subtitle a new voice clip just add a line to that file - no code needed.
/// (In the Editor a clip that has no subtitle yet is reported once in the Console.)
/// </summary>
public static class Subtitles
{
    /// <summary>The words on the screen now. A long line can be cut into parts that appear when they are spoken:
    ///     ClipName | First part {2.2} second part {5.5} third part      ({2.2} = from second 2.2 of the clip)</summary>
    public static string Current
    {
        get
        {
            if (full.IndexOf('{') < 0) return full;
            float t = Time.unscaledTime - StartedAt;
            string part = "";
            int i = 0; float from = 0f;
            while (true)
            {
                if (t < from) return part;
                int a = full.IndexOf('{', i);
                if (a < 0) return full.Substring(i).Trim();
                part = full.Substring(i, a - i).Trim();
                int b = full.IndexOf('}', a);
                if (b < 0 || !float.TryParse(full.Substring(a + 1, b - a - 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out from)) return part;
                i = b + 1;
            }
        }
    }
    private static string full = "";
    public static float Until { get; private set; }
    public static float StartedAt { get; private set; }

    private static Dictionary<string, KeyValuePair<string, float>> lines;
    private static readonly HashSet<string> reported = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { full = ""; Until = 0f; mode = -1; lines = null; reported.Clear(); }

    public static void Show(string text, float seconds)
    {
        if (string.IsNullOrEmpty(text)) return;
        full = text;
        StartedAt = Time.unscaledTime;
        Until = Time.unscaledTime + Mathf.Max(1.2f, seconds);
    }

    public static void Clear() { Until = 0f; }

    /// <summary>OPTIONS: 0 = off, 1 = on, 2 = large letters.</summary>
    public static int Mode { get { if (mode < 0) mode = Mathf.Clamp(PlayerPrefs.GetInt("TLC_Subtitles", 1), 0, 2); return mode; } set { mode = (value + 3) % 3; PlayerPrefs.SetInt("TLC_Subtitles", mode); } }
    public static string ModeText => Mode == 0 ? "OFF" : Mode == 1 ? "ON" : "LARGE";
    private static int mode = -1;

    /// <summary>Shows the subtitle that belongs to this voice clip (if there is one).</summary>
    public static void ForClip(AudioClip clip)
    {
        if (clip == null || Mode == 0) return;
        Load();
        if (lines.TryGetValue(clip.name.Trim().ToLowerInvariant(), out KeyValuePair<string, float> l))
        {
            Show(l.Key, l.Value > 0f ? l.Value : Mathf.Clamp(clip.length, 1.5f, 11f));
            return;
        }
#if UNITY_EDITOR
        if (reported.Add(clip.name))
            Debug.Log("[TLC] Subtitles: no subtitle for voice clip '" + clip.name + "'. Add a line  " + clip.name + " | text  to Assets/Resources/Subtitles.txt");
#endif
    }

    private static void Load()
    {
        if (lines != null) return;
        lines = new Dictionary<string, KeyValuePair<string, float>>();
        TextAsset ta = Resources.Load<TextAsset>("Subtitles");
        if (ta == null) return;
        foreach (string raw in ta.text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;
            string[] p = line.Split('|');
            if (p.Length < 2) continue;
            float secs = 0f;
            if (p.Length > 2) float.TryParse(p[2].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out secs);
            lines[p[0].Trim().ToLowerInvariant()] = new KeyValuePair<string, float>(p[1].Trim(), secs);
        }
    }
}
