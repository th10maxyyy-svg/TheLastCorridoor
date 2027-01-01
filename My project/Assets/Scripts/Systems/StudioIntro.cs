using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The opening of the game: HOLLOWVEIN STUDIOS. The camera is carried backwards through a living vein, blood cells rush past at every heart beat,
/// it is thrown out through the hollow of the letter O, the veins grow over the word and VEIN fills with blood. "STUDIOS". The heart stops, the
/// light goes out - and somebody looks through the O. Then the warning card, then the main menu. Any key skips it.
/// Built by Editor/StudioIntroSetup (scene Assets/Scenes/Intro.unity).
/// </summary>
public class StudioIntro : MonoBehaviour
{
    public string nextScene = "main menue";
    public Camera cam;
    public Renderer wall, cells, letters, studios, mist, eye;
    public Transform lineLeft, lineRight;
    public CanvasGroup card;
    public Image fade;
    public AudioSource sound;
    public Texture2D eyeOpen, eyeClosed;
    public float mouthX = -1.22f;

    public static readonly float[] Beats = { 0.9f, 2.05f, 3.1f, 4.05f, 4.9f, 5.6f, 7.35f, 8.65f, 9.9f };
    const float Out = 5.6f, Dead = 10.25f, EyeAt = 10.95f, CardAt = 13.0f, End = 17.0f;

    /// <summary>Seconds since the start (a test may set it).</summary>
    [System.NonSerialized] public float t;
    [System.NonSerialized] public bool hold;
    private float skip = -1f; private bool loading; private float flow;
    private Material mWall, mCells, mLetters, mStudios, mMist, mEye;

    void Start()
    {
        Cursor.visible = false; Time.timeScale = 1f; AudioListener.pause = false;
        mWall = wall.material; mCells = cells.material; mLetters = letters.material; mStudios = studios.material; mMist = mist.material; mEye = eye.material;
        card.alpha = 0f; Set(0f, 0f);
        StartCoroutine(Begin());
    }

    private bool running;
    private IEnumerator Begin()
    {
        fade.color = Color.black;
        // the first pictures of a program are slow, and so is everything that is drawn for the first time: draw each part once behind the black, then nothing can stutter later
        foreach (float at in new[] { Out + 2.4f, Out + 2.4f, EyeAt + 0.6f, EyeAt + 1.07f, CardAt + 1f, 0f, 0f }) { Set(at, 0f); yield return null; }
        if (sound != null && sound.clip != null) sound.Play();
        running = true;
    }

    void Update()
    {
        if (!running || loading) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (!hold) t += dt;
        // picture and sound stay together, also on a slow computer
        if (!hold && sound != null && sound.isPlaying && Mathf.Abs(sound.time - t) > 0.12f && t < End - 1f) t = Mathf.MoveTowards(t, sound.time, 0.04f);
        if (skip < 0f && t > 0.6f && !hold && Pad.AnyDown) skip = t;

        Set(t, dt);
        float f = 1f - Ramp(t, 0f, 0.5f); f = Mathf.Max(f, Ramp(t, End - 0.6f, End - 0.05f)); if (skip >= 0f) f = Mathf.Max(f, Ramp(t, skip, skip + 0.35f));
        fade.color = new Color(0f, 0f, 0f, f); if (sound != null && skip >= 0f) sound.volume = 1f - Ramp(t, skip, skip + 0.35f);
        if (t >= End || skip >= 0f && t > skip + 0.36f) { loading = true; Cursor.visible = true; SceneLoader.Load(nextScene); }
    }

    private static float Ramp(float x, float a, float b) { x = Mathf.Clamp01((x - a) / Mathf.Max(1e-4f, b - a)); return x * x * (3f - 2f * x); }
    private static float Line(float x, float a, float b) => Mathf.Clamp01((x - a) / Mathf.Max(1e-4f, b - a));
    private static Vector2 Bend(float z) { float x = Mathf.Clamp01((z - 1f) / 9f), k = x * x * (3f - 2f * x); return new Vector2(1.5f * Mathf.Sin(z * 0.23f), 1.1f * Mathf.Sin(z * 0.17f + 1.3f) - 1f) * k; }

    /// <summary>lub-dub</summary>
    private static float Beat(float t, out float last)
    {
        float v = 0f; last = -9f;
        foreach (float b in Beats) { float d = t - b; if (d < 0f) break; last = b; v = Mathf.Max(v, One(d)); v = Mathf.Max(v, 0.6f * One(d - 0.27f)); }
        return v;
    }
    private static float One(float d) => d < 0f ? 0f : (1f - Mathf.Exp(-d / 0.022f)) * Mathf.Exp(-d / 0.17f) * 1.35f;

    /// <summary>How far out of the vein (1 = at the O). Every beat pushes.</summary>
    private static float Way(float t)
    {
        float u = Line(t, 0.3f, Out), f = Mathf.Pow(u, 1.45f) * 0.58f, w = 0f;
        for (int i = 0; i < 5; i++) w += Ramp(t, Beats[i], Beats[i] + 0.62f) * 0.084f;
        return f + w;
    }

    private void Set(float t, float dt)
    {
        float last, beat = Beat(t, out last); bool outside = t >= Out;
        // ---- camera
        Transform c = cam.transform;
        if (!outside)
        {
            float z = Mathf.Lerp(27f, 0.35f, Way(t)); Vector2 p = Bend(z), q = Bend(z + 3.2f);
            Vector3 at = new Vector3(mouthX + p.x, p.y, z); at += new Vector3(Mathf.Sin(t * 1.7f), Mathf.Cos(t * 1.3f), 0f) * 0.12f * Mathf.Clamp01(z / 5f);
            c.position = at; c.rotation = Quaternion.LookRotation(new Vector3(mouthX + q.x, q.y, z + 3.2f) - at) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.8f) * 7f * Mathf.Clamp01(z / 6f));
            cam.fieldOfView = 78f + beat * 5f;
        }
        else
        {
            float k = 1f - Mathf.Pow(1f - Line(t, Out, Out + 2.3f), 3.2f), far = 13f / (Mathf.Tan(20f * Mathf.Deg2Rad) * Mathf.Max(1.2f, cam.aspect));
            float push = Mathf.Lerp(0f, 1.3f, Line(t, Out + 1.4f, Dead + 0.6f)); push += (far - 1.3f - 7.4f) * Ramp(t, Dead + 0.25f, EyeAt + 0.1f) + 0.9f * Line(t, EyeAt, CardAt);     // in the dark, unseen, close to the O
            c.position = new Vector3(Mathf.Lerp(mouthX, 0f, k) + Mathf.Lerp(0f, mouthX, Ramp(t, Dead + 0.25f, EyeAt + 0.1f)), Mathf.Lerp(0f, -0.42f, k) * (1f - Ramp(t, Dead + 0.25f, EyeAt + 0.1f)), Mathf.Lerp(0.35f, -far + push, k));
            float hit = Mathf.Exp(-(t - Out) / 0.35f); c.position += new Vector3(Mathf.PerlinNoise(t * 21f, 0f) - 0.5f, Mathf.PerlinNoise(0f, t * 21f) - 0.5f, 0f) * hit * 0.35f;
            c.rotation = Quaternion.identity; cam.fieldOfView = Mathf.Lerp(78f, 40f, Ramp(t, Out, Out + 1.9f));
        }
        // ---- the vein
        bool show = t < EyeAt - 0.1f; wall.enabled = cells.enabled = show;
        flow += dt * (0.20f + 0.55f * beat) * (outside ? 0.35f : 1f); if (hold) flow = t * 0.27f;
        float light = Ramp(t, 0.2f, 1.7f) * (outside ? Mathf.Lerp(1f, 0.75f, Line(t, Out, Out + 1f)) * (1f - Ramp(t, Dead - 0.1f, EyeAt - 0.2f)) : 1f);
        float wave = 38f - 46f * (t - last);
        foreach (Material m in new[] { mWall, mCells }) { m.SetFloat("_Flow", flow); m.SetFloat("_Beat", beat); m.SetFloat("_Wave", wave); m.SetFloat("_Light", 1.25f * light * (1f + 0.5f * beat)); m.SetFloat("_Comp", outside ? 3f : 8f); }
        // ---- the letters
        letters.enabled = mist.enabled = outside; studios.enabled = t > 7.3f; bool he = t > EyeAt - 0.05f && t < CardAt; eye.enabled = he;
        if (outside)
        {
            float dead = 1f - Ramp(t, Dead, Dead + 0.65f), lit = Mathf.Max(Ramp(t, Out + 0.02f, Out + 1.0f) * dead, 0.05f * Ramp(t, EyeAt, EyeAt + 0.5f) * (1f - Ramp(t, CardAt - 0.38f, CardAt - 0.22f))), flick = t > Dead && t < Dead + 0.5f && Mathf.PerlinNoise(t * 23f, 3f) > 0.52f ? 0.35f : 1f;
            float glow = Mathf.Lerp(3.2f, 1f, Line(t, Out, Out + 0.9f)) * dead, pulse = t >= Beats[6] ? (t - last) * 1.25f - 0.05f : -1f;
            foreach (Material m in new[] { mLetters, mStudios, mMist })
            {
                m.SetFloat("_Lit", lit * flick); m.SetFloat("_Grow", Mathf.Lerp(0f, 1.15f, Line(t, Out + 0.5f, Out + 3.0f))); m.SetFloat("_Pulse", pulse); m.SetFloat("_Beat", beat * dead);
                m.SetFloat("_Glow", glow); m.SetFloat("_Sweep", Mathf.Lerp(-15f, 17f, Line(t, Out + 1.3f, Out + 3.4f))); m.SetFloat("_Mouth", mouthX);
            }
            mStudios.SetFloat("_Lit", 2.6f * lit * flick * dead * Ramp(t, 7.35f, 8.3f)); float l = Ramp(t, 7.35f, 8.5f) * dead; lineLeft.localScale = lineRight.localScale = new Vector3(l, 1f, 1f);
        }
        // ---- somebody looks through the O
        if (he)
        {
            bool shut = t > EyeAt + 1.02f && t < EyeAt + 1.13f; Texture2D p = shut && eyeClosed != null ? eyeClosed : eyeOpen; if (p != null) mEye.SetTexture("_Pic", p);
            mEye.SetFloat("_Lit", Ramp(t, EyeAt, EyeAt + 0.45f) * (1f - Ramp(t, CardAt - 0.38f, CardAt - 0.22f)) * (0.92f + 0.08f * Mathf.PerlinNoise(t * 6f, 0f)));
            eye.transform.localPosition = new Vector3(mouthX + Mathf.Lerp(0.30f, 0f, Ramp(t, EyeAt, EyeAt + 0.55f)), Mathf.Lerp(-0.10f, 0f, Ramp(t, EyeAt, EyeAt + 0.9f)), eye.transform.localPosition.z);
        }
        card.alpha = Ramp(t, CardAt + 0.1f, CardAt + 0.7f);
    }
}
