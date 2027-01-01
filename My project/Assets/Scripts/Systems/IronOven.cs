using UnityEngine;

/// <summary>
/// One of the three iron ovens of the kitchen: the dial turns softly, the needle climbs after it, the fire behind the glass
/// grows with the heat, the iron begins to glow, something inside may knock. (OvenPuzzleManager directs, OvenSetup builds it.)
/// </summary>
public class IronOven : MonoBehaviour
{
    public Transform knob, needle, door, handle;
    public Renderer iron, bricks, coal, doorIron, glass;
    public Renderer[] flames;
    public Light glow;
    public GameObject handOnGlass;
    public AudioClip roar, pound, creak, shut, clank;
    [Tooltip("Degrees of the dial and the needle at 0 and at 500")] public float needleFrom = -125f, needleTo = 125f;

    /// <summary>What the needle shows.</summary>
    public float Shown { get; private set; }
    /// <summary>What the dial says.</summary>
    public float Wanted { get; private set; }
    public bool Settled => Mathf.Abs(Shown - Wanted) < 4f && Time.time - turned > 0.9f;
    public bool Open => swing > 40f;
    /// <summary>Fire a scene wants (-1 = as hot as the needle says).</summary>
    [System.NonSerialized] public float Fire = -1f;
    [System.NonSerialized] public float Trembling;

    private float velocity, knobAt, knobTo, knobV, turned = -9f, swing, swingTo, swingV, swingTime = 1f, handleAt, handleTo, fire, press = -1f, seed;
    private Material[] hot, burning;
    private AudioSource voice, knock;
    private Quaternion door0, handle0, knob0, needle0;
    private Vector3 door0p, hand0;
    private static readonly int Heat = Shader.PropertyToID("_Heat"), Amount = Shader.PropertyToID("_Amount"), Bright = Shader.PropertyToID("_Bright");

    void Awake()
    {
        seed = Random.Range(0f, 50f);
        door0 = door.localRotation; door0p = door.localPosition; handle0 = handle.localRotation; knob0 = knob.localRotation; needle0 = needle.localRotation;
        hot = new[] { iron.material, bricks.material, coal.material, doorIron.material };
        burning = new Material[flames.Length];
        for (int i = 0; i < flames.Length; i++) { burning[i] = flames[i].material; burning[i].SetFloat("_Seed", i * 1.37f + seed); }
        voice = Source(0.0f, 9f); voice.loop = true; voice.clip = roar; knock = Source(1f, 16f);
        if (handOnGlass != null) { hand0 = handOnGlass.transform.localPosition; handOnGlass.SetActive(false); }
    }

    private AudioSource Source(float volume, float far)
    {
        AudioSource a = new GameObject("Sound").AddComponent<AudioSource>();
        a.transform.SetParent(transform, false); a.transform.localPosition = new Vector3(0f, 1.2f, 0.4f);
        a.playOnAwake = false; a.spatialBlend = 1f; a.minDistance = 1.2f; a.maxDistance = far; a.rolloffMode = AudioRolloffMode.Linear; a.volume = volume; a.dopplerLevel = 0f;
        return a;
    }

    /// <summary>The dial stands at this temperature now.</summary>
    public void Set(int step, int steps, float degrees, bool atOnce)
    {
        Wanted = degrees; turned = Time.time;
        float a = step * 360f / steps;
        if (atOnce) { knobAt = knobTo = a; Shown = degrees; return; }
        knobTo = knobAt - Mathf.Repeat(knobAt, 360f) + a; if (knobTo < knobAt - 1f) knobTo += 360f;      // always onwards
        if (clank != null) knock.PlayOneShot(clank, 0.5f);
    }

    public void Knock(float volume = 1f) { if (pound != null) knock.PlayOneShot(pound, volume); Trembling = 1f; }
    /// <summary>A burnt hand slaps against the glass from inside and slides down.</summary>
    public void Hand() { if (handOnGlass == null) return; press = 0f; knock.PlayOneShot(ProcAudio.Thud, 1f); }
    public void Swing(bool open, float seconds) { swingTo = open ? 112f : 0f; swingTime = Mathf.Max(0.05f, seconds * 0.45f); handleTo = open ? 1f : 0f; AudioClip c = open ? creak : shut; if (c != null && seconds > 0.1f) knock.PlayOneShot(c, 0.9f); if (seconds <= 0.1f) { swing = swingTo; handleAt = handleTo; } }

    void Update()
    {
        float dt = Time.deltaTime; if (dt <= 0f) return;
        knobAt = Mathf.SmoothDamp(knobAt, knobTo, ref knobV, 0.09f);
        knob.localRotation = knob0 * Quaternion.Euler(0f, 0f, knobAt);
        // an old needle: it is slow, it shivers, it swings a little too far
        // (in small steps: with one big step - below 4 pictures a second - the spring blew up, the needle became NaN and the puzzle could never be solved)
        for (float left = dt; left > 0f; left -= 0.04f) { float h1 = Mathf.Min(left, 0.04f); velocity += ((Wanted - Shown) * 14f - velocity * 5.2f) * h1; Shown += velocity * h1; }
        float h = Mathf.Clamp01(Shown / 500f), shiver = (Mathf.PerlinNoise(Time.time * 7f, seed) - 0.5f) * (1.5f + 5f * h) * h + Trembling * Mathf.Sin(Time.time * 60f) * 4f;
        needle.localRotation = needle0 * Quaternion.Euler(0f, 0f, Mathf.LerpUnclamped(needleFrom, needleTo, Shown / 500f) + shiver);

        float to = Fire >= 0f ? Fire : h; fire = Mathf.MoveTowards(fire, to, dt * (to > fire ? 0.9f : 1.4f));
        float lick = 0.82f + 0.36f * Mathf.PerlinNoise(Time.time * 5f, seed + 3f);
        for (int i = 0; i < hot.Length; i++) hot[i].SetFloat(Heat, fire * (i == 1 ? 0.62f : i == 2 ? 0.66f : 0.56f) * (0.94f + 0.06f * lick));     // (iron only just begins to glow)
        bool burns = fire > 0.02f;
        for (int i = 0; i < flames.Length; i++)
        {
            if (flames[i].enabled != burns) flames[i].enabled = burns;
            if (burns) { burning[i].SetFloat(Amount, Mathf.Lerp(0.12f, 1.05f, fire) * lick); burning[i].SetFloat(Bright, 0.21f + 0.2f * fire); }
        }
        if (glow != null) { glow.enabled = burns; if (burns) { glow.intensity = Mathf.Lerp(0.12f, 1.35f, fire) * lick * (Open ? 1.7f : 1f); glow.color = Color.Lerp(new Color(1f, 0.46f, 0.17f), new Color(1f, 0.58f, 0.26f), fire); } }
        if (voice.clip != null)
        {
            voice.volume = Mathf.Clamp01(fire * 0.85f) * (Open ? 1f : 0.7f); voice.pitch = 0.75f + 0.4f * fire;
            if (burns && !voice.isPlaying) voice.Play(); else if (!burns && voice.isPlaying) voice.Stop();
        }

        swing = Mathf.SmoothDamp(swing, swingTo, ref swingV, swingTime); handleAt = Mathf.MoveTowards(handleAt, handleTo, dt * 2.2f);
        Trembling = Mathf.MoveTowards(Trembling, 0f, dt * 1.7f);
        float rattle = Trembling * Mathf.Sin(Time.time * 47f) * (swing < 2f ? 1f : 0f);
        door.localRotation = door0 * Quaternion.Euler(0f, swing + Mathf.Abs(rattle) * 1.3f, rattle * 0.25f);
        handle.localRotation = handle0 * Quaternion.Euler(0f, 0f, -72f * Mathf.SmoothStep(0f, 1f, handleAt) + rattle * 5f);

        if (press >= 0f && handOnGlass != null)
        {
            press += dt; bool on = press < 3.4f; if (handOnGlass.activeSelf != on) handOnGlass.SetActive(on);
            float slap = Mathf.SmoothStep(0f, 1f, press / 0.09f), away = Mathf.SmoothStep(0f, 1f, (press - 2.9f) / 0.45f), slide = Mathf.SmoothStep(0f, 1f, (press - 0.5f) / 2.4f);
            handOnGlass.transform.localPosition = hand0 + new Vector3(0f, -0.085f * slide, -0.16f * (1f - slap) - 0.2f * away);
            if (!on) press = -1f;
        }
    }
}
