using UnityEngine;

/// <summary>
/// The joker is a man of the theatre: when he puts on a little show (JokerTorment: dance, wave, stare) a tired old spot light
/// burns above him, wherever he stands. It buzzes on, trembles, and dies with the other lamps.
/// </summary>
public class StageLight : MonoBehaviour
{
    private Light lamp;
    private Transform man;
    private float want, level, seed;

    /// <summary>The spot over this man (made on first use).</summary>
    public static StageLight Over(Transform who)
    {
        StageLight s = new GameObject("Stage Light").AddComponent<StageLight>();
        s.man = who;
        s.seed = Random.Range(0f, 50f);
        s.lamp = s.gameObject.AddComponent<Light>();
        s.lamp.type = LightType.Spot;
        s.lamp.spotAngle = 58f; s.lamp.innerSpotAngle = 22f; s.lamp.range = 6.5f;
        s.lamp.color = new Color(1f, 0.90f, 0.70f);
        s.lamp.shadows = LightShadows.None;
        s.lamp.intensity = 0f;
        return s;
    }

    public void Show(bool on) { want = on ? 1f : 0f; }

    void LateUpdate()
    {
        level = Mathf.MoveTowards(level, want, Time.deltaTime * (want > 0f ? 2.2f : 6f));
        bool on = level > 0.01f && man != null && !HorrorLights.Dark;
        lamp.enabled = on;
        if (!on) return;
        // it hangs in front of him, so his face is lit and not only his bald head
        Vector3 floor = man.position - Vector3.up;
        Vector3 side = Camera.main != null ? Camera.main.transform.position - man.position : man.forward;      // from the side of the audience
        side.y = 0f; side = side.sqrMagnitude > 0.01f ? side.normalized : man.forward;
        Vector3 at = floor + side * 1.15f + Vector3.up * 3.0f;
        if (Physics.Raycast(floor + Vector3.up * 1.8f, (at - floor - Vector3.up * 1.8f).normalized, out RaycastHit h, 1.8f, ~0, QueryTriggerInteraction.Ignore) && !h.transform.IsChildOf(man))
            at = h.point - (at - floor).normalized * 0.12f;
        transform.position = at;
        transform.rotation = Quaternion.LookRotation(floor + Vector3.up * 0.75f - at);
        float buzz = Mathf.PerlinNoise(Time.time * 9f, seed);
        float gap = level < 0.95f && want > 0f ? (Mathf.PerlinNoise(Time.time * 24f, seed + 3f) > 0.45f ? 1f : 0.05f) : buzz < 0.16f ? 0.35f : 1f;   // it needs a moment to catch
        lamp.intensity = 17f * level * gap * (0.86f + 0.2f * buzz);
    }
}
