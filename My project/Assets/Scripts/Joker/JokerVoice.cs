using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything the joker says. He has ONE mouth: a new line never plays on top of another one.
/// The clips are sorted into groups (Inspector): strolling, whistling, searching, chasing...
///   - no line is repeated until all the others of its group were used
///   - the whistled tune goes on where he stopped last time
///   - behind a wall he sounds muffled, so the player can hear if he is in the same room
///   - Loudness tells JokerFace how far the mouth is open
/// The voice comes from his head (child object "Voice"), his steps from his feet (child object "Feet").
/// </summary>
[DisallowMultipleComponent]
public class JokerVoice : MonoBehaviour
{
    public enum Line { Stroll, Whistle, Chuckle, Laugh, Search, Spotted, Chase, Lost, Hiding, Hurt, Rise, Kill, Life, Scene, Toy, Scare, Eat, Dance, Sway }

    [System.Serializable]
    public class Group
    {
        public Line line;
        [Range(0f, 1f)] public float volume = 1f;
        public AudioClip[] clips;
    }

    [Header("Sound sources (children of the joker)")]
    public AudioSource mouth;
    public AudioSource feet;
    public AudioSource breath;

    [Header("His lines")]
    public Group[] groups;

    [Header("His steps")]
    public AudioClip[] steps;

    [Header("Behind a wall")]
    public LayerMask walls = 1;
    [Tooltip("Highest frequency (Hz) that gets through a wall")]
    public float muffledCutoff = 1100f;

    public bool Speaking => mouth != null && mouth.isPlaying;

    /// <summary>0 = silent, 1 = as loud as he gets. Read from the clip itself, so walls and distance do not matter.</summary>
    public float Loudness { get; private set; }
    [System.NonSerialized] public bool subtitled = true;

    private readonly Dictionary<Line, List<AudioClip>> left = new Dictionary<Line, List<AudioClip>>();
    private readonly Dictionary<AudioClip, float[]> envelopes = new Dictionary<AudioClip, float[]>();
    private AudioLowPassFilter[] filters;
    private AudioSource[] sources;
    private Transform head;
    private AudioListener ears;
    private float nextWallCheck, wall, wallTarget, mouthVolume = 1f;
    private int whistlePart, lastStep = -1;
    private const float EnvelopeRate = 60f;

    void Awake()
    {
        Animator a = null;
        foreach (Animator x in GetComponentsInChildren<Animator>(true)) if (x.isHuman) { a = x; break; }
        if (a != null) head = a.GetBoneTransform(HumanBodyBones.Head);

        List<AudioLowPassFilter> f = new List<AudioLowPassFilter>();
        List<AudioSource> s = new List<AudioSource>();
        foreach (AudioSource src in new[] { mouth, feet, breath })
        {
            if (src == null) continue;
            AudioLowPassFilter lp = src.GetComponent<AudioLowPassFilter>();
            if (lp == null) lp = src.gameObject.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 22000f;
            f.Add(lp);
            s.Add(src);
        }
        filters = f.ToArray();
        sources = s.ToArray();
    }

    // ------------------------------------------------------------------ speaking
    /// <summary>Says a line of this group. Without 'interrupt' he only speaks when his mouth is free. Returns the clip (or null).</summary>
    public AudioClip Say(Line line, bool interrupt = false)
    {
        if (mouth == null || (Speaking && !interrupt)) return null;
        Group g = Find(line);
        if (g == null || g.clips == null || g.clips.Length == 0) return null;
        AudioClip c = line == Line.Whistle ? g.clips[whistlePart++ % g.clips.Length] : Next(g);
        if (c != null) Speak(c, g.volume);
        return c;
    }

    /// <summary>Says exactly this clip now (whatever he was saying stops).</summary>
    public void Speak(AudioClip clip, float volume = 1f)
    {
        if (clip == null || mouth == null || !mouth.isActiveAndEnabled) return;
        mouth.Stop();
        mouth.clip = clip;
        mouth.loop = false;
        mouthVolume = volume;
        mouth.volume = volume;
        mouth.Play();
        if (subtitled) Subtitles.ForClip(clip);
    }

    /// <summary>The clip with this name (used by cinematics), or null.</summary>
    public AudioClip Named(string clipName)
    {
        foreach (Group g in groups) foreach (AudioClip c in g.clips) if (c != null && c.name == clipName) return c;
        return null;
    }

    public void Hush()
    {
        if (mouth != null) mouth.Stop();
    }

    private Group Find(Line line)
    {
        if (groups == null) return null;
        foreach (Group g in groups) if (g.line == line) return g;
        return null;
    }

    private AudioClip Next(Group g)
    {
        if (!left.TryGetValue(g.line, out List<AudioClip> l)) left[g.line] = l = new List<AudioClip>();
        if (l.Count == 0) l.AddRange(g.clips);
        int i = Random.Range(0, l.Count);
        AudioClip c = l[i];
        l.RemoveAt(i);
        return c;
    }

    // ------------------------------------------------------------------ steps
    /// <summary>One foot touches the floor (called by EnemyHorrorFX from the animation itself).</summary>
    public void Step(Vector3 at, float volume)
    {
        if (feet == null || steps == null || steps.Length == 0 || !feet.isActiveAndEnabled) return;
        int i = Random.Range(0, steps.Length);
        if (i == lastStep) i = (i + 1) % steps.Length;
        lastStep = i;
        feet.transform.position = at;
        feet.pitch = Random.Range(0.93f, 1.05f);
        feet.PlayOneShot(steps[i], volume * Random.Range(0.85f, 1f));
    }

    // ------------------------------------------------------------------ every frame
    void Update()
    {
        if (head != null)
        {
            if (mouth != null) mouth.transform.position = head.position;
            if (breath != null) breath.transform.position = head.position;
        }
        MuffleBehindWalls();
        Loudness = Speaking ? LoudnessOf(mouth) : 0f;
        if (breath != null && breath.isActiveAndEnabled)
        {
            breath.volume = Mathf.MoveTowards(breath.volume, Speaking ? 0f : 0.8f, Time.deltaTime * 2.5f);
            if (!breath.isPlaying && breath.clip != null) breath.Play();
        }
    }

    private void MuffleBehindWalls()
    {
        if (Time.time >= nextWallCheck)
        {
            nextWallCheck = Time.time + 0.15f;
            if (ears == null) ears = FindAnyObjectByType<AudioListener>();
            Vector3 from = head != null ? head.position : transform.position + Vector3.up * 0.7f;
            wallTarget = ears != null && Physics.Linecast(from, ears.transform.position, walls, QueryTriggerInteraction.Ignore) ? 1f : 0f;
        }
        wall = Mathf.MoveTowards(wall, wallTarget, Time.deltaTime * 4f);
        for (int i = 0; i < filters.Length; i++) filters[i].cutoffFrequency = Mathf.Lerp(22000f, muffledCutoff, Mathf.Sqrt(wall));
        if (mouth != null) mouth.volume = mouthVolume * Mathf.Lerp(1f, 0.8f, wall);
    }

    /// <summary>How loud this source's clip is right now (0 - 1).</summary>
    public float LoudnessOf(AudioSource s)
    {
        if (s == null || !s.isPlaying || s.clip == null) return 0f;
        float[] e = Envelope(s.clip);
        if (e.Length == 0) return 0.35f + 0.35f * Mathf.PerlinNoise(Time.time * 11f, 0f);   // unreadable clip: just keep the mouth moving
        int i = Mathf.Clamp((int)(s.time * EnvelopeRate), 0, e.Length - 1);
        return e[i];
    }

    private float[] Envelope(AudioClip c)
    {
        if (envelopes.TryGetValue(c, out float[] e)) return e;
        e = new float[0];
        if (c.loadType == AudioClipLoadType.DecompressOnLoad && c.loadState == AudioDataLoadState.Loaded)
        {
            float[] d = new float[c.samples * c.channels];
            if (c.GetData(d, 0))
            {
                int step = Mathf.Max(1, (int)(c.frequency * c.channels / EnvelopeRate));
                e = new float[d.Length / step + 1];
                float max = 0.0001f;
                for (int k = 0; k < e.Length; k++)
                {
                    float sum = 0f; int n = 0;
                    for (int i = k * step; i < Mathf.Min(d.Length, (k + 1) * step); i += 4) { sum += d[i] * d[i]; n++; }
                    e[k] = n > 0 ? Mathf.Sqrt(sum / n) : 0f;
                    max = Mathf.Max(max, e[k]);
                }
                for (int k = 0; k < e.Length; k++) e[k] = Mathf.Clamp01(e[k] / max);
            }
        }
        envelopes[c] = e;
        return e;
    }
}
