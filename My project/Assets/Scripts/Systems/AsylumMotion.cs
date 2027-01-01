using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// NOTHING STANDS STILL. What the player SEES living in every room (AsylumLife is mostly what he hears):
///   lamps    every tube has its own life: it shimmers, some are tired and stutter now and then, a few are dying - different in every new game.
///            Where the joker walks the lamps around him fail for a moment: he can be seen coming from far away.
///            The glass of a lamp is dark when its light is out.
///   doors    an open door moves in the draught; in a gust a shut one rattles in its frame
///   paper    a gust drives loose sheets along the corridors
///   chairs   he comes back into a room - and a chair stands differently: it faces the door he comes through
/// Only cosmetic: no sound reaches the joker, no puzzle, door or item is touched. Everything works only near the player.
/// Created by AsylumProps, which also makes the wind.
/// </summary>
public class AsylumMotion : MonoBehaviour
{
    private AsylumLife life;
    private System.Random dice;
    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    public static AsylumMotion Create(AsylumLife life)
    {
        AsylumMotion m = life.gameObject.AddComponent<AsylumMotion>();
        m.life = life;
        return m;
    }

    /// <summary>For tests.</summary>
    public string Report => "lamps " + lamps.Count + " near " + near.Count + " bursts " + bursts + " | doors " + doors.Count + " rattles " + rattles + " | sheets " + blown + " | chairs " + seats.Count + " turned " + turned;
    private int bursts, rattles, blown, turned;

    private AudioClip Clip(string path)
    {
        if (!clips.TryGetValue(path, out AudioClip c)) clips[path] = c = Resources.Load<AudioClip>(path);
        return c;
    }

    IEnumerator Start()
    {
        yield return new WaitForSeconds(1.5f);          // (the variation of this game has changed the lamps by now)
        int seed = SaveManager.instance != null && SaveManager.instance.currentSaveData != null ? SaveManager.instance.currentSaveData.variationSeed : 1;
        dice = new System.Random(seed);
        LearnLamps();
        yield return null;
        foreach (DoorController d in FindObjectsByType<DoorController>()) if (d.IsRoomDoor) doors.Add(d);
        LearnChairs();
        ready = true;
    }

    private bool ready;
    private float nextLook;

    void Update()
    {
        if (!ready || life.Player == null || Time.deltaTime <= 0f) return;
        Vector3 eye = life.EyePoint;
        if (Time.time >= nextLook) { nextLook = Time.time + 0.5f; PickLamps(eye); LookAtChairs(eye); }
        TickLamps();
        TickDoors(eye);
        TickSheets(eye);
    }

    void OnDisable() { foreach (Lamp l in near) Leave(l); near.Clear(); }

    private static bool InSight(Vector3 p, float edge = 0.55f)
    {
        Camera c = Camera.main;
        if (c == null) return false;
        Vector3 to = p - c.transform.position;
        return Vector3.Dot(to.normalized, c.transform.forward) > edge && !Physics.Linecast(c.transform.position, p - to.normalized * 0.3f, ~0, QueryTriggerInteraction.Ignore);
    }

    // ------------------------------------------------------------------------------------------ lamps
    private class Lamp
    {
        public Light l; public MeshRenderer glass; public Color glow; public Vector3 at;
        public int kind;                        // 0 healthy, 1 tired, 2 dying
        public float full, given = -1f, k = 1f, want = 1f, next, until, step, id;
        public bool dark;
        public HangingLamp loose;
    }
    private readonly List<Lamp> lamps = new List<Lamp>();
    private readonly List<Lamp> near = new List<Lamp>();
    private MaterialPropertyBlock block;
    private AudioSource buzz;
    private Lamp buzzing;
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private static bool IsLampMesh(string n) => n.StartsWith("NeonLamp") || n.StartsWith("LampWall") || n.StartsWith("SingleLight") || n.StartsWith("NeonLift") || n == "Lamp" || n.StartsWith("Lamp (");

    private void LearnLamps()
    {
        block = new MaterialPropertyBlock();
        List<MeshRenderer> glasses = new List<MeshRenderer>();
        foreach (MeshRenderer m in FindObjectsByType<MeshRenderer>())
            if (IsLampMesh(m.name) && m.sharedMaterial != null && m.sharedMaterial.HasProperty(EmissionId)) glasses.Add(m);
        foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
        {
            if (l.type != LightType.Point || l.GetComponentInParent<PlayerController>() != null || l.GetComponentInParent<EnemyAI>() != null) continue;
            if (l.GetComponent<MonoBehaviour>() != null && (l.GetComponent<LightFlicker>() != null || l.GetComponent<FlickeringLight>() != null || l.GetComponent<CandleFlicker>() != null)) continue;
            MeshRenderer best = null; float least = 1.3f * 1.3f;
            foreach (MeshRenderer g in glasses)
            {
                float d = (g.bounds.center - l.transform.position).sqrMagnitude;
                if (d < least) { least = d; best = g; }
            }
            if (best == null) continue;
            lamps.Add(new Lamp
            {
                l = l, loose = best.GetComponent<HangingLamp>(), glass = best, glow = best.sharedMaterial.GetColor(EmissionId), at = l.transform.position,
                id = (float)dice.NextDouble() * 200f, next = Time.time + Random.Range(1f, 9f)
            });
        }
        // wherever he stands, one lamp in sight is not well
        for (int i = lamps.Count - 1; i > 0; i--) { int q = dice.Next(i + 1); (lamps[i], lamps[q]) = (lamps[q], lamps[i]); }
        foreach (Lamp a in lamps)
        {
            bool alone = true;
            foreach (Lamp o in lamps) if (o.kind != 0 && Mathf.Abs(o.at.y - a.at.y) < 2f && (o.at - a.at).sqrMagnitude < 49f) { alone = false; break; }
            double r = dice.NextDouble();
            a.kind = a.loose != null ? 1 : alone ? (r < 0.75 ? 1 : 2) : r < 0.8 ? 0 : 1;
        }
        GameObject b = new GameObject("Lamp buzz");
        b.transform.SetParent(transform, false);
        buzz = b.AddComponent<AudioSource>();
        buzz.playOnAwake = false; buzz.loop = true; buzz.spatialBlend = 1f; buzz.rolloffMode = AudioRolloffMode.Linear; buzz.minDistance = 1f; buzz.maxDistance = 13f; buzz.dopplerLevel = 0f; buzz.volume = 0f;
        buzz.clip = Clip("HorrorAudio/TLC_Lamp_Buzz");
    }

    private void PickLamps(Vector3 eye)
    {
        for (int i = near.Count - 1; i >= 0; i--)
            if (near[i].l == null || Far(near[i], eye, 21f)) { Leave(near[i]); near.RemoveAt(i); }
        foreach (Lamp l in lamps)
            if (l.l != null && !near.Contains(l) && !Far(l, eye, 18f)) { l.given = -1f; l.k = l.want = 1f; near.Add(l); }
    }

    private static bool Far(Lamp l, Vector3 eye, float r) { Vector3 d = l.at - eye; return Mathf.Abs(d.y) > 4.2f || d.x * d.x + d.z * d.z > r * r; }

    private void Leave(Lamp l)
    {
        if (l.l != null && l.given >= 0f && Mathf.Abs(l.l.intensity - l.given) < 0.0005f) l.l.intensity = l.full;
        l.given = -1f;
        if (l.dark && l.glass != null) l.glass.SetPropertyBlock(null);
        l.dark = false;
    }

    private void TickLamps()
    {
        float t = Time.time, dt = Time.deltaTime;
        EnemyAI he = life.Enemy;
        bool around = he != null && he.isActiveAndEnabled && life.Calm;
        Vector3 his = around ? he.transform.position : Vector3.zero;
        Lamp loud = null; float loudest = 169f;
        foreach (Lamp a in near)
        {
            Light l = a.l;
            if (l == null) continue;
            if (!l.isActiveAndEnabled) { Glass(a, 0f); continue; }
            if (a.given < 0f || Mathf.Abs(l.intensity - a.given) > 0.0005f) a.full = l.intensity;          // (somebody else has set it)

            bool burst = t < a.until;
            if (!burst && t >= a.next)
            {
                float wait = a.kind == 0 ? Random.Range(9f, 30f) : a.kind == 1 ? Random.Range(2.5f, 9f) : Random.Range(1.5f, 6f);
                float lasts = a.kind == 0 ? Random.Range(0.05f, 0.14f) : a.kind == 1 ? Random.Range(0.3f, 1.5f) : Random.Range(0.4f, 2.2f);
                a.until = t + lasts; a.next = a.until + wait; a.step = 0f; burst = true; bursts++;
                if (a.loose != null && life.Calm) a.loose.Stutter();
            }
            if (around && !burst)
            {
                Vector3 d = a.at - his;
                if (d.y > -0.5f && d.y < 4f && d.x * d.x + d.z * d.z < 30f && Random.value < dt * 0.55f) { a.until = t + Random.Range(0.12f, 0.5f); a.step = 0f; burst = true; bursts++; }
            }
            if (burst)
            {
                if (t >= a.step)
                {
                    a.step = t + Random.Range(0.025f, a.kind == 2 ? 0.2f : 0.11f);
                    float r = Random.value;
                    a.want = a.kind == 0 && a.until - t < 0.15f ? 0.55f : r < 0.4f ? 0.05f : r < 0.65f ? 0.4f : 1.08f;
                }
                a.k = Mathf.Lerp(a.k, a.want, 1f - Mathf.Exp(-55f * dt));
            }
            else
            {
                float calm = 1f + 0.05f * (Mathf.PerlinNoise(t * 7f, a.id) - 0.5f);
                if (a.kind == 1) calm -= 0.07f * Mathf.PerlinNoise(t * 1.1f, a.id + 9f);
                if (a.kind == 2) calm = 0.42f + 0.3f * Mathf.PerlinNoise(t * 0.7f, a.id);
                a.k = Mathf.MoveTowards(a.k, calm, dt * 5f);
            }
            l.intensity = a.given = a.full * a.k;
            Glass(a, a.k);
            if (burst && a.kind != 0 || a.kind == 2)
            {
                float d = (a.at - life.EyePoint).sqrMagnitude;
                if (d < loudest) { loudest = d; loud = a; }
            }
        }
        // the nearest sick lamp can be heard
        if (buzz.clip == null) return;
        if (loud != null && loud != buzzing && buzz.volume < 0.02f) { buzzing = loud; buzz.transform.position = loud.at; if (!buzz.isPlaying) { buzz.time = Random.Range(0f, buzz.clip.length * 0.8f); buzz.Play(); } }
        float v = loud != null && loud == buzzing ? (loud.k < 0.3f ? 0.02f : 0.26f) : 0f;
        buzz.volume = Mathf.MoveTowards(buzz.volume, v, dt * 3f);
        if (v <= 0f && buzz.volume <= 0.001f && buzz.isPlaying) { buzz.Stop(); buzzing = null; }
    }

    /// <summary>The tube itself is as bright as its light. (A lamp that burns normally keeps the shared material: nothing extra to draw.)</summary>
    private void Glass(Lamp a, float k)
    {
        bool dark = k < 0.9f;
        if (a.glass == null || !dark && !a.dark) return;
        if (!dark) { a.glass.SetPropertyBlock(null); a.dark = false; return; }
        block.SetColor(EmissionId, a.glow * Mathf.Max(0.0015f, Mathf.Pow(k, 2.2f)));
        a.glass.SetPropertyBlock(block);
        a.dark = true;
    }

    // ------------------------------------------------------------------------------------------ doors in the draught
    private readonly List<DoorController> doors = new List<DoorController>();
    private float lastWind, nextRattle;

    private void TickDoors(Vector3 eye)
    {
        float wind = AsylumProps.Wind;
        bool rises = wind > 0.3f && lastWind <= 0.3f;
        lastWind = wind;
        DoorController shut = null; float least = 81f;
        for (int i = 0; i < doors.Count; i++)
        {
            DoorController d = doors[i];
            if (d == null) continue;
            Vector3 to = d.transform.position - eye;
            float far = to.sqrMagnitude;
            if (far > 196f || Mathf.Abs(to.y) > 2.6f) { d.Draught = 0f; continue; }
            if (d.IsOpen) d.Draught = wind * (4.5f + 4f * Mathf.Sin(Time.time * 1.3f + i)) + 1.4f * Mathf.PerlinNoise(Time.time * 0.35f, i * 7.7f);
            else { d.Draught = 0f; if (far > 5f && far < least) { least = far; shut = d; } }
        }
        if (!rises) return;
        if (shut != null && life.Calm && !life.Hunted && Time.time >= nextRattle && Random.value < 0.6f) { nextRattle = Time.time + Random.Range(35f, 90f); StartCoroutine(Shake(shut)); }
        BlowSheets(eye);
    }

    private IEnumerator Shake(DoorController d)
    {
        rattles++;
        AudioSource.PlayClipAtPoint(ProcAudio.LockedDoor, d.transform.position, 0.16f);
        float end = Time.time + Random.Range(0.7f, 1.3f), side = 1f;
        while (Time.time < end && d != null && !d.IsOpen)
        {
            d.Rattle(side * Random.Range(0.25f, 0.9f));
            side = -side;
            yield return new WaitForSeconds(Random.Range(0.06f, 0.14f));
        }
    }

    // ------------------------------------------------------------------------------------------ loose sheets of paper
    private class Sheet
    {
        public Transform t; public MeshRenderer r; public Mesh mesh; public Vector3[] v;
        public Vector3 dir; public float speed, top, age, last, hop, phase, turn, yaw, floor, y; public bool moving; public Quaternion spin;
    }
    private readonly List<Sheet> sheets = new List<Sheet>();
    private const int Nx = 4, Ny = 6;
    private const float Sx = 0.21f, Sy = 0.3f;

    private Sheet NewSheet()
    {
        Material m = Resources.Load<Material>("Life/TLC_Paper");
        if (m == null) return null;
        Sheet s = new Sheet();
        const int Half = Nx * Ny, Tris = (Nx - 1) * (Ny - 1) * 6;      // two sides: each has its own normals
        s.v = new Vector3[Half * 2];
        Vector2[] uv = new Vector2[Half * 2];
        int[] tri = new int[Tris * 2];
        for (int y = 0, i = 0; y < Ny; y++) for (int x = 0; x < Nx; x++, i++) uv[i] = uv[i + Half] = new Vector2(0.03f + 0.66f * x / (Nx - 1f), 0.02f + 0.96f * y / (Ny - 1f));
        for (int y = 0, q = 0; y < Ny - 1; y++)
            for (int x = 0; x < Nx - 1; x++)
            {
                int i = y * Nx + x;
                tri[q++] = i; tri[q++] = i + Nx; tri[q++] = i + 1; tri[q++] = i + 1; tri[q++] = i + Nx; tri[q++] = i + Nx + 1;
            }
        for (int q = 0; q < Tris; q += 3) { tri[Tris + q] = tri[q] + Half; tri[Tris + q + 1] = tri[q + 2] + Half; tri[Tris + q + 2] = tri[q + 1] + Half; }
        s.mesh = new Mesh { name = "Sheet" };
        s.mesh.MarkDynamic();
        Bend(s, 0.02f, 0f);
        s.mesh.uv = uv; s.mesh.triangles = tri;
        s.mesh.RecalculateNormals(); s.mesh.RecalculateTangents();
        GameObject g = new GameObject("Loose sheet", typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(transform, false);
        g.GetComponent<MeshFilter>().sharedMesh = s.mesh;
        s.r = g.GetComponent<MeshRenderer>();
        s.r.sharedMaterial = m;
        s.r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        s.t = g.transform;
        sheets.Add(s);
        return s;
    }

    private static void Bend(Sheet s, float curl, float wave)
    {
        for (int y = 0, i = 0; y < Ny; y++)
            for (int x = 0; x < Nx; x++, i++)
            {
                float u = x / (Nx - 1f) - 0.5f, w = y / (Ny - 1f) - 0.5f;
                s.v[i] = s.v[i + Nx * Ny] = new Vector3(u * Sx, curl * (4f * w * w + 1.6f * u * u) + wave * Mathf.Sin(w * 5f + s.phase), w * Sy);
            }
        s.mesh.vertices = s.v;
    }

    /// <summary>The wind comes from behind him and drives the sheets down the corridor in front of him.</summary>
    private void BlowSheets(Vector3 eye)
    {
        if (Camera.main == null || !life.Calm) return;
        Vector3 look = Camera.main.transform.forward; look.y = 0f; look.Normalize();
        Vector3 knee = eye + Vector3.down * 1.1f, dir = Vector3.zero;
        float best = 6.5f;
        for (int i = -4; i <= 4; i++)
        {
            Vector3 d = Quaternion.Euler(0f, i * 15f, 0f) * look;
            float l = Physics.SphereCast(knee, 0.2f, d, out RaycastHit h, 16f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 16f;
            l -= Mathf.Abs(i) * 0.5f;
            if (l > best) { best = l; dir = d; }
        }
        if (dir == Vector3.zero) return;                                                // a small room: no wind at the floor
        int n = Random.Range(2, 5);
        for (int i = 0; i < n; i++)
        {
            Sheet s = null;
            foreach (Sheet q in sheets) if (!q.moving && (!q.r.enabled || (q.t.position - eye).sqrMagnitude > 9f && !InSight(q.t.position))) { s = q; break; }
            if (s == null && sheets.Count < 7) s = NewSheet();
            if (s == null) return;
            Vector3 from = knee - dir * Random.Range(1.2f, 2.6f) + Vector3.Cross(Vector3.up, dir) * Random.Range(-1f, 1f);
            if (Physics.Linecast(knee, from, ~0, QueryTriggerInteraction.Ignore) || InSight(from, 0.3f)) from = knee - dir * 0.5f;
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit f, 2f, ~0, QueryTriggerInteraction.Ignore)) continue;
            s.floor = s.y = f.point.y + 0.008f;
            s.t.position = new Vector3(from.x, s.y, from.z);
            s.dir = Quaternion.Euler(0f, Random.Range(-7f, 7f), 0f) * dir;
            s.age = -i * Random.Range(0.15f, 0.5f); s.last = Random.Range(3.4f, 6f); s.top = Random.Range(2f, 3.8f); s.hop = Random.Range(0.1f, 0.42f);
            s.phase = Random.Range(0f, 6f); s.yaw = Random.Range(0f, 360f); s.turn = 0f; s.spin = Quaternion.Euler(0f, s.yaw, 0f); s.speed = 0f;
            s.moving = true; s.r.enabled = false;
            blown++;
        }
        AudioClip c = Clip("Life/TLC_Life_Paper_0" + Random.Range(1, 3));
        if (c != null) AudioSource.PlayClipAtPoint(c, knee - dir + Vector3.down * 0.3f, 0.3f);
    }

    private void TickSheets(Vector3 eye)
    {
        float dt = Time.deltaTime;
        foreach (Sheet s in sheets)
        {
            if (!s.moving) continue;
            s.age += dt;
            if (s.age < 0f) continue;
            s.r.enabled = true;
            float w = Mathf.SmoothStep(0f, 1f, s.age / 0.5f) * (1f - Mathf.SmoothStep(0f, 1f, (s.age - s.last * 0.55f) / (s.last * 0.45f)));
            s.speed = s.top * w;
            Vector3 p = s.t.position;
            if (s.speed > 0.05f && Physics.Raycast(new Vector3(p.x, s.floor + 0.12f, p.z), s.dir, 0.25f + s.speed * dt, ~0, QueryTriggerInteraction.Ignore)) { s.last = Mathf.Min(s.last, s.age); s.speed = 0f; }
            p += s.dir * (s.speed * dt) + Vector3.Cross(Vector3.up, s.dir) * (Mathf.Sin(s.age * 2.3f + s.phase) * 0.25f * w * dt);
            if (Physics.Raycast(new Vector3(p.x, s.floor + 0.5f, p.z), Vector3.down, out RaycastHit f, 2.5f, ~0, QueryTriggerInteraction.Ignore)) s.floor = f.point.y + 0.008f;
            float up = s.hop * w * Mathf.Pow(Mathf.Abs(Mathf.Sin(s.age * 2.9f + s.phase)), 1.4f);
            // it turns over while it flies and lies down flat again
            s.turn += s.speed * 210f * dt * Mathf.Clamp01(up / 0.06f);
            float flat = Mathf.Round(s.turn / 180f) * 180f;
            if (up < 0.05f) s.turn = Mathf.MoveTowards(s.turn, flat, 420f * dt);
            s.yaw += Mathf.Sin(s.age * 1.7f + s.phase) * 60f * w * dt;
            float tilt = Mathf.Abs(Mathf.Sin(s.turn * Mathf.Deg2Rad));
            s.y = Mathf.MoveTowards(s.y, s.floor + up + tilt * Sy * 0.5f, (1.4f + s.speed) * dt);
            s.t.SetPositionAndRotation(new Vector3(p.x, s.y, p.z), Quaternion.AngleAxis(s.turn, Vector3.Cross(Vector3.up, s.dir)) * Quaternion.Euler(0f, s.yaw, 0f));
            s.phase += dt * 9f * w;
            Bend(s, (0.02f + 0.02f * w) * Mathf.Cos(s.turn * Mathf.Deg2Rad), 0.022f * w);       // (the corners always point up)
            s.mesh.RecalculateNormals();
            s.mesh.RecalculateBounds();
            if (s.age > s.last + 1.2f && Mathf.Abs(s.turn - flat) < 0.5f && Mathf.Abs(s.y - s.floor) < 0.01f) s.moving = false;
        }
    }

    // ------------------------------------------------------------------------------------------ chairs that have been moved
    private class Seat { public Transform t; public Vector3 home; public Quaternion rest; public Bounds box; public Vector3 front; public float away; public bool visited; }
    private readonly List<Seat> seats = new List<Seat>();
    private float nextTurn;

    private void LearnChairs()
    {
        foreach (TurnedChair c in FindObjectsByType<TurnedChair>())
            if (c.front != Vector3.zero) seats.Add(new Seat { t = c.transform, home = c.transform.position, rest = c.transform.rotation, box = c.box, front = c.front });
    }

    /// <summary>He was in this room and has gone: when he comes back, a chair faces the door.</summary>
    private void LookAtChairs(Vector3 eye)
    {
        foreach (Seat s in seats)
        {
            Vector3 d = s.home - eye;
            bool here = Mathf.Abs(d.y) < 2.6f && d.x * d.x + d.z * d.z < 20f;
            if (here) { s.visited = true; s.away = 0f; continue; }
            if (!s.visited || Mathf.Abs(d.y) < 2.6f && d.x * d.x + d.z * d.z < 110f) continue;
            s.away += 0.5f;
            if (s.away < 22f || Time.time < nextTurn || InSight(s.home + Vector3.up * 0.5f, 0.3f)) continue;
            s.visited = false; s.away = 0f;
            if (Random.value < 0.35f) continue;
            if (TurnToDoor(s)) { nextTurn = Time.time + Random.Range(40f, 100f); turned++; }
        }
    }

    private bool TurnToDoor(Seat s)
    {
        DoorController door = null; float least = 120f;
        foreach (DoorController d in doors)
        {
            if (d == null || Mathf.Abs(d.transform.position.y - s.home.y) > 3f) continue;
            float q = (d.transform.position - s.home).sqrMagnitude;
            if (q < least && q > 2f) { least = q; door = d; }
        }
        if (door == null) return false;
        Vector3 to = door.transform.position - s.home; to.y = 0f;
        Vector3 f = s.rest * s.front; f.y = 0f;
        Quaternion turn = Quaternion.FromToRotation(f.normalized, to.normalized) * s.rest;
        Collider own = s.t.GetComponent<Collider>();
        Vector3 half = Vector3.Scale(s.box.extents, s.t.lossyScale) * 0.92f; half = new Vector3(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z));
        // where it stands, or a little nearer to the door - but never inside a table or a wall
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = s.home + to.normalized * (i * 0.28f);
            Vector3 c = p + turn * Vector3.Scale(s.box.center, s.t.lossyScale) + Vector3.up * 0.05f;
            bool free = true;
            foreach (Collider o in Physics.OverlapBox(c, half, turn, ~0, QueryTriggerInteraction.Ignore))
                if (o != own && o.bounds.max.y > s.home.y + 0.12f && o.GetComponentInParent<PlayerController>() == null) { free = false; break; }
            if (!free) continue;
            s.t.SetPositionAndRotation(p, turn);
            return true;
        }
        return false;
    }
}
