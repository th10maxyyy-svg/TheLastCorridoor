using UnityEngine;

/// <summary>
/// Short sound effects made in code (no audio files needed): the clown's heavy footsteps, heart beat, body thud,
/// electric zap and the gasp after holding the breath. Made once, then reused.
/// </summary>
public static class ProcAudio
{
    private const int Rate = 44100;
    private static AudioClip[] steps;
    private static AudioClip heart, thud, zap, gasp, tick, knock, slide, bell, padKey, padYes, padNo, keys, take, lockedDoor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { steps = null; heart = thud = zap = gasp = tick = knock = slide = bell = padKey = padYes = padNo = keys = take = lockedDoor = null; }

    // ------------------------------------------------------------------ interface (see UISound)
    public static AudioClip UiTick
    {
        get
        {
            if (tick == null) tick = Make("TLC_UiTick", 0.07f, (t, r) =>
                Mathf.Sin(2f * Mathf.PI * 620f * t) * Mathf.Exp(-t * 90f) + Noise(r) * 0.25f * Mathf.Exp(-t * 260f), 5);
            return tick;
        }
    }

    public static AudioClip UiKnock
    {
        get
        {
            if (knock == null)
            {
                float lp = 0f;
                knock = Make("TLC_UiKnock", 0.28f, (t, r) =>
                {
                    lp += (Noise(r) - lp) * 0.3f;
                    return Mathf.Sin(2f * Mathf.PI * (95f * t + 0.8f * (1f - Mathf.Exp(-t * 60f)))) * Mathf.Exp(-t * 22f) + lp * 0.9f * Mathf.Exp(-t * 90f);
                }, 6);
            }
            return knock;
        }
    }

    public static AudioClip UiSlide
    {
        get
        {
            if (slide == null)
            {
                float lo = 0f, hi = 0f;
                slide = Make("TLC_UiSlide", 0.35f, (t, r) =>
                {
                    float k = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.35f));
                    lo += (Noise(r) - lo) * (0.05f + 0.12f * k);
                    hi += (lo - hi) * 0.02f;
                    return (lo - hi) * k * k;
                }, 7);
            }
            return slide;
        }
    }

    /// <summary>A far, dull bell for new objectives and achievements.</summary>
    public static AudioClip UiBell
    {
        get
        {
            if (bell == null) bell = Make("TLC_UiBell", 1.4f, (t, r) =>
                Mathf.Sin(2f * Mathf.PI * 196f * t) * Mathf.Exp(-t * 3.2f) + 0.5f * Mathf.Sin(2f * Mathf.PI * 541f * t) * Mathf.Exp(-t * 6f)
                + 0.25f * Mathf.Sin(2f * Mathf.PI * 1058f * t) * Mathf.Exp(-t * 11f), 8);
            return bell;
        }
    }

    // ------------------------------------------------------------------ hands on things
    private static float Sq(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t) + 0.33f * Mathf.Sin(2f * Mathf.PI * 3f * f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * 5f * f * t);

    /// <summary>A key of an old keypad: the click of the rubber, then a cheap little speaker.</summary>
    public static AudioClip PadKey
    {
        get
        {
            if (padKey == null) padKey = Make("TLC_PadKey", 0.16f, (t, r) =>
                Noise(r) * 0.8f * Mathf.Exp(-t * 420f) + (t > 0.012f ? Sq(1180f, t) * 0.42f * Mathf.Clamp01((0.105f - t) * 400f) : 0f), 11);
            return padKey;
        }
    }

    public static AudioClip PadYes
    {
        get
        {
            if (padYes == null)
            {
                float lp = 0f;
                padYes = Make("TLC_PadYes", 0.95f, (t, r) =>
                {
                    float s = t < 0.13f ? Sq(1180f, t) : t > 0.17f && t < 0.42f ? Sq(1570f, t) : 0f;
                    lp += (Noise(r) - lp) * 0.35f;
                    float k = t - 0.52f;                                  // then the bolt slides back
                    float bolt = k > 0f ? (Mathf.Sin(2f * Mathf.PI * 130f * k) * Mathf.Exp(-k * 26f) + lp * 1.1f * Mathf.Exp(-k * 55f) + Mathf.Sin(2f * Mathf.PI * 2350f * k) * 0.18f * Mathf.Exp(-k * 38f)) * 1.5f : 0f;
                    return s * 0.36f + bolt;
                }, 12);
            }
            return padYes;
        }
    }

    public static AudioClip PadNo
    {
        get
        {
            if (padNo == null) padNo = Make("TLC_PadNo", 0.62f, (t, r) =>
                (t < 0.2f || (t > 0.27f && t < 0.55f) ? Sq(233f, t) * 0.6f + Sq(247f, t) * 0.45f : 0f), 13);
            return padNo;
        }
    }

    private static float Ping(float t, float at, float f, float decay) => t < at ? 0f : Mathf.Sin(2f * Mathf.PI * f * (t - at)) * Mathf.Exp(-(t - at) * decay);

    /// <summary>A key is taken: small pieces of metal against each other.</summary>
    public static AudioClip Keys
    {
        get
        {
            if (keys == null)
            {
                float[] at = { 0f, 0.05f, 0.085f, 0.15f, 0.19f, 0.27f, 0.36f };
                float[] f = { 3150f, 4420f, 3720f, 5230f, 2890f, 4010f, 3380f };
                keys = Make("TLC_Keys", 0.7f, (t, r) =>
                {
                    float s = 0f;
                    for (int i = 0; i < at.Length; i++)
                    {
                        float g = 1f - i * 0.1f;
                        s += g * (Ping(t, at[i], f[i], 42f) + 0.6f * Ping(t, at[i], f[i] * 1.47f, 60f) + 0.35f * Ping(t, at[i], f[i] * 2.13f, 85f));
                        if (t >= at[i]) s += Noise(r) * 0.5f * g * Mathf.Exp(-(t - at[i]) * 380f);
                    }
                    return s;
                }, 14);
            }
            return keys;
        }
    }

    /// <summary>Something is taken into the hand: cloth and a dull knock.</summary>
    public static AudioClip Take
    {
        get
        {
            if (take == null)
            {
                float lo = 0f, hi = 0f;
                take = Make("TLC_Take", 0.34f, (t, r) =>
                {
                    float n = Noise(r);
                    lo += (n - lo) * 0.4f; hi += (lo - hi) * 0.09f;
                    float cloth = (lo - hi) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.3f)) * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 17f * t));
                    return cloth * 0.8f + Mathf.Sin(2f * Mathf.PI * 165f * t) * Mathf.Exp(-t * 48f) * 0.7f;
                }, 15);
            }
            return take;
        }
    }

    /// <summary>The handle of a locked door is pushed: it rattles in its frame and does not open.</summary>
    public static AudioClip LockedDoor
    {
        get
        {
            if (lockedDoor == null)
            {
                float[] at = { 0f, 0.07f, 0.24f, 0.30f, 0.37f, 0.52f };
                float lp = 0f;
                lockedDoor = Make("TLC_LockedDoor", 0.85f, (t, r) =>
                {
                    lp += (Noise(r) - lp) * 0.22f;
                    float s = 0f;
                    for (int i = 0; i < at.Length; i++)
                    {
                        if (t < at[i]) continue;
                        float k = t - at[i], g = i == 0 || i == 2 ? 1f : 0.62f;
                        s += g * (Mathf.Sin(2f * Mathf.PI * 118f * k) * Mathf.Exp(-k * 34f) + lp * 1.6f * Mathf.Exp(-k * 48f)
                            + 0.3f * Mathf.Sin(2f * Mathf.PI * 1240f * k) * Mathf.Exp(-k * 70f) + 0.2f * Mathf.Sin(2f * Mathf.PI * 2710f * k) * Mathf.Exp(-k * 95f));
                    }
                    return s;
                }, 16);
            }
            return lockedDoor;
        }
    }

    private static AudioClip Make(string name, float seconds, System.Func<float, System.Random, float> f, int seed)
    {
        int n = Mathf.CeilToInt(seconds * Rate);
        float[] d = new float[n];
        System.Random r = new System.Random(seed);
        float peak = 0.0001f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float fade = Mathf.Clamp01((seconds - t) / 0.02f);
            d[i] = f(t, r) * fade;
            peak = Mathf.Max(peak, Mathf.Abs(d[i]));
        }
        for (int i = 0; i < n; i++) d[i] = d[i] / peak * 0.9f;
        AudioClip c = AudioClip.Create(name, n, 1, Rate, false);
        c.SetData(d, 0);
        return c;
    }

    private static float Noise(System.Random r) => (float)r.NextDouble() * 2f - 1f;

    /// <summary>Four heavy boot steps: a low thump, then a dry scuff.</summary>
    public static AudioClip[] HeavySteps
    {
        get
        {
            if (steps != null && steps[0] != null) return steps;
            steps = new AudioClip[4];
            for (int i = 0; i < steps.Length; i++)
            {
                float f0 = 58f + i * 5f, scuff = 0.07f + i * 0.012f, lp = 0f;
                steps[i] = Make("TLC_ClownStep" + i, 0.34f, (t, r) =>
                {
                    lp += (Noise(r) - lp) * 0.22f;
                    float body = Mathf.Sin(2f * Mathf.PI * (f0 * t + 1.6f * (1f - Mathf.Exp(-t * 40f)))) * Mathf.Exp(-t * 17f);
                    float click = lp * Mathf.Exp(-t * 70f) * 1.1f;
                    float tail = t > scuff ? lp * Mathf.Exp(-(t - scuff) * 26f) * 0.35f : 0f;
                    return body + click + tail;
                }, 11 + i);
            }
            return steps;
        }
    }

    /// <summary>One heart beat (lub-dub).</summary>
    public static AudioClip Heart
    {
        get
        {
            if (heart == null) heart = Make("TLC_HeartBeat", 0.42f, (t, r) =>
            {
                float a = Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t * 24f) * Mathf.Clamp01(t * 200f);
                float u = t - 0.17f;
                float b = u > 0f ? Mathf.Sin(2f * Mathf.PI * 64f * u) * Mathf.Exp(-u * 30f) * 0.7f * Mathf.Clamp01(u * 200f) : 0f;
                return a + b;
            }, 1);
            return heart;
        }
    }

    /// <summary>A body hitting the floor.</summary>
    private static AudioClip neck, bones;
    /// <summary>A neck that turns further than it should: a few dry cracks.</summary>
    public static AudioClip Neck => neck != null ? neck : neck = Cracks("Neck", 1.5f, new[] { 0.05f, 0.28f, 0.41f, 0.66f, 0.74f, 1.02f, 1.16f }, 900f, 0.010f, 5);
    /// <summary>A skeleton falls on tiles.</summary>
    public static AudioClip Bones => bones != null ? bones : bones = Cracks("Bones", 1.6f, new[] { 0f, 0.05f, 0.08f, 0.15f, 0.21f, 0.24f, 0.33f, 0.41f, 0.5f, 0.56f, 0.71f, 0.8f, 0.98f, 1.2f }, 1700f, 0.028f, 9);

    private static AudioClip Cracks(string name, float seconds, float[] at, float tone, float ring, int seed)
    {
        const int hz = 44100; float[] d = new float[(int)(hz * seconds)]; System.Random r = new System.Random(seed);
        for (int k = 0; k < at.Length; k++)
        {
            float f = tone * (0.7f + 0.8f * (float)r.NextDouble()), loud = 0.45f + 0.5f * (float)r.NextDouble() * (1f - 0.4f * k / at.Length); int from = (int)(at[k] * hz);
            for (int i = 0; i < hz * 0.16f && from + i < d.Length; i++)
            {
                float t = i / (float)hz, n = (float)r.NextDouble() * 2f - 1f;
                d[from + i] += loud * (n * Mathf.Exp(-t / 0.0022f) * 0.9f + (Mathf.Sin(t * f * 6.2832f) + 0.6f * Mathf.Sin(t * f * 2.76f * 6.2832f)) * 0.42f * Mathf.Exp(-t / ring) + n * 0.12f * Mathf.Exp(-t / (ring * 1.4f)));
            }
        }
        for (int i = 0; i < d.Length; i++) d[i] = d[i] / (1f + Mathf.Abs(d[i])) * 1.25f;
        AudioClip c = AudioClip.Create(name, d.Length, 1, hz, false); c.SetData(d, 0); return c;
    }

    public static AudioClip Thud
    {
        get
        {
            if (thud == null)
            {
                float lp = 0f;
                thud = Make("TLC_BodyThud", 0.6f, (t, r) =>
                {
                    lp += (Noise(r) - lp) * 0.12f;
                    return Mathf.Sin(2f * Mathf.PI * (44f * t + 1.8f * (1f - Mathf.Exp(-t * 30f)))) * Mathf.Exp(-t * 9f)
                           + lp * 2.4f * Mathf.Exp(-t * 28f);
                }, 2);
            }
            return thud;
        }
    }

    /// <summary>A burst of electricity (about a second and a half).</summary>
    public static AudioClip Zap
    {
        get
        {
            if (zap == null)
            {
                float gate = 1f; int hold = 0;
                zap = Make("TLC_Zap", 1.5f, (t, r) =>
                {
                    if (hold-- <= 0) { hold = r.Next(120, 1500); gate = r.NextDouble() < 0.72 ? 0.5f + (float)r.NextDouble() * 0.5f : 0.06f; }
                    float buzz = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 100f * t)) * 0.45f + Mathf.Sin(2f * Mathf.PI * 1900f * t) * 0.12f;
                    return (buzz + Noise(r) * 0.75f) * gate * Mathf.Exp(-t * 1.1f);
                }, 3);
            }
            return zap;
        }
    }

    /// <summary>A sharp breath in (when the player runs out of air, or lets it go).</summary>
    public static AudioClip Gasp
    {
        get
        {
            if (gasp == null)
            {
                float lo = 0f, hi = 0f;
                gasp = Make("TLC_Gasp", 0.75f, (t, r) =>
                {
                    float n = Noise(r);
                    lo += (n - lo) * 0.32f;          // soften
                    hi += (lo - hi) * 0.07f;         // and take the rumble out
                    float env = Mathf.Clamp01(t / 0.22f) * Mathf.Clamp01((0.75f - t) / 0.4f);
                    return (lo - hi) * env * (0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 23f * t));
                }, 4);
            }
            return gasp;
        }
    }
}
