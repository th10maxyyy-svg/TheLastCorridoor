using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// THE BIG SCARES. Rules (what makes a jump scare work is what comes BEFORE it):
///   - never while the joker is hunting or near, never in the first minute, and always a long pause between two of them
///   - the player's mind is on something else (a note, a key, a door), it gets quiet - then it happens
///   - every kind happens only a few times per game (saved), so nobody can learn it. Some are only a threat: nothing comes
///   NeckWhisper  after he has used something: "Behind you." - whoever turns round looks into the joker's face
///   DoorFace     he opens a door and the joker stands right behind it
///   Lift         the dead lift on the ground floor: somebody stands in the cabin
///   LampDies     the lamps die, somebody breathes; when the light is back a grinning face is there: "Boo."
///   Pounding     fists hammer against the closed door the player walks past
///   Rush         boots race up from behind, the lamps flicker, they run right through him - and nobody is there
///   Hands        two long hands close over the player's eyes from behind. "Shhh... don't move." Then they are gone
///   Ceiling      something creaks above; the lamps die; when they are back he hangs there head down: "Boo."
///   DoorSlam     the player opens a door - a hand pulls it shut again right in front of his nose. "WRONG WAY!"
///   Ball         a red ball rolls out of the dark up to his feet. Whoever looks up sees who has thrown it
///   Message      the objective in the corner is suddenly not the objective any more
/// The figure is a hallucination (JokerPhantom.Create): the real joker is somewhere else in the building.
/// </summary>
public partial class BigScares : MonoBehaviour
{
    public enum Kind { NeckWhisper, DoorFace, LampDies, Pounding, Rush, Hands, Ceiling, DoorSlam, Ball, Message, Closer, Lift }

    [Header("Pacing (seconds)")]
    public float firstAfter = 70f;
    public float pause = 72f;
    [Tooltip("The real joker must be at least this far away (metres)")]
    public float jokerAway = 11f;

    [Header("How often per game")]
    public int neckWhispers = 2, doorFaces = 2, lampDies = 2, poundings = 3, rushes = 2, hands = 2, ceilings = 2, doorSlams = 2, balls = 1, messages = 4, closers = 2, lifts = 1;

    [Header("Sounds")]
    public AudioClip[] stabs;
    public AudioClip[] poundingClips;
    public AudioClip boots, riser, breath;

    /// <summary>A scare is running (the small events of HorrorDirector wait).</summary>
    public static bool Playing { get; private set; }
    public static float LastEnd { get; private set; } = -99f;

    private PlayerController pc;
    private PlayerStats stats;
    private EnemyAI joker;
    private HeadlampController lamp;
    private float next, nextLook;
    private int stab;
    private readonly Dictionary<Kind, float> notBefore = new Dictionary<Kind, float>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Playing = false; LastEnd = -99f; }

    void OnEnable() { DoorController.PlayerOpened += OnDoor; InteractionRaycast.Used += OnUsed; }
    void OnDisable()
    {
        DoorController.PlayerOpened -= OnDoor; InteractionRaycast.Used -= OnUsed;
        if (Playing) { Playing = false; HorrorLights.On(); PlayerFeel.Blackout = 0f; PlayerFeel.SetTerror(0f); }
    }

    void Start() { next = Time.time + firstAfter; }

    // ------------------------------------------------------------------ when
    private bool Find()
    {
        if (pc == null) { pc = FindAnyObjectByType<PlayerController>(); if (pc != null) { stats = pc.GetComponent<PlayerStats>(); lamp = pc.GetComponentInChildren<HeadlampController>(true); } }
        if (joker == null) joker = FindAnyObjectByType<EnemyAI>(FindObjectsInactive.Include);
        return pc != null;
    }

    private bool Calm()
    {
        if (!Find() || pc.isHidden || pc.isDead || pc.isCinematicPlaying || pc.InShow || pc.IsWakingUp || !pc.enabled) return false;
        if (stats != null && stats.IsDead()) return false;
        if (Time.time - JokerTorment.LastEnd < 20f) return false;
        if (KeypadController.IsAnyKeypadOpen || GameUI.IsSummaryOpen || Time.timeScale <= 0f || HorrorLights.Dark) return false;
        if (GameManager.instance != null && GameManager.instance.IsGameOver()) return false;
        if (joker != null && joker.isActiveAndEnabled)
        {
            EnemyAI.AIState s = joker.State;
            if (s == EnemyAI.AIState.Chase || s == EnemyAI.AIState.Torment || s == EnemyAI.AIState.Tease || s == EnemyAI.AIState.CinematicEscape) return false;
            if (Vector3.Distance(joker.transform.position, pc.transform.position) < jokerAway) return false;
        }
        return true;
    }

    private static string Flag(Kind k, int n) => "BigScare_" + k + "_" + n;
    private int Limit(Kind k) => k == Kind.NeckWhisper ? neckWhispers : k == Kind.DoorFace ? doorFaces : k == Kind.LampDies ? lampDies : k == Kind.Pounding ? poundings : k == Kind.Rush ? rushes :
        k == Kind.Hands ? hands : k == Kind.Ceiling ? ceilings : k == Kind.DoorSlam ? doorSlams : k == Kind.Ball ? balls : k == Kind.Closer ? closers : k == Kind.Lift ? lifts : messages;

    /// <summary>One more of this kind in this game?</summary>
    private bool Left(Kind k)
    {
        if (notBefore.TryGetValue(k, out float t) && Time.time < t) return false;
        SaveManager sm = SaveManager.instance;
        return sm == null || !sm.HasFlag(Flag(k, Limit(k)));
    }

    private void Count(Kind k)
    {
        notBefore[k] = Time.time + 260f;
        SaveManager sm = SaveManager.instance;
        if (sm == null) return;
        for (int i = 1; i <= Limit(k); i++) if (!sm.HasFlag(Flag(k, i))) { sm.SetFlag(Flag(k, i)); return; }
    }

    private bool Ready(Kind k) => awake && !Playing && Time.time >= next && Left(k) && Calm();

    private void OnUsed(IInteractable what)
    {
        if (what is DoorController || what is HidingSpot || what is KeypadController) return;
        if (Ready(Kind.Hands) && Random.value < 0.35f) { Run(Kind.Hands, null); return; }
        if (Ready(Kind.NeckWhisper) && Random.value < 0.6f) Run(Kind.NeckWhisper, null);
    }

    private void OnDoor(DoorController d)
    {
        if (d == null || string.IsNullOrEmpty(d.RoomName) || Random.value > 0.6f) return;
        bool face = Ready(Kind.DoorFace), slam = Ready(Kind.DoorSlam);
        if (slam && (!face || Random.value < 0.5f)) Run(Kind.DoorSlam, d);
        else if (face) Run(Kind.DoorFace, d);
    }

    void Update()
    {
        if (Playing || Time.time < next || Time.time < nextLook) return;
        nextLook = Time.time + 0.5f;
        // the first minute after he has woken up belongs to the player (the long film before it does not count)
        if (!awake)
        {
            if (Find() && !pc.isCinematicPlaying && !pc.IsWakingUp && pc.enabled) { awake = true; next = Mathf.Max(next, Time.time + firstAfter); }
            return;
        }
        if (!Calm()) return;

        // walks past a closed door
        if (Left(Kind.Pounding) && pc.GetCurrentSpeed() > 0.5f && Random.value < 0.35f)
            foreach (Collider c in Physics.OverlapSphere(pc.transform.position, 1.9f, ~0, QueryTriggerInteraction.Ignore))
            {
                DoorController d = c.GetComponentInParent<DoorController>();
                if (d == null || d.IsOpen || string.IsNullOrEmpty(d.RoomName)) continue;
                Run(Kind.Pounding, d);
                return;
            }
        bool walks = pc.GetCurrentSpeed() > 0.5f;
        stood = walks ? 0f : stood + 0.5f;
        if (!walks)
        {
            // he stands and thinks (a note, a riddle, a lock): somebody has time to come up behind him
            if (stood > 5f && Left(Kind.Hands) && Random.value < 0.06f) { stood = 0f; Run(Kind.Hands, null); }
            return;
        }
        if (Random.value > 0.03f) return;                          // about every 17 s of calm walking
        Kind[] some = { Kind.Ceiling, Kind.Ball, Kind.Closer, Kind.LampDies, Kind.Rush, Kind.Message };
        int from = Random.Range(0, some.Length);
        for (int i = 0; i < some.Length; i++)
        {
            Kind k = some[(from + i) % some.Length];
            if (!Left(k) || (k == Kind.LampDies && (lamp == null || !lamp.IsOn))) continue;
            Run(k, null);
            return;
        }
    }

    /// <summary>Plays this scare now (also used for testing).</summary>
    public void Run(Kind k, DoorController door)
    {
        if (Playing || !Find()) return;
        StartCoroutine(Play(k, door));
    }

    private IEnumerator Play(Kind k, DoorController door)
    {
        Playing = true;
        Debug.Log("BigScares: " + k);
        switch (k)
        {
            case Kind.NeckWhisper: yield return NeckWhisper(); break;
            case Kind.DoorFace: yield return DoorFace(door); break;
            case Kind.LampDies: yield return LampDies(); break;
            case Kind.Pounding: yield return Pounding(door); break;
            case Kind.Hands: yield return Hands(); break;
            case Kind.Ceiling: yield return Ceiling(); break;
            case Kind.DoorSlam: yield return DoorSlam(door); break;
            case Kind.Ball: yield return Ball(); break;
            case Kind.Message: yield return Message(); break;
            case Kind.Closer: yield return Closer(); break;
            case Kind.Lift: yield return Lift(); break;
            default: yield return Rush(); break;
        }
        if (happened) { Count(k); next = Time.time + pause * Random.Range(0.85f, 1.35f); }
        else next = Time.time + 8f;
        PlayerFeel.SetTerror(0f);
        PlayerFeel.Blackout = 0f;
        HorrorLights.On();
        Playing = false;
        if (happened) LastEnd = Time.time;
    }
    private bool happened, awake;
    private float stood;

    // ------------------------------------------------------------------ the scares
    private IEnumerator NeckWhisper()
    {
        happened = false;
        yield return new WaitForSeconds(Random.Range(0.9f, 1.6f));
        if (!Calm()) yield break;
        Transform eye = Camera.main.transform;
        Vector3 back = -Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
        if (!Floor(pc.transform.position + back * 1.15f, eye.position, out Vector3 at)) yield break;
        JokerPhantom j = JokerPhantom.Create(null);
        if (j == null) yield break;
        happened = true;
        j.Stand(at, eye.position);
        j.Bend = 14f;
        Say("Joker_Behind_01", at + Vector3.up * 1.6f, 1f);
        PlayerFeel.SetTerror(0.6f);
        bool turned = false;
        for (float t = 0f; t < 5.5f && !turned; t += Time.deltaTime)
        {
            // he stays at the neck
            back = -Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
            if (Vector3.Distance(Flat(j.transform.position), Flat(pc.transform.position)) > 1.8f && Floor(pc.transform.position + back * 1.15f, eye.position, out at)) j.Stand(at, eye.position);
            j.FaceTo(eye.position, 12f);
            turned = Vector3.Dot(eye.forward, (j.Head - eye.position).normalized) > 0.55f;
            if (pc.isHidden || pc.isCinematicPlaying || pc.isDead) break;
            yield return null;
        }
        if (turned) yield return InTheFace(j, "Joker_Scare_01");
        else
        {
            Say("Joker_Chuckle_01", j.Head, 0.9f);
            yield return new WaitForSeconds(0.5f);
            Destroy(j.gameObject);
        }
    }

    private IEnumerator DoorFace(DoorController door)
    {
        happened = false;
        Transform eye = Camera.main.transform;
        Collider dc = door.GetComponentInChildren<Collider>();
        Vector3 mid = dc != null ? dc.bounds.center : door.transform.position;
        Vector3 through = Vector3.ProjectOnPlane(mid - pc.transform.position, Vector3.up);
        if (through.magnitude > 3.2f || through.magnitude < 0.2f) yield break;
        // straight through the frame: the wall's own direction, not where the player happens to stand
        Vector3 n = Mathf.Abs(Vector3.Dot(door.transform.forward, through.normalized)) > Mathf.Abs(Vector3.Dot(door.transform.right, through.normalized)) ? door.transform.forward : door.transform.right;
        n = Vector3.ProjectOnPlane(n, Vector3.up).normalized * Mathf.Sign(Vector3.Dot(n, through));
        if (!Floor(new Vector3(mid.x, pc.transform.position.y, mid.z) + n * 1.12f, Vector3.zero, out Vector3 at)) yield break;
        JokerPhantom j = JokerPhantom.Create(null);
        if (j == null) yield break;
        happened = true;
        j.Stand(at, eye.position);
        HorrorLights.Off(at, 7f, false);
        // the door swings - there he is, quite still, one heartbeat long
        yield return new WaitForSeconds(0.38f);
        j.FaceTo(eye.position, 1000f);
        yield return InTheFace(j, "Joker_Scare_02");
    }

    private IEnumerator LampDies()
    {
        happened = false;
        Transform eye = Camera.main.transform;
        Vector3 f = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
        if (!Floor(pc.transform.position + f * 1.7f, eye.position, out Vector3 at)) yield break;
        happened = true;
        yield return HorrorLights.Fail(pc.transform, 15f, null, 3, 0.1f);
        yield return new WaitForSeconds(0.5f);
        HorrorLights.Off(pc.transform.position, 15f, true);
        PlayerFeel.Blackout = 0.6f;
        PlayerFeel.SetTerror(0.6f);
        yield return new WaitForSeconds(0.9f);
        if (breath != null) PlayAt(breath, eye.position - eye.right * 0.5f, 1f, 1.6f);
        yield return new WaitForSeconds(1.5f);
        f = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
        JokerPhantom j = Floor(pc.transform.position + f * 1.15f, eye.position, out at) ? JokerPhantom.Create(null) : null;
        if (j != null) { j.Stand(at, eye.position); j.FaceWeight = 1f; j.FacePoint = EnemyHorrorFX.BeforeTheEyes(eye, 0.56f); }
        yield return null;
        PlayerFeel.Blackout = 0f;
        HorrorLights.On();
        if (j == null) yield break;
        PlayerFeel.Sound(Stab(), 0.9f);
        PlayerFeel.Shake(0.7f);
        PlayerFeel.Gasp();
        Say("Joker_Toy_02", j.Head, 1f);
        for (float t = 0f; t < 0.75f; t += Time.deltaTime) { j.FaceTo(eye.position, 15f); j.FaceWeight = 1f; j.FacePoint = EnemyHorrorFX.BeforeTheEyes(eye, Mathf.Lerp(0.56f, 0.46f, t / 0.75f)); yield return null; }
        yield return HorrorLights.Fail(pc.transform, 15f, () => Destroy(j.gameObject), 1, 0.25f);
    }

    private IEnumerator Pounding(DoorController door)
    {
        happened = false;
        if (poundingClips == null || poundingClips.Length == 0) yield break;
        happened = true;
        AudioClip c = poundingClips[Random.Range(0, poundingClips.Length)];
        Collider dc = door.GetComponentInChildren<Collider>();
        Vector3 at = dc != null ? dc.bounds.center : door.transform.position;
        PlayAt(c, at, 1f, 3f);
        PlayerFeel.Shake(0.6f);
        PlayerFeel.Gasp();
        PlayerFeel.SetTerror(0.7f);
        // the door really shakes in its frame
        Transform d = door.transform;
        for (float t = 0f; t < Mathf.Min(5f, c.length); t += 0.2f)
        {
            if (door.IsOpen) break;
            if (Vector3.Distance(pc.transform.position, at) < 5f) PlayerFeel.Shake(0.32f);
            door.Rattle(Random.Range(0.5f, 1.3f) * (Random.value < 0.5f ? -1f : 1f));
            yield return new WaitForSeconds(0.2f);
        }
        yield return new WaitForSeconds(1.2f);
        if (!door.IsOpen) Say("Joker_Hide_02", at, 1f);
        yield return new WaitForSeconds(1.5f);
    }

    private IEnumerator Rush()
    {
        happened = false;
        if (boots == null) yield break;
        // the way he "comes": from a place far behind the player, along the floor
        Transform eye = Camera.main.transform;
        NavMeshPath path = new NavMeshPath();
        Vector3[] way = null;
        if (!NavMesh.SamplePosition(pc.transform.position, out NavMeshHit me, 2.2f, NavMesh.AllAreas)) yield break;
        for (int i = 0; i < 16 && way == null; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f) * -Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
            if (!NavMesh.SamplePosition(pc.transform.position + dir * Random.Range(13f, 18f), out NavMeshHit h, 3f, NavMesh.AllAreas)) continue;
            if (NavMesh.CalculatePath(h.position, me.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) way = path.corners;
        }
        if (way == null || way.Length < 2) yield break;
        happened = true;
        AudioSource s = PlayAt(boots, way[0], 1f, 2.5f, 34f);
        PlayerFeel.SetTerror(0.65f);
        float total = 0f; for (int i = 1; i < way.Length; i++) total += Vector3.Distance(way[i - 1], way[i]);
        float speed = Mathf.Max(6.5f, total / 3f), run = 0f;
        while (run < total && s != null)
        {
            run += speed * Time.deltaTime;
            float r = run; Vector3 p = way[way.Length - 1];
            for (int i = 1; i < way.Length; i++) { float l = Vector3.Distance(way[i - 1], way[i]); if (r <= l) { p = Vector3.Lerp(way[i - 1], way[i], r / Mathf.Max(0.01f, l)); break; } r -= l; }
            s.transform.position = p + Vector3.up * 0.3f;
            if (total - run < 5f) PlayerFeel.Shake(0.3f * (1f - (total - run) / 5f));
            yield return null;
        }
        // right through him - dark - nothing
        if (s != null) s.Stop();
        PlayerFeel.Shake(0.7f);
        PlayerFeel.Gasp();
        yield return HorrorLights.Fail(pc.transform, 15f, null, 3, 0.4f);
        yield return new WaitForSeconds(2.2f);
        Say("Joker_Chuckle_02", eye.position - eye.forward * 0.8f, 0.9f);
        yield return new WaitForSeconds(1.5f);
    }

    /// <summary>He screams and comes at the eyes; the light dies; he is gone.</summary>
    private IEnumerator InTheFace(JokerPhantom j, string scream)
    {
        Transform eye = Camera.main.transform;
        j.Bend = 0f;
        j.Pose("Mutant Roar", 0.04f, 0.5f);
        PlayerFeel.Sound(Stab(), 1f);
        Say(scream, j.Head, 1f);
        PlayerFeel.SetTerror(1f);
        PlayerFeel.Shake(1f);
        PlayerFeel.Gasp();
        pc.LookAt(() => j != null ? j.Head : eye.position + eye.forward, 0.9f, 16f);
        pc.SlowFor(0.3f, 1.3f);
        Vector3 from = j.transform.position;
        for (float t = 0f; t < 0.85f; t += Time.deltaTime)
        {
            Vector3 f = Vector3.ProjectOnPlane(eye.position - from, Vector3.up);
            Vector3 to = Vector3.Lerp(from, new Vector3(eye.position.x, from.y, eye.position.z) - f.normalized * 0.62f, Mathf.SmoothStep(0f, 1f, t / 0.22f));
            j.transform.position = to;
            j.FaceTo(eye.position, 25f);
            j.FaceWeight = Mathf.SmoothStep(0f, 1f, t / 0.16f);
            j.FacePoint = EnemyHorrorFX.BeforeTheEyes(eye, Mathf.Lerp(0.62f, 0.40f, t / 0.85f)) + Random.insideUnitSphere * 0.012f;
            yield return null;
        }
        yield return HorrorLights.Fail(pc.transform, 15f, () => { if (j != null) Destroy(j.gameObject); }, 1, 0.45f);
        HorrorLights.On();
        PlayerFeel.SetTerror(0.4f);
        yield return new WaitForSeconds(2.5f);
    }

    // ------------------------------------------------------------------ tools
    private AudioClip Stab() => stabs != null && stabs.Length > 0 ? stabs[stab++ % stabs.Length] : null;
    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Is there floor (and, with an eye, a free view) at this place?</summary>
    private static bool Floor(Vector3 p, Vector3 eye, out Vector3 at)
    {
        at = p;
        if (!NavMesh.SamplePosition(p, out NavMeshHit h, 1.4f, NavMesh.AllAreas)) return false;
        if (Vector3.Distance(Flat(h.position), Flat(p)) > 0.45f) return false;
        at = h.position;
        if (Physics.Raycast(at + Vector3.up * 1f, Vector3.down, out RaycastHit f, 2f, ~0, QueryTriggerInteraction.Ignore)) at.y = f.point.y;
        if (eye == Vector3.zero) return true;
        foreach (RaycastHit x in Physics.RaycastAll(eye, at + Vector3.up * 1.5f - eye, Vector3.Distance(eye, at + Vector3.up * 1.5f), ~0, QueryTriggerInteraction.Ignore))
            if (x.collider.GetComponentInParent<PlayerController>() == null) return false;
        return true;
    }

    private void Say(string clip, Vector3 at, float volume)
    {
        AudioClip c = joker != null && joker.Voice != null ? joker.Voice.Named(clip) : null;
        if (c == null) return;
        PlayAt(c, at, volume, 1.5f);
        Subtitles.ForClip(c);
    }

    private static AudioSource PlayAt(AudioClip c, Vector3 at, float volume, float near, float far = 24f)
    {
        GameObject g = new GameObject("Scare Sound");
        g.transform.position = at;
        AudioSource s = g.AddComponent<AudioSource>();
        s.clip = c; s.volume = volume; s.spatialBlend = 1f; s.dopplerLevel = 0f; s.priority = 5;
        s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = near; s.maxDistance = far;
        s.Play();
        Destroy(g, c.length + 0.2f);
        return s;
    }
}
