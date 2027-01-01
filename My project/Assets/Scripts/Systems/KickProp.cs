using UnityEngine;

/// <summary>A small thing on the floor (a can): it rolls when somebody walks into it and rings when it hits something. AsylumProps does the kicking.</summary>
[RequireComponent(typeof(Rigidbody))]
public class KickProp : MonoBehaviour
{
    public float Rest { get; private set; }
    private Rigidbody body;
    private float nextRing;

    void Awake() { body = GetComponent<Rigidbody>(); }

    public void Kick(Vector3 dir, float speed)
    {
        Rest = Time.time + 0.45f;
        Vector3 side = Vector3.Cross(Vector3.up, dir) * Random.Range(-0.45f, 0.45f);
        body.WakeUp();
        body.linearVelocity = (dir + side).normalized * speed * Random.Range(1.05f, 1.45f) + Vector3.up * speed * 0.16f;
        body.angularVelocity = Random.insideUnitSphere * speed * 5f;
        Ring(0.25f + speed * 0.11f);
    }

    private void Ring(float volume)
    {
        if (Time.time < nextRing || AsylumLife.Instance == null) return;
        nextRing = Time.time + 0.09f;
        AsylumLife.Instance.Play(AsylumLife.Instance.Clip("Tin_Hit_0" + Random.Range(1, 3)), transform.position, Mathf.Min(0.75f, volume), 15f, Random.Range(0.86f, 1.18f));
    }

    void OnCollisionEnter(Collision c)
    {
        float v = c.relativeVelocity.magnitude;
        if (v > 0.7f && Time.timeSinceLevelLoad > 4f) Ring(v * 0.13f);
    }
}
