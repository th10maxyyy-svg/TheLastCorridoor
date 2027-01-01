using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// CAT AND MOUSE. When the joker finds the player he usually does not attack at once - he plays with him first:
///   APPROACH  he only stands there. Every time the lamps fail he is closer. Then he walks around the frozen player,
///             whispers - and gives him a chance: "Go on... run. I will give you three."
///   BEHIND    the lamps fail and he is gone. "Behind you." Whoever turns round has him in his face.
///   STARE     "Don't look away from me." As long as the player looks at him he cannot come closer. Look away and he
///             does. Whoever is brave long enough bores him - he leaves.
///   GRAB      he comes on all fours, takes the player by the throat, lifts him up - "I could end it now..." - drops him
///             and skips away laughing
/// And when nobody is hunting anybody he shows himself, just for fun (JokerMind calls TryShow):
///   DASH      he races across the corridor and is gone
///   WAVE      he steps out of a doorway, waves, and runs away when the player comes nearer
///   DANCE     he dances alone under a dying lamp - until he notices that he is being watched
///   FOLLOW    a second pair of feet walks behind the player. They stop when he stops.
///   FEAST, WALTZ, CORNER, HAUL   he is mad: see JokerMadness.cs
/// Every play ends in a chance: run, hide, use the taser - he waits, then he hunts for real (EnemyAI.Chase).
/// EnemyAI asks TryBegin() when he spots the player; while a play is on, EnemyAI rests in the state Torment.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(EnemyAI))]
public partial class JokerTorment : MonoBehaviour
{
    public enum Play { None, Approach, Behind, Stare, Grab, Dash, Wave, Dance, Follow, Mercy, Feast, Waltz, Corner, Haul, Dinner, Ride }

    [Header("How often")]
    [Tooltip("Seconds after one play before the next one may start (in between he attacks straight away)")]
    public float pause = 55f;
    [Range(0f, 1f)] public float chance = 0.85f;

    [Header("The chance he gives the player")]
    [Tooltip("Seconds of silence after \"One... two...\"")]
    public float headStart = 1.6f;
    [Tooltip("Seconds the fear gives the player strength (faster, no stamina used)")]
    public float adrenaline = 9f;

    [Header("Distances (metres)")]
    public float faceDistance = 1.35f;
    public float circleRadius = 1.75f;

    [Header("Sounds")]
    public AudioClip[] stabs;
    public AudioClip step;

    public Play Current { get; private set; }
    /// <summary>He goes round the player bent forward (EnemyAI picks the creeping walk).</summary>
    public bool Creeping { get; private set; }
    public int Played { get; private set; }
    /// <summary>Time.time when the last play was over (other scares keep their distance).</summary>
    public static float LastEnd { get; private set; } = -99f;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { LastEnd = -99f; }

    private EnemyAI ai;
    private JokerMind mind;
    private NavMeshAgent agent;
    private EnemyHorrorFX fx;
    private JokerBody body;
    private PlayerController pc;
    private PlayerStats stats;
    private float nextAllowed;
    private NavMeshPath path;
    private int turnLine, stab;
    private Play lastPlay, lastShow;
    // the player in his hand (GRAB)
    private bool holding;
    private Transform cam;
    private Vector3 camPos;
    private Quaternion camRot;
    private float fov;
    private StageLight spot;
    private Coroutine running;

    void Awake()
    {
        ai = GetComponent<EnemyAI>();
        mind = GetComponent<JokerMind>();
        agent = GetComponent<NavMeshAgent>();
        body = GetComponent<JokerBody>();
        path = new NavMeshPath();
    }

    void OnDisable() { if (Current != Play.None) CleanUp(); }

    // ------------------------------------------------------------------ may he play?
    public bool TryBegin()
    {
        if (Current != Play.None || Time.time < nextAllowed || !isActiveAndEnabled) return false;
        if (pc == null) { pc = FindAnyObjectByType<PlayerController>(); if (pc != null) stats = pc.GetComponent<PlayerStats>(); }
        if (fx == null) fx = GetComponent<EnemyHorrorFX>();
        if (pc == null || !Free() || Time.time - BigScares.LastEnd < 12f) return false;
        float d = Dist();
        if (d < 2.2f && Played > 0) return false;                   // ran right into him: no games
        if (PathLength() < 0f) return false;                        // cannot reach him
        if (Played > 0 && Random.value > chance) { nextAllowed = Time.time + 40f; return false; }

        Play p = Play.Approach;
        if (Played > 0)
        {
            // never the same one twice in a row
            for (int i = 0; i < 12; i++)
            {
                float r = Random.value;
                p = r < 0.36f ? Play.Grab : r < 0.6f ? Play.Behind : r < 0.82f ? Play.Stare : Play.Approach;
                if (p == lastPlay || (p == Play.Stare && d < 6f) || (p == Play.Behind && d > 16f)) continue;
                break;
            }
        }
        lastPlay = p;
        Begin(p);
        return true;
    }

    /// <summary>He has hurt the player twice in a row (called by EnemyAI): he could end it now, but where is the fun in that?</summary>
    public bool TryMercy()
    {
        if (Current != Play.None || !isActiveAndEnabled) return false;
        if (pc == null) { pc = FindAnyObjectByType<PlayerController>(); if (pc != null) stats = pc.GetComponent<PlayerStats>(); }
        if (!Free()) return false;
        Begin(Play.Mercy);
        return true;
    }

    /// <summary>He shows himself, just to frighten (called by JokerMind while he strolls).</summary>
    public bool TryShow()
    {
        if (Current != Play.None || !isActiveAndEnabled || ai.State != EnemyAI.AIState.Patrol) return false;
        if (pc == null) { pc = FindAnyObjectByType<PlayerController>(); if (pc != null) stats = pc.GetComponent<PlayerStats>(); }
        if (pc == null || !Free() || BigScares.Playing || Time.time - BigScares.LastEnd < 20f || Time.time - LastEnd < 25f) return false;
        if (!Scene(out _, out _, out _)) return false;
        Play p = lastShow;
        // the first times he shows the worst, afterwards anything
        if (Shown < MadFirst.Length) p = MadFirst[Shown];
        else while (p == lastShow) { float r = Random.value; p = r < 0.16f ? Play.Dash : r < 0.28f ? Play.Wave : r < 0.39f ? Play.Dance : r < 0.52f ? Play.Follow : r < 0.66f ? Play.Feast : r < 0.76f ? Play.Waltz : r < 0.84f ? Play.Corner : r < 0.92f ? Play.Haul : Play.Ride; }
        Shown++;
        lastShow = p;
        Begin(p);
        return true;
    }

    /// <summary>Starts this play now.</summary>
    public void Begin(Play p)
    {
        if (Current != Play.None || !isActiveAndEnabled) return;
        if (pc == null) { pc = FindAnyObjectByType<PlayerController>(); if (pc != null) stats = pc.GetComponent<PlayerStats>(); }
        if (fx == null) fx = GetComponent<EnemyHorrorFX>();
        if (pc == null) return;
        Current = p;
        ai.EnterTorment();
        running = StartCoroutine(Run(p));
    }

    private IEnumerator Run(Play p)
    {
        Debug.Log("JokerTorment: plays " + p);
        // showing himself from afar or letting go is no meeting: the next time they meet he still plays first
        bool show = p == Play.Dash || p == Play.Wave || p == Play.Dance || p == Play.Follow || p >= Play.Feast, mercy = p == Play.Mercy;
        float rest = show ? 6f : mercy ? 12f : pause * Random.Range(0.85f, 1.3f);
        if (!show && !mercy) Played++;
        nextAllowed = Mathf.Max(nextAllowed, Time.time + rest);
        IEnumerator act = p == Play.Behind ? Behind() : p == Play.Stare ? Stare() : p == Play.Grab ? Grab() : p == Play.Dash ? Dash() :
                          p == Play.Wave ? Wave() : p == Play.Dance ? DanceAlone() : p == Play.Follow ? Follow() : p == Play.Mercy ? Mercy() :
                          p == Play.Feast ? Feast() : p == Play.Waltz ? Waltz() : p == Play.Corner ? Corner() : p == Play.Haul ? Haul() : p == Play.Dinner ? Dinner() : p == Play.Ride ? Ride() : Approach();
        // (nested steps are run by hand, so a taser hit ends everything at once)
        System.Collections.Generic.Stack<IEnumerator> stack = new System.Collections.Generic.Stack<IEnumerator>();
        stack.Push(act);
        while (stack.Count > 0 && Alive())
        {
            if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
            if (stack.Peek().Current is IEnumerator inner) { stack.Push(inner); continue; }
            yield return stack.Peek().Current;
        }
        CleanUp();
        nextAllowed = Mathf.Max(nextAllowed, Time.time + rest * 0.7f);
    }

    private void CleanUp()
    {
        if (running != null) StopCoroutine(running);
        running = null;
        Current = Play.None;
        Creeping = false;
        faceUntil = 0f;
        if (fx != null) fx.faceWeight = 0f;
        LastEnd = Time.time;
        LetGo();
        Spot(false);
        if (fx != null) { fx.bend = 0f; fx.gesturePace = 1f; fx.owl = -1f; fx.owlTilt = 0f; fx.owlLift = 0f; fx.stepsInScene = false; }
        MadEnd();
        HorrorLights.On();
        PlayerFeel.Blackout = 0f;
        PlayerFeel.SetTerror(0f);
        // the taser, a cinematic... took over: they decide what happens next. Otherwise he must not stay in this state
        if (ai != null && ai.State == EnemyAI.AIState.Torment) ai.LeaveTorment(true, 0f);
    }

    private bool Free() => pc != null && !pc.isHidden && !pc.isDead && !pc.isCinematicPlaying && !pc.InShow && !pc.IsWakingUp && pc.enabled &&
                           (stats == null || !stats.IsDead()) && !KeypadController.IsAnyKeypadOpen && !GameUI.IsSummaryOpen;
    private bool Alive() => ai.State == EnemyAI.AIState.Torment && pc != null && !pc.isDead && (holding || !pc.isCinematicPlaying) && (stats == null || !stats.IsDead());

    // ------------------------------------------------------------------ APPROACH
    private IEnumerator Approach()
    {
        bool first = Played <= 1;
        Stand();
        Spot(true);
        PlayerFeel.SetTerror(0.35f);
        float say = first ? Speak(ai.PeekLine) : Speak("Joker_Spotted_02");
        yield return Hold(Mathf.Max(first ? 2.6f : 1.6f, say * 0.8f));
        if (pc.isHidden) { ai.LeaveTorment(true, 0f); yield break; }

        // every time the light fails he is closer
        int steps = first ? 3 : 2;
        for (int i = 0; i < steps; i++)
        {
            bool last = i == steps - 1;
            float rest = PathLength();
            if (rest < 0f || pc.isHidden) { ai.LeaveTorment(true, 0f); yield break; }
            float to = last ? faceDistance : Mathf.Max(2.7f, rest * 0.5f);
            int pose = i;
            yield return HorrorLights.Fail(pc.transform, 17f, () => { Place(to, pose); Freeze(pose); if (last) Spot(false); }, 2 + i, last ? 0.3f : 0.18f);
            PlayerFeel.SetTerror(last ? 1f : 0.5f + 0.15f * i);
            if (last) { Stab(0.75f); PlayerFeel.Gasp(); PlayerFeel.Shake(0.55f); }
            else if (step != null) AudioSource.PlayClipAtPoint(step, transform.position, 0.8f);
            if (!last) yield return Hold(Mathf.Lerp(1.15f, 0.6f, i / 2f));
        }

        // face to face: the legs do not obey
        pc.SlowFor(0.28f, 6f);
        pc.LookAt(Face, 1.5f, 6f);
        if (fx != null) fx.bend = 16f;
        yield return Hold(Speak("Joker_Toy_01") * 0.55f);
        if (fx != null) fx.bend = 0f;
        yield return Circle(1.6f);
        string[] mean = { "Joker_Toy_03", "Joker_Toy_05", "Joker_Stroll_06" };
        yield return Circle(Speak(mean[turnLine++ % mean.Length]) + 0.4f);
        yield return Chance();
    }

    /// <summary>"Go on... run. I will give you three. One... two..."  - and then he comes.</summary>
    private IEnumerator Chance()
    {
        Stand();
        pc.Adrenaline(adrenaline);
        PlayerFeel.SetTerror(0.7f);
        float len = Speak("Joker_Toy_04");
        InteractionRaycast.Notify(stats, "RUN - or hide before he stops counting.", 3.5f);
        yield return Hold(3.1f);
        if (body != null) body.Do("Count", 0.3f, 0.7f);             // one finger... two fingers...
        yield return Hold(Mathf.Max(0.5f, len - 3.1f));
        // the light round him dies while he waits
        HorrorLights.Off(transform.position, 6f, false);
        yield return Hold(headStart);
        HorrorLights.Off(transform.position, 14f, false);
        Stab(0.9f);
        Speak("Joker_Toy_06");
        if (ai.enemyAnimator != null) ai.enemyAnimator.CrossFadeInFixedTime("Mutant Roar", 0.08f, 0, 0.35f);
        PlayerFeel.Shake(0.5f);
        yield return Hold(0.75f);
        HorrorLights.On();
        ai.LeaveTorment(true, 7f);
    }

    // ------------------------------------------------------------------ BEHIND
    private IEnumerator Behind()
    {
        Stand();
        PlayerFeel.SetTerror(0.3f);
        yield return HorrorLights.Fail(pc.transform, 17f, PlaceBehind, 3, 0.35f);
        yield return Hold(0.7f);                                    // nothing. silence.
        Speak("Joker_Behind_01");
        PlayerFeel.SetTerror(0.75f);
        bool turned = false;
        for (float t = 0f; t < 5f && !turned; t += Time.deltaTime)
        {
            if (pc.isHidden) { ai.LeaveTorment(true, 0f); yield break; }
            // he stays at the player's neck, without a sound
            if (Dist() > 1.7f && NavMesh.SamplePosition(BehindPoint(), out NavMeshHit h, 1f, NavMesh.AllAreas)) agent.Warp(h.position);
            FaceNow(12f);
            turned = Looks(0.5f);
            yield return null;
        }
        if (turned)
        {
            InTheFace("Joker_Scare_01");
            yield return Hold(1.15f);
            yield return HorrorLights.Fail(pc.transform, 17f, () => Place(7f, 0), 1, 0.3f);
            pc.Adrenaline(adrenaline);
            Speak(Random.value < 0.5f ? "Joker_Laugh_02" : "Joker_Laugh_01");
            if (body != null) body.Joy();
            yield return Hold(2.6f);
            if (body != null) body.Rest();
            ai.LeaveTorment(true, 5f);
        }
        else
        {
            Speak("Joker_Toy_02");
            yield return Hold(1.2f);
            yield return HorrorLights.Fail(pc.transform, 17f, Vanish, 2, 0.3f);
            ai.LeaveTorment(false, 0f);
            if (mind != null) mind.GoBackstage();
        }
    }

    // ------------------------------------------------------------------ STARE
    private IEnumerator Stare()
    {
        Stand();
        Spot(true);
        PlayerFeel.SetTerror(0.4f);
        pc.LookAt(Face, 0.6f, 3f);
        Speak("Joker_Toy_05");
        InteractionRaycast.Notify(stats, "Do not look away.", 3f);
        yield return Hold(1.2f);
        float seen = 0f, unseen = 0f;
        int pose = 0;
        for (float t = 0f; t < 26f; t += Time.deltaTime)
        {
            if (pc.isHidden || Dist() > 24f) { ai.LeaveTorment(true, 0f); yield break; }
            FaceNow(8f);
            if (Looks(0.7f) && ai.ClearLineToPlayer) { seen += Time.deltaTime; unseen = 0f; }
            else unseen += Time.deltaTime;

            if (seen > 7f)
            {
                // brave: he loses interest
                yield return Hold(Speak("Joker_Toy_03") * 0.9f);
                yield return HorrorLights.Fail(pc.transform, 17f, Vanish, 3, 0.35f);
                ai.LeaveTorment(false, 0f);
                if (mind != null) mind.GoBackstage();
                yield break;
            }
            if (unseen > 0.4f)
            {
                unseen = 0f;
                float rest = PathLength();
                if (rest < 0f) { ai.LeaveTorment(true, 0f); yield break; }
                float to = rest * 0.6f;
                if (to < 1.7f) { yield return Strike(); yield break; }
                Place(to, ++pose);
                if (step != null) AudioSource.PlayClipAtPoint(step, transform.position, 1f);
                PlayerFeel.SetTerror(Mathf.Clamp(1f - to / 14f, 0.45f, 0.9f));
            }
            yield return null;
        }
        ai.LeaveTorment(true, 0f);
    }

    private IEnumerator Strike()
    {
        Place(1.1f, 0);
        for (float t = 0f; t < 1.4f && !Looks(0.45f); t += Time.deltaTime) { FaceNow(20f); yield return null; }
        InTheFace("Joker_Scare_02");
        yield return Hold(0.35f);
        if (stats != null && stats.GetHealth() > 25f) stats.TakeDamage(15f, DamageKind.Clown, transform);
        yield return Hold(0.8f);
        yield return HorrorLights.Fail(pc.transform, 17f, () => Place(8f, 0), 1, 0.3f);
        pc.Adrenaline(adrenaline * 0.6f);
        Speak("Joker_Laugh_01");
        if (body != null) body.Do("Laugh Big", 0.2f, 1.2f);
        yield return Hold(2f);
        if (body != null) body.Rest();
        ai.LeaveTorment(true, 5f);
    }

    // ------------------------------------------------------------------ MERCY
    private static readonly string[] MercyLines = { "Joker_Toy_03", "Joker_Life_2", "Joker_Toy_01", "Joker_Stroll_06" };
    private static readonly string[] MercyMoves = { "Laugh Big", "Bow", "Clap", "Twist" };
    private int mercies;
    private IEnumerator Mercy()
    {
        Stand();
        if (body != null) body.Rest(0.25f);
        PlayerFeel.SetTerror(0.5f);
        Spot(true);
        pc.LookAt(Face, 1.5f, 4.5f);
        // every time in other words, and another way to take his leave
        int k = mercies++ % MercyLines.Length;
        float say = Mathf.Max(2.6f, Speak(MercyLines[k]));
        for (float t = 0f; t < say && !pc.isHidden && Dist() < 9f; t += Time.deltaTime)
        {
            FaceNow(7f);
            // one step back, so that the player sees all of him, and bent down like to a child
            Vector3 off = transform.position - pc.transform.position; off.y = 0f;
            if (off.magnitude < 1.55f && agent.isOnNavMesh) agent.Move((off.sqrMagnitude > 0.01f ? off.normalized : -transform.forward) * 1.5f * Time.deltaTime);
            if (fx != null) fx.bend = 13f * Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 1.2f);
            yield return null;
        }
        if (fx != null) fx.bend = 0f;
        Speak(Random.value < 0.5f ? "Joker_Laugh_02" : "Joker_Laugh_03");
        if (body != null) body.Do(MercyMoves[k], 0.2f, 1.2f);
        yield return Hold(MercyMoves[k] == "Laugh Big" ? 0.9f : 1.5f);
        yield return HorrorLights.Fail(pc.transform, 17f, Vanish, 3, 0.35f);
        if (body != null) body.Rest();
        ai.LeaveTorment(false, 0f, 15f);
        if (mind != null) mind.GoBackstage(Random.Range(16f, 26f));
    }

    // ------------------------------------------------------------------ GRAB
    private IEnumerator Grab()
    {
        PlayerFeel.SetTerror(0.55f);
        Speak(Random.value < 0.5f ? "Joker_Spotted_01" : "Joker_Chase_02");
        if (body != null) body.Use(JokerBody.Run.Upright, 7f);
        bool caught = false;
        Go();
        for (float t = 0f; t < 7f && !caught; t += Time.deltaTime)
        {
            if (pc.isHidden) { ai.LeaveTorment(true, 0f); yield break; }
            agent.speed = Mathf.Min(9.4f, Mathf.Max(6.8f, pc.GetCurrentSpeed() + 3f));
            if (NavMesh.SamplePosition(pc.transform.position, out NavMeshHit h, 2.2f, NavMesh.AllAreas)) ai.RunTo(h.position);
            caught = Dist() < 1.5f && Mathf.Abs(pc.transform.position.y - transform.position.y) < 1.2f && ai.ClearLineToPlayer;
            yield return null;
        }
        if (!caught) { ai.LeaveTorment(true, 3f); yield break; }

        // --- the hand at the throat ---
        Stand();
        if (body != null) { body.Use(JokerBody.Run.Upright, 6f); body.Do("Choke Lift", 0.1f, 1f); }
        holding = true;
        pc.isCinematicPlaying = true;
        cam = Camera.main.transform;
        camPos = cam.localPosition; camRot = cam.localRotation; fov = Camera.main.fieldOfView;
        Vector3 c0 = cam.position; Quaternion q0 = cam.rotation;
        Vector3 dir = pc.transform.position - transform.position; dir.y = 0f;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
        Vector3 from = transform.position, to = new Vector3(pc.transform.position.x, transform.position.y, pc.transform.position.z) - dir * 0.8f;
        Transform hand = Hand();
        Stab(1f);
        PlayerFeel.Shake(1f);
        PlayerFeel.Gasp();
        bool said = false, broke = false;
        const float drop = 3.55f;
        for (float t = 0f; t < drop; t += Time.deltaTime)
        {
            if (fx != null) fx.gesturePace = t < 0.32f ? 1f : 0.24f;      // the arm stays stretched out
            if (t < 0.18f) Put(Vector3.Lerp(from, to, t / 0.18f));
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 14f * Time.deltaTime);
            float lift = Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.75f);
            hand = Hand();
            Vector3 held = hand != null ? hand.position + Vector3.up * 0.27f + dir * 0.1f - transform.right * 0.12f : c0 + Vector3.up * 0.4f;
            held = Clear(c0, held);
            // the feet kick in the air: a slow swing and the trembling of somebody who cannot breathe
            held += (Vector3.Cross(Vector3.up, dir) * Mathf.Sin(t * 5.5f) * 0.035f + Vector3.up * Mathf.Sin(t * 9f) * 0.012f) * lift;
            cam.position = Vector3.Lerp(c0, held, lift);
            Camera.main.fieldOfView = Mathf.Lerp(fov, fov * 0.62f, Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 2.6f));      // the world shrinks to his face
            Quaternion look = Quaternion.LookRotation(Face() - Vector3.up * 0.1f - cam.position) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 4.3f) * 5f * lift);
            cam.rotation = Quaternion.Slerp(q0, look, Mathf.SmoothStep(0f, 1f, t / 0.4f));
            PlayerFeel.Eyes = 0.30f * lift + 0.22f * lift * Mathf.Max(0f, Mathf.Sin(t * 6.5f));   // the picture closes in with every heartbeat
            PlayerFeel.Shake(0.18f * lift);
            if (!said && t > 0.55f) { said = true; Speak("Joker_Toy_03"); }
            if (t > 0.6f && Struggle.Tick(Time.deltaTime)) { broke = true; break; }
            yield return null;
        }
        if (broke) { yield return TornFree(); yield break; }
        // --- dropped like a toy ---
        if (fx != null) fx.gesturePace = 1f;
        if (body != null) body.Do("Choke Lift", 0.08f, 3.68f);
        Vector3 top = cam.position; Quaternion topRot = cam.rotation;
        Vector3 down = Clear(c0, new Vector3(pc.transform.position.x, c0.y - 1.36f, pc.transform.position.z) + dir * 0.3f);
        pc.SetBodyVisible(false);                 // the camera is on the floor: never look at the own body from outside
        if (fx != null) fx.stareAt = cam;         // and he looks down at it, not at the height where the head used to be
        for (float t = 0f; t < 0.34f; t += Time.deltaTime)
        {
            float k = t / 0.34f;
            Camera.main.fieldOfView = Mathf.Lerp(fov * 0.62f, fov, k);
            cam.position = Vector3.Lerp(top, down, k * k);
            cam.rotation = Quaternion.Slerp(topRot, Quaternion.LookRotation(Face() - down) * Quaternion.Euler(0f, 0f, 12f), k);
            yield return null;
        }
        PlayerFeel.Sound(ProcAudio.Thud, 1f);
        PlayerFeel.Shake(1f);
        PlayerFeel.Eyes = 0.8f;
        if (stats != null && stats.GetHealth() > 30f) stats.TakeDamage(12f, DamageKind.Clown, transform);
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            if (fx != null) fx.bend = Mathf.SmoothStep(0f, 30f, t / 0.6f);
            PlayerFeel.Eyes = Mathf.Lerp(0.8f, 0f, t / 0.7f);
            cam.position = down + Vector3.up * Mathf.Sin(t * 4f) * 0.01f;
            cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(Face() - down) * Quaternion.Euler(0f, 0f, 9f), 6f * Time.deltaTime);
            yield return null;
        }
        // --- and off he goes ---
        if (fx != null) fx.bend = 0f;
        Speak("Joker_Laugh_01");
        bool way = Hidden(transform.position, 6f, 26f, out Vector3 goal);
        if (body != null) body.Use(JokerBody.Run.Silly, 6f);
        if (way) { Go(); agent.speed = 6.4f; agent.SetDestination(goal); }
        else if (body != null) body.Do("Laugh Big", 0.2f, 1f);
        Quaternion lie = cam.rotation;
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            Vector3 f = Face() - cam.position;
            if (f.sqrMagnitude > 0.5f) lie = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(f) * Quaternion.Euler(0f, 0f, 9f), 5f * Time.deltaTime);
            cam.rotation = lie;
            yield return null;
        }
        // back on the feet, looking after him
        Vector3 e = cam.rotation.eulerAngles;
        pc.transform.rotation = Quaternion.Euler(0f, e.y, 0f);
        cam.position = down; cam.rotation = lie;
        Vector3 lp = cam.localPosition; Quaternion lq = cam.localRotation;
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.9f);
            cam.localPosition = Vector3.Lerp(lp, camPos, k);
            cam.localRotation = Quaternion.Slerp(lq, camRot, k);
            yield return null;
        }
        LetGo();
        pc.Adrenaline(3f);
        for (float t = 0f; t < 3f && way && Seen(transform.position); t += Time.deltaTime) yield return null;
        if (!way) yield return HorrorLights.Fail(pc.transform, 17f, Vanish, 2, 0.3f);
        ai.LeaveTorment(false, 0f);
        if (mind != null) mind.GoBackstage(16f);
    }

    /// <summary>The player tapped hard enough (Struggle): he tears himself out of the hand, lands on his own feet and has a lead.</summary>
    private IEnumerator TornFree()
    {
        if (fx != null) fx.gesturePace = 1f;
        Speak(Random.value < 0.5f ? "Joker_Hurt_02" : "Joker_Hurt_02b");
        if (body != null) body.Do("Light Hit", 0.07f, 0.35f);
        PlayerFeel.Sound(ProcAudio.Thud, 0.8f);
        PlayerFeel.Gasp();
        PlayerFeel.Shake(0.9f);
        Vector3 from = cam.position, away = pc.transform.position - transform.position; away.y = 0f;
        Quaternion fromRot = cam.rotation;
        away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
        pc.transform.rotation = Quaternion.LookRotation(-away);
        CharacterController cc = pc.GetComponent<CharacterController>();
        Transform up = cam.parent;
        float fovNow = Camera.main.fieldOfView;
        const float fall = 0.5f;
        for (float t = 0f; t < fall; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / fall);
            if (cc != null && cc.enabled) cc.Move((away * 2.1f * (1f - k) + Vector3.down * 2f) * Time.deltaTime);
            // down to the own height, knees give way for a moment
            Vector3 stand = (up != null ? up.TransformPoint(camPos) : from) + Vector3.down * 0.35f * Mathf.Sin(k * Mathf.PI);
            cam.position = Vector3.Lerp(from, stand, 1f - (1f - k) * (1f - k));
            cam.rotation = Quaternion.Slerp(fromRot, (up != null ? up.rotation : pc.transform.rotation) * camRot * Quaternion.Euler(0f, 0f, 7f * Mathf.Sin(k * Mathf.PI)), Mathf.SmoothStep(0f, 1f, k));
            Camera.main.fieldOfView = Mathf.Lerp(fovNow, fov, k);
            PlayerFeel.Eyes = 0.3f * (1f - k);
            yield return null;
        }
        LetGo();
        pc.Adrenaline(4.5f);
        // he holds his hand, surprised - that is the lead
        yield return Hold(1.5f);
        if (body != null) body.Rest(0.25f);
        ai.LeaveTorment(true, 2f);
    }

    /// <summary>The player has his body back.</summary>
    private void LetGo()
    {
        if (!holding) return;
        holding = false;
        if (fx != null && fx.stareAt == cam) fx.stareAt = null;
        if (cam != null) { cam.localPosition = camPos; cam.localRotation = camRot; Camera.main.fieldOfView = fov; }
        if (pc != null && !pc.isDead) pc.SetBodyVisible(true);
        PlayerFeel.Eyes = 0f;
        if (pc != null && !pc.isDead) pc.isCinematicPlaying = false;
    }

    private Transform Hand()
    {
        if (ai.enemyAnimator == null || !ai.enemyAnimator.isHuman) return null;
        Transform l = ai.enemyAnimator.GetBoneTransform(HumanBodyBones.LeftHand), r = ai.enemyAnimator.GetBoneTransform(HumanBodyBones.RightHand);
        return l != null && r != null && l.position.y > r.position.y ? l : r;
    }

    /// <summary>The camera never goes into a wall or the ceiling.</summary>
    private Vector3 Clear(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from; float len = d.magnitude, best = len;
        if (len < 0.01f) return to;
        foreach (RaycastHit h in Physics.SphereCastAll(from, 0.14f, d / len, len, ~0, QueryTriggerInteraction.Ignore))
            if (h.distance > 0f && h.distance < best && !h.transform.IsChildOf(pc.transform) && !h.transform.IsChildOf(transform)) best = h.distance;
        return from + d / len * best;
    }

    // ------------------------------------------------------------------ DASH
    private IEnumerator Dash()
    {
        if (!Scene(out Vector3 a, out Vector3 v, out Vector3 b)) { ai.LeaveTorment(false, 0f); yield break; }
        agent.Warp(a);
        if (body != null) body.Use(Random.value < 0.6f ? JokerBody.Run.AllFours : JokerBody.Run.Silly, 6f);
        Speak(Random.value < 0.5f ? "Joker_Chuckle_01" : "Joker_Laugh_02");
        yield return new WaitForSeconds(0.35f);
        Go();
        agent.autoBraking = false;
        bool startled = false;
        foreach (Vector3 p in new[] { v, b })
        {
            agent.speed = 8.2f;
            agent.SetDestination(p);
            for (float t = 0f; t < 4f && (agent.pathPending || agent.remainingDistance > 0.7f); t += Time.deltaTime)
            {
                if (!startled && Seen(transform.position) && Looks(0.6f)) { startled = true; Stab(0.5f); PlayerFeel.SetTerror(0.5f); PlayerFeel.Gasp(); }
                yield return null;
            }
        }
        agent.autoBraking = true;
        yield return new WaitForSeconds(0.3f);
        ai.LeaveTorment(false, 0f);
        if (mind != null) mind.GoBackstage(9f);
    }

    // ------------------------------------------------------------------ WAVE
    private IEnumerator Wave()
    {
        if (!Scene(out Vector3 a, out Vector3 v, out Vector3 b)) { ai.LeaveTorment(false, 0f); yield break; }
        agent.Warp(a);
        if (body != null) body.Use(JokerBody.Walk.Clown, 12f);
        Go();
        agent.speed = 2.3f;
        agent.SetDestination(v);
        for (float t = 0f; t < 6f && (agent.pathPending || agent.remainingDistance > 0.4f); t += Time.deltaTime)
        {
            if (Dist() < 4.5f) break;
            yield return null;
        }
        Stand();
        Spot(true);
        PlayerFeel.SetTerror(0.3f);
        yield return Hold(0.6f);
        Speak("Joker_Spotted_02");
        if (body != null) body.Do("Wave", 0.25f);
        for (float t = 0f; t < 3.6f && Dist() > 4.2f; t += Time.deltaTime) { FaceNow(6f); yield return null; }
        Spot(false);
        Speak(Random.value < 0.5f ? "Joker_Laugh_01" : "Joker_Laugh_03");
        if (body != null) { body.Rest(0.12f); body.Use(JokerBody.Run.Silly, 6f); }
        Go();
        agent.speed = 6.2f;
        agent.SetDestination(b);
        for (float t = 0f; t < 5f && (agent.pathPending || agent.remainingDistance > 0.6f); t += Time.deltaTime) yield return null;
        ai.LeaveTorment(false, 0f);
        if (mind != null) mind.GoBackstage(9f);
    }

    // ------------------------------------------------------------------ DANCE
    private IEnumerator DanceAlone()
    {
        if (!Scene(out _, out Vector3 v, out Vector3 b)) { ai.LeaveTorment(false, 0f); yield break; }
        yield return HorrorLights.Fail(pc.transform, 20f, () =>
        {
            agent.Warp(v); Stand();
            transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(v - pc.transform.position, Vector3.up));   // his back to the player
            if (body != null) body.Do("Twist", 0.02f);
            Spot(true);
        }, 3, 0.3f);
        Speak("Joker_Whistle_01");
        PlayerFeel.SetTerror(0.3f);
        float watched = 0f;
        for (float t = 0f; t < 14f && watched < 5f && Dist() > 5f; t += Time.deltaTime)
        {
            if (Looks(0.75f)) watched += Time.deltaTime;
            else if (watched > 0.5f && !Looks(0f)) break;           // the player walks away
            yield return null;
        }
        // he has noticed: everything stops
        if (body != null) { body.Rest(0.1f); body.Use(JokerBody.Stand.Twitching, 5f); }
        ai.Voice.Hush();
        PlayerFeel.SetTerror(0.6f);
        yield return new WaitForSeconds(1.1f);
        for (float t = 0f; t < 1.1f; t += Time.deltaTime) { FaceNow(3.2f); yield return null; }
        Speak("Joker_Stroll_06");
        yield return Hold(1.2f);
        if (body != null) body.Do("Bow", 0.25f);
        yield return Hold(2.5f);
        if (Random.value < 0.5f && PathLength() > 0f)
        {
            yield return HorrorLights.Fail(pc.transform, 20f, () => { Spot(false); Place(faceDistance, 0); }, 2, 0.45f);
            InTheFace("Joker_Scare_02");
            yield return Hold(1.1f);
            yield return HorrorLights.Fail(pc.transform, 20f, Vanish, 1, 0.3f);
        }
        else yield return HorrorLights.Fail(pc.transform, 20f, Vanish, 3, 0.4f);
        ai.LeaveTorment(false, 0f);
        if (mind != null) mind.GoBackstage(12f);
    }

    // ------------------------------------------------------------------ FOLLOW
    private IEnumerator Follow()
    {
        // somewhere behind the player, out of his sight
        Vector3 at = Vector3.zero; bool ok = false;
        for (int i = 0; i < 24 && !ok; i++)
        {
            Vector3 back = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * -Flat(Camera.main.transform.forward).normalized;
            if (!NavMesh.SamplePosition(pc.transform.position + back * Random.Range(5.5f, 8f), out NavMeshHit h, 1.5f, NavMesh.AllAreas)) continue;
            at = h.position;
            ok = ai.CanPatrolTo(at) && !InPicture(at) && Way(at, pc.transform.position) is float w && w > 0f && w < 12f;
        }
        if (!ok) { ai.LeaveTorment(false, 0f); yield break; }
        agent.Warp(at);
        if (body != null) body.Use(JokerBody.Walk.Thief, 24f);
        PlayerFeel.SetTerror(0.2f);
        bool seen = false;
        for (float t = 0f; t < 20f && !seen; t += Time.deltaTime)
        {
            if (pc.isHidden) { ai.LeaveTorment(true, 0f); yield break; }
            float d = Dist();
            bool walks = pc.GetCurrentSpeed() > 0.6f && d > 2.2f;
            if (walks)
            {
                if (agent.isStopped) Go();
                agent.speed = Mathf.Clamp(pc.GetCurrentSpeed() * (d > 4f ? 1.25f : 1f), 2.2f, 7f);
                if (NavMesh.SamplePosition(pc.transform.position, out NavMeshHit h, 2.2f, NavMesh.AllAreas)) ai.RunTo(h.position);
            }
            else if (!agent.isStopped) Stand();
            PlayerFeel.SetTerror(Mathf.Lerp(0.2f, 0.55f, t / 12f));
            seen = InPicture(transform.position) && Seen(transform.position);
            if (!seen && t > 13f && d < 3.2f)
            {
                // he never looked back: a breath at his ear
                Stand();
                Speak("Joker_Hide_01");
                yield return Hold(2.2f);
                seen = Looks(0.4f);
                if (!seen) { ai.LeaveTorment(false, 0f); if (mind != null) mind.GoBackstage(9f); yield break; }
            }
            yield return null;
        }
        Stand();
        if (!seen) { ai.LeaveTorment(false, 0f); yield break; }
        // caught in the act: he stands there, quite still
        if (body != null) body.Use(JokerBody.Stand.Ready, 4f);
        if (Dist() < 3.4f) { InTheFace("Joker_Scare_01"); yield return Hold(1.2f); }
        else { Stab(0.8f); PlayerFeel.SetTerror(0.8f); PlayerFeel.Shake(0.4f); PlayerFeel.Gasp(); yield return Hold(1.3f); }
        yield return RunOff(JokerBody.Run.AllFours, 5.6f, "Joker_Chuckle_02");
        ai.LeaveTorment(false, 0f);
        if (mind != null) mind.GoBackstage(12f);
    }

    /// <summary>He turns and runs until he is out of sight.</summary>
    private IEnumerator RunOff(JokerBody.Run how, float speed, string line)
    {
        Speak(line);
        if (!Hidden(transform.position, 5f, 24f, out Vector3 goal)) { yield return HorrorLights.Fail(pc.transform, 17f, Vanish, 2, 0.3f); yield break; }
        if (body != null) { body.Rest(0.1f); body.Use(how, 6f); }
        Go();
        agent.speed = speed;
        agent.SetDestination(goal);
        for (float t = 0f; t < 5f && (agent.pathPending || agent.remainingDistance > 0.6f); t += Time.deltaTime) yield return null;
    }

    // ------------------------------------------------------------------ places
    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Can the player's eyes reach a man who stands here?</summary>
    private bool Seen(Vector3 floor)
    {
        Vector3 eye = Camera.main.transform.position;
        float y = Mathf.Abs(floor.y - transform.position.y) < 0.3f ? floor.y - agent.baseOffset : floor.y;
        return Open(eye, new Vector3(floor.x, y + 1.55f, floor.z)) || Open(eye, new Vector3(floor.x, y + 0.7f, floor.z));
    }

    private bool Open(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        foreach (RaycastHit h in Physics.RaycastAll(a, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!h.transform.IsChildOf(transform) && !h.transform.IsChildOf(pc.transform)) return false;
        return true;
    }

    private bool InPicture(Vector3 p)
    {
        Transform c = Camera.main.transform;
        return Vector3.Dot(Flat(c.forward).normalized, Flat(p - c.position).normalized) > 0.45f;
    }

    private float Way(Vector3 a, Vector3 b)
    {
        if (!NavMesh.SamplePosition(a, out NavMeshHit h1, 2.2f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out NavMeshHit h2, 2.2f, NavMesh.AllAreas)) return -1f;
        if (!NavMesh.CalculatePath(h1.position, h2.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return -1f;
        float l = 0f; Vector3[] c = path.corners;
        for (int i = 1; i < c.Length; i++) l += Vector3.Distance(c[i - 1], c[i]);
        return l;
    }

    /// <summary>A place out of the player's sight that he can run to without passing him.</summary>
    private bool Hidden(Vector3 from, float near, float far, out Vector3 at)
    {
        at = from; float best = 999f;
        Vector3 pl = pc.transform.position;
        for (int i = 0; i < 40; i++)
        {
            Vector2 c = Random.insideUnitCircle.normalized * Random.Range(near, far);
            if (!NavMesh.SamplePosition(from + new Vector3(c.x, 0f, c.y), out NavMeshHit h, 2f, NavMesh.AllAreas) || !ai.CanPatrolTo(h.position)) continue;
            if (Vector3.Distance(Flat(h.position), Flat(pl)) < 6f || SeenFloor(h.position)) continue;
            float w = Way(from, h.position);
            if (w < 0f || w > best || w > 34f) continue;
            bool past = false;
            Vector3[] k = path.corners;
            for (int j = 1; j < k.Length && !past; j++) past = Near(Flat(k[j - 1]), Flat(k[j]), Flat(pl)) < 1.3f;
            if (past) continue;
            best = w; at = h.position;
        }
        return best < 999f;
    }

    private bool SeenFloor(Vector3 floor)
    {
        Vector3 eye = Camera.main.transform.position;
        return Open(eye, floor + Vector3.up * 1.55f) || Open(eye, floor + Vector3.up * 0.7f);
    }

    private static float Near(Vector3 a, Vector3 b, Vector3 p)
    {
        Vector3 d = b - a;
        float t = d.sqrMagnitude < 0.001f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude);
        return Vector3.Distance(p, a + d * t);
    }

    /// <summary>
    /// A small stage in front of the player: v = a place he sees (7 - 15 m away), a and b = two places out of sight close to it.
    /// </summary>
    private bool Scene(out Vector3 a, out Vector3 v, out Vector3 b, float near = 6.5f, float away = 12f)
    {
        a = v = b = Vector3.zero;
        Camera c = Camera.main;
        if (c == null || SeenFloor(transform.position - Vector3.up * agent.baseOffset)) return false;   // he may only disappear from where nobody sees him
        Vector3 fwd = Flat(c.transform.forward).normalized, pl = pc.transform.position;
        for (int i = 0; i < 24; i++)
        {
            Vector3 p = pl + Quaternion.Euler(0f, Random.Range(-1f, 1f) * (12f + i), 0f) * fwd * Random.Range(near, away);
            if (!NavMesh.SamplePosition(p, out NavMeshHit h, 1.2f, NavMesh.AllAreas) || Mathf.Abs(h.position.y - (pl.y - 1f)) > 1.2f) continue;
            if (!ai.CanPatrolTo(h.position) || !Open(c.transform.position, h.position + Vector3.up * 1.55f) || !Open(c.transform.position, h.position + Vector3.up * 0.3f)) continue;
            v = h.position;
            int found = 0; float far = 0f;
            for (int k = 0; k < 16; k++)
            {
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(2.5f, 8f);
                if (!NavMesh.SamplePosition(v + new Vector3(r.x, 0f, r.y), out NavMeshHit q, 1f, NavMesh.AllAreas) || SeenFloor(q.position)) continue;
                float w = Way(q.position, v);
                if (w < 0f || w > 11f) continue;
                if (found == 0) { a = b = q.position; found = 1; }
                else if (Vector3.Distance(a, q.position) > far) { far = Vector3.Distance(a, q.position); b = q.position; found = 2; }
            }
            if (found > 0) return true;
        }
        return false;
    }

    /// <summary>The theatre lamp above him.</summary>
    private void Spot(bool on)
    {
        if (spot == null) { if (!on) return; spot = StageLight.Over(transform); }
        spot.Show(on);
    }

    private void Go()
    {
        Creeping = false;
        if (!agent.isOnNavMesh) return;
        agent.isStopped = false;
        agent.updateRotation = true;
        agent.stoppingDistance = 0f;
    }

    /// <summary>Moves him to this place (same height as he stands).</summary>
    private void Put(Vector3 at)
    {
        if (NavMesh.SamplePosition(at - Vector3.up * agent.baseOffset, out NavMeshHit h, 0.8f, NavMesh.AllAreas)) agent.Warp(h.position);
    }

    /// <summary>Every time the light comes back he stands there in another way.</summary>
    private void Freeze(int i)
    {
        if (body == null) return;
        if (i == 0) { body.Rest(0.02f); body.Use(JokerBody.Stand.Twitching, 6f); }
        else if (i == 1) body.Do("Arms Back", 0.02f, 0.9f);
        else body.Rest(0.02f);
    }

    // ------------------------------------------------------------------ tools
    /// <summary>The full force of a jump scare: he is there, screams, the picture shakes.</summary>
    private float faceStart, faceUntil;
    private void FaceOff() { faceUntil = 0f; if (fx != null) fx.faceWeight = 0f; }

    void LateUpdate()   // before EnemyHorrorFX
    {
        if (fx == null) return;
        bool on = Time.time < faceUntil && Current != Play.None && !HorrorLights.Dark && Camera.main != null;
        if (!on) { if (fx.faceWeight > 0f && Time.time >= faceUntil) fx.faceWeight = 0f; return; }
        float t = Time.time - faceStart;
        fx.faceWeight = Mathf.SmoothStep(0f, 1f, t / 0.14f);
        fx.facePoint = EnemyHorrorFX.BeforeTheEyes(Camera.main.transform, Mathf.Lerp(0.64f, 0.42f, t)) + Random.insideUnitSphere * 0.012f;
    }

    private void InTheFace(string scream)
    {
        // exactly in front of the eyes, as close as the floor allows
        Camera c = Camera.main;
        if (c != null)
        {
            Vector3 f = Vector3.ProjectOnPlane(c.transform.forward, Vector3.up).normalized;
            Vector3 p = new Vector3(c.transform.position.x, transform.position.y, c.transform.position.z) + f * 0.95f;
            if (NavMesh.SamplePosition(p, out NavMeshHit h, 0.6f, NavMesh.AllAreas)) agent.Warp(h.position);
        }
        FaceNow(1000f);
        if (ai.enemyAnimator != null) ai.enemyAnimator.CrossFadeInFixedTime("Mutant Roar", 0.04f, 0, 0.5f);
        faceStart = Time.time; faceUntil = Time.time + 1.3f;
        Speak(scream);
        Stab(1f);
        PlayerFeel.SetTerror(1f);
        PlayerFeel.Shake(1f);
        PlayerFeel.Gasp();
        pc.LookAt(Face, 1f, 14f);
        pc.SlowFor(0.25f, 1.6f);
    }

    private Vector3 Face()
    {
        Transform head = ai.enemyAnimator != null && ai.enemyAnimator.isHuman ? ai.enemyAnimator.GetBoneTransform(HumanBodyBones.Head) : null;
        return head != null ? head.position + Vector3.up * 0.05f : transform.position + Vector3.up * 1.6f;
    }

    private void Stab(float volume)
    {
        if (stabs != null && stabs.Length > 0) PlayerFeel.Sound(stabs[stab++ % stabs.Length], volume);
    }

    private float Speak(string clip) => ai.Voice != null ? Speak(ai.Voice.Named(clip)) : 0f;
    private float Speak(AudioClip clip)
    {
        if (clip == null || ai.Voice == null) return 0f;
        ai.Voice.Speak(clip);
        return clip.length;
    }

    private float Dist() => Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), new Vector3(pc.transform.position.x, 0f, pc.transform.position.z));

    /// <summary>He is in the middle of the player's picture (1 = exactly).</summary>
    private bool Looks(float dot)
    {
        Camera c = Camera.main;
        return c != null && Vector3.Dot(c.transform.forward, (Face() - c.transform.position).normalized) > dot;
    }

    private void Stand()
    {
        Creeping = false;
        if (!agent.isActiveAndEnabled || !agent.isOnNavMesh) return;
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        agent.updateRotation = false;
    }

    private void FaceNow(float speed)
    {
        Vector3 d = pc.transform.position - transform.position; d.y = 0f;
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Mathf.Clamp01(speed * Time.deltaTime));
    }

    private IEnumerator Hold(float seconds)
    {
        for (float t = 0f; t < seconds && Alive(); t += Time.deltaTime) { FaceNow(7f); yield return null; }
    }

    /// <summary>Length of the way to the player, or -1 when there is none.</summary>
    private float PathLength()
    {
        if (!agent.isActiveAndEnabled || !agent.isOnNavMesh) return -1f;
        if (!NavMesh.SamplePosition(pc.transform.position, out NavMeshHit h, 2.2f, NavMesh.AllAreas)) return -1f;
        if (!agent.CalculatePath(h.position, path) || path.status != NavMeshPathStatus.PathComplete) return -1f;
        float l = 0f;
        Vector3[] c = path.corners;
        for (int i = 1; i < c.Length; i++) l += Vector3.Distance(c[i - 1], c[i]);
        return l;
    }

    /// <summary>Puts him on his way to the player, 'rest' metres before him.</summary>
    private void Place(float rest, int pose)
    {
        FaceOff();
        float len = PathLength();
        if (len < 0f) return;
        Vector3 p = transform.position;
        if (len > rest)
        {
            Vector3[] c = path.corners;
            for (int i = c.Length - 1; i > 0; i--)
            {
                float seg = Vector3.Distance(c[i], c[i - 1]);
                if (rest <= seg) { p = Vector3.Lerp(c[i], c[i - 1], rest / Mathf.Max(0.01f, seg)); break; }
                rest -= seg;
            }
        }
        else
        {
            // he is nearer than that: away from the player, where there is floor
            Vector3 away = transform.position - pc.transform.position; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -pc.transform.forward;
            for (int k = 0; k < 8; k++)
            {
                Vector3 q = pc.transform.position + Quaternion.Euler(0f, (k % 2 == 0 ? 1f : -1f) * 25f * (k / 2 + 0.01f), 0f) * away.normalized * rest;
                if (NavMesh.SamplePosition(q, out NavMeshHit h, 1.5f, NavMesh.AllAreas) && agent.CalculatePath(h.position, path) && path.status == NavMeshPathStatus.PathComplete) { p = h.position; break; }
            }
        }
        agent.Warp(p);
        Stand();
        FaceNow(1000f);
        if (fx != null) fx.bend = pose % 3 == 1 ? 34f : pose % 3 == 2 ? 12f : 0f;   // every time he stands there differently
    }

    private Vector3 BehindPoint()
    {
        Camera c = Camera.main;
        Vector3 f = Vector3.ProjectOnPlane(c != null ? c.transform.forward : pc.transform.forward, Vector3.up).normalized;
        return pc.transform.position - f * 1.15f;
    }

    private void PlaceBehind()
    {
        if (NavMesh.SamplePosition(BehindPoint(), out NavMeshHit h, 1.2f, NavMesh.AllAreas)) agent.Warp(h.position);
        Stand();
        FaceNow(1000f);
        if (fx != null) fx.bend = 10f;
    }

    private void Vanish() { ai.SlipAway(18f, 34f); Stand(); }

    /// <summary>He walks round the player, bent, his face always turned to him.</summary>
    private IEnumerator Circle(float seconds)
    {
        if (!agent.isOnNavMesh) yield break;
        Creeping = true;
        agent.isStopped = false;
        agent.updateRotation = true;
        agent.stoppingDistance = 0f;
        float side = Random.value < 0.5f ? 1f : -1f, blocked = 0f;
        for (float t = 0f; t < seconds && Alive(); t += Time.deltaTime)
        {
            agent.speed = Mathf.Max(2.1f, pc.GetCurrentSpeed() + 0.6f);
            Vector3 r = transform.position - pc.transform.position; r.y = 0f;
            if (r.sqrMagnitude < 0.01f) r = pc.transform.forward;
            Vector3 q = pc.transform.position + Quaternion.Euler(0f, 48f * side, 0f) * r.normalized * circleRadius;
            q.y -= 1f;
            if (NavMesh.SamplePosition(q, out NavMeshHit h, 0.9f, NavMesh.AllAreas) && NavMesh.SamplePosition(transform.position - Vector3.up * agent.baseOffset, out NavMeshHit me, 0.9f, NavMesh.AllAreas) && !NavMesh.Raycast(me.position, h.position, out _, NavMesh.AllAreas)) { agent.SetDestination(h.position); blocked = 0f; }
            else { blocked += Time.deltaTime; if (blocked > 0.15f) { side = -side; blocked = -1f; } }
            yield return null;
        }
        Stand();
    }
}
