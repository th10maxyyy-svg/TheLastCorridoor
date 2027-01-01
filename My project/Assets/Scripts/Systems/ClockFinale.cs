using System.Collections;
using UnityEngine;

/// <summary>
/// A quarter past three in the head office (GrandfatherClockPuzzle starts it): the pendulum stands still, the quarter strikes, the lamps
/// turn red, the hands run backwards and the clock begins to bleed. Dark. Tick... tock... In the case, where the pendulum was, hangs his
/// head and swings with the beat. "Time is up, little guest." Then he comes out. When the light is back the glass lies broken
/// on the floor, the key in the middle of it, and the clock goes again.
/// </summary>
public class ClockFinale : MonoBehaviour
{
    public ClockWork work;
    public Light[] lamps;
    public Renderer bleeding;                 // blood under the dial (its material has "_Amount")
    public GameObject shards;                 // the broken glass on the floor (hidden until the end)
    public AudioClip chime, whispers;
    [Tooltip("Farther away than this he does not come out (metres)")] public float reach = 3.4f;

    public bool Running { get; private set; }

    private PlayerController pc;
    private EnemyAI real;
    private JokerVoice voice;
    private JokerPhantom ghost;
    private AudioSource strike, murmur;
    private Color[] was; private float[] power;
    private float outward, up, tilt, grip, stare, glow;
    private bool lunge;
    private MaterialPropertyBlock mpb;

    private Vector3 In(float x, float y, float z) => work.transform.TransformPoint(new Vector3(x, y, z));
    private static AudioClip Clip(string n) => Resources.Load<AudioClip>("HorrorAudio/" + n);
    private void Bleed(float a) { if (bleeding == null) return; bleeding.enabled = a > 0.01f; if (mpb == null) mpb = new MaterialPropertyBlock(); mpb.SetFloat("_Amount", a); bleeding.SetPropertyBlock(mpb); }

    void Awake() { if (shards != null) shards.SetActive(false); Bleed(0f); }

    /// <summary>The state after a load: everything has already happened.</summary>
    public void Afterwards() { if (shards != null) shards.SetActive(true); Bleed(1f); }

    private AudioSource Source(AudioClip c, float volume, float far)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>(); s.clip = c; s.volume = volume; s.spatialBlend = 0.85f; s.dopplerLevel = 0f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 2f; s.maxDistance = far; s.playOnAwake = false; s.Play();
        return s;
    }

    private float Say(string clip)
    {
        JokerVoice r = real != null ? real.GetComponent<JokerVoice>() : null;
        if (r == null) return 0f;
        if (voice == null)
        {
            GameObject g = new GameObject("Voice in the clock"); g.SetActive(false); g.transform.SetParent(transform, false);
            AudioSource m = g.AddComponent<AudioSource>(); m.playOnAwake = false; m.spatialBlend = 0.85f; m.dopplerLevel = 0f; m.priority = 4; m.rolloffMode = AudioRolloffMode.Linear; m.minDistance = 2.5f; m.maxDistance = 22f;
            voice = g.AddComponent<JokerVoice>(); voice.mouth = m; voice.groups = r.groups; voice.steps = r.steps; voice.walls = 0;
            g.SetActive(true);
        }
        voice.transform.position = In(0f, 1.25f, 0.35f);
        AudioClip c = voice.Named(clip); if (c == null) return 0f;
        voice.Speak(c); return c.length;
    }

    /// <param name="reward">puts the key down</param>
    public IEnumerator Play(System.Action reward)
    {
        Running = true;
        pc = FindAnyObjectByType<PlayerController>(); real = FindAnyObjectByType<EnemyAI>(FindObjectsInactive.Include);
        bool hunted = real != null && real.isActiveAndEnabled && (real.State == EnemyAI.AIState.Chase || real.State == EnemyAI.AIState.Torment);
        if (pc != null) pc.showUntil = Time.time + (hunted ? 4f : 30f);
        if (!hunted && real != null) real.StandAside(32f);
        was = new Color[lamps.Length]; power = new float[lamps.Length];
        for (int i = 0; i < lamps.Length; i++) if (lamps[i] != null) { was[i] = lamps[i].color; power[i] = lamps[i].intensity; }

        // --- it stands still. The quarter strikes
        work.Going = false; work.Beat(true, 1f);
        yield return new WaitForSeconds(hunted ? 0.3f : 1.3f);
        if (chime != null) strike = Source(chime, 0.9f, 30f);
        if (hunted) { yield return new WaitForSeconds(1.2f); Broken(reward); work.Going = true; Running = false; yield break; }

        pc.LookAt(() => In(0f, 1.72f, 0.2f), 3.2f, 1.4f);
        if (whispers != null) murmur = Source(whispers, 0f, 30f);
        PlayerFeel.Sound(Clip("TLC_Riser_02"), 0.45f);
        const float long1 = 6.4f;
        for (float t = 0f; t < long1; t += Time.deltaTime)
        {
            float k = t / long1, red = Mathf.SmoothStep(0f, 1f, t / 3.2f);
            Lamps(red, Mathf.Lerp(1f, 0.55f, k) * (1f - 0.25f * k * Mathf.PerlinNoise(Time.time * 11f, 3f)));
            work.Spin = -Mathf.Pow(Mathf.Clamp01((t - 0.8f) / (long1 - 0.8f)), 2.2f) * 900f;            // backwards, faster and faster
            Bleed(Mathf.SmoothStep(0f, 1f, (t - 2.2f) / 4f));
            if (murmur != null) murmur.volume = 0.8f * k;
            PlayerFeel.SetTerror(0.15f + 0.6f * k);
            yield return null;
        }

        // --- dark. Nothing. Only the clock
        work.Spin = 0f; work.Set(195f);
        HorrorLights.Off(work.transform.position, 12f, true);
        AudioClip bulb = Clip("TLC_Scare_Bulb"); if (bulb != null) AudioSource.PlayClipAtPoint(bulb, In(0f, 2.6f, 2.5f), 0.6f);
        if (murmur != null) murmur.Stop(); if (strike != null) strike.Stop();
        PlayerFeel.Shake(0.25f);
        Lamps(0f, 1f);
        yield return new WaitForSeconds(1.6f);

        ghost = JokerPhantom.Create(null);
        if (ghost != null)
        {
            ghost.transform.SetPositionAndRotation(In(0f, 0.02f, -0.6f), work.transform.rotation);
            if (ghost.Feet != null) ghost.Feet.enabled = false;
            outward = 0.02f; up = 1.17f; tilt = 0f; grip = 0f; stare = 0.1f; glow = 0f; lunge = false;
            ghost.Own = Pose;
            if (work.pendulum != null) Show(work.pendulum, false);
        }
        pc.LookAt(Face, 7.5f, 2f);
        for (int beat = 0; beat < 3; beat++)
        {
            work.Beat(beat % 2 == 1, 1f); PlayerFeel.Shake(0.06f);
            float from = tilt, to = beat % 2 == 0 ? 17f : -17f;
            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                tilt = Mathf.Lerp(from, to, 0.5f - 0.5f * Mathf.Cos(Mathf.PI * t));
                glow = Mathf.MoveTowards(glow, 1f, Time.deltaTime * 0.45f);
                grip = Mathf.Clamp01(grip + Time.deltaTime * (beat > 0 ? 0.8f : 0f));
                yield return null;
            }
            if (beat == 0) { PlayerFeel.Gasp(); PlayerFeel.SetTerror(0.85f); }
        }
        // --- "Tick... tock... Time is up, little guest."
        float say = Mathf.Max(2.5f, Say("Joker_Clock_01"));
        for (float t = 0f; t < say + 0.1f; t += Time.deltaTime)
        {
            float still = Mathf.SmoothStep(0f, 1f, (t - 0.45f * say) / 0.8f);                                // the head swings with "tick, tock" and stops on "time is up"
            tilt = Mathf.Lerp(-17f * Mathf.Cos(Mathf.PI * t), 9f, still);
            stare = Mathf.MoveTowards(stare, still > 0.1f ? 1f : 0.35f, Time.deltaTime * 1.4f);
            glow = Mathf.MoveTowards(glow, 1f, Time.deltaTime); grip = Mathf.MoveTowards(grip, 1f, Time.deltaTime);
            outward = Mathf.Lerp(0.02f, 0.13f, still);
            yield return null;
        }

        // --- he comes out
        Vector3 cam = Camera.main.transform.position, front = In(0f, 0f, 0.3f); cam.y = front.y = 0f;
        if (Vector3.Distance(cam, front) < reach)
        {
            lunge = true;
            Say("Joker_Scare_02"); PlayerFeel.Sound(Clip("TLC_Sting_03"), 0.9f); PlayerFeel.Shake(1f); PlayerFeel.Flash = 0.25f;
            float eye = work.transform.InverseTransformPoint(Camera.main.transform.position).y;
            for (float t = 0f; t < 0.40f; t += Time.deltaTime)
            {
                float k = 1f - Mathf.Pow(1f - t / 0.40f, 3f);
                outward = Mathf.Lerp(0.13f, 0.72f, k); up = Mathf.Lerp(1.17f, eye - 0.06f, k); tilt = Mathf.Lerp(9f, 0f, k); yield return null;
            }
        }
        PlayerFeel.Blackout = 1f;
        if (ghost != null) { ghost.Own = null; Destroy(ghost.gameObject); ghost = null; }
        if (voice != null) voice.Hush();
        if (work.pendulum != null) Show(work.pendulum, true);
        yield return new WaitForSeconds(0.25f);
        Broken(reward);
        yield return new WaitForSeconds(0.55f);
        HorrorLights.On(); PlayerFeel.Blackout = 0f; PlayerFeel.Shake(0.4f);
        work.Going = true;
        yield return new WaitForSeconds(0.7f);
        pc.LookAt(() => In(0f, 0.02f, 0.50f), 1.8f, 3.2f);
        PlayerFeel.SetTerror(0.12f);
        yield return new WaitForSeconds(3.5f);
        PlayerFeel.SetTerror(0f);
        if (pc != null) pc.showUntil = 0f;
        Running = false;
    }

    private void Broken(System.Action reward)
    {
        AudioClip c = Clip("TLC_Scare_Bulb"); if (c != null) AudioSource.PlayClipAtPoint(c, In(0f, 0.4f, 0.6f), 0.9f);
        Afterwards();
        reward?.Invoke();
    }

    private static void Show(Transform t, bool on) { foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) r.enabled = on; }

    private void Lamps(float red, float k)
    {
        for (int i = 0; i < lamps.Length; i++) if (lamps[i] != null) { lamps[i].color = Color.Lerp(was[i], new Color(1f, 0.05f, 0.03f), red); lamps[i].intensity = power[i] * k * (1f + 0.6f * red); }
    }

    private Vector3 Face() => ghost != null ? ghost.Head : In(0f, 1.2f, 0.1f);

    /// <summary>He is squeezed into the narrow case: the body behind the clock, only the head and the fingers in front.</summary>
    private void Pose()
    {
        Animator a = ghost.Body; if (a == null || !a.isHuman) return;
        Transform m = work.transform, hips = a.GetBoneTransform(HumanBodyBones.Hips), spine = a.GetBoneTransform(HumanBodyBones.Spine), head = a.GetBoneTransform(HumanBodyBones.Head);
        Vector3 eye = Camera.main.transform.position;
        hips.rotation = Quaternion.AngleAxis(lunge ? 48f : 62f, m.right) * hips.rotation;
        if (spine != null) spine.rotation = Quaternion.AngleAxis(-8f, m.right) * spine.rotation;
        Vector3 at = m.TransformPoint(new Vector3(0f, up, outward)) + (lunge ? Vector3.ProjectOnPlane(eye - m.position, m.forward) * 0f : Vector3.zero);
        hips.position += at - head.position;
        EnemyHorrorFX.LookStraight(a, head, eye, tilt, stare);
        hips.position += at - head.position;
        for (int i = 0; i < 2; i++)
        {
            bool left = i == 0; float s = left ? -1f : 1f; Vector3 side = m.right * s;
            if (!lunge)
            {
                // the fingers come round the frame of the case, one hand higher than the other
                float h = up + (left ? -0.17f : 0.02f);
                Vector3 wrist = m.TransformPoint(new Vector3(s * 0.115f, h, Mathf.Lerp(-0.02f, 0.105f, grip)));
                JokerArms.Reach(a, left, wrist, (m.forward * 0.9f + side * 0.55f + m.up * 0.25f).normalized, side, (-m.up + side * 0.2f).normalized);
                for (int f = 1; f < 5; f++) JokerArms.Finger(a, left, f, 22f + 38f * grip, (f - 2.5f) * 4f);
            }
            else
            {
                Transform sh = a.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                Vector3 to = (eye + side * 0.17f - Vector3.up * 0.06f - sh.position).normalized;
                JokerArms.Reach(a, left, sh.position + to * JokerArms.Length(a, left) * 0.94f, (to + Vector3.up * 0.2f).normalized, -m.up, (side + m.up * 0.2f).normalized);
                for (int f = 1; f < 5; f++) JokerArms.Finger(a, left, f, 26f, (f - 2.5f) * 9f);
            }
        }
        if (ghost.Glow != null)
        {
            ghost.Glow.intensity = PlayerFeel.IsBlackout ? 0f : 0.46f * glow; ghost.Glow.color = new Color(1f, 0.66f, 0.40f);
            // from below, but always from the side of the player: the face must never be black
            ghost.Glow.transform.position = head.position + (eye - head.position).normalized * (lunge ? 0.42f : 0.36f) - Vector3.up * 0.17f + m.right * 0.10f;
        }
    }

    void OnDisable()
    {
        if (!Running) return;
        Running = false; HorrorLights.On(); PlayerFeel.Blackout = 0f; PlayerFeel.SetTerror(0f);
        if (was != null) Lamps(0f, 1f);
        if (ghost != null) Destroy(ghost.gameObject);
    }
}
