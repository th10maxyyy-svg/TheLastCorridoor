using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// THE DIRECTOR BEHIND THE JOKER (the idea is known from "Alien: Isolation").
/// The joker himself only knows what he sees and hears. This second mind knows where the player is, but it never tells
/// him the exact place - it only decides in WHICH PART of the building he strolls:
///   MENACE rises while he is near the player (fast when the player can see him) and sinks when he is far away
///   FULL   -> he has been a threat long enough: he goes "backstage", far away, and the player can breathe again
///   LOW    -> nothing has happened for a while: he is led back towards the player
/// So the fear comes in waves instead of a constant noise. Now and then he RUNS a stretch: steps race through the dark
/// corridors, a giggle - and nobody can say where he is now. Or he drags his pipe along the wall.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(EnemyAI))]
public class JokerMind : MonoBehaviour
{
    [Header("Menace (0 = forgotten, 1 = the player needs a break)")]
    [Range(0f, 1f)] public float menace;
    [Tooltip("Seconds in the player's sight until the menace is full")]
    public float secondsSeen = 14f;
    [Tooltip("Seconds near the player (but unseen) until the menace is full")]
    public float secondsNear = 45f;
    [Tooltip("Seconds far away until it is gone again")]
    public float secondsToForget = 40f;
    [Tooltip("How long he stays backstage (seconds, from - to)")]
    public Vector2 backstage = new Vector2(24f, 42f);

    [Header("Where he strolls (metres from the player)")]
    public Vector2 hungry = new Vector2(5f, 12f);
    public Vector2 normal = new Vector2(9f, 19f);
    public Vector2 away = new Vector2(24f, 42f);

    [Header("Sudden runs through the dark")]
    [Range(0f, 1f)] public float runChance = 0.3f;

    [Header("The pipe on the wall")]
    public AudioSource noise;
    public AudioClip[] pipe;
    public Vector2 pipeEvery = new Vector2(55f, 110f);

    [Header("He shows himself just for fun (JokerTorment.TryShow)")]
    public Vector2 showEvery = new Vector2(38f, 70f);

    public bool Backstage => Time.time < backstageUntil;

    private EnemyAI ai;
    private NavMeshAgent agent;
    private Transform player;
    private float backstageUntil, nextLook, nextPipe, nextShow;
    private JokerTorment torment;
    private bool seen;
    private int lastPipe;
    private NavMeshPath path;

    void Awake()
    {
        ai = GetComponent<EnemyAI>();
        agent = GetComponent<NavMeshAgent>();
        path = new NavMeshPath();
        torment = GetComponent<JokerTorment>();
        nextShow = Time.time + 30f;
        nextPipe = Time.time + Random.Range(30f, 60f);
    }

    void Update()
    {
        if (player == null)
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return;
            player = pc.transform;
        }
        float d = Vector3.Distance(transform.position, player.position);
        if (Time.time >= nextLook)
        {
            nextLook = Time.time + 0.25f;
            seen = d < 24f && PlayerSees();
        }
        bool hunting = ai.State == EnemyAI.AIState.Chase || ai.State == EnemyAI.AIState.Torment;
        if (hunting || seen) menace += Time.deltaTime / secondsSeen;
        else if (d < 13f) menace += Time.deltaTime / secondsNear;
        else menace -= Time.deltaTime / secondsToForget;
        menace = Mathf.Clamp01(menace);

        if (menace >= 1f && ai.State == EnemyAI.AIState.Patrol && !Backstage) GoBackstage();
        Pipe(d);
        if (torment != null && Time.time >= nextShow && !Backstage && !seen && ai.State == EnemyAI.AIState.Patrol)
            nextShow = Time.time + (torment.TryShow() ? Random.Range(showEvery.x, showEvery.y) : 1.5f);
    }

    /// <summary>He has had his fun and leaves for a while.</summary>
    public void GoBackstage(float seconds = 0f)
    {
        backstageUntil = Time.time + (seconds > 0f ? seconds : Random.Range(backstage.x, backstage.y));
        menace = 0f;
        ai.NewPatrolTarget();
    }

    private void Pipe(float d)
    {
        if (noise == null || pipe == null || pipe.Length == 0) return;
        if (noise.isPlaying && ai.State != EnemyAI.AIState.Patrol) noise.volume = Mathf.MoveTowards(noise.volume, 0f, Time.deltaTime * 2f);
        if (Time.time < nextPipe || ai.State != EnemyAI.AIState.Patrol || seen || d < 6f || d > 24f || agent.velocity.magnitude < 0.5f || agent.velocity.magnitude > 2.6f) return;
        if (Mathf.Abs(player.position.y - transform.position.y) > 2.6f) return;
        nextPipe = Time.time + Random.Range(pipeEvery.x, pipeEvery.y);
        noise.clip = pipe[lastPipe++ % pipe.Length];
        noise.volume = 0.8f;
        noise.Play();
    }

    /// <summary>Is he in the player's picture, with nothing in between?</summary>
    public bool PlayerSees()
    {
        Camera c = Camera.main;
        if (c == null) return false;
        Vector3 chest = transform.position + Vector3.up * 1.2f, to = chest - c.transform.position;
        if (Vector3.Dot(c.transform.forward, to.normalized) < 0.6f) return false;
        return ai.ClearLineToPlayer;
    }

    /// <summary>Picks the next place he strolls to. False = no good place found (EnemyAI uses its own way).</summary>
    public bool Choose(out Vector3 place, out bool run)
    {
        place = transform.position; run = false;
        if (player == null || agent == null || !agent.isOnNavMesh) return false;
        Vector2 ring = Backstage ? away : menace < 0.35f ? hungry : normal;
        for (int i = 0; i < 14; i++)
        {
            Vector2 c = Random.insideUnitCircle.normalized * Random.Range(ring.x, ring.y);
            Vector3 p = player.position + new Vector3(c.x, 0f, c.y);
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
            if (!ai.CanPatrolTo(hit.position)) continue;
            if (!Backstage && Mathf.Abs(hit.position.y - player.position.y) > 2.6f) continue;
            if ((hit.position - transform.position).sqrMagnitude < 9f) continue;
            if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            place = hit.position;
            float d = Vector3.Distance(transform.position, player.position);
            run = !seen && d > 8f && (Backstage || Random.value < runChance);
            if (run && !Backstage) ai.Say(JokerVoice.Line.Chuckle);
            return true;
        }
        return false;
    }
}
