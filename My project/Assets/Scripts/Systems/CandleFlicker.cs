using UnityEngine;

/// <summary>Candles: the flames lean and shrink, the light trembles with them. HorrorLights may put them out like any other lamp.</summary>
public class CandleFlicker : MonoBehaviour
{
    private Light lamp; private Transform[] flames; private float full, seed; private Vector3 place;

    void Awake()
    {
        lamp = GetComponentInChildren<Light>(); if (lamp != null) { full = lamp.intensity; place = lamp.transform.localPosition; }
        System.Collections.Generic.List<Transform> l = new System.Collections.Generic.List<Transform>();
        foreach (Transform t in transform) if (t.name == "Flame") l.Add(t);
        flames = l.ToArray(); seed = Random.Range(0f, 90f);
    }

    void Update()
    {
        float t = Time.time * 6f + seed, a = Mathf.PerlinNoise(t, 1f), b = Mathf.PerlinNoise(t * 0.35f, 7f);
        if (lamp != null) { lamp.intensity = full * (0.72f + 0.38f * a * b * 1.6f); lamp.transform.localPosition = place + new Vector3(a - 0.5f, 0f, b - 0.5f) * 0.03f; }
        bool on = lamp == null || lamp.enabled;
        for (int i = 0; i < flames.Length; i++)
        {
            float k = Mathf.PerlinNoise(t + i * 5f, 3f);
            flames[i].localScale = on ? new Vector3(1f, 0.75f + 0.55f * k, 1f) : Vector3.zero;
            flames[i].localRotation = Quaternion.Euler((k - 0.5f) * 16f, 0f, (Mathf.PerlinNoise(t, i * 5f) - 0.5f) * 16f);
        }
    }
}
