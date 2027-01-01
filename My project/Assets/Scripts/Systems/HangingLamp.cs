using UnityEngine;

/// <summary>
/// A tube whose one end has come off the ceiling. It hangs on the other end and swings - its light with it.
/// Gusts and thunder push it, it stutters like a tired lamp (AsylumMotion) and sometimes throws sparks.
/// The lamp is hung up by "Tools/Last Corridor/Life: prepare the things that move"; the numbers are in the lamp's own space.
/// </summary>
public class HangingLamp : MonoBehaviour
{
    [Tooltip("The end that still holds, in the lamp's own space")]
    public Vector3 pin;
    [Tooltip("The axis it swings about, in the lamp's own space")]
    public Vector3 axis = Vector3.forward;
    [Tooltip("How far the loose end hangs down (degrees)")]
    public float drop = 52f;

    private Vector3 home, pinAt;
    private Quaternion rest;
    private float angle, speed, twist, twistSpeed, nextPush, nextSpark;
    private ParticleSystem sparks;
    private Light flash;
    private static Material hot;
    private Transform eye;

    void Awake()
    {
        home = transform.position; rest = transform.rotation;
        pinAt = transform.TransformPoint(pin);
        angle = drop + Random.Range(-4f, 4f);
        Pose();
    }

    private void Pose()
    {
        Quaternion q = Quaternion.AngleAxis(twist, Vector3.up) * rest * Quaternion.AngleAxis(angle, axis);
        transform.SetPositionAndRotation(pinAt - q * Vector3.Scale(pin, transform.lossyScale), q);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        if (eye == null) { if (Camera.main == null) return; eye = Camera.main.transform; }
        Vector3 d = eye.position - pinAt;
        if (Mathf.Abs(d.y) > 4f || d.x * d.x + d.z * d.z > 900f) return;           // nobody is there
        if (flash != null && flash.intensity > 0f) flash.intensity = Mathf.MoveTowards(flash.intensity, 0f, dt * 26f);
        if (Time.time >= nextPush)
        {
            nextPush = Time.time + Random.Range(2.5f, 7f);
            float push = Random.Range(9f, 20f) + 34f * AsylumProps.Wind;
            speed += push * (Random.value < 0.5f ? -1f : 1f);
            twistSpeed += push * (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.6f, 1.3f);
        }
        speed += ((drop - angle) * 9.5f - speed * 0.22f) * dt;
        twistSpeed += (-twist * 4f - twistSpeed * 0.2f) * dt;
        angle = Mathf.Clamp(angle + speed * dt, 12f, 88f);
        twist = Mathf.Clamp(twist + twistSpeed * dt, -24f, 24f);
        Pose();
    }

    /// <summary>The tube stutters: now and then the torn wire throws sparks.</summary>
    public void Stutter()
    {
        if (Time.time < nextSpark || Random.value < 0.45f) return;
        nextSpark = Time.time + Random.Range(4f, 11f);
        if (sparks == null)
        {
            sparks = BloodFX.Drops(transform, "Sparks", 40, 0.9f);
            if (hot == null) hot = new Material(BloodFX.Drop) { name = "Sparks", color = new Color(7f, 3.4f, 1.1f, 1f) };
            ParticleSystemRenderer r = sparks.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = hot; r.velocityScale = 0.045f;
            var main = sparks.main; main.startColor = Color.white;
            var col = sparks.collision; col.bounce = 0.35f; col.dampen = 0.4f; col.lifetimeLoss = 0.25f;
            GameObject f = new GameObject("Spark light");
            f.transform.SetParent(transform, false);
            flash = f.AddComponent<Light>();
            flash.type = LightType.Point; flash.range = 4f; flash.color = new Color(1f, 0.72f, 0.4f); flash.shadows = LightShadows.None; flash.intensity = 0f;
        }
        Vector3 end = pinAt + Vector3.down * 0.05f;
        flash.transform.position = end + Vector3.down * 0.15f;
        flash.intensity = 4.5f;
        int n = Random.Range(7, 19);
        for (int i = 0; i < n; i++)
        {
            Vector2 c = Random.insideUnitCircle * 1.5f;
            BloodFX.Emit(sparks, end, new Vector3(c.x, Random.Range(-0.8f, 1.1f), c.y), Random.Range(0.006f, 0.012f), Random.Range(0.45f, 1.1f));
        }
        speed += Random.Range(-22f, 22f); twistSpeed += Random.Range(-26f, 26f);
        AudioSource.PlayClipAtPoint(ProcAudio.Zap, end, 0.13f);
    }
}
