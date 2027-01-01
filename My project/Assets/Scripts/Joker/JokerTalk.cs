using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// HE SPEAKS WITH HIS WHOLE BODY. While a line is running:
///   HEAD   nods on every stressed word (JokerFace.Stress = the voice is suddenly louder), rocks a little in between
///   HANDS  play the line: a finger on the lips for "Shhh...", he points at "you", opens his arms for "my show", lays the hand on
///          his heart... (the table Script below; lines without an entry get a random one). Stressed words get a beat of the hand
///   LAUGH  shakes his shoulders and his back
/// It is laid over whatever animation runs (standing, strolling) and fades out when he runs, strikes or plays a gesture clip.
/// EnemyHorrorFX adds this component; the arm tools at the bottom (JokerArms) are also used by the scares.
/// </summary>
[DefaultExecutionOrder(60)]   // after EnemyHorrorFX (head, back), before JokerFeet
public class JokerTalk : MonoBehaviour
{
    private enum Pose { None, Open, Point, Heart, Wide, Shush }

    [Range(0f, 1f)] public float hands = 1f;
    [Tooltip("Degrees of the nod on a stressed word")]
    public float nod = 9f;

    /// <summary>A scene lets him use his hands although his mind is switched off.</summary>
    [System.NonSerialized] public bool inScene;

    private static readonly Dictionary<string, string> Script = new Dictionary<string, string>
    {
        { "Joker_End_Stay", "S0 P2.6 W4.5" }, { "Joker_End_Gate", "P0" },
        { "Joker_Toy_01", "O0 P2.7" }, { "Joker_Toy_03", "P0 W1.6" }, { "Joker_Toy_04", "P0 N2.9" }, { "Joker_Toy_05", "P0" },
        { "Joker_Spotted_00", "W0 P1.8" }, { "Joker_Spotted_01", "P0" }, { "Joker_Spotted_02", "O0" }, { "Joker_Spotted_03", "P0" },
        { "Joker_Stroll_01", "O0 S3.2" }, { "Joker_Stroll_02", "H0 S3.6" }, { "Joker_Stroll_03", "P0 O3.8" }, { "Joker_Stroll_04", "O0" }, { "Joker_Stroll_05", "S0 O1.5" },
        { "Joker_Stroll_06", "H0" }, { "Joker_Stroll_07", "W0 P2.5" }, { "Joker_Stroll_08", "H0" },
        { "Joker_Search_01", "O0 P2.6" }, { "Joker_Search_02", "S0 P2" }, { "Joker_Search_03", "O0 W2.5" }, { "Joker_Search_04", "P0" }, { "Joker_Search_05", "W0 H1.8" },
        { "Joker_Lost_01", "P0" }, { "Joker_Lost_02", "W0" }, { "Joker_Rise_01", "H0" }, { "Joker_Rise_02", "P0" },
        { "Joker_Hide_01", "S0" }, { "Joker_Hide_02", "O0" }, { "Joker_Hide_03", "S0" }, { "Joker_Life_2", "P0" }, { "Joker_Life_1", "P0 H1.4" },
        { "Joker_Kill_01", "O0" }, { "Joker_Kill_02", "S0 W1.3" }, { "Joker_Behind_01", "O0" },
    };

    private static readonly int Stand = Animator.StringToHash("Male Standing Pose"), Walk = Animator.StringToHash("Walking");
    private static readonly Dictionary<Animator, JokerTalk> all = new Dictionary<Animator, JokerTalk>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics() { all.Clear(); }

    private EnemyAI ai;
    private JokerVoice voice;
    private JokerFace face;
    private Animator anim;
    private Transform head, neck, chest, spine;
    private AudioClip clip;
    private readonly List<(float at, Pose pose)> plan = new List<(float, Pose)>();
    private bool leftHand, laughs;
    private float beat, rock, seed, shake;
    private readonly float[] weight = new float[2];
    private readonly Vector3[] place = new Vector3[2], fingers = new Vector3[2], palm = new Vector3[2];
    private readonly Pose[] shown = new Pose[2];

    /// <summary>Degrees his head is nodding right now (for scenes that hold his face in place).</summary>
    public static float NodOf(Animator a) => a != null && all.TryGetValue(a, out JokerTalk t) && t != null ? t.Nod : 0f;
    private float Nod => nod * beat + rock;

    void Start()
    {
        ai = GetComponent<EnemyAI>(); voice = GetComponent<JokerVoice>(); face = GetComponent<JokerFace>();
        anim = ai != null ? ai.enemyAnimator : null;
        if (anim == null || !anim.isHuman || voice == null) { enabled = false; return; }
        head = anim.GetBoneTransform(HumanBodyBones.Head); neck = anim.GetBoneTransform(HumanBodyBones.Neck);
        chest = anim.GetBoneTransform(HumanBodyBones.Chest); spine = anim.GetBoneTransform(HumanBodyBones.Spine);
        seed = Random.Range(0f, 50f);
        all[anim] = this;
    }

    void OnDestroy() { if (anim != null) all.Remove(anim); }

    private void NewLine(AudioClip c)
    {
        clip = c; plan.Clear();
        string n = c.name;
        laughs = n.Contains("Laugh") || n.Contains("Chuckle");
        if (laughs || n.Contains("Whistle") || n.Contains("Hurt")) return;
        if (n.Length > 1 && n[n.Length - 1] == 'b' && char.IsDigit(n[n.Length - 2])) n = n.Substring(0, n.Length - 1);
        leftHand = !leftHand;
        if (Script.TryGetValue(n, out string s))
            foreach (string p in s.Split(' '))
            {
                Pose k = p[0] == 'O' ? Pose.Open : p[0] == 'P' ? Pose.Point : p[0] == 'H' ? Pose.Heart : p[0] == 'W' ? Pose.Wide : p[0] == 'S' ? Pose.Shush : Pose.None;
                plan.Add((float.Parse(p.Substring(1), System.Globalization.CultureInfo.InvariantCulture), k));
            }
        else plan.Add((0f, Random.value < 0.5f ? Pose.Open : Pose.Point));
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || head == null) return;
        bool speaks = voice.Speaking;
        if (speaks && voice.mouth.clip != clip) NewLine(voice.mouth.clip);
        if (!speaks) { clip = null; laughs = false; }

        bool mind = ai.isActiveAndEnabled;
        EnemyAI.AIState s = ai.State;
        bool alive = mind ? s != EnemyAI.AIState.Stunned && s != EnemyAI.AIState.Dormant : true;

        // ---- the head
        float stress = speaks && face != null && alive ? face.Stress : 0f;
        beat = Mathf.Lerp(beat, stress, 1f - Mathf.Exp(-(stress > beat ? 17f : 7f) * dt));
        rock = Mathf.Lerp(rock, speaks && alive && !laughs ? (Mathf.PerlinNoise(Time.time * 1.5f, seed) - 0.5f) * 7f : 0f, 1f - Mathf.Exp(-5f * dt));
        if (mind && alive)
        {
            Vector3 axis = Vector3.Cross(Vector3.up, head.forward).normalized;
            if (neck != null) neck.rotation = Quaternion.AngleAxis(Nod * 0.45f, axis) * neck.rotation;
            head.rotation = Quaternion.AngleAxis(Nod * 0.55f, axis) * head.rotation;
        }

        // ---- the laugh comes from the belly
        shake = Mathf.Lerp(shake, laughs && alive ? voice.Loudness : 0f, 1f - Mathf.Exp(-22f * dt));
        if (shake > 0.01f && spine != null && chest != null)
        {
            Quaternion q = Quaternion.AngleAxis(-shake * 5f, transform.right);
            spine.rotation = q * spine.rotation; chest.rotation = q * chest.rotation;
        }

        // ---- the hands
        AnimatorStateInfo now = anim.GetCurrentAnimatorStateInfo(0);
        int state = anim.IsInTransition(0) ? anim.GetNextAnimatorStateInfo(0).shortNameHash : now.shortNameHash;
        bool free = alive && (state == Stand || state == Walk) && (mind ? s != EnemyAI.AIState.Chase : inScene);
        Pose pose = Pose.None;
        if (speaks && free) { float t = voice.mouth.time; foreach ((float at, Pose p) in plan) if (t >= at) pose = p; }
        for (int i = 0; i < 2; i++)
        {
            bool left = i == 0, mine = pose == Pose.Wide || (pose != Pose.None && left == leftHand);
            weight[i] = Mathf.MoveTowards(weight[i], mine ? hands : 0f, dt * (free ? 2.6f : 7f));
            if (weight[i] <= 0.001f) { shown[i] = Pose.None; continue; }
            if (mine) Aim(i, pose, dt);
            Play(i);
        }
    }

    /// <summary>Where this hand wants to be, in the space of his body (so it goes with him).</summary>
    private void Aim(int i, Pose p, float dt)
    {
        bool left = i == 0; float s = left ? -1f : 1f;
        Transform u = anim.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        float l = JokerArms.Length(anim, left);
        Vector3 f = transform.forward, r = transform.right * s, up = Vector3.up, w, d, n;
        Vector3 b = -up * 0.10f * beat + f * 0.05f * beat + new Vector3(Mathf.PerlinNoise(Time.time * 0.9f, seed + i) - 0.5f, Mathf.PerlinNoise(Time.time * 0.8f, seed + 7f + i) - 0.5f, 0f) * 0.07f;
        switch (p)
        {
            case Pose.Point: w = u.position + (f * 0.74f - r * 0.10f - up * 0.10f + b * 1.3f) * l; d = f + up * 0.10f - r * 0.12f; n = -up; break;
            case Pose.Heart: w = u.position + (f * 0.40f - r * 0.30f - up * 0.40f + b * 0.4f) * l; d = -r + up * 0.42f + f * 0.05f; n = -f; break;
            case Pose.Wide: w = u.position + (f * 0.46f + r * 0.50f - up * 0.34f + b) * l; d = r * 0.70f + f * 0.50f + up * 0.34f; n = up * 0.85f + f * 0.55f; break;
            case Pose.Shush: w = head.position + head.forward * 0.165f - head.up * 0.150f + r * 0.035f + b * 0.02f; d = up * 1f - r * 0.10f - f * 0.05f; n = -r; break;
            default: w = u.position + (f * 0.62f + r * 0.24f - up * 0.36f + b) * l; d = f * 0.85f + r * 0.40f + up * 0.12f; n = up * 0.95f - r * 0.25f; break;
        }
        w = transform.InverseTransformPoint(w); d = transform.InverseTransformDirection(d.normalized); n = transform.InverseTransformDirection(n.normalized);
        float k = shown[i] == Pose.None ? 1f : 1f - Mathf.Exp(-7.5f * dt);
        place[i] = Vector3.Lerp(place[i], w, k); fingers[i] = Vector3.Slerp(fingers[i], d, k).normalized; palm[i] = Vector3.Slerp(palm[i], n, k).normalized;
        shown[i] = p;
    }

    private void Play(int i)
    {
        bool left = i == 0; float w = Mathf.SmoothStep(0f, 1f, weight[i]), s = left ? -1f : 1f;
        JokerArms.Reach(anim, left, transform.TransformPoint(place[i]), transform.TransformDirection(fingers[i]), transform.TransformDirection(palm[i]), (-Vector3.up + transform.right * s * 0.45f - transform.forward * 0.25f).normalized, w);
        bool one = shown[i] == Pose.Point || shown[i] == Pose.Shush;
        for (int f = 1; f < 5; f++) JokerArms.Finger(anim, left, f, one ? (f == 1 ? 1f : 68f) : 7f + 3f * f, (f - 2.4f) * (one ? 0f : 5f), w);
    }
}

/// <summary>Arms and fingers of a human model, posed by hand (on top of the animation).</summary>
public static class JokerArms
{
    private static Transform B(Animator a, HumanBodyBones b) => a.GetBoneTransform(b);

    public static float Length(Animator a, bool left)
    {
        Transform u = B(a, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm), l = B(a, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm), h = B(a, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        return Vector3.Distance(u.position, l.position) + Vector3.Distance(l.position, h.position);
    }

    /// <summary>The hand is at this place, the fingers point there, the palm faces that way.</summary>
    public static void Reach(Animator a, bool left, Vector3 wrist, Vector3 fingers, Vector3 palm, Vector3 elbow, float weight = 1f)
    {
        Transform u = B(a, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm), l = B(a, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm), h = B(a, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        if (u == null || l == null || h == null) return;
        JokerFeet.Bend(u, l, h, Vector3.Lerp(h.position, wrist, weight), elbow);
        // turn the whole arm about the line shoulder - hand until the elbow hangs where it should
        Vector3 line = h.position - u.position, is0 = Vector3.ProjectOnPlane(l.position - u.position, line), want = Vector3.ProjectOnPlane(elbow, line);
        if (is0.sqrMagnitude > 0.0001f && want.sqrMagnitude > 0.0001f) u.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(is0, want, line) * weight, line) * u.rotation;
        if (!Hand(a, left, out Vector3 along, out Vector3 inside)) return;
        Quaternion q = Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(Quaternion.LookRotation(along, inside));
        h.rotation = Quaternion.Slerp(Quaternion.identity, q, weight) * h.rotation;
    }

    /// <summary>Which way the fingers and the palm of this hand look right now.</summary>
    public static bool Hand(Animator a, bool left, out Vector3 along, out Vector3 inside)
    {
        along = inside = Vector3.zero;
        Transform h = B(a, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand), m = B(a, left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
        Transform i = B(a, left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal), z = B(a, left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
        if (h == null || m == null || i == null || z == null) return false;
        along = (m.position - h.position).normalized;
        inside = Vector3.Cross(along, i.position - z.position).normalized * (left ? -1f : 1f);
        return true;
    }

    /// <summary>One finger (1 = index ... 4 = little): 'bend' degrees per joint towards the palm, 'side' degrees spread.</summary>
    public static void Finger(Animator a, bool left, int finger, float bend, float side, float weight = 1f)
    {
        if (!Hand(a, left, out Vector3 along, out Vector3 inside)) return;
        int first = (int)(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal) + finger * 3;
        Vector3 axis = Vector3.Cross(along, inside);
        along = Quaternion.AngleAxis(side * (left ? -1f : 1f), inside) * along;
        for (int k = 0; k < 2; k++)
        {
            Transform j = B(a, (HumanBodyBones)(first + k)), n = B(a, (HumanBodyBones)(first + k + 1));
            if (j == null || n == null) return;
            Vector3 to = Quaternion.AngleAxis(bend * (k + 1), axis) * along;
            j.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(n.position - j.position, to), weight) * j.rotation;
        }
    }
}
