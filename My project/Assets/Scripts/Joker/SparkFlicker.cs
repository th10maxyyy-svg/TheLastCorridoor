using UnityEngine;

/// <summary>Uneven blue flashes of an electric arc (light on the joker while the taser current runs through him).</summary>
[RequireComponent(typeof(Light))]
public class SparkFlicker : MonoBehaviour
{
    public float brightness = 2.6f;
    private Light arc;
    private float next, level;

    void Awake() { arc = GetComponent<Light>(); }

    void Update()
    {
        if (Time.time >= next)
        {
            next = Time.time + Random.Range(0.02f, 0.11f);
            level = Random.value < 0.35f ? 0.08f : Random.Range(0.45f, 1f);
        }
        arc.intensity = Mathf.Lerp(arc.intensity, brightness * level, 1f - Mathf.Exp(-45f * Time.deltaTime));
    }
}
