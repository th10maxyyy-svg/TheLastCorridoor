using System.Collections;
using UnityEngine;

/// <summary>
/// What the three ovens do to the player (OvenPuzzleManager starts it):
///   first oven right    somebody hammers against the door from inside. "Is it getting... warm in here?"
///   second oven right   a burnt hand slaps against the glass and slides down
///   third oven right    the needles run into the red, the lamps die, the fires go out. Two knocks. The middle door opens by itself -
///                       and his face lies in the flames. "Dinner... is ready." Then he comes out. When the light is back there are only
///                       charred bones, and the hand holds the key.
/// </summary>
public class OvenFinale : MonoBehaviour
{
    public IronOven[] ovens;                  // I, II, III
    public Transform key;
    public ParticleSystem burst;
    public AudioClip burstSound;
    public GameObject bones;                  // the charred rest (hidden until the end)
    [Tooltip("Farther away than this he does not come out (metres)")] public float reach = 3.2f;

    public bool Running { get; private set; }

    private PlayerController pc;
    private EnemyAI real;
    private JokerVoice voice;
    private JokerPhantom ghost;
    private float bend, push, grip, stare, tilt;
    private bool lunge;

    private IronOven Mid => ovens[1];
    private Vector3 In(float x, float y, float z) => Mid.transform.TransformPoint(new Vector3(x, y, z));

    private bool Find()
    {
        if (pc == null) pc = FindAnyObjectByType<PlayerController>();
        if (real == null) real = FindAnyObjectByType<EnemyAI>(FindObjectsInactive.Include);
        return pc != null;
    }

    /// <summary>He speaks out of this oven.</summary>
    private float Say(string clip, IronOven from)
    {
        JokerVoice r = real != null ? real.GetComponent<JokerVoice>() : null;
        if (r == null) return 0f;
        if (voice == null)
        {
            GameObject g = new GameObject("Voice in the oven"); g.SetActive(false); g.transform.SetParent(transform, false);
            AudioSource m = g.AddComponent<AudioSource>(); m.playOnAwake = false; m.spatialBlend = 0.85f; m.dopplerLevel = 0f; m.priority = 4; m.rolloffMode = AudioRolloffMode.Linear; m.minDistance = 2.5f; m.maxDistance = 22f;
            voice = g.AddComponent<JokerVoice>(); voice.mouth = m; voice.groups = r.groups; voice.steps = r.steps; voice.walls = 0;
            g.SetActive(true);
        }
        voice.transform.position = from.transform.TransformPoint(new Vector3(0f, 1.2f, 0.6f));
        AudioClip c = voice.Named(clip);
        if (c == null) return 0f;
        voice.Speak(c);
        return c.length;
    }

    private static AudioClip Clip(string n) => Resources.Load<AudioClip>("HorrorAudio/" + n);

    /// <summary>A small sign that this one is right. No sign while he hunts the player.</summary>
    public void Sign(int oven)
    {
        if (!Find() || (pc.transform.position - Mid.transform.position).sqrMagnitude > 81f) return;
        StartCoroutine(oven == 0 ? Hammering() : Slap());
    }

    private IEnumerator Hammering()
    {
        IronOven o = ovens[0];
        yield return new WaitForSeconds(0.35f);
        o.Knock(1f); PlayerFeel.Shake(0.35f); PlayerFeel.SetTerror(0.3f); PlayerFeel.Gasp();
        pc.LookAt(() => o.transform.TransformPoint(new Vector3(0f, 1.25f, 0.5f)), 0.8f, 1.6f);
        yield return new WaitForSeconds(1.1f); o.Knock(0.7f);
        yield return new WaitForSeconds(1.2f);
        Say("Joker_Oven_01", o);
        yield return new WaitForSeconds(3f); PlayerFeel.SetTerror(0f);
    }

    private IEnumerator Slap()
    {
        IronOven o = ovens[1];
        yield return new WaitForSeconds(0.4f);
        o.Hand(); PlayerFeel.Shake(0.45f); PlayerFeel.SetTerror(0.5f); PlayerFeel.Gasp();
        PlayerFeel.Sound(Clip("TLC_Sting_02"), 0.5f);
        pc.LookAt(() => o.transform.TransformPoint(new Vector3(0f, 1.22f, 0.5f)), 1.2f, 2f);
        yield return new WaitForSeconds(2.6f); PlayerFeel.SetTerror(0f);
    }

    /// <summary>The state after a load: everything has already happened.</summary>
    public void Afterwards()
    {
        foreach (IronOven o in ovens) o.Fire = o == Mid ? 0.3f : 0.12f;
        Mid.Swing(true, 0f);
        Rest();
    }

    private void Rest()
    {
        if (bones != null) bones.SetActive(true);
        if (key != null) { key.gameObject.SetActive(true); key.SetPositionAndRotation(In(0.12f, 1.05f, 0.46f), Quaternion.Euler(0f, 35f, 0f)); }
        if (glint == null)
        {
            glint = new GameObject("Glint").AddComponent<Light>(); glint.transform.SetParent(Mid.transform, false); glint.transform.localPosition = new Vector3(0.10f, 1.30f, 0.60f);
            glint.type = LightType.Point; glint.range = 0.85f; glint.intensity = 0.55f; glint.color = new Color(1f, 0.86f, 0.62f); glint.shadows = LightShadows.None;
        }
    }
    private Light glint;

    /// <summary>The small light belongs to the key: when it is taken there is nothing left to see here.</summary>
    void Update() { if (glint != null && glint.enabled && (key == null || !key.gameObject.activeInHierarchy)) glint.enabled = false; }

    public IEnumerator Play()
    {
        Running = true;
        if (!Find()) { Afterwards(); Running = false; yield break; }
        bool hunted = real != null && real.isActiveAndEnabled && (real.State == EnemyAI.AIState.Chase || real.State == EnemyAI.AIState.Torment);
        if (pc != null) pc.showUntil = Time.time + (hunted ? 4f : 22f);
        if (!hunted && real != null) real.StandAside(24f);

        // --- too hot
        PlayerFeel.Sound(Clip("TLC_Riser_01"), 0.7f); PlayerFeel.SetTerror(0.6f);
        foreach (IronOven o in ovens) o.Fire = 1.35f;
        pc.LookAt(() => In(0f, 1.25f, 0.5f), 2.4f, 1.6f);
        for (float t = 0f; t < 2.2f; t += 0.2f) { foreach (IronOven o in ovens) o.Trembling = 1f; PlayerFeel.Shake(0.12f + 0.12f * t); yield return new WaitForSeconds(0.2f); }

        if (hunted)
        {
            Burst(); Mid.Swing(true, 0.5f); Rest();
            foreach (IronOven o in ovens) o.Fire = 0.15f;
            PlayerFeel.SetTerror(0f); Running = false; yield break;
        }

        // --- nothing. Only the dark
        Vector3 room = Mid.transform.position;
        HorrorLights.Off(room, 17f, true);
        AudioClip bulb = Clip("TLC_Scare_Bulb"); if (bulb != null) AudioSource.PlayClipAtPoint(bulb, room + Vector3.up * 3f, 0.7f);
        foreach (IronOven o in ovens) o.Fire = 0.05f;
        yield return new WaitForSeconds(1.7f);
        Mid.Knock(0.8f); yield return new WaitForSeconds(0.9f);
        Mid.Knock(1f); PlayerFeel.Shake(0.3f); yield return new WaitForSeconds(1.0f);

        // --- the door
        ghost = JokerPhantom.Create(null);
        if (ghost != null)
        {
            ghost.transform.SetPositionAndRotation(In(0f, 0.02f, -0.1f), Mid.transform.rotation);
            if (ghost.Feet != null) ghost.Feet.enabled = false;
            bend = 74f; push = 0f; grip = 0f; stare = 0.25f; tilt = 24f; lunge = false;
            ghost.Own = Pose;
        }
        Mid.Fire = 0.10f; Mid.Swing(true, 2.6f);
        pc.LookAt(Face, 5.5f, 2.2f);
        yield return new WaitForSeconds(1.5f);
        for (float t = 0f; t < 0.7f; t += Time.deltaTime) { Mid.Fire = Mathf.Lerp(0.1f, 0.62f, t / 0.7f); grip = Mathf.SmoothStep(0f, 1f, t / 0.7f); yield return null; }
        PlayerFeel.Sound(Clip("TLC_Sting_01"), 0.6f); PlayerFeel.SetTerror(0.9f); PlayerFeel.Gasp();
        float say = Mathf.Max(1.6f, Say("Joker_Oven_02", Mid));
        for (float t = 0f; t < say + 0.15f; t += Time.deltaTime)
        {
            stare = Mathf.MoveTowards(stare, 1f, Time.deltaTime * 1.6f); tilt = Mathf.Lerp(24f, -14f, Mathf.SmoothStep(0f, 1f, t / say));
            push = Mathf.Lerp(0f, 0.24f, Mathf.SmoothStep(0f, 1f, t / say));
            yield return null;
        }

        // --- he comes out
        if (Near() < reach)
        {
            lunge = true; tilt = 0f;
            Say("Joker_Scare_02", Mid); PlayerFeel.Sound(Clip("TLC_Sting_04"), 0.9f); PlayerFeel.Shake(1f); PlayerFeel.Flash = 0.25f;
            for (float t = 0f; t < 0.42f; t += Time.deltaTime) { push = Mathf.Lerp(0.24f, 0.70f, 1f - Mathf.Pow(1f - t / 0.42f, 3f)); Mid.Fire = 1.5f; yield return null; }
        }
        PlayerFeel.Blackout = 1f;
        if (ghost != null) { ghost.Own = null; Destroy(ghost.gameObject); ghost = null; }
        if (voice != null) voice.Hush();
        Rest();
        foreach (IronOven o in ovens) o.Fire = o == Mid ? 0.3f : 0.12f;
        yield return new WaitForSeconds(0.55f);
        Burst();
        HorrorLights.On(); PlayerFeel.Blackout = 0f; PlayerFeel.Shake(0.5f);
        yield return new WaitForSeconds(0.8f);
        pc.LookAt(() => In(0.05f, 1.02f, 0.4f), 1.3f, 1.4f);
        PlayerFeel.SetTerror(0.12f);
        yield return new WaitForSeconds(4f);
        PlayerFeel.SetTerror(0f);
        if (pc != null) pc.showUntil = 0f;
        Running = false;
    }

    private void Burst()
    {
        if (burst != null) { burst.transform.position = In(0f, 1.15f, 0.45f); burst.Play(); }
        if (burstSound != null) AudioSource.PlayClipAtPoint(burstSound, In(0f, 1.2f, 0.6f), 0.8f);
    }

    private float Near() => Vector3.Distance(Flat(Camera.main.transform.position), Flat(In(0f, 0f, 0.5f)));
    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    private Vector3 Face() => ghost != null ? ghost.Head : In(0f, 1.25f, 0.45f);

    /// <summary>He lies in the oven: the hips deep inside, the body comes level through the opening, the hands hold the frame.</summary>
    private void Pose()
    {
        Animator a = ghost.Body; if (a == null || !a.isHuman) return;
        Transform m = Mid.transform, hips = a.GetBoneTransform(HumanBodyBones.Hips), spine = a.GetBoneTransform(HumanBodyBones.Spine), head = a.GetBoneTransform(HumanBodyBones.Head), neck = a.GetBoneTransform(HumanBodyBones.Neck);
        Vector3 eye = Camera.main.transform.position;
        hips.rotation = Quaternion.AngleAxis(bend, m.right) * hips.rotation;
        if (spine != null) spine.rotation = Quaternion.AngleAxis(-10f - 26f * push, m.right) * spine.rotation;
        hips.position = m.TransformPoint(new Vector3(0f, 1.015f + 0.16f * push, -0.33f + push));
        // the head: up, towards the player, crooked
        EnemyHorrorFX.LookStraight(a, head, eye, tilt, stare);
        for (int i = 0; i < 2; i++)
        {
            bool left = i == 0; float s = left ? -1f : 1f;                                 // his left hand is at the player's right... (own space of the oven: +x is his right)
            Vector3 side = m.right * s;
            if (!lunge)
            {
                Vector3 wrist = m.TransformPoint(new Vector3(s * 0.33f, 0.955f, 0.40f));
                JokerArms.Reach(a, left, wrist, (m.forward + m.up * 0.10f - side * 0.1f).normalized, -m.up, (side + m.up * 0.5f).normalized, grip);
                for (int f = 1; f < 5; f++) JokerArms.Finger(a, left, f, 20f + 34f * grip, (f - 2.5f) * 5f, grip);
            }
            else
            {
                Transform sh = a.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                Vector3 to = (eye + side * 0.16f - Vector3.up * 0.05f - sh.position).normalized;
                JokerArms.Reach(a, left, sh.position + to * JokerArms.Length(a, left) * 0.94f, (to + Vector3.up * 0.2f).normalized, -m.up, (side + m.up * 0.2f).normalized);
                for (int f = 1; f < 5; f++) JokerArms.Finger(a, left, f, 26f, (f - 2.5f) * 9f);
            }
        }
        if (ghost.Glow != null) { ghost.Glow.intensity = PlayerFeel.IsBlackout ? 0f : 0.55f; ghost.Glow.color = new Color(1f, 0.55f, 0.25f); ghost.Glow.transform.position = head.position + (eye - head.position).normalized * 0.55f - Vector3.up * 0.25f; }
    }

    void OnDisable()
    {
        if (!Running) return;
        Running = false; HorrorLights.On(); PlayerFeel.Blackout = 0f; PlayerFeel.SetTerror(0f);
        if (ghost != null) Destroy(ghost.gameObject);
    }
}
