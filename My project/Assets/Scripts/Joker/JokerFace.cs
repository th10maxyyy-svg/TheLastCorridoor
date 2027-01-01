using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// The joker's face. The shapes come from JokerFaceBuilder, the timing of every sound he makes from Resources/JokerWords.txt.
///   speaking  jaw and lips are two different things (the way JALI does it): the JAW opens with the vowel and with the loudness,
///             the LIPS form the sound - closed for m b p, under the teeth for f v, round for oo, wide for ee. Neighbouring sounds
///             flow into each other and the lips are a little ahead of the voice.
///   laughing / humming / screaming   lines without words
///   resting   a grin that breathes; brows, lids and grin follow what he is doing (hunting, teasing, searching, hurt)
///   roaring   wide open, whatever he says
/// Scenes may take over: forced (jaw), grin, anger, lids; Wink().
/// </summary>
[DisallowMultipleComponent]
public class JokerFace : MonoBehaviour
{
    public SkinnedMeshRenderer face;
    [Tooltip("How quickly the jaw follows")]
    public float speed = 26f;
    [Range(0f, 1f)] public float restingMouth = 0.06f;

    /// <summary>Cinematics: 0 = closed ... 1 = wide open. Below 0 the mouth moves by itself.</summary>
    [System.NonSerialized] public float forced = -1f;
    /// <summary>Cinematics, below 0 = by himself. Grin 0-1, anger -1 (brows up) ... 1 (brows down) with 'moody' on, lids 0-1.</summary>
    [System.NonSerialized] public float grin = -1f, lids = -1f, anger;
    [System.NonSerialized] public bool moody;
    /// <summary>0 - 1: how much weight he puts on the syllable he says right now (the head nods with it).</summary>
    public float Stress { get; private set; }

    private enum S { Closed, Wide, LipsClosed, LipsRound, LipsWide, LipIn, LipsUp, Tongue, BrowsDown, BrowsUp, LidL, LidR, EyesWide, Count }
    private static readonly string[] Names = { "JawClosed", "JawWide", "LipsClosed", "LipsRound", "LipsWide", "LipIn", "LipsUp", "Tongue", "BrowsDown", "BrowsUp", "LidL", "LidR", "EyesWide" };

    /// <summary>What the mouth does for one sound.</summary>
    private struct Pose
    {
        public float jaw, closed, round, wide, lipIn, up, tongue, strong;
        public Pose(float jaw, float closed, float round, float wide, float lipIn, float up, float tongue, float strong)
        { this.jaw = jaw; this.closed = closed; this.round = round; this.wide = wide; this.lipIn = lipIn; this.up = up; this.tongue = tongue; this.strong = strong; }
        public void Add(Pose p, float w)
        {
            jaw += p.jaw * w; closed += p.closed * w; round += p.round * w; wide += p.wide * w;
            lipIn += p.lipIn * w; up += p.up * w; tongue += p.tongue * w;
        }
    }

    //                                                                jaw  closed round  wide lipIn    up tongue strong
    private static readonly Dictionary<char, Pose> Sounds = new Dictionary<char, Pose>
    {
        { '_', new Pose(0.06f, 0f, 0f, 0.30f, 0f, 0f, 0f, 0.7f) },
        { 'M', new Pose(0.03f, 1f, 0f, 0f, 0f, 0f, 0f, 5f) },          // m b p
        { 'F', new Pose(0.12f, 0f, 0f, 0.1f, 1f, 0.15f, 0f, 2.4f) },     // f v
        { 'T', new Pose(0.20f, 0f, 0f, 0.15f, 0f, 0.2f, 1f, 1.2f) },     // th
        { 'D', new Pose(0.15f, 0f, 0f, 0.15f, 0f, 0.1f, 0.7f, 0.8f) },   // d t n
        { 'L', new Pose(0.28f, 0f, 0f, 0.1f, 0f, 0.1f, 1f, 0.9f) },
        { 'S', new Pose(0.04f, 0f, 0f, 0.45f, 0f, 0.35f, 0.2f, 1.2f) },  // s z
        { 'H', new Pose(0.07f, 0f, 0.75f, 0f, 0f, 0.45f, 0f, 1.4f) },    // sh ch j
        { 'K', new Pose(0.24f, 0f, 0f, 0.1f, 0f, 0f, 0f, 0.5f) },        // k g ng h
        { 'E', new Pose(0.16f, 0f, 0f, 0.95f, 0f, 0.1f, 0f, 1.2f) },     // ee
        { 'I', new Pose(0.22f, 0f, 0f, 0.55f, 0f, 0.05f, 0f, 1f) },
        { 'A', new Pose(0.50f, 0f, 0f, 0.45f, 0f, 0.15f, 0f, 1.1f) },    // e a
        { 'V', new Pose(0.64f, 0f, 0f, 0.1f, 0f, 0.05f, 0f, 1.2f) },     // ah
        { 'U', new Pose(0.34f, 0f, 0.05f, 0.05f, 0f, 0f, 0f, 0.8f) },
        { 'C', new Pose(0.52f, 0f, 0.55f, 0f, 0f, 0f, 0f, 1.2f) },       // aw
        { 'O', new Pose(0.34f, 0f, 0.80f, 0f, 0f, 0f, 0f, 1.2f) },
        { 'W', new Pose(0.12f, 0.15f, 1f, 0f, 0f, 0f, 0f, 1.5f) },       // oo w
        { 'R', new Pose(0.22f, 0f, 0.5f, 0f, 0f, 0.15f, 0.3f, 0.9f) },
    };

    private class Track { public float[] at; public char[] sound; }
    private static Dictionary<string, Track> tracks;

    private JokerVoice voice;
    private EnemyAI ai;
    private Animator anim;
    private AudioSource body;
    private readonly int[] shape = new int[(int)S.Count];
    private readonly float[] now = new float[(int)S.Count], want = new float[(int)S.Count];
    private float jaw = 0.1f, clock, slowLoud, nextBlink = 3f, blink = 9f, blinkTime = 0.16f, winkEnd = -1f, seed;
    private AudioClip clockClip;

    private static readonly int[] RoarStates =
    {
        Animator.StringToHash("Mutant Roar"), Animator.StringToHash("Standing Yell"), Animator.StringToHash("Agony"),
        Animator.StringToHash("Light Hit"), Animator.StringToHash("Hell Slammer A"), Animator.StringToHash("Slam"), Animator.StringToHash("Grab")
    };

    void Awake()
    {
        voice = GetComponent<JokerVoice>();
        ai = GetComponent<EnemyAI>();
        body = GetComponent<AudioSource>();
        seed = Random.Range(0f, 50f);
        if (face == null)
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0) { face = r; break; }
        for (int i = 0; i < shape.Length; i++) shape[i] = face != null && face.sharedMesh != null ? face.sharedMesh.GetBlendShapeIndex(Names[i]) : -1;
        if (face != null) anim = face.GetComponentInParent<Animator>();
        if (shape[0] < 0 || shape[1] < 0) enabled = false;   // the plain model without face shapes
        Load();
    }

    private static void Load()
    {
        if (tracks != null) return;
        tracks = new Dictionary<string, Track>();
        TextAsset t = Resources.Load<TextAsset>("JokerWords");
        if (t == null) return;
        foreach (string line in t.text.Split('\n'))
        {
            int bar = line.IndexOf('|');
            if (bar < 0 || line[0] == '#') continue;
            string[] k = line.Substring(bar + 1).Trim().Split(' ');
            Track r = new Track { at = new float[k.Length], sound = new char[k.Length] };
            for (int i = 0; i < k.Length; i++)
            {
                r.sound[i] = k[i][k[i].Length - 1];
                float.TryParse(k[i].Substring(0, k[i].Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out r.at[i]);
            }
            tracks[line.Substring(0, bar).Trim()] = r;
        }
    }

    /// <summary>One eye. For him, everything is a joke.</summary>
    public void Follow(JokerVoice v) { voice = v; }
    public void Wink(float seconds = 0.45f) { winkEnd = Time.time + seconds; }

    // ------------------------------------------------------------------ every frame
    void LateUpdate()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < want.Length; i++) want[i] = 0f;
        float open, loud = 0f, lipSpeed = 34f;
        Mood();
        bool speaking = voice != null && voice.Speaking;
        Stress = Mathf.MoveTowards(Stress, 0f, dt * 5f);

        if (speaking)
        {
            loud = voice.Loudness;
            AudioClip c = voice.mouth.clip;
            // the position of the sound source jumps from buffer to buffer: an own clock runs smoothly beside it
            float t = voice.mouth.time;
            if (c != clockClip || Mathf.Abs(t - clock) > 0.09f) { clock = t; clockClip = c; }
            else clock += dt * voice.mouth.pitch + (t - clock) * 0.12f;
            open = c != null && tracks.TryGetValue(c.name, out Track r) ? Words(r, clock, loud) : NoWords(c != null ? c.name : "", loud);
            slowLoud = Mathf.Lerp(slowLoud, loud, 1f - Mathf.Exp(-3f * dt));
            if (loud > slowLoud + 0.22f) Stress = Mathf.Max(Stress, Mathf.Clamp01((loud - slowLoud) * 1.8f));
        }
        else
        {
            clockClip = null;
            open = restingMouth + 0.05f * Mathf.Sin(Time.time * 1.4f);
            if (ai != null && ai.isActiveAndEnabled && ai.State == EnemyAI.AIState.Chase)
            {
                open = 0.42f + 0.1f * Mathf.Sin(Time.time * 7f);
                want[(int)S.LipsUp] = 0.5f;
                if (voice != null && body != null && body.isPlaying) open = Mathf.Max(open, 0.15f + 0.7f * voice.LoudnessOf(body));   // his laugh while he runs
            }
        }
        if (anim != null && !(speaking && forced < 0f && loud > 0.05f))
        {
            int s = anim.GetCurrentAnimatorStateInfo(0).shortNameHash;
            foreach (int k in RoarStates)
                if (s == k)
                {
                    open = Mathf.Max(open, 0.78f + 0.12f * Mathf.Sin(Time.time * 17f));
                    want[(int)S.LipsUp] = 0.8f; want[(int)S.LipsWide] = 0.35f; want[(int)S.BrowsDown] = 0.9f; want[(int)S.EyesWide] = 1f;
                    break;
                }
        }
        if (forced >= 0f)
        {
            open = forced;
            if (!speaking) { want[(int)S.LipsUp] = Mathf.Max(want[(int)S.LipsUp], 0.6f * forced); want[(int)S.EyesWide] = Mathf.Max(want[(int)S.EyesWide], forced); }
        }

        jaw = Mathf.Lerp(jaw, Mathf.Clamp01(open), 1f - Mathf.Exp(-speed * dt));
        // 0 = teeth together, 0.5 = the way he was modelled, 1 = wide open
        want[(int)S.Closed] = Mathf.Clamp01(1f - jaw * 2f);
        want[(int)S.Wide] = Mathf.Clamp01(jaw * 2f - 1f);
        Eyes(dt);
        for (int i = 0; i < shape.Length; i++)
        {
            if (shape[i] < 0) continue;
            bool direct = i <= (int)S.Wide || i == (int)S.LidL || i == (int)S.LidR;
            float rate = i >= (int)S.BrowsDown ? 7f : lipSpeed;
            float v = direct ? want[i] : Mathf.Lerp(now[i], want[i], 1f - Mathf.Exp(-rate * dt));
            if (v < 0.002f) v = 0f;
            if (v == now[i]) continue;
            now[i] = v;
            face.SetBlendShapeWeight(shape[i], v * 100f);
        }
    }

    // ------------------------------------------------------------------ words
    /// <summary>The mouth at this moment of a spoken line: every sound near this moment pulls at it, the closer the stronger.</summary>
    private float Words(Track r, float t, float loud)
    {
        Pose lips = Blend(r, t + 0.035f), chin = Blend(r, t + 0.015f);
        want[(int)S.LipsClosed] = Mathf.Clamp01(lips.closed * 1.15f);
        want[(int)S.LipsRound] = lips.round;
        want[(int)S.LipsWide] = Mathf.Max(lips.wide, want[(int)S.LipsWide] * 0.25f * (1f - lips.round));
        want[(int)S.LipIn] = lips.lipIn;
        want[(int)S.Tongue] = lips.tongue;
        // shouting bares the teeth and opens the jaw, a whisper is made with the lips
        float force = Mathf.Lerp(0.72f, 1.35f, loud);
        want[(int)S.LipsUp] = Mathf.Clamp01(lips.up + 0.35f * Mathf.InverseLerp(0.55f, 1f, loud) * (1f - lips.closed) * (1f - lips.round));
        return chin.jaw * Mathf.Lerp(force, 1f, lips.closed) * (1f - 0.8f * lips.closed);
    }

    private static Pose Blend(Track r, float t)
    {
        int i = System.Array.BinarySearch(r.at, t);
        if (i < 0) i = Mathf.Max(0, ~i - 1);
        Pose sum = new Pose(); float all = 0f;
        for (int k = Mathf.Max(0, i - 2); k <= Mathf.Min(r.at.Length - 1, i + 2); k++)
        {
            float a = r.at[k], b = k + 1 < r.at.Length ? r.at[k + 1] : a + 0.3f;
            // away from the sound by so many seconds (0 while it lasts, a long sound holds)
            float d = t < a ? a - t : t > b ? t - b : 0f;
            float inside = Mathf.Min(1f, 0.55f + (b - a) * 5f);                 // very short sounds are only hinted at
            Pose p = Sounds.TryGetValue(r.sound[k], out Pose q) ? q : Sounds['_'];
            if (p.closed > 0.9f || p.lipIn > 0.9f) inside = 1f;                  // ... but lips that must meet always meet
            float w = p.strong * inside * Mathf.Exp(-(d * d) / (0.042f * 0.042f));
            sum.Add(p, w); all += w;
        }
        if (all < 0.0001f) return Sounds['_'];
        Pose o = new Pose(); o.Add(sum, 1f / all);
        return o;
    }

    /// <summary>Laughing, humming, screaming.</summary>
    private float NoWords(string clip, float loud)
    {
        if (clip.Contains("Whistle"))
        {
            want[(int)S.LipsRound] = 0.75f; want[(int)S.LipsClosed] = 0.55f; want[(int)S.LipsWide] = 0f;
            return 0.08f + 0.1f * loud;
        }
        if (clip.Contains("Hurt") || clip.Contains("Scare"))
        {
            want[(int)S.LipsUp] = 0.9f * loud; want[(int)S.LipsWide] = 0.4f; want[(int)S.EyesWide] = 1f;
            want[(int)S.BrowsUp] = clip.Contains("Hurt") ? 1f : 0f; want[(int)S.BrowsDown] = clip.Contains("Hurt") ? 0f : 1f;
            return 0.12f + 0.88f * Mathf.Pow(loud, 0.5f);
        }
        // laughter: every "ha" throws the jaw open, the cheeks push the eyes together
        want[(int)S.LipsWide] = 0.95f; want[(int)S.LipsUp] = 0.3f + 0.3f * loud; want[(int)S.EyesWide] = 0f; want[(int)S.BrowsUp] = 0.6f; want[(int)S.BrowsDown] = 0f;
        squeeze = 0.45f;
        return 0.14f + 0.72f * Mathf.Pow(loud, 0.7f);
    }

    // ------------------------------------------------------------------ what he feels
    private float squeeze;
    private void Mood()
    {
        float smile = 0.35f, angry = 0f, wideEyes = 0f; squeeze = 0f;
        if (ai != null && ai.isActiveAndEnabled)
            switch (ai.State)
            {
                case EnemyAI.AIState.Chase: smile = 0.75f; angry = 0.85f; wideEyes = 0.7f; break;
                case EnemyAI.AIState.Torment: smile = 0.95f; angry = Mathf.Sin(Time.time * 0.6f + seed) * 0.6f; squeeze = 0.18f; break;
                case EnemyAI.AIState.Tease: smile = 0.8f; angry = 0.7f; wideEyes = 0.8f; break;
                case EnemyAI.AIState.Stunned: smile = 0.1f; angry = -0.9f; wideEyes = 1f; break;
                case EnemyAI.AIState.Search: case EnemyAI.AIState.InvestigateSound: smile = 0.45f; angry = -0.5f; break;
                default: smile = 0.35f + 0.25f * Mathf.PerlinNoise(Time.time * 0.13f, seed); angry = Mathf.PerlinNoise(seed, Time.time * 0.17f) - 0.4f; break;
            }
        if (moody) angry = anger;
        if (grin >= 0f) smile = grin;
        want[(int)S.LipsWide] = smile;
        want[(int)S.BrowsDown] = Mathf.Clamp01(angry); want[(int)S.BrowsUp] = Mathf.Clamp01(-angry);
        want[(int)S.EyesWide] = wideEyes;
    }

    private void Eyes(float dt)
    {
        want[(int)S.BrowsUp] = Mathf.Clamp01(want[(int)S.BrowsUp] + Stress * 0.5f * (1f - want[(int)S.BrowsDown]));
        nextBlink -= dt; blink += dt;
        if (nextBlink <= 0f)
        {
            // he does not blink the way people do: seldom, sometimes twice, sometimes much too slowly
            blink = 0f; blinkTime = Random.value < 0.2f ? 0.7f : 0.17f;
            nextBlink = Random.value < 0.15f ? 0.35f : Random.Range(4f, 11f);
        }
        float shut = blink < blinkTime ? Mathf.Sin(Mathf.PI * blink / blinkTime) : 0f;
        shut = Mathf.Clamp01(shut * 1.25f);
        if (lids >= 0f) shut = Mathf.Max(shut, lids); else shut = Mathf.Max(shut, squeeze);
        want[(int)S.LidL] = want[(int)S.LidR] = shut;
        if (Time.time < winkEnd) want[(int)S.LidL] = 1f;
    }
}
