using UnityEngine;

/// <summary>
/// The works of the grandfather clock: hands that turn (never jump), a pendulum that swings once a second and a tick with every swing.
/// Own space: +z out of the wall to the player, y up, metres.
/// </summary>
public class ClockWork : MonoBehaviour
{
    public Transform hour, minute, pendulum;
    public Vector3 hook = new Vector3(0f, 1.5f, 0.08f);        // the pendulum hangs here (own space)
    public AudioClip tick, tock, ratchet;

    /// <summary>What the hands show, in minutes (0 = twelve o'clock).</summary>
    public float Shown { get; private set; }
    /// <summary>The clock is alive: the pendulum swings.</summary>
    public bool Going { get; set; }
    /// <summary>Not 0: the hands run on their own (minutes per second, negative = backwards).</summary>
    [System.NonSerialized] public float Spin;

    private float want, vel, swing, phase, jolt;
    private Vector3 hangPos; private Quaternion hangRot; private bool hung;
    private AudioSource voice;

    void Awake()
    {
        if (pendulum != null) { hangPos = transform.InverseTransformPoint(pendulum.position); hangRot = Quaternion.Inverse(transform.rotation) * pendulum.rotation; hung = true; }
        voice = gameObject.AddComponent<AudioSource>(); voice.playOnAwake = false; voice.spatialBlend = 1f; voice.dopplerLevel = 0f; voice.rolloffMode = AudioRolloffMode.Linear; voice.minDistance = 1.2f; voice.maxDistance = 11f;
    }

    /// <summary>To this time at once.</summary>
    public void Set(float minutes) { Shown = want = minutes; vel = 0f; Hands(); }
    /// <summary>Forward to this time, the hands turn there.</summary>
    public void TurnTo(float minutes)
    {
        while (minutes < want - 0.01f) minutes += 720f;
        want = minutes; jolt = 1f;
        if (ratchet != null) voice.PlayOneShot(ratchet, 0.35f);
        if (tick != null) voice.PlayOneShot(tick, 0.9f);
    }
    public bool Arrived => Mathf.Abs(Shown - want) < 0.4f;
    /// <summary>One heavy beat.</summary>
    public void Beat(bool second, float volume) { AudioClip c = second && tock != null ? tock : tick; if (c != null) voice.PlayOneShot(c, volume); }

    void Update()
    {
        float dt = Time.deltaTime; if (dt <= 0f) return;
        if (Spin != 0f) { Shown += Spin * dt; want = Shown; vel = 0f; }
        else
        {
            Shown = Mathf.SmoothDamp(Shown, want, ref vel, 0.13f, 400f, dt);
            if (Shown > 1440f && Arrived) { Shown -= 720f; want -= 720f; }
        }
        jolt = Mathf.MoveTowards(jolt, 0f, dt * 5f);
        Hands();

        swing = Mathf.MoveTowards(swing, Going ? 1f : 0f, dt * (Going ? 0.4f : 0.9f));
        if (swing > 0f)
        {
            float before = Mathf.Cos(phase); phase += dt * Mathf.PI; float now = Mathf.Cos(phase);
            if (Going && before * now < 0f) Beat(now > 0f, 0.42f * swing);
            if (phase > Mathf.PI * 2f) phase -= Mathf.PI * 2f;
        }
        if (hung)
        {
            Quaternion q = Quaternion.AngleAxis(3.1f * swing * Mathf.Sin(phase), Vector3.forward);
            pendulum.SetPositionAndRotation(transform.TransformPoint(hook + q * (hangPos - hook)), transform.rotation * q * hangRot);
        }
    }

    private void Hands()
    {
        // seen from the player clockwise is + round our z
        if (minute != null) minute.localRotation = Quaternion.Euler(0f, 0f, Shown * 6f + 1.2f * Mathf.Sin(jolt * 18f) * jolt);
        if (hour != null) hour.localRotation = Quaternion.Euler(0f, 0f, Shown * 0.5f);
    }
}
