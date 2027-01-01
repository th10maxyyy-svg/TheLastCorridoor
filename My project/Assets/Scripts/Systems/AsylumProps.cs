using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// THE THINGS OF THE ASYLUM MOVE:
///   curtains     hang in the draught, a gust of the storm presses them into the room (shader TLC/Cloth, one global number)
///   lamps        chandeliers and surgery lamps swing on their rods - more when it thunders
///   wheelchairs  turn towards him while he looks away; now and then one rolls a little by itself
///   televisions  switch themselves on, snow, and for a blink somebody looks out of them
///   taps         start to run in empty washrooms and stop when he comes close
///   cans         lie around, roll when they are kicked - and the clown can hear that (KickProp)
///   the window   in some flashes of lightning somebody stands outside
/// Works together with AsylumLife (created by it). The objects themselves are prepared once in the scene by
/// "Tools/Last Corridor/Life: prepare the things that move".
/// </summary>
public class AsylumProps : MonoBehaviour
{
    public static AsylumProps Instance { get; private set; }
    public string Report => "swings " + swings.Count + " chairs " + chairs.Count + " turned " + turned + " rolled " + rolled + " tvs " + tvs.Count + " on " + tvCount + " taps " + tapCount + " cans " + cans.Length + " kicked " + kicks + " at window " + shadowCount;

    private AsylumLife life;
    private int turned, rolled, tvCount, tapCount, kicks, shadowCount;
    private static readonly int WindId = Shader.PropertyToID("_TlcWind"), PowerId = Shader.PropertyToID("_Power"), ShowId = Shader.PropertyToID("_Show"), OnId = Shader.PropertyToID("_On");

    private class Swing { public Transform t; public Vector3 pin, home, a, v; public Quaternion rest; public float hard; }
    private class Chair { public Transform t; public Vector3 home; public Quaternion rest; public float unseen, next; public bool busy; }
    private class Tv { public MeshRenderer screen; public Material m; public Light glow; public AudioSource snd; public Vector3 at; public float next, power; public bool on; }

    private readonly List<Swing> swings = new List<Swing>();
    private readonly List<Chair> chairs = new List<Chair>();
    private readonly List<Tv> tvs = new List<Tv>();
    private readonly List<Renderer> glass = new List<Renderer>();
    private KickProp[] cans = new KickProp[0];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; }

    public static AsylumProps Create(AsylumLife life)
    {
        AsylumProps p = life.gameObject.AddComponent<AsylumProps>();
        p.life = life;
        Instance = p;
        AsylumMotion.Create(life);
        return p;
    }

    void OnDestroy() { if (Instance == this) Instance = null; Shader.SetGlobalFloat(WindId, 0f); foreach (Tv t in tvs) if (t.m != null) Destroy(t.m); if (pane != null) Destroy(pane.sharedMaterial); }

    /// <summary>Called by AsylumLife for every mesh of the building.</summary>
    public void Learn(MeshRenderer m)
    {
        string n = m.name;
        if (n.StartsWith("Chandelier") || n.StartsWith("SurgeryLamp"))
        {
            if (m.isPartOfStaticBatch) return;
            Bounds b = m.bounds;
            Transform t = m.transform;
            swings.Add(new Swing { t = t, home = t.position, rest = t.rotation, pin = new Vector3(t.position.x, b.max.y, t.position.z), hard = n[0] == 'C' ? 1f : 0.6f });
        }
        else if (n.StartsWith("WheelChair") && !m.isPartOfStaticBatch)
            chairs.Add(new Chair { t = m.transform, home = m.transform.position, rest = m.transform.rotation, next = Time.time + Random.Range(10f, 30f) });
        else if (n.StartsWith("TV_Retro")) AddTv(m, new Vector2(-0.090f, -0.188f), new Vector2(0.556f, 0.391f), -0.268f);
        else if (n.StartsWith("Television") && m.GetComponentInParent<CreepyTV>() == null) AddTv(m, new Vector2(0f, -0.080f), new Vector2(0.333f, 0.329f), -0.211f);
        else if (n.StartsWith("Window") && !n.StartsWith("Window_")) glass.Add(m);
    }

    private static Mesh quad;
    private static Mesh Quad()
    {
        if (quad == null)
        {
            quad = new Mesh { name = "Picture", vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, triangles = new[] { 0, 3, 2, 0, 2, 1 } };
            quad.RecalculateBounds();
        }
        return quad;
    }

    private MeshRenderer Picture(string name, string material, Vector3 at, Vector3 lookAlong, Vector2 size)
    {
        GameObject g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(transform, false);
        g.transform.SetPositionAndRotation(at, Quaternion.LookRotation(lookAlong));
        g.transform.localScale = new Vector3(size.x, size.y, 1f);
        g.GetComponent<MeshFilter>().sharedMesh = Quad();
        MeshRenderer r = g.GetComponent<MeshRenderer>();
        Material m = Resources.Load<Material>(material);
        r.sharedMaterial = m != null ? new Material(m) : null;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.enabled = false;
        return r;
    }

    private void AddTv(MeshRenderer m, Vector2 off, Vector2 size, float front)
    {
        Transform t = m.transform;
        Vector3 f = t.forward, r = Vector3.Cross(Vector3.up, f);
        Vector3 at = m.bounds.center + r * off.x + Vector3.up * off.y + f * front;
        Tv tv = new Tv { at = at, next = Time.time + Random.Range(5f, 30f) };
        tv.screen = Picture("Television picture", "Life/TLC_Tv", at, f, size);
        tv.m = tv.screen.sharedMaterial;
        tv.glow = tv.screen.gameObject.AddComponent<Light>();
        tv.glow.type = LightType.Point; tv.glow.range = 4.5f; tv.glow.color = new Color(0.68f, 0.88f, 0.84f); tv.glow.shadows = LightShadows.None; tv.glow.enabled = false;
        tv.snd = tv.screen.gameObject.AddComponent<AudioSource>();
        tv.snd.playOnAwake = false; tv.snd.loop = true; tv.snd.spatialBlend = 1f; tv.snd.rolloffMode = AudioRolloffMode.Linear; tv.snd.minDistance = 0.8f; tv.snd.maxDistance = 13f; tv.snd.dopplerLevel = 0f; tv.snd.volume = 0f;
        tv.snd.clip = life.Clip("Static");
        tvs.Add(tv);
    }

    IEnumerator Start()
    {
        cans = FindObjectsByType<KickProp>();
        yield return new WaitForSeconds(4f);
        StartCoroutine(Taps());
    }

    // ------------------------------------------------------------------------------------------ every frame
    private float gust, gustTarget, nextGust, nextSlow;
    /// <summary>How strong the draught is now (0 - 1).</summary>
    public static float Wind => Instance != null ? Instance.gust : 0f;

    void Update()
    {
        if (!life.Ready) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // the draught: always a little, and gusts that come and go
        if (Time.time >= nextGust) { nextGust = Time.time + Random.Range(11f, 26f); gustTarget = Random.Range(0.35f, 0.8f); life.WindSwell = gustTarget; }
        gust = Mathf.MoveTowards(gust, gustTarget, dt * (gustTarget > gust ? 0.55f : 0.16f));
        if (gust >= gustTarget - 0.01f) gustTarget = 0f;
        Shader.SetGlobalFloat(WindId, Mathf.Clamp01(gust + 0.10f * Mathf.PerlinNoise(Time.time * 0.21f, 3f)));

        TickSwings(dt);
        TickTvs(dt);
        if (Time.time >= nextSlow) { nextSlow = Time.time + 0.1f; TickCans(); TickChairs(0.1f); }
    }

    /// <summary>Thunder, something heavy above: the lamps swing and the curtains fly.</summary>
    public void Knock(float force)
    {
        gustTarget = Mathf.Max(gustTarget, force);
        foreach (Swing s in swings) s.v += new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized * force * 9f;
    }

    private void TickSwings(float dt)
    {
        Vector3 e = life.EyePoint;
        foreach (Swing s in swings)
        {
            if ((s.home - e).sqrMagnitude > 700f) continue;
            float t = Time.time * 0.6f + s.home.x;
            Vector3 push = new Vector3(Mathf.PerlinNoise(t, 1.3f) - 0.5f, 0f, Mathf.PerlinNoise(2.7f, t) - 0.5f) * (2.2f + gust * 9f);
            s.v += (push - s.a * 7.5f - s.v * 0.32f) * Mathf.Min(dt, 0.05f);
            s.a += s.v * Mathf.Min(dt, 0.05f);
            Quaternion q = Quaternion.Euler(s.a.x * s.hard, 0f, s.a.z * s.hard);
            s.t.SetPositionAndRotation(s.pin + q * (s.home - s.pin), q * s.rest);
        }
    }

    // ------------------------------------------------------------------------------------------ cans
    private bool told;

    private void TickCans()
    {
        PlayerController pc = life.Player;
        EnemyAI he = life.Enemy;
        if (pc == null) return;
        Vector3 p = pc.transform.position - Vector3.up * 1f;
        bool heIs = he != null && he.isActiveAndEnabled;
        foreach (KickProp c in cans)
        {
            if (c == null || Time.time < c.Rest) continue;
            Vector3 d = c.transform.position - p;
            if (Mathf.Abs(d.y) < 0.6f && !pc.isHidden && new Vector2(d.x, d.z).sqrMagnitude < 0.16f && pc.GetCurrentSpeed() > 0.7f)
            {
                float v = Mathf.Min(5f, pc.GetCurrentSpeed()) * (pc.IsCrouching ? 0.35f : 1f);
                c.Kick(pc.transform.forward, v);
                kicks++;
                if (heIs && v > 1.2f)
                {
                    he.HearNoise(c.transform.position, v > 3.5f ? 14f : 9f);
                    if (!told) { told = true; InteractionRaycast.Notify(pc.GetComponent<PlayerStats>(), "That was loud. He can hear things like that.", 3f); }
                }
                continue;
            }
            if (!heIs) continue;
            d = c.transform.position - he.transform.position;
            if (Mathf.Abs(d.y) < 0.6f && new Vector2(d.x, d.z).sqrMagnitude < 0.20f) c.Kick(he.transform.forward, 3.4f);
        }
    }

    // ------------------------------------------------------------------------------------------ wheelchairs (their front is -z)
    private float nextRoll = -1f;

    private void TickChairs(float dt)
    {
        if (nextRoll < 0f) nextRoll = Time.time + Random.Range(30f, 60f);
        if (!life.Calm || life.Hunted || BigScares.Playing) return;
        Vector3 e = life.EyePoint;
        foreach (Chair c in chairs)
        {
            if (c.busy) continue;
            Vector3 to = e - c.t.position;
            if (Mathf.Abs(to.y) > 2.5f) continue;
            to.y = 0f;
            float d = to.magnitude;
            bool seen = life.Seen(c.t.position + Vector3.up * 0.6f);
            c.unseen = seen ? 0f : c.unseen + dt;
            Quaternion want = Quaternion.LookRotation(-to.normalized);
            if (!seen && c.unseen > 1.2f && d > 3f && d < 13f && Time.time >= c.next)
            {
                c.next = Time.time + Random.Range(35f, 70f);
                if (Quaternion.Angle(c.t.rotation, want) < 25f) continue;
                c.t.SetPositionAndRotation(c.home, want);          // behind his back it has turned to him
                turned++;
                life.Play(life.Clip("Wheel_Squeak_01"), c.t.position + Vector3.up * 0.4f, 0.5f, 16f, Random.Range(0.8f, 1f));
            }
            else if (seen && d > 3.6f && d < 8.5f && Time.time >= nextRoll && !Physics.CheckBox(c.t.position - c.t.forward * 0.95f + Vector3.up * 0.6f, new Vector3(0.36f, 0.4f, 0.42f), c.t.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                nextRoll = Time.time + Random.Range(150f, 260f);
                StartCoroutine(Roll(c));
            }
        }
    }

    private IEnumerator Roll(Chair c)
    {
        c.busy = true;
        rolled++;
        life.Play(life.Clip("Wheel_Squeak_01"), c.t.position + Vector3.up * 0.4f, 0.7f, 18f, 0.78f);
        Vector3 from = c.t.position, dir = -c.t.forward;
        float turn = Random.Range(-14f, 14f);
        Quaternion r0 = c.t.rotation;
        const float time = 3.6f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time, s = 1f - (1f - k) * (1f - k) * (1f - k);
            float start = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 6f));
            c.t.SetPositionAndRotation(from + dir * 0.72f * s * start, r0 * Quaternion.Euler(0f, turn * s, 0f));
            yield return null;
        }
        // back to its place when nobody looks (the clown's paths know it there)
        float unseen = 0f;
        while (unseen < 8f) { yield return new WaitForSeconds(0.5f); unseen = life.Seen(c.t.position + Vector3.up * 0.6f) || life.Seen(c.home + Vector3.up * 0.6f) ? 0f : unseen + 0.5f; }
        c.t.SetPositionAndRotation(c.home, c.t.rotation);
        c.busy = false;
    }

    // ------------------------------------------------------------------------------------------ televisions
    private void TickTvs(float dt)
    {
        Vector3 e = life.EyePoint;
        foreach (Tv t in tvs)
        {
            float d = Vector3.Distance(e, t.at);
            if (!t.on && Time.time >= t.next)
            {
                t.next = Time.time + 1f;
                if (d > 1.9f && d < 8f && Mathf.Abs(e.y - t.at.y) < 2.4f && life.Calm && !life.Hunted && !BigScares.Playing && Random.value < 0.4f) StartCoroutine(TvRun(t));
            }
            if (t.power > 0f || t.on)
            {
                t.power = Mathf.MoveTowards(t.power, t.on ? 1f : 0f, dt * (t.on ? 2.6f : 5f));
                bool lit = t.power > 0.02f;
                t.screen.enabled = lit; t.glow.enabled = lit;
                t.m.SetFloat(PowerId, t.power);
                t.glow.intensity = t.power * (1.15f + 0.55f * Mathf.PerlinNoise(Time.time * 17f, t.at.x));
                t.snd.volume = t.power * 0.34f;
                if (!lit && t.snd.isPlaying) t.snd.Stop();
            }
        }
    }

    public void TestTv(Vector3 at) { Tv b = null; foreach (Tv t in tvs) if (b == null || (t.at - at).sqrMagnitude < (b.at - at).sqrMagnitude) b = t; if (b != null && !b.on) StartCoroutine(TvRun(b)); }

    private IEnumerator TvRun(Tv t)
    {
        t.on = true; t.power = 0.02f; tvCount++;
        t.m.SetFloat(ShowId, 0f);
        t.snd.time = Random.Range(0f, 3f);
        t.snd.Play();
        float end = Time.time + Random.Range(9f, 17f), nextFace = Time.time + Random.Range(1.8f, 4f);
        while (Time.time < end && life.Player != null)
        {
            float d = Vector3.Distance(life.EyePoint, t.at);
            if (d < 1.55f && life.Seen(t.at - t.screen.transform.forward * 0.05f))
            {   // he bends down to it: the face is there
                t.m.SetFloat(ShowId, 1f);
                life.Play(TLCSound("TLC_Sting_02"), t.at, 0.75f, 12f, 1.05f);
                PlayerFeel.Shake(0.35f);
                yield return new WaitForSeconds(0.5f);
                break;
            }
            if (Time.time >= nextFace)
            {
                nextFace = Time.time + Random.Range(2.2f, 5f);
                int n = Random.Range(1, 4);
                for (int i = 0; i < n; i++)
                {
                    t.m.SetFloat(ShowId, Random.Range(0.75f, 1f));
                    yield return new WaitForSeconds(Random.Range(0.05f, 0.14f));
                    t.m.SetFloat(ShowId, 0f);
                    yield return new WaitForSeconds(Random.Range(0.04f, 0.10f));
                }
            }
            yield return null;
        }
        t.on = false;
        t.next = Time.time + Random.Range(80f, 150f);
        yield return new WaitForSeconds(0.4f);
        t.m.SetFloat(ShowId, 0f);
    }

    private readonly Dictionary<string, AudioClip> horror = new Dictionary<string, AudioClip>();
    private AudioClip TLCSound(string n) { if (!horror.TryGetValue(n, out AudioClip c)) horror[n] = c = Resources.Load<AudioClip>("HorrorAudio/" + n); return c; }

    // ------------------------------------------------------------------------------------------ taps that run by themselves
    private IEnumerator Taps()
    {
        AudioSource s = new GameObject("Running tap").AddComponent<AudioSource>();
        s.transform.SetParent(transform, false);
        s.playOnAwake = false; s.loop = true; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 0.8f; s.maxDistance = 14f; s.clip = life.Clip("Tap"); s.volume = 0f; s.dopplerLevel = 0f;
        float next = Time.time + Random.Range(5f, 20f);
        while (true)
        {
            yield return new WaitForSeconds(0.5f);
            if (Time.time < next || !life.Calm || life.Hunted) continue;
            if (!life.TapNear(2.6f, 8f, out Vector3 mouth, out float ground)) continue;
            tapCount++;
            s.transform.position = mouth; s.volume = 0f; s.pitch = Random.Range(0.9f, 1.1f); s.Play();
            float end = Time.time + Random.Range(10f, 18f);
            bool run = true;
            while (run || s.volume > 0.01f)
            {
                if (run && (Time.time > end || Vector3.Distance(life.EyePoint, mouth) < 1.7f || life.Player == null)) run = false;
                s.volume = Mathf.MoveTowards(s.volume, run ? 0.5f : 0f, Time.deltaTime * (run ? 1.2f : 3f));
                if (run) life.Stream(mouth, ground);
                yield return null;
            }
            s.Stop();
            next = Time.time + Random.Range(45f, 100f);
        }
    }

    // ------------------------------------------------------------------------------------------ the window in the lightning
    private MeshRenderer pane;
    private float nextShadow = -1f;

    /// <summary>The window nearest to 'near' shines while the lightning lasts. 'somebody': he stands behind it.</summary>
    public Pane Window(Vector3 near)
    {
        Renderer best = null;
        foreach (Renderer r in glass) if (r != null && (best == null || (r.bounds.center - near).sqrMagnitude < (best.bounds.center - near).sqrMagnitude)) best = r;
        if (best == null || (best.bounds.center - near).sqrMagnitude > 0.5f) return default;
        bool hall = best.name.StartsWith("WindowHall");
        if (pane == null) { pane = Picture("Light of the storm", "Life/TLC_Window_Shadow", Vector3.zero, Vector3.forward, Vector2.one); if (pane.sharedMaterial == null) return default; }
        Vector3 outward = best.transform.forward;
        pane.transform.SetPositionAndRotation(best.bounds.center + outward * (hall ? -0.010f : 0.014f), Quaternion.LookRotation(outward));
        pane.transform.localScale = hall ? new Vector3(1.42f, 1.42f, 1f) : new Vector3(1.04f, 1.66f, 1f);

        // somebody? only if he looks at the window, not too often, never when the clown is really here
        if (nextShadow < 0f) nextShadow = 60f;
        bool who = shadowCount < 4 && Time.timeSinceLevelLoad > nextShadow && !life.Hunted && !BigScares.Playing && life.Seen(best.bounds.center - outward * 0.25f) &&
                   (life.EyePoint - best.bounds.center).sqrMagnitude < 64f && (life.Enemy == null || !life.Enemy.isActiveAndEnabled || (life.Enemy.transform.position - life.EyePoint).sqrMagnitude > 100f);
        if (who || ForceShadow) { nextShadow = Time.timeSinceLevelLoad + Random.Range(200f, 330f); shadowCount++; ForceShadow = false; who = true; }
        return new Pane { r = pane, somebody = who };
    }
    /// <summary>For tests: the next lightning shows him.</summary>
    public static bool ForceShadow;

    public struct Pane
    {
        public MeshRenderer r; public bool somebody;
        private static readonly int FigureId = Shader.PropertyToID("_Figure");
        /// <summary>light 0..1; figure: he is there in this beat.</summary>
        public void Set(float light, bool figure)
        {
            if (r == null) return;
            r.enabled = light > 0.02f;
            r.sharedMaterial.SetFloat(OnId, light);
            r.sharedMaterial.SetFloat(FigureId, figure ? 1f : 0f);
        }
    }

    public void Sting() { life.Play(TLCSound("TLC_Sting_03"), life.EyePoint + Vector3.up * 0.2f, 0.5f, 30f, 0.9f); PlayerFeel.Shake(0.3f); }
}
