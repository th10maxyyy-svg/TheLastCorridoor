using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The lamps of the asylum as one instrument: every scare that lets the lights fail uses this class.
///   Off / On       lamps around a point go out / exactly those come back
///   Fail           they buzz and flicker, it is pitch dark for a blink - and in that blink 'inTheDark' is called
///                  (the joker has moved when the light returns)
/// </summary>
public class HorrorLights : MonoBehaviour
{
    private static HorrorLights inst;
    private readonly HashSet<Light> off = new HashSet<Light>();
    private Light[] all;
    private float nextSearch;
    private AudioClip buzz;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { inst = null; }

    private static HorrorLights Get()
    {
        if (inst == null) inst = new GameObject("Horror Lights").AddComponent<HorrorLights>();
        return inst;
    }

    void Awake() { buzz = Resources.Load<AudioClip>("HorrorAudio/TLC_Scare_Bulb"); }

    void OnDestroy() { if (inst == this) inst = null; }

    /// <summary>All lamps within 'radius' go out. 'torch' = the player's headlamp too.</summary>
    public static void Off(Vector3 at, float radius, bool torch)
    {
        HorrorLights h = Get();
        if (h.all == null || Time.time >= h.nextSearch) { h.nextSearch = Time.time + 6f; h.all = FindObjectsByType<Light>(); }
        foreach (Light l in h.all)
        {
            if (l == null || !l.enabled || !l.gameObject.activeInHierarchy || l.type == LightType.Directional || l.name == "Face Light" || l.name == "Stage Light") continue;
            bool player = l.GetComponentInParent<PlayerController>() != null;
            if (player ? !torch : (l.transform.position - at).sqrMagnitude > radius * radius) continue;
            l.enabled = false;
            h.off.Add(l);
        }
    }

    /// <summary>Everything that was switched off by Off() comes back.</summary>
    public static void On()
    {
        if (inst == null) return;
        foreach (Light l in inst.off) if (l != null) l.enabled = true;
        inst.off.Clear();
    }

    public static bool Dark => inst != null && inst.off.Count > 0;

    /// <summary>The lamps fail for a moment. 'inTheDark' happens while nothing at all can be seen.</summary>
    public static IEnumerator Fail(Transform around, float radius, System.Action inTheDark, int flickers = 3, float darkness = 0.16f)
    {
        HorrorLights h = Get();
        if (h.buzz != null && around != null) AudioSource.PlayClipAtPoint(h.buzz, around.position + Vector3.up * 1.2f, 0.55f);
        for (int i = 0; i < flickers; i++)
        {
            Off(around.position, radius, true);
            yield return new WaitForSeconds(Random.Range(0.03f, 0.07f));
            On();
            yield return new WaitForSeconds(Random.Range(0.03f, 0.1f));
        }
        Off(around.position, radius, true);
        PlayerFeel.Blackout = 1f;
        yield return new WaitForSeconds(darkness * 0.5f);
        inTheDark?.Invoke();
        yield return new WaitForSeconds(darkness * 0.5f);
        PlayerFeel.Blackout = 0f;
        On();
    }
}
