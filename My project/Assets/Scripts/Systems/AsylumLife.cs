using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// THE ASYLUM IS ALIVE: everything that breathes, drips, buzzes and crawls around the player.
///   air      dust in the beam of the headlamp, breath in cold rooms, low mist in the basement
///   rooms    every floor has its own tone; rain on the nearest window, humming fridges, roaring boilers, flies on the dead
///   water    taps and wet ceilings drip, each drop with its splash and its sound
///   storm    lightning through the windows, thunder follows
///   far away steps on the floor above, doors, pipes, chains, something scratching in the wall
///   vermin   rats along the walls (AsylumRat), cockroaches that flee from the light, moths at the lamps
///
/// Only cosmetic: the clown hears nothing of it and no puzzle is touched. Everything is pooled and exists only near the player,
/// weak PCs get fewer pieces (GraphicsQuality). Created automatically by GameUI in the game level.
/// </summary>
public class AsylumLife : MonoBehaviour
{
    public static AsylumLife Instance { get; private set; }
    /// <summary>For tests: what is going on right now.</summary>
    public string Report => "floor " + floor + " room " + (room != null ? room.name : "-") + " bed " + (bed != null && bed.clip != null ? bed.clip.name + " " + bed.volume.ToString("F2") : "-") +
                            " drips " + drips.Count + " bodies " + bodies.Count + " far sounds " + farCount + " flashes " + flashCount + " rats " + ratCount + " roach runs " + roachCount;

    private class Room { public string name; public int floor; public Bounds box; public float size; }
    private class Loop { public Vector3 at; public AudioClip clip; public float volume, pitch, range; }

    private PlayerController player;
    private HeadlampController torch;
    private EnemyAI enemy;
    private Camera cam;

    private readonly List<Room> rooms = new List<Room>();
    private readonly List<Vector3> windows = new List<Vector3>(), taps = new List<Vector3>(), pipes = new List<Vector3>(), bodies = new List<Vector3>();
    private readonly List<Loop> loops = new List<Loop>();
    private readonly List<Light> lamps = new List<Light>();
    private Room room;
    private int floor = 1;
    private float nextSlow;
    private int farCount, flashCount, ratCount, roachCount;
    private bool weak;

    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private static readonly int TorchPos = Shader.PropertyToID("_TlcTorchPos"), TorchDir = Shader.PropertyToID("_TlcTorchDir"),
                                LampPos = Shader.PropertyToID("_TlcLampPos"), LampCol = Shader.PropertyToID("_TlcLampCol");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    public AudioClip Clip(string n)
    {
        if (!clips.TryGetValue(n, out AudioClip c)) clips[n] = c = Resources.Load<AudioClip>("Life/TLC_Life_" + n);
        return c;
    }
    private AudioClip Any(string n, int count) => Clip(n + "_0" + Random.Range(1, count + 1));

    // ------------------------------------------------------------------------------------------ start: learn the building once
    IEnumerator Start()
    {
        weak = GraphicsQuality.Active == GraphicsQuality.Level.Low;
        yield return null;
        yield return null;
        props = AsylumProps.Create(this);
        GameObject house = GameObject.Find("Asylum Variant");
        if (house != null)
        {
            foreach (Transform f in house.transform)
            {
                int n = f.name.StartsWith("1st") ? 1 : f.name.StartsWith("2nd") ? 2 : f.name.StartsWith("Base") ? 0 : -1;
                if (n < 0) continue;
                foreach (Transform r in f)
                {
                    Room q = new Room { name = r.name, floor = n };
                    bool any = false;
                    foreach (MeshRenderer m in r.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (!any) { q.box = m.bounds; any = true; } else q.box.Encapsulate(m.bounds);
                        Learn(m, n);
                        props.Learn(m);
                    }
                    if (!any) continue;
                    q.size = q.box.size.x * q.box.size.z;
                    rooms.Add(q);
                }
                yield return null;
            }
        }
        foreach (Transform t in FindObjectsByType<Transform>())
            if (t.name.StartsWith("Corpse_") || t.name.StartsWith("DeadBodyCovered"))
            {
                bodies.Add(t.position);
                loops.Add(new Loop { at = t.position + Vector3.up * 0.3f, clip = Clip("Flies"), volume = 0.34f, pitch = Random.Range(0.94f, 1.06f), range = 6.5f });
            }
        BuildAir();
        BuildSound();
        StartCoroutine(FarSounds());
        StartCoroutine(Storm());
        StartCoroutine(Vermin());
        StartCoroutine(Steam());
        Ready = true;
    }

    private void Learn(MeshRenderer m, int f)
    {
        string n = m.name;
        Bounds b = m.bounds;
        if (n.StartsWith("Tap")) taps.Add(b.center);
        else if (n.StartsWith("Window") && !n.StartsWith("Window_") && f > 0) windows.Add(b.center);
        else if (n.StartsWith("Pipe") && f == 0) pipes.Add(b.center);
        else if (n.StartsWith("Fridge") && !n.Contains("oor")) loops.Add(new Loop { at = b.center, clip = Clip("Fridge"), volume = 0.42f, pitch = Random.Range(0.9f, 1.05f), range = 9f });
        else if (n.StartsWith("BigBoiler")) loops.Add(new Loop { at = b.center, clip = Clip("Boiler"), volume = 0.6f, pitch = Random.Range(0.92f, 1.03f), range = 14f });
        else if (n.StartsWith("MorgueBox (") && f == 0 && loops.FindIndex(l => (l.at - b.center).sqrMagnitude < 30f) < 0)
            loops.Add(new Loop { at = b.center, clip = Clip("Fridge"), volume = 0.4f, pitch = 0.78f, range = 12f });
    }

    // ------------------------------------------------------------------------------------------ helpers
    public PlayerController Player => player;
    public EnemyAI Enemy => enemy;
    public bool Ready { get; private set; }
    public Vector3 EyePoint => player != null ? Eye : Vector3.zero;
    /// <summary>A gust of wind: the room tone swells with the curtains.</summary>
    public float WindSwell { get; set; }
    private AsylumProps props;

    public bool Calm => player != null && player.enabled && !player.isDead && !player.isCinematicPlaying && Time.timeScale > 0f && !GameUI.IsSummaryOpen;
    public bool Hunted => enemy != null && enemy.isActiveAndEnabled && (enemy.State == EnemyAI.AIState.Chase || enemy.State == EnemyAI.AIState.Torment);
    private Vector3 Eye => cam != null ? cam.transform.position : player.transform.position + Vector3.up * 1.6f;

    private static bool Blocked(Vector3 a, Vector3 b) => Physics.Linecast(a, b, ~0, QueryTriggerInteraction.Ignore);

    private bool InView(Vector3 p, float margin = 0.05f)
    {
        if (cam == null) return true;
        Vector3 v = cam.WorldToViewportPoint(p);
        return v.z > 0f && v.x > -margin && v.x < 1f + margin && v.y > -margin && v.y < 1f + margin;
    }
    /// <summary>The player really sees this point: inside the picture and nothing in front of it.</summary>
    public bool Seen(Vector3 p) => InView(p) && !Blocked(Eye, p);

    private int nearestCount;
    private readonly Vector3[] nearest = new Vector3[4];
    private void Nearest(List<Vector3> from, float range)
    {
        nearestCount = 0;
        Vector3 e = Eye;
        float r2 = range * range;
        foreach (Vector3 p in from)
        {
            float d = (p - e).sqrMagnitude;
            if (d > r2 || Mathf.Abs(p.y - e.y) > 2.7f) continue;
            int i = Mathf.Min(nearestCount, nearest.Length - 1);
            if (nearestCount == nearest.Length && (nearest[i] - e).sqrMagnitude <= d) continue;
            while (i > 0 && (nearest[i - 1] - e).sqrMagnitude > d) { nearest[i] = nearest[i - 1]; i--; }
            nearest[i] = p;
            if (nearestCount < nearest.Length) nearestCount++;
        }
    }

    // ------------------------------------------------------------------------------------------ every frame
    void Update()
    {
        if (Time.unscaledTime >= nextSlow) { nextSlow = Time.unscaledTime + 0.35f; Slow(); }
        if (player == null || cam == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        TickSound(dt);
        TickWater();
        TickBreath();
        TickBugs(dt);
    }

    void LateUpdate()
    {
        if (cam == null || dust == null) return;
        dust.transform.position = cam.transform.position;
        Light l = torch != null ? torch.Lamp : null;
        bool on = l != null && l.isActiveAndEnabled && l.intensity > 0.01f;
        if (on)
        {
            Shader.SetGlobalVector(TorchPos, V4(l.transform.position, 1f));
            Shader.SetGlobalVector(TorchDir, V4(l.transform.forward, Mathf.Cos(l.spotAngle * 0.5f * Mathf.Deg2Rad)));
        }
        else Shader.SetGlobalVector(TorchPos, Vector4.zero);
        for (int i = 0; i < 4; i++)
        {
            Light q = near[i];
            bool lit = q != null && q.isActiveAndEnabled;
            lampPos[i] = lit ? V4(q.transform.position, q.range) : new Vector4(0f, -999f, 0f, 0.1f);
            // a lamp behind a wall does not light the air on this side
            float goal = 0f;
            if (lit)
            {
                if (!lampSeen.TryGetValue(q, out float had)) had = 0f;
                goal = Mathf.MoveTowards(had, lampFree[i] ? 1f : 0f, Time.deltaTime * 2f);
                lampSeen[q] = goal;
            }
            lampCol[i] = lit ? (Vector4)(q.color * (Mathf.Min(1f, q.intensity * 0.35f) * goal)) : Vector4.zero;
        }
        Shader.SetGlobalVectorArray(LampPos, lampPos);
        Shader.SetGlobalVectorArray(LampCol, lampCol);
    }

    private static Vector4 V4(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);
    private readonly Vector4[] lampPos = new Vector4[4], lampCol = new Vector4[4];
    private readonly Light[] near = new Light[4];
    private readonly bool[] lampFree = new bool[4];
    private readonly Dictionary<Light, float> lampSeen = new Dictionary<Light, float>();

    /// <summary>Is there air between his eyes and this lamp? (the shade and the glass of the lamp itself do not count)</summary>
    private bool FreeTo(Light l)
    {
        Vector3 e = Eye, to = l.transform.position - e;
        float d = to.magnitude;
        return d < 0.6f || !Physics.Raycast(e, to / d, d - 0.45f, 1, QueryTriggerInteraction.Ignore);
    }
    private float nextLamps;

    private void Slow()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (torch == null) torch = FindAnyObjectByType<HeadlampController>();
        if (enemy == null) enemy = FindAnyObjectByType<EnemyAI>();
        if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
        if (player == null || cam == null) return;
        if (Time.unscaledTime >= nextLamps)
        {
            nextLamps = Time.unscaledTime + 12f;
            lamps.Clear(); if (lampSeen.Count > 200) lampSeen.Clear();
            foreach (Light l in FindObjectsByType<Light>())
                if ((l.type == LightType.Point || l.type == LightType.Spot) && l.GetComponentInParent<PlayerController>() == null && l != flash) lamps.Add(l);
        }
        Vector3 e = cam.transform.position;
        // the four lamps whose light is strongest here (a lamp enters the list while it still gives no light: nothing jumps)
        for (int i = 0; i < 4; i++) near[i] = null;
        foreach (Light l in lamps)
        {
            if (l == null || !l.isActiveAndEnabled) continue;
            float s = Vector3.Distance(l.transform.position, e) - l.range;
            if (s > 4f) continue;
            for (int i = 0; i < 4; i++)
                if (near[i] == null || Vector3.Distance(near[i].transform.position, e) - near[i].range > s)
                {
                    for (int k = 3; k > i; k--) near[k] = near[k - 1];
                    near[i] = l;
                    break;
                }
        }
        for (int i = 0; i < 4; i++) lampFree[i] = near[i] != null && FreeTo(near[i]);
        // where is he?
        Vector3 at = player.transform.position + Vector3.up;
        floor = at.y < -0.6f ? 0 : at.y < 3.7f ? 1 : 2;
        Room best = null;
        foreach (Room r in rooms)
            if (r.floor == floor && r.box.Contains(at) && (best == null || r.size < best.size)) best = r;
        room = best;
        ChooseDrips();
        ChooseLoops();
        ChooseBugs();
    }

    private bool Cold => floor == 0 || room != null && (room.name.StartsWith("Kitchen") || room.name.StartsWith("Stock"));
    private bool Wet => floor == 0 || room != null && (room.name.StartsWith("Toilet") || room.name.StartsWith("Bath") || room.name.StartsWith("Kitchen"));

    // ------------------------------------------------------------------------------------------ the air
    private MeshRenderer dust;
    private ParticleSystem vapour, drops, bugs, roach;
    private float nextBreath, nextMist;

    private void BuildAir()
    {
        Material md = Resources.Load<Material>("Life/TLC_Air_Dust");
        if (md != null)
        {
            int n = weak ? 260 : 620;
            Vector3[] v = new Vector3[n * 4]; Vector2[] uv = new Vector2[n * 4]; List<Vector4> r = new List<Vector4>(n * 4); int[] t = new int[n * 6];
            System.Random rng = new System.Random(5);
            for (int i = 0; i < n; i++)
            {
                Vector3 s = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble());
                Vector4 q = new Vector4((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble());
                for (int k = 0; k < 4; k++) { v[i * 4 + k] = s; uv[i * 4 + k] = new Vector2(k == 1 || k == 2 ? 1 : 0, k >= 2 ? 1 : 0); r.Add(q); }
                int o = i * 6, b = i * 4;
                t[o] = b; t[o + 1] = b + 1; t[o + 2] = b + 2; t[o + 3] = b; t[o + 4] = b + 2; t[o + 5] = b + 3;
            }
            Mesh m = new Mesh { name = "Dust", vertices = v, uv = uv, triangles = t };
            m.SetUVs(1, r);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 12f);
            GameObject g = new GameObject("Dust in the air", typeof(MeshFilter), typeof(MeshRenderer));
            g.transform.SetParent(transform, false);
            g.GetComponent<MeshFilter>().sharedMesh = m;
            dust = g.GetComponent<MeshRenderer>();
            dust.sharedMaterial = md;
            dust.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dust.receiveShadows = false;
        }
        vapour = Particles("Vapour", "Life/TLC_Air_Vapour", 90, 0f, ParticleSystemRenderMode.Billboard);
        ParticleSystem.SizeOverLifetimeModule so = vapour.sizeOverLifetime; so.enabled = true;
        so.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1f));
        ParticleSystem.ColorOverLifetimeModule co = vapour.colorOverLifetime; co.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.22f), new GradientAlphaKey(0.7f, 0.55f), new GradientAlphaKey(0f, 1f) });
        co.color = gr;
        ParticleSystem.LimitVelocityOverLifetimeModule li = vapour.limitVelocityOverLifetime; li.enabled = true; li.drag = 1.6f; li.limit = 6f;
        ParticleSystem.RotationOverLifetimeModule ro = vapour.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

        drops = Particles("Drops", "Life/TLC_Air_Drop", 60, 1f, ParticleSystemRenderMode.Stretch);
        ParticleSystemRenderer dr = drops.GetComponent<ParticleSystemRenderer>(); dr.velocityScale = 0.018f; dr.lengthScale = 1.4f;
        bugs = Particles("Flies and moths", "Life/TLC_Air_Fly", 40, 0f, ParticleSystemRenderMode.Billboard);
        roach = Particles("Cockroaches", "Life/TLC_Air_Roach", 16, 0f, ParticleSystemRenderMode.HorizontalBillboard);
    }

    private ParticleSystem Particles(string n, string mat, int max, float gravity, ParticleSystemRenderMode mode)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(transform, false);
        ParticleSystem p = g.AddComponent<ParticleSystem>();
        p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule m = p.main;
        m.loop = false; m.playOnAwake = false; m.maxParticles = max; m.gravityModifier = gravity; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startSpeed = 0f;
        ParticleSystem.EmissionModule e = p.emission; e.enabled = false;
        ParticleSystem.ShapeModule s = p.shape; s.enabled = false;
        ParticleSystemRenderer r = p.GetComponent<ParticleSystemRenderer>();
        r.renderMode = mode; r.sharedMaterial = Resources.Load<Material>(mat); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        r.minParticleSize = 0f; r.maxParticleSize = 3f;
        return p;
    }

    private void Puff(Vector3 at, Vector3 vel, float size, float life, float alpha)
    {
        ParticleSystem.EmitParams e = new ParticleSystem.EmitParams { position = at, velocity = vel, startSize = size, startLifetime = life, startColor = new Color(0.90f, 0.92f, 0.94f, alpha), rotation = Random.Range(0f, 360f) };
        vapour.Emit(e, 1);
    }

    /// <summary>Cold rooms: he sees his own breath - faster after running. In the basement mist creeps over the floor.</summary>
    private void TickBreath()
    {
        if (vapour == null || !Calm || player.isHidden && !Cold) return;
        if (Cold && Time.time >= nextBreath)
        {
            float run = Mathf.Clamp01(player.GetCurrentSpeed() / 5f);
            nextBreath = Time.time + Mathf.Lerp(3.6f, 1.5f, Hunted ? 1f : run) * Random.Range(0.9f, 1.15f);
            StartCoroutine(Breathe(floor == 0 ? 1f : 0.65f));
        }
        if (floor == 0 && !weak && Time.time >= nextMist)
        {
            nextMist = Time.time + 0.55f;
            Vector2 c = Random.insideUnitCircle * 6.5f;
            Vector3 p = player.transform.position + cam.transform.forward * 2.5f + new Vector3(c.x, 0.6f, c.y);
            if (NavMesh.SamplePosition(p, out NavMeshHit h, 1.6f, NavMesh.AllAreas))
                Puff(h.position + Vector3.up * Random.Range(0.30f, 0.55f), new Vector3(Random.Range(-0.16f, 0.16f), 0.01f, Random.Range(-0.16f, 0.16f)), Random.Range(1.3f, 2.2f), Random.Range(7f, 10f), 0.24f);
        }
    }

    private IEnumerator Breathe(float k)
    {
        for (int i = 0; i < 8; i++)
        {
            if (cam == null) yield break;
            Transform t = cam.transform;
            Puff(t.position + t.forward * 0.30f - t.up * 0.13f, t.forward * Random.Range(0.55f, 0.8f) - t.up * 0.05f + player.transform.forward * player.GetCurrentSpeed() * 0.8f, Random.Range(0.20f, 0.42f), Random.Range(1.1f, 1.8f), 0.12f * k);
            yield return new WaitForSeconds(0.07f);
        }
    }

    // ------------------------------------------------------------------------------------------ water
    private class Drip { public Vector3 from; public float ground, wait; public bool tap; }
    private readonly List<Drip> drips = new List<Drip>();
    private float nextCeiling;

    private void ChooseDrips()
    {
        if (!Wet) { drips.RemoveAll(d => (d.from - Eye).sqrMagnitude > 100f); if (drips.Count == 0) return; }
        drips.RemoveAll(d => (d.from - Eye).sqrMagnitude > 121f);
        Nearest(taps, 9f);
        for (int i = 0; i < Mathf.Min(2, nearestCount); i++)
        {
            Vector3 p = nearest[i];
            if (drips.Exists(d => (d.from - p).sqrMagnitude < 0.2f)) continue;
            Vector3 mouth = p + Vector3.down * 0.06f;
            // not every tap leaks - but the same ones always do
            if (((Mathf.RoundToInt(p.x * 10f) * 73 ^ Mathf.RoundToInt(p.z * 10f) * 151) & 3) == 0) continue;
            float g = Physics.Raycast(mouth + Vector3.down * 0.05f, Vector3.down, out RaycastHit h, 2f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : p.y - 0.25f;
            drips.Add(new Drip { from = mouth, ground = g, wait = Time.time + Random.Range(0.4f, 2f), tap = true });
        }
        if (floor == 0 && Time.time >= nextCeiling && drips.Count < 5)
        {
            nextCeiling = Time.time + 1.3f;
            Vector2 c = Random.insideUnitCircle.normalized * Random.Range(2.5f, 8f);
            if (NavMesh.SamplePosition(player.transform.position + new Vector3(c.x, 0.4f, c.y), out NavMeshHit n, 1.2f, NavMesh.AllAreas) &&
                Physics.Raycast(n.position + Vector3.up * 0.4f, Vector3.up, out RaycastHit up, 6f, ~0, QueryTriggerInteraction.Ignore) && up.distance > 1.2f)
                drips.Add(new Drip { from = up.point + Vector3.down * 0.02f, ground = n.position.y + 0.02f, wait = Time.time + Random.Range(0.5f, 3f) });
        }
    }

    private void TickWater()
    {
        if (drops == null) return;
        for (int i = 0; i < drips.Count; i++)
        {
            Drip d = drips[i];
            if (Time.time < d.wait) continue;
            d.wait = Time.time + (d.tap ? Random.Range(1.1f, 2.6f) : Random.Range(2.2f, 5.5f));
            float h = Mathf.Max(0.05f, d.from.y - d.ground), fall = Mathf.Sqrt(2f * h / 9.81f);
            drops.Emit(new ParticleSystem.EmitParams { position = d.from, velocity = Vector3.down * 0.05f, startSize = 0.011f, startLifetime = fall, startColor = new Color(0.85f, 0.93f, 1f, 0.95f) }, 1);
            StartCoroutine(Splash(new Vector3(d.from.x, d.ground, d.from.z), fall, d.tap));
        }
    }

    private IEnumerator Splash(Vector3 at, float wait, bool tap)
    {
        yield return new WaitForSeconds(wait);
        if (player == null) yield break;
        for (int i = 0; i < 6; i++)
        {
            Vector2 c = Random.insideUnitCircle * 0.55f;
            drops.Emit(new ParticleSystem.EmitParams { position = at + Vector3.up * 0.01f, velocity = new Vector3(c.x, Random.Range(0.5f, 1.15f), c.y), startSize = Random.Range(0.003f, 0.006f), startLifetime = Random.Range(0.12f, 0.22f), startColor = new Color(0.85f, 0.93f, 1f, 0.8f) }, 1);
        }
        Play(Any("Drip", 4), at, tap ? 0.22f : 0.38f, 11f, Random.Range(0.88f, 1.15f));
    }

    /// <summary>A tap he does not look at, between min and max metres away.</summary>
    public bool TapNear(float min, float max, out Vector3 mouth, out float ground)
    {
        mouth = Vector3.zero; ground = 0f;
        Nearest(taps, max);
        for (int i = nearestCount - 1; i >= 0; i--)
        {
            Vector3 p = nearest[i];
            if ((p - Eye).magnitude < min || Seen(p + Vector3.up * 0.15f)) continue;
            mouth = p + Vector3.down * 0.06f;
            ground = Physics.Raycast(mouth + Vector3.down * 0.05f, Vector3.down, out RaycastHit h, 2f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : p.y - 0.25f;
            return true;
        }
        return false;
    }

    /// <summary>Running water for this frame.</summary>
    public void Stream(Vector3 mouth, float ground)
    {
        if (drops == null) return;
        float h = Mathf.Max(0.05f, mouth.y - ground);
        const float v0 = 0.9f;
        float life = (Mathf.Sqrt(v0 * v0 + 2f * 9.81f * h) - v0) / 9.81f;
        drops.Emit(new ParticleSystem.EmitParams { position = mouth + Vector3.down * Random.Range(0f, 0.03f), velocity = Vector3.down * v0, startSize = 0.016f, startLifetime = life, startColor = new Color(0.85f, 0.93f, 1f, 0.75f) }, 1);
        if (Random.value < 0.5f)
        {
            Vector2 c = Random.insideUnitCircle * 0.5f;
            drops.Emit(new ParticleSystem.EmitParams { position = new Vector3(mouth.x, ground + 0.01f, mouth.z), velocity = new Vector3(c.x, Random.Range(0.4f, 1f), c.y), startSize = Random.Range(0.003f, 0.006f), startLifetime = Random.Range(0.1f, 0.2f), startColor = new Color(0.85f, 0.93f, 1f, 0.7f) }, 1);
        }
    }

    /// <summary>A pipe lets go of its steam right beside him - now and then, never twice in a row.</summary>
    private IEnumerator Steam()
    {
        while (true)
        {
            yield return new WaitForSeconds(0.5f);
            if (floor != 0 || !Calm || BigScares.Playing || pipes.Count == 0) continue;
            Nearest(pipes, 3.4f);
            if (nearestCount == 0) continue;
            Vector3 p = nearest[Random.Range(0, nearestCount)];
            if (!InView(p) || Random.value > 0.35f) continue;
            Vector3 dir = Eye - p; dir.y *= 0.2f; dir.Normalize();
            Play(Clip("Steam_Burst_01"), p, 0.75f, 15f, Random.Range(0.92f, 1.08f));
            float end = Time.time + 1.3f;
            while (Time.time < end)
            {
                Puff(p + dir * 0.12f, dir * Random.Range(1.6f, 3.2f) + Random.insideUnitSphere * 0.5f + Vector3.up * 0.3f, Random.Range(0.35f, 0.75f), Random.Range(0.7f, 1.4f), 0.20f);
                yield return new WaitForSeconds(0.045f);
            }
            yield return new WaitForSeconds(Random.Range(38f, 75f));
        }
    }

    // ------------------------------------------------------------------------------------------ sound
    private AudioSource bed, bedOld, rain;
    private readonly AudioSource[] loopOut = new AudioSource[3];
    private readonly AudioSource[] shots = new AudioSource[7];
    private readonly AudioLowPassFilter[] shotWall = new AudioLowPassFilter[7];
    private readonly Loop[] loopNow = new Loop[3];
    private readonly float[] loopWall = { 1f, 1f, 1f };
    private Vector3 rainAt;
    private bool rainOn;

    private AudioSource Source(string n, bool loop, float space)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(transform, false);
        AudioSource s = g.AddComponent<AudioSource>();
        s.playOnAwake = false; s.loop = loop; s.spatialBlend = space; s.volume = 0f; s.dopplerLevel = 0f;
        s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 1f; s.maxDistance = 12f; s.priority = 170; s.spread = space > 0f ? 40f : 0f;
        return s;
    }

    private void BuildSound()
    {
        bed = Source("Room tone A", true, 0f); bedOld = Source("Room tone B", true, 0f);
        rain = Source("Rain on the window", true, 1f); rain.clip = Clip("Rain"); rain.spread = 110f;
        for (int i = 0; i < loopOut.Length; i++) loopOut[i] = Source("Loop " + i, true, 1f);
        for (int i = 0; i < shots.Length; i++) { shots[i] = Source("Shot " + i, false, 1f); shotWall[i] = shots[i].gameObject.AddComponent<AudioLowPassFilter>(); shotWall[i].enabled = false; }
    }

    /// <summary>One sound somewhere in the building; behind a wall it is dull and quieter.</summary>
    public void Play(AudioClip c, Vector3 at, float volume, float range, float pitch = 1f, bool far = false)
    {
        if (c == null || player == null) return;
        int use = -1;
        for (int i = 0; i < shots.Length; i++) if (shots[i] != null && !shots[i].isPlaying) { use = i; break; }
        if (use < 0) return;
        AudioSource s = shots[use];
        bool wall = far || Blocked(at + (Eye - at).normalized * 0.12f, Eye);
        shotWall[use].enabled = wall;
        shotWall[use].cutoffFrequency = far ? 1500f : 2300f;
        s.transform.position = at; s.clip = c; s.volume = volume * (wall && !far ? 0.65f : 1f); s.pitch = pitch; s.maxDistance = range; s.minDistance = far ? range * 0.35f : 1f;
        s.Play();
    }

    private void ChooseLoops()
    {
        if (bed == null) return;
        // the loudest three; a loop keeps its place as long as it is among them
        for (int i = 0; i < loopNow.Length; i++)
            if (loopNow[i] != null && Vector3.Distance(loopNow[i].at, Eye) > loopNow[i].range * 1.1f && loopOut[i].volume < 0.01f) { loopOut[i].Stop(); loopNow[i] = null; }
        foreach (Loop l in loops)
        {
            if (l.clip == null || Vector3.Distance(l.at, Eye) > l.range || Mathf.Abs(l.at.y - Eye.y) > 3f || System.Array.IndexOf(loopNow, l) >= 0) continue;
            int free = System.Array.IndexOf(loopNow, null);
            if (free < 0) break;
            loopNow[free] = l;
            loopOut[free].transform.position = l.at; loopOut[free].clip = l.clip; loopOut[free].pitch = l.pitch; loopOut[free].maxDistance = l.range; loopOut[free].volume = 0f;
            loopOut[free].time = Random.Range(0f, l.clip.length * 0.9f);
            loopOut[free].Play();
        }
        for (int i = 0; i < loopNow.Length; i++) if (loopNow[i] != null) loopWall[i] = Blocked(loopNow[i].at + (Eye - loopNow[i].at).normalized * 0.6f, Eye) ? 0.45f : 1f;
        Nearest(windows, 9f);
        rainOn = floor > 0 && nearestCount > 0;
        if (rainOn) rainAt = nearest[0];
    }

    private void TickSound(float dt)
    {
        if (bed == null) return;
        float quiet = player.isDead || BigScares.Playing ? 0f : player.isCinematicPlaying ? 0.35f : Hunted ? 0.55f : 1f;
        AudioClip want = Clip(floor == 0 ? "Pipes" : "Wind");
        if (bed.clip != want)
        {
            (bed, bedOld) = (bedOld, bed);
            bed.clip = want; bed.volume = 0f; bed.time = 0f; bed.Play();
        }
        float level = floor == 0 ? 0.30f : room != null && room.name.StartsWith("Hall") ? 0.22f : 0.15f;
        WindSwell = Mathf.MoveTowards(WindSwell, 0f, dt * 0.12f);
        if (floor > 0) level *= 1f + WindSwell * 1.1f;
        bed.volume = Mathf.MoveTowards(bed.volume, level * quiet, dt * 0.09f);
        bedOld.volume = Mathf.MoveTowards(bedOld.volume, 0f, dt * 0.09f);
        if (bedOld.volume <= 0f && bedOld.isPlaying) bedOld.Stop();

        if (rainOn) { if (!rain.isPlaying) { rain.transform.position = rainAt; rain.Play(); } rain.transform.position = Vector3.Lerp(rain.transform.position, rainAt, dt * 1.5f); }
        rain.volume = Mathf.MoveTowards(rain.volume, rainOn ? 0.30f * quiet : 0f, dt * 0.15f);
        if (!rainOn && rain.volume <= 0f && rain.isPlaying) rain.Stop();
        for (int i = 0; i < loopOut.Length; i++)
        {
            Loop l = loopNow[i];
            loopOut[i].volume = Mathf.MoveTowards(loopOut[i].volume, l == null || Vector3.Distance(l.at, Eye) > l.range * 1.05f ? 0f : l.volume * loopWall[i] * quiet, dt * 0.35f);
        }
    }

    /// <summary>Somewhere in the building something happens - always out of sight, never the same twice in a row.</summary>
    private IEnumerator FarSounds()
    {
        int last = -1;
        yield return new WaitForSeconds(12f);
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(9f, 21f));
            if (!Calm || Hunted || BigScares.Playing) continue;
            Vector3 me = player.transform.position;
            int k = Random.Range(0, 8);
            if (k == last) k = (k + 1 + Random.Range(0, 6)) % 8;
            last = k;
            Vector2 c = Random.insideUnitCircle.normalized;
            Vector3 side = new Vector3(c.x, 0f, c.y);
            switch (k)
            {
                case 0: // someone walks on the floor above
                    if (floor == 2) goto case 3;
                    yield return Walk(me + side * 3f + Vector3.up * 4f, new Vector3(-side.z, 0f, side.x));
                    break;
                case 1: Play(Any("Door_Far", 3), me + side * Random.Range(11f, 17f) + Vector3.up, 0.75f, 34f, Random.Range(0.86f, 1.05f), true); break;
                case 2: Play(Any("Pipe_Bang", 3), me + side * Random.Range(9f, 15f) + Vector3.up * 2f, floor == 0 ? 0.75f : 0.4f, 32f, Random.Range(0.85f, 1.05f), true); break;
                case 3: Play(Any("Wood_Creak", 3), me + side * Random.Range(4f, 8f) + Vector3.up * 2.4f, 0.55f, 16f, Random.Range(0.8f, 1.05f)); break;
                case 4: // in the wall right beside him
                    if (Physics.Raycast(Eye, side, out RaycastHit h, 6f, ~0, QueryTriggerInteraction.Ignore)) Play(Any("Wall_Scratch", 2), h.point, 0.5f, 9f, Random.Range(0.85f, 1.1f));
                    else goto case 3;
                    break;
                case 5: Play(Any("Rat_Squeak", 3), me + side * Random.Range(4f, 8f) + Vector3.up * 0.1f, 0.3f, 13f, Random.Range(0.92f, 1.12f)); break;
                case 6: if (floor == 0) Play(Clip("Chain_01"), me + side * Random.Range(8f, 13f) + Vector3.up, 0.6f, 26f, Random.Range(0.8f, 0.95f), true); else goto case 1; break;
                default: Play(Clip(Random.value < 0.5f ? "Chair_Scrape_01" : "Metal_Swing_01"), me + side * Random.Range(8f, 14f) + Vector3.up * 0.4f, 0.55f, 26f, Random.Range(0.85f, 1.05f), true); break;
            }
            farCount++;
        }
    }

    private IEnumerator Walk(Vector3 from, Vector3 dir)
    {
        AudioClip c = Any("Steps_Above", 3);
        if (c == null) yield break;
        int before = -1;
        for (int i = 0; i < shots.Length; i++) if (!shots[i].isPlaying) { before = i; break; }
        Play(c, from, 0.85f, 14f, Random.Range(0.94f, 1.03f), true);
        if (before < 0) yield break;
        while (shots[before].isPlaying && shots[before].clip == c) { shots[before].transform.position += dir * Time.deltaTime * 1.1f; yield return null; }
    }

    // ------------------------------------------------------------------------------------------ the storm outside
    private Light flash;

    private IEnumerator Storm()
    {
        yield return new WaitForSeconds(20f);
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(26f, 62f));
            if (!Calm) continue;
            yield return Flash(Random.Range(0.35f, 1f));
        }
    }

    /// <summary>One lightning. near01: 1 = right over the building. Only a window he can stand at lets the light in.</summary>
    public IEnumerator Flash(float near01)
    {
        Nearest(windows, 11f);
        bool light = floor > 0 && nearestCount > 0;
        if (light)
        {
            if (flash == null)
            {
                flash = new GameObject("Lightning").AddComponent<Light>();
                flash.transform.SetParent(transform, false);
                flash.type = LightType.Point; flash.color = new Color(0.66f, 0.78f, 1f); flash.shadows = LightShadows.None; flash.enabled = false;
            }
            Vector3 w = nearest[0], to = Eye - w; to.y = 0f;
            flash.transform.position = w + to.normalized * 0.45f + Vector3.up * 0.35f;
            flash.range = 11f;
            flashCount++;
            float top = Mathf.Lerp(2.5f, 7f, near01);
            AsylumProps.Pane pane = props.Window(w);
            float[] beat = { 1f, 0.15f, 0.75f, 0.05f, 0.5f };
            for (int i = 0; i < beat.Length; i++)
            {
                // the first flash shows an empty window, the second one does not
                bool he = pane.somebody && i >= 2;
                flash.enabled = true; flash.intensity = top * beat[i];
                pane.Set(beat[i] * Mathf.Lerp(0.55f, 1f, near01), he);
                if (he && i == 2) props.Sting();
                yield return new WaitForSeconds(he ? 0.11f : Random.Range(0.035f, 0.075f));
            }
            for (float t = 0f; t < 0.28f; t += Time.deltaTime) { float q = 0.45f * (1f - t / 0.28f); flash.intensity = top * q; pane.Set(q, pane.somebody); yield return null; }
            flash.enabled = false;
            pane.Set(0f, false);
        }
        yield return new WaitForSeconds(Mathf.Lerp(2.6f, 0.45f, near01));
        if (player == null) yield break;
        props.Knock(Mathf.Lerp(0.15f, 0.9f, near01));
        Vector3 from = light ? flash.transform.position : player.transform.position + Vector3.up * 6f;
        Play(Clip(near01 > 0.72f && floor > 0 ? "Thunder_01" : "Thunder_0" + Random.Range(2, 4)), from, (floor == 0 ? 0.32f : 0.8f) * Mathf.Lerp(0.55f, 1f, near01), 60f, Random.Range(0.85f, 1.05f), floor == 0);
    }

    // ------------------------------------------------------------------------------------------ flies, moths, cockroaches, rats
    private readonly ParticleSystem.Particle[] bugBuf = new ParticleSystem.Particle[40];
    private readonly ParticleSystem.Particle[] roachBuf = new ParticleSystem.Particle[16];
    private Vector3 flyAt, mothAt;
    private float flyOn, mothOn;
    private bool flyWant, mothWant;

    private void ChooseBugs()
    {
        Nearest(bodies, 7f);
        bool f = nearestCount > 0;
        if (f && flyOn <= 0.01f) flyAt = nearest[0];
        flyWant = f && (nearest[0] - flyAt).sqrMagnitude < 0.05f;
        // moths: the nearest burning lamp on the ceiling or the wall
        Light best = null; float bd = 49f;
        for (int i = 0; i < 4; i++)
            if (near[i] != null && near[i].isActiveAndEnabled && near[i].type == LightType.Point && near[i].range > 4.5f)
            { float d = (near[i].transform.position - Eye).sqrMagnitude; if (d < bd) { bd = d; best = near[i]; } }
        if (best != null && mothOn <= 0.01f) mothAt = best.transform.position;
        mothWant = best != null && (best.transform.position - mothAt).sqrMagnitude < 0.05f && floor > 0;
    }

    private static float Wave(float t, float a, float b, float c) => Mathf.Sin(t * a) * 0.5f + Mathf.Sin(t * b + 1.7f) * 0.32f + Mathf.Sin(t * c + 4.1f) * 0.18f;

    private void TickBugs(float dt)
    {
        if (bugs == null) return;
        flyOn = Mathf.MoveTowards(flyOn, flyWant ? 1f : 0f, dt * 0.8f);
        mothOn = Mathf.MoveTowards(mothOn, mothWant ? 1f : 0f, dt * 0.8f);
        int n = 0;
        int flies = flyOn > 0f ? (weak ? 10 : 22) : 0, moths = mothOn > 0f ? 4 : 0;
        for (int i = 0; i < flies; i++)
        {
            float t = Time.time * (0.75f + (i % 5) * 0.11f) + i * 17.3f;
            // each fly: some seconds in the air, some seconds sitting on the body
            float sit = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(t * 0.55f) * 3f - 1.2f));
            Vector3 air = new Vector3(Wave(t, 3.1f, 7.3f, 13f), 0.55f + 0.35f * Wave(t, 2.7f, 5.9f, 11f), Wave(t + 9f, 3.6f, 6.7f, 12f)) * 0.62f;
            Vector3 low = new Vector3(Mathf.Sin(i * 2.4f) * 0.30f, 0.30f, Mathf.Cos(i * 3.1f) * 0.30f);
            Put(ref bugBuf[n++], flyAt + Vector3.Lerp(air, low, sit), 0.019f, new Color(0.30f, 0.31f, 0.33f, flyOn));
        }
        for (int i = 0; i < moths; i++)
        {
            float t = Time.time * (0.9f + i * 0.13f) + i * 31.7f;
            Vector3 p = new Vector3(Wave(t, 4.3f, 9.1f, 17f), -0.18f + 0.55f * Wave(t, 3.7f, 8.3f, 15f), Wave(t + 5f, 5.1f, 8.7f, 16f)) * 0.42f;
            Put(ref bugBuf[n++], mothAt + p, 0.013f + 0.009f * Mathf.Abs(Mathf.Sin(t * 38f)), new Color(0.78f, 0.70f, 0.56f, mothOn * 0.95f));
        }
        bugs.SetParticles(bugBuf, n);
        TickRoaches(dt);
    }

    private static void Put(ref ParticleSystem.Particle p, Vector3 at, float size, Color c, float rot = 0f)
    {
        p.position = at; p.startSize = size; p.startColor = c; p.startLifetime = 10f; p.remainingLifetime = 5f; p.rotation = rot; p.velocity = Vector3.zero;
    }

    private struct Roach { public Vector3 at, to; public float wait, speed, alive, turn; }
    private readonly Roach[] roaches = new Roach[14];
    private int roachN;

    private void TickRoaches(float dt)
    {
        int n = 0;
        for (int i = 0; i < roachN; i++)
        {
            ref Roach r = ref roaches[i];
            if (r.alive <= 0f) continue;
            Vector3 to = r.to - r.at; to.y = 0f;
            float d = to.magnitude, near01 = Mathf.Clamp01(1f - ((r.at - Eye).magnitude - 1.8f) / 2.5f);
            r.wait -= dt * (1f + near01 * 4f);
            if (r.wait <= 0f && d > 0.02f)
            {
                r.turn += dt;
                Vector3 dir = to / d, side = new Vector3(-dir.z, 0f, dir.x) * Mathf.Sin(r.turn * 9f + i) * 0.45f * Mathf.Clamp01(d);
                Vector3 step = (dir + side).normalized * r.speed * dt;
                r.at += Vector3.ClampMagnitude(step, d);
                Put(ref roachBuf[n], r.at, 0.045f, new Color(0.34f, 0.17f, 0.09f, r.alive), Mathf.Atan2(step.x, step.z) * Mathf.Rad2Deg);
            }
            else Put(ref roachBuf[n], r.at, 0.045f, new Color(0.34f, 0.17f, 0.09f, r.alive), i * 77f);
            if (d <= 0.02f) r.alive -= dt * 5f;      // under the skirting board
            n++;
        }
        roach.SetParticles(roachBuf, n);
        if (n == 0) roachN = 0;
    }

    /// <summary>A handful of cockroaches on the floor in front of him: they run for the wall as soon as the light touches them.</summary>
    private bool RoachRun()
    {
        if (roachN > 0) return false;
        Vector3 f = cam.transform.forward; f.y = 0f; f.Normalize();
        Vector3 c = player.transform.position + f * Random.Range(2.6f, 3.8f);
        if (!NavMesh.SamplePosition(c, out NavMeshHit h, 0.8f, NavMesh.AllAreas) || !Physics.Raycast(h.position + Vector3.up * 0.3f, Vector3.down, out RaycastHit g, 0.8f, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (!NavMesh.FindClosestEdge(h.position, out NavMeshHit edge, NavMesh.AllAreas) || edge.distance > 3f || g.normal.y < 0.95f) return false;
        Vector3 wall = edge.position - h.position; wall.y = 0f;
        Vector3 on = wall.sqrMagnitude > 0.0001f ? wall.normalized : f, along = new Vector3(-on.z, 0f, on.x);
        int n = weak ? 7 : 13;
        for (int i = 0; i < n; i++)
        {
            Vector2 r = Random.insideUnitCircle * 0.55f;
            Vector3 p = new Vector3(h.position.x + r.x, g.point.y + 0.006f, h.position.z + r.y);
            Vector3 to = new Vector3(edge.position.x, p.y, edge.position.z) + on * 0.42f + along * Random.Range(-1.3f, 1.3f);
            roaches[i] = new Roach { at = p, to = to, wait = Random.Range(0.1f, 1.4f), speed = Random.Range(0.7f, 1.35f), alive = 1f };
        }
        roachN = n;
        roachCount++;
        Play(Any("Rat_Run", 2), h.position, 0.16f, 6f, 1.7f);
        return true;
    }

    private AsylumRat[] rats;

    private IEnumerator Vermin()
    {
        yield return new WaitForSeconds(6f);
        rats = new AsylumRat[weak ? 1 : 2];
        for (int i = 0; i < rats.Length; i++) rats[i] = AsylumRat.Create(transform, this);
        float nextRat = Time.time + Random.Range(6f, 14f), nextRoach = Time.time + Random.Range(10f, 25f);
        while (true)
        {
            yield return new WaitForSeconds(0.6f);
            if (!Calm || Hunted || player.isHidden) continue;
            if (Time.time >= nextRat)
            {
                nextRat = Time.time + 2f;
                foreach (AsylumRat r in rats)
                    if (!r.Running) { if (r.TryRun(player.transform.position, cam.transform)) { ratCount++; nextRat = Time.time + Random.Range(floor == 0 ? 14f : 24f, floor == 0 ? 32f : 55f); Play(Any(Random.value < 0.6f ? "Rat_Squeak" : "Rat_Run", 2), r.transform.position, 0.32f, 13f, Random.Range(0.92f, 1.1f)); } break; }
            }
            if (Wet && Time.time >= nextRoach) nextRoach = Time.time + (RoachRun() ? Random.Range(35f, 70f) : 3f);
        }
    }

    // ------------------------------------------------------------------------------------------ for tests
    public void TestRoach() { RoachRun(); }
    public bool TestRat() { foreach (AsylumRat r in rats) if (!r.Running && r.TryRun(player.transform.position, cam.transform)) { ratCount++; return true; } return false; }
}
