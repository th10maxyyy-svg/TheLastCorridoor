using UnityEngine;

/// <summary>
/// The joker's body language. The AI decides WHERE he goes, this decides HOW it looks - so the player never knows
/// what comes round the corner next:
///   strolling  his swagger, the crooked clown walk, or the long bent steps of a thief
///   standing   breathing, twitching, ready to jump, rubbing his hands
///   running    a real sprint (JokerRun gives it weight) - and some hunts begin on ALL FOURS before he gets up and runs
///   gestures   Do("Bow"), Do("Twist"), Do("Clap") ... (states made by JokerMovesSetup)
/// The three gait numbers are blend tree parameters of his animator.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(EnemyAI))]
public class JokerBody : MonoBehaviour
{
    public enum Walk { Swagger, Clown, Thief }
    public enum Run { Silly, Upright, AllFours }
    public enum Stand { Breathing, Twitching, Ready, Plotting }

    [Header("Ground speed of each gait at normal playback (metres per second)")]
    public float[] walkSpeed = { 1.24f, 1.23f, 3.25f };
    [System.NonSerialized] public float[] runSpeed = Runs;

    [Header("How often a hunt begins on all fours (then he gets up and runs)")]
    [Range(0f, 1f)] public float fromTheFloor = 0.3f;

    private EnemyAI ai;
    private Animator anim;
    private float walk, run = 1f, stand, walkTo, runTo = 1f, standTo;
    private float forcedUntil;
    private EnemyAI.AIState last;
    private float lowUntil;
    private float nextStand, nextWalk;

    private static readonly int WalkGait = Animator.StringToHash("WalkGait"), RunGait = Animator.StringToHash("RunGait"), IdleGait = Animator.StringToHash("IdleGait");
    private static readonly string[] Joys = { "Laugh Big", "Clap", "Twist", "Arms Back", "Bow", "Wrist" };
    private int joy = -1;

    private UnityEngine.AI.NavMeshAgent agent;

    void Awake() { ai = GetComponent<EnemyAI>(); agent = GetComponent<UnityEngine.AI.NavMeshAgent>(); }

    void OnEnable() { anim = null; }

    private Animator Anim { get { if (anim == null && ai != null) anim = ai.enemyAnimator; return anim; } }

    /// <summary>The scene decides for these seconds, not the dice.</summary>
    public void Use(Walk w, float seconds) { walkTo = (int)w; forcedUntil = Mathf.Max(forcedUntil, Time.time + seconds); }
    public void Use(Run r, float seconds) { runTo = (int)r; forcedUntil = Mathf.Max(forcedUntil, Time.time + seconds); }
    public void Use(Stand s, float seconds) { standTo = (int)s; nextStand = Time.time + seconds; }

    /// <summary>He does this now (a state of his animator). Returns false when the state does not exist.</summary>
    public bool Do(string state, float fade = 0.18f, float offset = 0f)
    {
        if (Anim == null || !anim.isActiveAndEnabled || !anim.HasState(0, Animator.StringToHash(state))) return false;
        anim.speed = 1f;
        anim.CrossFadeInFixedTime(state, fade, 0, offset);
        return true;
    }

    /// <summary>Back to standing (from there his animator goes on by itself).</summary>
    public void Rest(float fade = 0.22f) { Do("Male Standing Pose", fade); }

    /// <summary>He enjoys himself - every time in another way.</summary>
    public string Joy()
    {
        joy = (joy + Random.Range(1, Joys.Length)) % Joys.Length;
        Do(Joys[joy], 0.2f);
        return Joys[joy];
    }

    /// <summary>How fast the running / walking clip moves over the ground right now (EnemyHorrorFX: no sliding feet).</summary>
    public float RunSpeed => At(runSpeed, run);
    public float WalkSpeed => At(walkSpeed, walk);
    public bool Low => run > 1.5f;
    /// <summary>On hands and feet he cannot be as fast as on his legs (the clip would run like a film at the wrong speed).</summary>
    public float MostSpeed => run > 1.02f ? RunSpeed * Mathf.Lerp(1.35f, 1.95f, run - 1f) : 99f;

    private static readonly float[] Walks = { 1.24f, 1.23f, 3.25f }, Runs = { 5.6f, 8.0f, 2.9f };
    private static readonly int WalkState = Animator.StringToHash("Walking"), RunState = Animator.StringToHash("Run"), CreepState = Animator.StringToHash("Creep Walk");
    /// <summary>Ground speed of the walking or running clip an animator plays now; 0 = he does not walk (works for every double of him).</summary>
    public static float Natural(Animator a)
    {
        AnimatorStateInfo i = a.IsInTransition(0) ? a.GetNextAnimatorStateInfo(0) : a.GetCurrentAnimatorStateInfo(0);
        if (i.shortNameHash == WalkState) return At(Walks, a.GetFloat(WalkGait));
        if (i.shortNameHash == RunState) return At(Runs, a.GetFloat(RunGait));
        return i.shortNameHash == CreepState ? 1.95f : 0f;
    }

    private static float At(float[] s, float g)
    {
        int i = Mathf.Clamp(Mathf.FloorToInt(g), 0, s.Length - 2);
        return Mathf.Lerp(s[i], s[i + 1], g - i);
    }

    void Update()
    {
        if (ai == null || Anim == null || !anim.isActiveAndEnabled) return;
        // a scene (film, wake-up, the gate) has switched his mind off and sets the gait itself
        if (!ai.enabled) { walk = anim.GetFloat(WalkGait); run = anim.GetFloat(RunGait); stand = anim.GetFloat(IdleGait); return; }
        EnemyAI.AIState s = ai.State;
        bool free = Time.time >= forcedUntil;
        if (free)
        {
            if (s == EnemyAI.AIState.Chase)
            {
                if (last != EnemyAI.AIState.Chase) lowUntil = Random.value < fromTheFloor && Far(9f) ? Time.time + Random.Range(1.6f, 2.4f) : 0f;
                runTo = Time.time < lowUntil && Far(4f) ? 2f : 1f;
            }
            else if (s != last) runTo = Random.value < 0.35f ? 0f : 1f;
            if (Time.time >= nextWalk)
            {
                nextWalk = Time.time + Random.Range(9f, 18f);
                float r = Random.value;
                walkTo = r < 0.45f ? 1f : 0f;
            }
        }
        if (Time.time >= nextStand)
        {
            nextStand = Time.time + Random.Range(3f, 7f);
            standTo = Random.Range(0, 4);
        }
        last = s;
        float dt = Time.deltaTime;
        walk = Mathf.MoveTowards(walk, walkTo, dt * 2f);
        run = Mathf.MoveTowards(run, runTo, dt * 2.6f);
        stand = Mathf.MoveTowards(stand, standTo, dt * 2.5f);
        anim.SetFloat(WalkGait, walk);
        anim.SetFloat(RunGait, run);
        anim.SetFloat(IdleGait, stand);
    }

    void LateUpdate()
    {
        // His legs decide how fast he can be: the first steps are short, on all fours he is slower, before a sharp corner he brakes.
        if (ai == null || !ai.enabled || agent == null || !agent.enabled || Anim == null) return;
        int next = anim.IsInTransition(0) ? anim.GetNextAnimatorStateInfo(0).shortNameHash : anim.GetCurrentAnimatorStateInfo(0).shortNameHash;
        runIn = next == RunState ? runIn + Time.deltaTime : 0f;
        // the hunt goes on while he still laughs or bows: he runs, he does not slide along in his pose
        bool hunts = ai.State == EnemyAI.AIState.Chase && !ai.Savouring && !agent.isStopped && agent.desiredVelocity.sqrMagnitude > 4f;
        posing = hunts && next != RunState && next != WalkState && next != CreepState && next != Swipe && next != Slam && next != Yell && next != Stood ? posing + Time.deltaTime : 0f;
        if (posing > 0.1f) { posing = 0f; anim.speed = 1f; anim.CrossFadeInFixedTime(RunState, 0.2f); }
        Vector3 v = agent.velocity;
        float now = v.magnitude;
        if (now < 2.4f) return;
        float most = Mathf.Min(MostSpeed, Mathf.Lerp(2.4f, 10.5f, runIn / 0.6f));
        Vector3 to = agent.desiredVelocity;
        if (to.sqrMagnitude > 1f) most = Mathf.Min(most, Mathf.Lerp(10.5f, 5.2f, Mathf.InverseLerp(20f, 100f, Vector3.Angle(transform.forward, to))));
        if (now > most) agent.velocity = v * (Mathf.MoveTowards(now, most, 30f * Time.deltaTime) / now);
    }
    private float runIn, posing;
    private static readonly int Swipe = Animator.StringToHash("Hell Slammer A"), Slam = Animator.StringToHash("Slam"), Yell = Animator.StringToHash("Standing Yell"), Stood = Animator.StringToHash("Male Standing Pose");

    private bool Far(float metres)
    {
        Camera c = Camera.main;
        return c != null && (c.transform.position - transform.position).sqrMagnitude > metres * metres;
    }
}
