using UnityEngine;

/// <summary>
/// Everything of the main gate that only the ending needs: two real door leaves that swing outwards, the daylight behind them, the
/// light that falls into the hall, smoke and embers. (Made by The Last Corridor / Setup Gate Scene; during the game all of it is
/// switched off and the normal door stands there.) This object stands in the middle of the threshold, its blue arrow points into the hall.
/// </summary>
public class GateStage : MonoBehaviour
{
    [Tooltip("The normal door of the level (hidden while the leaves are used)")]
    public GameObject normalDoor;
    public Transform leafLeft, leafRight;
    [Tooltip("The white morning outside")]
    public Renderer daylight;
    [Tooltip("The light in the dusty air")]
    public Renderer rays;
    public Light sun, fill;
    public ParticleSystem smoke, embers;
    public float sunPower = 60f, fillPower = 2.2f;

    /// <summary>1 = full light, less = my eyes are turned to the dark hall (the picture is not washed out by the haze).</summary>
    [System.NonSerialized] public float bright = 1f;

    /// <summary>0 = closed, 1 = wide open.</summary>
    public float Open { get; private set; }

    public Vector3 At(float into, float right, float up) { return transform.position + transform.forward * into + transform.right * right + Vector3.up * up; }

    public void Use(bool on)
    {
        if (normalDoor != null)
            foreach (Renderer r in normalDoor.GetComponentsInChildren<Renderer>(true)) r.enabled = !on;
        foreach (Transform t in new[] { leafLeft, leafRight, daylight.transform, rays.transform, sun.transform, fill.transform }) if (t != null) t.gameObject.SetActive(on);
        if (!on) { smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
        bright = 1f;
        Swing(0f);
    }

    /// <summary>Both leaves (degrees) and with them all of the light.</summary>
    public void Swing(float angle)
    {
        Open = Mathf.Clamp01(angle / 100f);
        if (leafLeft != null) leafLeft.localRotation = Quaternion.Euler(0f, angle, 0f);
        if (leafRight != null) leafRight.localRotation = Quaternion.Euler(0f, -angle, 0f);
        float gap = 1f - Mathf.Cos(Mathf.Min(angle, 90f) * Mathf.Deg2Rad);          // how much of the opening is free
        float wide = Mathf.Max(gap, Mathf.Clamp01(angle / 90f) * 0.35f);
        if (rays != null) { rays.enabled = angle > 0.3f && bright > 0.55f; rays.transform.localScale = new Vector3(Mathf.Lerp(0.025f, 1f, wide), 1f, 1f); }
        if (sun != null) { sun.enabled = angle > 0.3f; sun.intensity = sunPower * bright * Mathf.Lerp(0.03f, 1f, wide) * (0.96f + 0.04f * Mathf.Sin(Time.time * 7f)); }
        if (fill != null) { fill.enabled = angle > 0.3f; fill.intensity = fillPower * bright * Mathf.Lerp(0.10f, 1f, wide); }
    }

    /// <summary>He smokes and glows where the light touches him.</summary>
    public void Burn(Transform on, bool burning)
    {
        foreach (ParticleSystem p in new[] { smoke, embers })
        {
            if (p == null) continue;
            if (on != null) p.transform.position = on.position;
            if (burning && !p.isPlaying) p.Play();
            if (!burning && p.isPlaying) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
