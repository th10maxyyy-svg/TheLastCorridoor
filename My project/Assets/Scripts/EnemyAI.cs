using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyAI : MonoBehaviour
{
    public enum AIState { Dormant, Patrol, Chase, Search, InvestigateSound, Tease, LeaveTease, VanishAfterKill, Stunned, CinematicEscape, BasementRefuse, Torment }

    [Header("State")]
    [SerializeField] private AIState currentState = AIState.Dormant; // Starts asleep!

    [Header("Detection Settings")]
    [SerializeField] private float detectionRange = 15f;
    [SerializeField] private float fovAngle = 90f;
    [SerializeField] private LayerMask obstacleMask;

    [Header("Speed Settings")]
    [SerializeField] private float patrolSpeed = 2.0f;
    [SerializeField] private float chaseSpeed = 3.5f;

    [Header("Search Settings")]
    [SerializeField] private float searchDuration = 5f;
    [SerializeField] private float searchRadius = 5f;

    [Header("Attack Settings")]
    [SerializeField] private float attackRange = 1.5f;
    [SerializeField] private float damageAmount = 25f;
    [SerializeField] private float attackRate = 1.5f;

    [Header("Audio Settings")]
    [SerializeField] private AudioSource enemyAudioSource;
    [SerializeField] private AudioClip[] footstepSounds;
    [SerializeField] private AudioClip chaseMusic;
    [SerializeField] private AudioClip ambientSound;
    [SerializeField] private AudioClip[] teaseVoiceLines; // Voice lines for teasing the player
    [Tooltip("Clown ke random bolne ke sounds (laughs, grunts) isme dalein")]
    [SerializeField] private AudioClip[] patrolVoiceLines;
    [SerializeField] private float minVoiceDelay = 5f;
    [SerializeField] private float maxVoiceDelay = 15f;
    [SerializeField] private float stepInterval = 0.6f;

    [Header("Animation Settings")]
    [Tooltip("Isme churail (witch) ka 3D model drag karein jis par Animator laga ho")]
    public Animator enemyAnimator;
    [Tooltip("Agar attack ke waqt clown terha (sideways) ho jaye, to yahan 90 ya -90 set karein")]
    public float attackRotationOffset = 90f;
    [Tooltip("Agar enemy hawa mein hai to isay -1.2 ya -1.3 karein taake paon zameen par aa jayen")]
    public float groundOffset = -1.1f;

    [Header("Attack Animation Timing")]
    [Tooltip("Attack clip (Hell Slammer A) shuru hone ke itne seconds baad damage lagta hai. Isay clip ke 'slam' wale moment ke mutabiq set karein.")]
    public float attackHitDelay = 2.15f;
    [Tooltip("Attack animation ki lambai (seconds). Agla attack isse pehle nahi hota, taake animation beech mein restart na ho.")]
    public float attackAnimLength = 2.7f;

    private float stepTimer = 0f;
    private float teaseTimer = 0f; // Timer for how long the enemy teases
    private float nextVoiceTime = 0f; // NEW: Timer for random patrol voices
    private Transform teaseTarget; // Who to look at while teasing
    private Transform teaseLeaveTarget; // Where to go after teasing
    private NavMeshAgent agent;
    private Transform playerTransform;
    private PlayerStats playerStats;

    private Vector3 lastKnownPosition;
    private float searchTimer;
    private float nextAttackTime;
    private Vector3 patrolTarget;
    private bool hasInitializedPatrol = false;
    private float stuckTimer = 0f;
    private Vector3 lastStuckPosition;
    private float ignorePlayerTimer = 0f;
    private float leaveStuckTimer = 0f;
    private bool hasSetLeaveDestination = false;

    // Breadcrumb system for safe teleports
    private System.Collections.Generic.List<Vector3> playerBreadcrumbs = new System.Collections.Generic.List<Vector3>();
    private float breadcrumbTimer = 0f;

    private float navMeshCheckCooldown = 0f;

    [Header("Chase Settings")]
    [Tooltip("Player nazar se ojhal ho jaye to kitne seconds baad enemy chase chhor kar dhoondna shuru kare")]
    [SerializeField] private float loseSightTime = 3f;
    [Tooltip("Attack sirf tab jab player itni height ke farq ke andar ho (warna farsh/chhat ke aar paar maarta tha)")]
    [SerializeField] private float maxAttackHeightDifference = 1.8f;

    [Header("Debug")]
    [Tooltip("Screen par enemy ki debug info dikhaye (sirf testing ke liye)")]
    [SerializeField] private bool showDebugOverlay = false;

    private PlayerController playerController;
    private float lostSightTimer = 0f;
    private float stunEndTime = 0f;
    private bool externallyActivated = false;
    private float playerMissingWarnTime = 0f;

    /// <summary>Inspector values, so the DDA system adjusts around them instead of hard-coded numbers.</summary>
    public float BaseChaseSpeed { get; private set; }
    public float BaseDetectionRange { get; private set; }
    public float BaseSearchDuration { get; private set; }
    public float BaseSearchRadius { get; private set; }

    // ---------------- ADAPTIVE AI (set by PlayerBehaviorTracker, see FYP document Section 7.4) ----------------
    /// <summary>Current aggression level 1 (gentle) to 5 (relentless). 3 = the Inspector values.</summary>
    public int AggressionLevel { get; private set; } = 3;
    private bool hasFavouriteSpot = false;
    private Vector3 favouriteSpot;
    private int searchPhase = 0;          // 0 = go to last known position, 1 = check favourite hiding spot, 2 = sweep around
    private float spotLingerTimer = 0f;
    private bool favouriteChecked = false;

    public AIState State => currentState;

    [Header("Horror Behaviour")]
    [Tooltip("Patrol ke doran kabhi kabhi ruk kar player ki taraf ghoorta aur hansta hai")]
    [SerializeField] private bool stalkPauses = true;
    [Tooltip("Chase mein player se itna faasla rakhta hai (warna model camera ke andar ghus jata tha)")]
    [SerializeField] private float chaseStandOffDistance = 1.1f;

    [Header("Clown Tuning (fast, relentless hunter)")]
    [Tooltip("Attack animation plays this much faster, so the swing is a quick lunge instead of a slow wind-up")]
    public float attackAnimSpeed = 1.7f;
    [Tooltip("Within this distance he senses the player even from behind (but still needs a clear line)")]
    [SerializeField] private float closeSenseRange = 5f;
    [Tooltip("Extra speed multiplier when the player is close (a lunge)")]
    [SerializeField] private float lungeSpeedMultiplier = 1.25f;
    [Tooltip("Extra speed multiplier for a few seconds after waking up / after a stun (rage)")]
    [SerializeField] private float rageSpeedMultiplier = 1.2f;

    // the scene was saved with soft values (walk 1, run 5, 90 degree view): these floors keep him a real threat.
    // Walking pace = the pace of his walk animation (1.25 m/s): he used to glide over the floor at twice the speed of his legs.
    private const float MinPatrolSpeed = 1.6f, MaxPatrolSpeed = 1.9f;    // walk animation plays below Speed 2.5, run above it
    private const float CreepSpeed = 2.4f;                               // bent forward, looking for the player
    private const float UnseenSpeed = 5.2f;                              // far away and out of sight he RUNS: his steps race through the building
    private const float DashSpeed = 5.8f;                                // a sudden run on his stroll (JokerMind)
    private const float MaxHuntSpeed = 9.8f;                             // nothing makes him faster than this (the player sprints 7)
    private const float MinChaseSpeed = 7.2f, MinDetectionRange = 16f, MinFov = 140f, MinAttackRange = 2.0f, MinDamage = 30f, MinLoseSight = 5f;
    private float rageUntil = 0f;
    private float voiceMuteUntil = 0f;   // while set, no random laughs / ambient loop (used around the basement scene)

    // ------------------------------------------------------------------ his voice (see JokerVoice)
    private JokerVoice voice;
    /// <summary>His mouth: all of his lines, sorted by situation.</summary>
    public JokerVoice Voice { get { if (voice == null) voice = GetComponent<JokerVoice>(); return voice; } }

    /// <summary>Says a random line for this situation (only if he is not already talking, unless 'interrupt').</summary>
    public void Say(JokerVoice.Line line, bool interrupt = false)
    {
        if (Voice != null) voice.Say(line, interrupt);
    }

    /// <summary>Says exactly this clip.</summary>
    public void Say(AudioClip clip)
    {
        if (clip == null) return;
        if (Voice != null) voice.Speak(clip);
        else if (enemyAudioSource != null) { enemyAudioSource.PlayOneShot(clip); Subtitles.ForClip(clip); }
    }

    /// <summary>Plays his tease line (used by the ending cinematic).</summary>
    public void PlayTeaseLine()
    {
        if (enemyAudioSource != null) enemyAudioSource.Stop();
        if (teaseVoiceLines != null && teaseVoiceLines.Length > 0) Say(teaseVoiceLines[0]);
    }

    /// <summary>Length of his tease line ("Peek-a-boo, I finally found you"), so the scene can wait until he has finished saying it.</summary>
    public float TeaseDialogueLength
    {
        get { return (teaseVoiceLines != null && teaseVoiceLines.Length > 0 && teaseVoiceLines[0] != null) ? teaseVoiceLines[0].length : 0f; }
    }

    /// <summary>Speed the animator should assume for the attack clip (read by EnemyHorrorFX).</summary>
    public float AttackAnimSpeed => attackAnimSpeed;

    private float nextStalkPauseTime = 0f;
    private float stalkPauseUntil = 0f;
    private float nextSpottedLineTime = 0f;
    private bool saidPeekaboo;
    private float nextTaunt;
    private int strollTurn;
    private float chaseYellUntil = 0f;

    void Awake()
    {
        JokerPhantom.Roomy(gameObject);
        agent = GetComponent<NavMeshAgent>();
        ApplyClownTuning();
        if (BaseChaseSpeed <= 0f) // (may already be set if the adaptive AI configured us while inactive)
        {
            BaseChaseSpeed = chaseSpeed;
            BaseDetectionRange = detectionRange;
            BaseSearchDuration = searchDuration;
            BaseSearchRadius = searchRadius;
        }

        LoadDefaultAudio();
        if (GetComponent<EnemyHorrorFX>() == null) gameObject.AddComponent<EnemyHorrorFX>();
        if (GetComponent<JokerFeet>() == null) gameObject.AddComponent<JokerFeet>();      // no sliding, no sinking into the floor
        if (GetComponent<JokerRun>() == null) gameObject.AddComponent<JokerRun>();        // weight: he leans, he brakes, he snatches
        mind = GetComponent<JokerMind>();
        torment = GetComponent<JokerTorment>();
        body = GetComponent<JokerBody>();

        // Failsafe: Agar user enemy ko disable karna bhool jaye, to game shuru hote hi ye khud chupp jayega!
        // (Lekin agar kisi script ne isay jagane ke liye EnsureActive() call kiya hai to wapas band na ho)
        if (currentState == AIState.Dormant && !externallyActivated)
        {
            gameObject.SetActive(false);
        }
    }

    private void ApplyClownTuning()
    {
        if (!slamOffsetCaptured) { slamRotationOffset = Mathf.DeltaAngle(0f, attackRotationOffset); slamOffsetCaptured = true;   /* BUG FIX: the short way round (he used to spin by 250 degrees) */ } // the scene's value belongs to the clown's own (sideways) slam clip
        attackRotationOffset = 0f;   // the zombie swipe clip already faces forward
        patrolSpeed = Mathf.Clamp(patrolSpeed, MinPatrolSpeed, MaxPatrolSpeed);
        chaseSpeed = Mathf.Max(chaseSpeed, MinChaseSpeed);
        detectionRange = Mathf.Max(detectionRange, MinDetectionRange);
        fovAngle = Mathf.Max(fovAngle, MinFov);
        attackRange = Mathf.Max(attackRange, MinAttackRange);
        damageAmount = Mathf.Max(damageAmount, MinDamage);
        loseSightTime = Mathf.Max(loseSightTime, MinLoseSight);
        searchDuration = Mathf.Max(searchDuration, 8f);
        if (BaseChaseSpeed > 0f) // the adaptive AI configured us before Awake: keep its numbers above the floors too
        {
            BaseChaseSpeed = Mathf.Max(BaseChaseSpeed, MinChaseSpeed);
            BaseDetectionRange = Mathf.Max(BaseDetectionRange, MinDetectionRange);
            BaseSearchDuration = Mathf.Max(BaseSearchDuration, 8f);
        }

        if (agent != null)
        {
            // snappy movement: the default agent accelerates and turns so slowly that he looked heavy and "stuck on rails"
            agent.acceleration = 38f;
            agent.angularSpeed = 720f;
            agent.autoBraking = false;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        }
    }

    /// <summary>
    /// Scene mein enemy ki cheekh / hansi wali lists khali thin (is liye woh bilkul chup tha).
    /// Agar Inspector mein kuch nahi dala gaya to Resources/HorrorAudio se khud bhar lo.
    /// </summary>
    private void LoadDefaultAudio()
    {
        if (teaseVoiceLines == null || teaseVoiceLines.Length == 0)
        {
            teaseVoiceLines = LoadClips("HorrorAudio/Peek_a_boo_I_finally_found", "HorrorAudio/sound_should_be_like_heath_ledg");
        }
        if (patrolVoiceLines == null || patrolVoiceLines.Length == 0)
        {
            patrolVoiceLines = LoadClips("HorrorAudio/oliper18-scary-laugh-377526");
        }
        // his footstep list was empty in the scene, so he walked without a sound - and "listen for his footsteps" is a hint!
        if (footstepSounds == null || footstepSounds.Length == 0) footstepSounds = ProcAudio.HeavySteps;
        if (enemyAudioSource != null)
        {
            // 3D voice so the player can tell WHERE he is in the dark
            enemyAudioSource.spatialBlend = Mathf.Max(enemyAudioSource.spatialBlend, 0.85f);
            enemyAudioSource.rolloffMode = AudioRolloffMode.Linear;
            enemyAudioSource.minDistance = 2f;
            enemyAudioSource.maxDistance = Mathf.Max(enemyAudioSource.maxDistance, 35f);
        }
    }

    private static AudioClip[] LoadClips(params string[] paths)
    {
        System.Collections.Generic.List<AudioClip> clips = new System.Collections.Generic.List<AudioClip>();
        foreach (string p in paths)
        {
            AudioClip c = Resources.Load<AudioClip>(p);
            if (c != null) clips.Add(c);
        }
        return clips.ToArray();
    }

    /// <summary>He spotted the player: start the chase with a "Peek-a-boo... I finally found you!" (not every few seconds).</summary>
    private JokerMind mind;
    private JokerTorment torment;
    /// <summary>"Peek-a-boo... I finally found you" - his very first words to the player.</summary>
    public AudioClip PeekLine { get { saidPeekaboo = true; return teaseVoiceLines != null && teaseVoiceLines.Length > 0 ? teaseVoiceLines[0] : null; } }
    public bool ClearLineToPlayer => HasLineOfSightToPlayer();
    /// <summary>May he stroll to this place? (the basement is closed to him until he has broken in)</summary>
    public bool CanPatrolTo(Vector3 p) => BasementOpenToHim || IsInBasement(transform.position) || !IsInBasement(p);
    public void NewPatrolTarget() { if (currentState == AIState.Patrol && agent != null && agent.isOnNavMesh) { stalkPauseUntil = 0f; GetNewPatrolTarget(); } }

    /// <summary>He starts to play with the player (JokerTorment moves him until LeaveTorment).</summary>
    public void EnterTorment()
    {
        currentState = AIState.Torment;
        stalkPauseUntil = 0f;
        sawPlayerHide = false;
        ResetAnimTriggers();
        if (enemyAudioSource != null) { enemyAudioSource.Stop(); enemyAudioSource.clip = null; }
        if (playerTransform != null) lastKnownPosition = playerTransform.position;
    }

    /// <summary>The play is over: he hunts ('rage' seconds at full speed) or strolls on.</summary>
    public void LeaveTorment(bool hunt, float rage, float blindFor = 6f)
    {
        if (currentState != AIState.Torment) return;
        if (agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = false;
        agent.updateRotation = true;
        if (hunt)
        {
            currentState = AIState.Chase;
            lostSightTimer = 0f;
            if (playerTransform != null) lastKnownPosition = playerTransform.position;
            rageUntil = Time.time + rage;
            nextTaunt = Time.time + Random.Range(2.5f, 4f);
            nextSpottedLineTime = Time.time + 12f;
            nextAttackTime = Time.time + 0.4f;
        }
        else
        {
            currentState = AIState.Patrol;
            ignorePlayerTimer = Mathf.Max(ignorePlayerTimer, blindFor);
            hasInitializedPatrol = false;
        }
    }

    /// <summary>Gone: he is somewhere else in the building, out of the player's sight.</summary>
    public void SlipAway(float from, float to)
    {
        if (playerTransform == null || !agent.isOnNavMesh) return;
        Vector3 pl = playerTransform.position, eye = pl + Vector3.up * 0.7f;
        NavMeshPath path = new NavMeshPath();
        Vector3 feet = NavMesh.SamplePosition(transform.position - Vector3.up * agent.baseOffset, out NavMeshHit me, 1.5f, NavMesh.AllAreas) ? me.position : transform.position;
        for (int i = 0; i < 110; i++)
        {
            // no luck at this distance: look nearer and further away
            float easy = i < 40 ? 0f : (i - 40) / 70f;
            Vector2 c = Random.insideUnitCircle.normalized * Random.Range(Mathf.Lerp(from, 7f, easy), to + easy * 12f);
            if (!NavMesh.SamplePosition(pl + new Vector3(c.x, 0f, c.y), out NavMeshHit hit, 4f, NavMesh.AllAreas) || !CanPatrolTo(hit.position)) continue;
            if (!Physics.Linecast(eye, hit.position + Vector3.up * 1.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (!NavMesh.CalculatePath(hit.position, feet, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            if (agent.Warp(hit.position)) return;
        }
        // the basement is small and full of closed doors: then he is upstairs again, near the way down
        if (!IsInBasement(pl) || !haveAboveBasement) return;
        for (int i = 0; i < 30; i++)
        {
            Vector2 c = Random.insideUnitCircle * (4f + i * 0.4f);
            if (!NavMesh.SamplePosition(lastAboveBasement + new Vector3(c.x, 0f, c.y), out NavMeshHit hit, 2.5f, NavMesh.AllAreas) || IsInBasement(hit.position)) continue;
            if (agent.Warp(hit.position)) return;
        }
    }

    /// <summary>Somewhere else a great scene is played with his double: he is far away and does not care for the player until it is over.</summary>
    public void StandAside(float seconds)
    {
        if (!isActiveAndEnabled || currentState == AIState.Chase || currentState == AIState.Torment) return;
        asideUntil = Time.time + seconds;
        ignorePlayerTimer = Mathf.Max(ignorePlayerTimer, seconds);
        voiceMuteUntil = Mathf.Max(voiceMuteUntil, asideUntil);
        SlipAway(16f, 30f);
        if (currentState != AIState.Patrol) ForcePatrol();
    }
    private float asideUntil;

    private static bool toldLookBack;

    private void BeginChase(bool mayPlay = true)
    {
        if (!toldLookBack && playerController != null && !playerController.isHidden) { toldLookBack = true; InteractionRaycast.Notify(playerStats, "Hold Q to look behind you.", 3f); }
        if (mayPlay && torment != null && Time.time >= voiceMuteUntil && torment.TryBegin()) return;   // cat and mouse first
        currentState = AIState.Chase;
        standing = false;
        if (playerTransform != null) lastKnownPosition = playerTransform.position;
        nextBurst = Time.time + Random.Range(1f, 2f);
        sawPlayerHide = false;
        stalkPauseUntil = 0f;
        nextTaunt = Time.time + Random.Range(3.5f, 6f);
        if (Time.time >= nextSpottedLineTime)
        {
            // the first time: the long "Peek-a-boo... I finally found you"; later one of his short lines
            if (!saidPeekaboo && teaseVoiceLines != null && teaseVoiceLines.Length > 0) { saidPeekaboo = true; Say(teaseVoiceLines[0]); }
            else Say(JokerVoice.Line.Spotted, true);
            nextSpottedLineTime = Time.time + 12f;
            // NO tease pose here: spotting the player only plays his voice - he keeps running straight at them.
            // (The tease / yell pose is reserved for the basement scene, see StartTeasing.)
            rageUntil = Mathf.Max(rageUntil, Time.time + 3f);
        }
    }

    /// <summary>Use this instead of gameObject.SetActive(true) to wake the enemy up.</summary>
    public void EnsureActive()
    {
        externallyActivated = true;
        if (!gameObject.activeSelf) gameObject.SetActive(true);
    }

    /// <summary>After a death-respawn: back on the hunt, but gives the player a few seconds before it can spot them.</summary>
    public void ResumeHuntAfterRespawn(float graceSeconds)
    {
        EnsureActive();
        currentState = AIState.Patrol;
        ignorePlayerTimer = graceSeconds;
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = false;
            agent.speed = patrolSpeed;
        }
        hasInitializedPatrol = false; // picks a fresh patrol target once on the NavMesh
    }

    void OnDisable()
    {
        FreeAfterPull();
        if (underLook != null) SeeUnder(0f, Vector3.zero);
        // If disabled mid-stun the coroutine dies - never leave him frozen/lying down
        if (currentState == AIState.Stunned)
        {
            StandUpFromStun();
            currentState = AIState.Patrol;
        }
        if (agent != null) agent.updateRotation = true;
    }

    void Start()
    {
        // Tareeqa 1: Script se dhoondo
        PlayerStats stats = FindAnyObjectByType<PlayerStats>();
        if (stats != null) playerTransform = stats.transform;

        // Tareeqa 2: Name se dhoondo (Hierarchy mein jo naam hai)
        if (playerTransform == null)
        {
            GameObject p = GameObject.Find("Player");
            if (p != null) playerTransform = p.transform;
        }

        // Tareeqa 3: Tag se dhoondo
        if (playerTransform == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerTransform = p.transform;
        }

        if (playerTransform != null)
        {
            playerStats = playerTransform.GetComponent<PlayerStats>();
            playerController = playerTransform.GetComponent<PlayerController>();
        }

        if (agent != null) agent.speed = patrolSpeed;
        nextVoiceTime = Time.time + Random.Range(minVoiceDelay, maxVoiceDelay);
    }

    void Update()
    {
        if (agent == null) return;

        OpenDoorsOnTheWay();

        if (ignorePlayerTimer > 0)
        {
            ignorePlayerTimer -= Time.deltaTime;
        }

        // Record breadcrumbs every 0.5 seconds
        if (playerTransform != null)
        {
            breadcrumbTimer += Time.deltaTime;
            if (breadcrumbTimer >= 0.5f)
            {
                playerBreadcrumbs.Add(playerTransform.position);
                if (playerBreadcrumbs.Count > 20) // Keep last 10 seconds of positions
                {
                    playerBreadcrumbs.RemoveAt(0);
                }
                breadcrumbTimer = 0f;
            }
        }

        // Safe Check: Agar agent NavMesh par nahi hai to AI run na karein
        if (!agent.isOnNavMesh)
        {
            navMeshCheckCooldown -= Time.deltaTime;

            if (navMeshCheckCooldown <= 0f)
            {
                navMeshCheckCooldown = 1f; // Check once per second, NOT every frame!

                // Try to snap/warp the enemy to the nearest NavMesh point
                NavMeshHit hit;
                if (NavMesh.SamplePosition(transform.position, out hit, 10.0f, NavMesh.AllAreas))
                {
                    agent.Warp(hit.position);
                    Debug.Log("Enemy ko NavMesh par wapas snap kar diya gaya hai.");
                }
                else
                {
                    // Agar floor delete ho chuka hai aur enemy bohat pichay reh gaya hai to usay aagay teleport kar dein
                    if (playerTransform != null && Vector3.Distance(transform.position, playerTransform.position) > 30f)
                    {
                        Debug.Log("Enemy bohat pichay reh gaya tha, teleporting safely using Breadcrumbs.");

                        // Safe Teleport: Player jahan 5-10 second pehle tha, wahan teleport karo!
                        if (playerBreadcrumbs.Count > 5)
                        {
                            Vector3 safePos = playerBreadcrumbs[0]; // Oldest position
                            NavMeshHit tp_hit;
                            if (NavMesh.SamplePosition(safePos, out tp_hit, 5f, NavMesh.AllAreas))
                            {
                                agent.Warp(tp_hit.position);
                                currentState = AIState.Search;
                                ResetSearchPlan();
                                Debug.Log("Enemy safely teleported behind the player.");
                            }
                        }
                    }
                    else
                    {
                        Debug.LogWarning("Enemy is NOT on the NavMesh and can't find a close point!");
                    }
                }
            }
            return; // Jab tak NavMesh na mile, aagay ka code na chalaye
        }

        // Ensure agent is not stopped (unless dormant, teasing or stunned)
        if (agent.isStopped && currentState != AIState.Dormant && currentState != AIState.Tease && currentState != AIState.LeaveTease && currentState != AIState.Stunned && currentState != AIState.VanishAfterKill && currentState != AIState.CinematicEscape && currentState != AIState.BasementRefuse && currentState != AIState.Torment && !Savouring && !standing && !pulling && Time.time >= doorUntil && (playerStats == null || !playerStats.IsDead()))
        {
            agent.isStopped = false;
        }

        // Attack ke waqt rotation band hoti hai - chase ke ilawa har state mein NavMesh ko wapas rotation do (warna enemy ulta chalta tha)
        if (currentState != AIState.Chase && currentState != AIState.Stunned && currentState != AIState.Torment && !agent.updateRotation)
        {
            agent.updateRotation = true;
        }
        if (currentState != AIState.Chase && agent.stoppingDistance != 0f)
        {
            agent.stoppingDistance = 0f; // stand-off distance is only for the chase
        }

        // Animator ki speed update karein (taake walk/run automatically ho)
        if (enemyAnimator != null)
        {
            float animSpeed = agent.velocity.magnitude;
            // his legs begin to run in the moment he WANTS to run (he used to glide half a second before the legs came)
            if (agent.speed > 2.6f && !agent.isStopped && agent.desiredVelocity.sqrMagnitude > 4f) animSpeed = Mathf.Max(animSpeed, 2.7f);
            // Ending cinematic: while he stands screaming, leftover agent velocity must not pull him out of the yell pose
            if (currentState == AIState.CinematicEscape && (cinematicHolding || (hasFlinched && flinchTimer > 0f))) animSpeed = 0f;
            // BUG FIX: he struck while still moving, so the legs took over at once: the player was hurt by a swing nobody saw
            if (Striking) animSpeed = 0f;
            enemyAnimator.SetFloat("Speed", animSpeed);
            enemyAnimator.SetBool(CreepParam, currentState == AIState.Search || (currentState == AIState.Torment && torment != null && torment.Creeping));
        }
        // his running laugh steps back while he says something
        if (enemyAudioSource != null)
            enemyAudioSource.volume = Mathf.MoveTowards(enemyAudioSource.volume, Voice != null && voice.Speaking ? 0.35f : 1f, Time.deltaTime * 3f);

        // Start patrolling once the agent is on the NavMesh
        if (!hasInitializedPatrol)
        {
            if (currentState == AIState.Patrol) GetNewPatrolTarget();
            hasInitializedPatrol = true;
        }

        // Handle game over / player death safely
        if (playerTransform == null)
        {
            if (Time.time >= playerMissingWarnTime)
            {
                Debug.LogWarning("EnemyAI: Player nahi mila! Enemy isliye nahi chal raha.");
                playerMissingWarnTime = Time.time + 5f; // har frame console spam nahi
            }
            return;
        }

        if (playerStats != null && playerStats.IsDead())
        {
            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
            }
            return;
        }

        BasementStory();
        ListenForPlayer();

        switch (currentState)
        {
            case AIState.Dormant:
                // Do absolutely nothing until awakened
                if (agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = true;
                break;
            case AIState.Patrol:
                PatrolBehavior();
                break;
            case AIState.Chase:
                ChaseBehavior();
                break;
            case AIState.Search:
                SearchBehavior();
                break;
            case AIState.InvestigateSound:
                InvestigateSoundBehavior();
                break;
            case AIState.Tease:
                TeaseBehavior();
                break;
            case AIState.LeaveTease:
                LeaveTeaseBehavior();
                break;
            case AIState.VanishAfterKill:
                // Do nothing, just stand still
                break;
            case AIState.Stunned:
                // Frozen by coroutine, do nothing
                break;
            case AIState.CinematicEscape:
                CinematicEscapeBehavior();
                break;
            case AIState.BasementRefuse:
                BasementRefuseBehavior();
                break;
            case AIState.Torment:
                break;   // JokerTorment moves him
        }
    }

    // --- PHASE 4 ESCAPE CINEMATIC LOGIC ---
    private Transform cinematicRunTarget;
    private Transform cinematicRetreatTarget;
    private string cinematicAnimationName;
    private bool hasFlinched = false;
    private float flinchTimer = 0f;

    [Header("Escape Cinematic Tuning")]
    [Tooltip("How close (metres) the enemy gets to the run target before he stops and screams")]
    public float cinematicStopDistance = 2f;
    [Tooltip("When true the ending cinematic plays all enemy voices itself (timed to the animation); he makes no voice of his own")]
    public bool silentCinematicVoice = false;
    [Tooltip("How long he screams at the gate before walking back into the darkness")]
    public float cinematicFlinchDuration = 3f;
    [Tooltip("Run speed multiplier (x chaseSpeed) during the escape cinematic")]
    public float cinematicRunSpeedMultiplier = 1.5f;
    [Tooltip("If > 0 he RUNS back into the darkness at chaseSpeed x this value instead of a slow defeated walk")]
    public float cinematicRetreatSpeedMultiplier = 0f;
    /// <summary>True once the enemy has reached the gate and is screaming/retreating.</summary>
    public bool CinematicHasArrived => hasFlinched;

    public void PlayCinematicEscape(Transform runTarget, Transform retreatTarget, string animationName)
    {
        ResetAnimTriggers();
        // If he was lying on the floor from the taser, stand him up first (otherwise he "runs" frozen and sideways)
        if (currentState == AIState.Stunned) StandUpFromStun();
        StopAllCoroutines(); // no stun / vanish routine may interfere with the ending

        // Chase music and the ambient loop must not play under the ending
        if (enemyAudioSource != null && enemyAudioSource.clip != null)
        {
            enemyAudioSource.Stop();
            enemyAudioSource.clip = null;
        }

        currentState = AIState.CinematicEscape;
        cinematicDestinationSet = false;
        cinematicHolding = false;
        cinematicRunTarget = runTarget;
        cinematicRetreatTarget = retreatTarget;
        cinematicAnimationName = animationName;
        hasFlinched = false;

        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = false;
            agent.speed = chaseSpeed * cinematicRunSpeedMultiplier; // Fast aggressive run towards the door!
            agent.updateRotation = true;
            cinematicDestinationSet = agent.SetDestination(cinematicRunTarget.position);
        }
    }

    private bool cinematicDestinationSet = false;
    private bool cinematicHolding = false;
    private Vector3 cinematicLookPoint;

    /// <summary>
    /// Ending cinematic, part 1: he stands still in the dark, stares at the player and (optionally) screams.
    /// Call PlayCinematicEscape afterwards to make him charge.
    /// </summary>
    public void HoldForCinematic(Vector3 lookPoint, string animTrigger, bool scream)
    {
        ResetAnimTriggers();
        if (currentState == AIState.Stunned) StandUpFromStun();
        StopAllCoroutines();

        if (enemyAudioSource != null && enemyAudioSource.clip != null)
        {
            enemyAudioSource.Stop();
            enemyAudioSource.clip = null;
        }

        currentState = AIState.CinematicEscape;
        cinematicHolding = true;
        hasFlinched = false;
        cinematicLookPoint = lookPoint;

        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        if (enemyAnimator != null && !string.IsNullOrEmpty(animTrigger)) enemyAnimator.SetTrigger(animTrigger);
        if (scream) PlayScream();
    }

    /// <summary>His loud laugh.</summary>
    public void PlayScream() => Say(JokerVoice.Line.Laugh, true);

    private void StandUpFromStun()
    {
        ShowShock(false);
        if (enemyAnimator != null)
        {
            enemyAnimator.speed = 1f;
            if (enemyAnimator.isActiveAndEnabled) enemyAnimator.CrossFadeInFixedTime(IdleState, 0.2f, 0);
        }
        if (agent != null) agent.updateRotation = true;
    }

    private static readonly int CreepParam = Animator.StringToHash("Creep");
    private const string IdleState = "Male Standing Pose";

    [Header("Taser")]
    [Tooltip("Sparks and blue light on his body while the current runs through him")]
    public GameObject shockEffect;
    private CapsuleCollider bodyCollider;
    private float bodyRadius;

    /// <summary>Electric arcs on/off. While he is stunned his collider is slim, so the player can squeeze past him in a corridor.</summary>
    private void ShowShock(bool on)
    {
        if (shockEffect != null) shockEffect.SetActive(on);
        if (bodyCollider == null)
        {
            bodyCollider = GetComponent<CapsuleCollider>();
            if (bodyCollider != null) bodyRadius = bodyCollider.radius;
        }
        if (bodyCollider != null) bodyCollider.radius = on ? Mathf.Min(bodyRadius, 0.2f) : bodyRadius;
    }

    private void CinematicEscapeBehavior()
    {
        // 0. Standing in the dark, staring at the player
        if (cinematicHolding)
        {
            Vector3 dir = cinematicLookPoint - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 4f);
            }
            return;
        }

        if (cinematicRunTarget == null) return;

        // 1. Running towards the light
        if (!hasFlinched)
        {
            // BUG FIX: agar shuru mein agent NavMesh par nahi tha to destination kabhi set nahi hoti thi
            // aur "remainingDistance = 0" ki wajah se wo spawn par hi khara ho kar cheekhne lagta tha.
            if (!cinematicDestinationSet || (!agent.hasPath && !agent.pathPending))
            {
                agent.isStopped = false;
                agent.speed = chaseSpeed * cinematicRunSpeedMultiplier;
                cinematicDestinationSet = agent.SetDestination(cinematicRunTarget.position);
            }

            HandleFootsteps(0.4f); // SOUND SYNC: one footstep per stride of the Run animation (0.63 s cycle, 2 steps)

            Vector3 flat = cinematicRunTarget.position - transform.position;
            flat.y = 0f;
            float arriveDistance = Mathf.Max(cinematicStopDistance, agent.stoppingDistance + 0.1f);
            bool reached = flat.magnitude < arriveDistance ||
                           (cinematicDestinationSet && agent.hasPath && !agent.pathPending && agent.remainingDistance < arriveDistance);

            if (reached)
            {
                // Reached the door, trigger the flinch/scream!
                hasFlinched = true;
                flinchTimer = cinematicFlinchDuration; // Scream at the gate

                if (agent.isActiveAndEnabled && agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                }

                if (enemyAnimator != null && !string.IsNullOrEmpty(cinematicAnimationName))
                {
                    enemyAnimator.SetTrigger(cinematicAnimationName); // Trigger custom user animation
                }

                if (!silentCinematicVoice && teaseVoiceLines != null && teaseVoiceLines.Length > 0) Say(teaseVoiceLines[0]); // Scream sound
            }
        }
        // 2. Screaming at the light
        else if (flinchTimer > 0)
        {
            flinchTimer -= Time.deltaTime;
            if (flinchTimer <= 0)
            {
                // Time to retreat back into the darkness
                if (agent.isActiveAndEnabled && agent.isOnNavMesh && cinematicRetreatTarget != null)
                {
                    agent.isStopped = false;
                    agent.speed = cinematicRetreatSpeedMultiplier > 0f ? chaseSpeed * cinematicRetreatSpeedMultiplier : patrolSpeed; // walk back, or flee in panic
                    agent.SetDestination(cinematicRetreatTarget.position);
                }
            }
        }
        // 3. Retreating
        else
        {
            HandleFootsteps(cinematicRetreatSpeedMultiplier > 0f ? 0.4f : 0.6f); // Slow footsteps (or panicked sprint)
        }
    }

    /// <summary>Puts the model at the right height (used by cinematics that switch his AI off, where LateUpdate no longer does it).</summary>
    public void KeepGrounded()
    {
        if (enemyAnimator == null) return;
        enemyAnimator.transform.localRotation = Quaternion.identity;
        enemyAnimator.transform.localPosition = new Vector3(0f, groundOffset, 0f);
    }

    void LateUpdate()
    {
        if (enemyAnimator != null)
        {
            // The attack clip faces sideways, so the model is turned by 'attackRotationOffset' while it plays.
            // ANIMATION FIX: the turn is now blended together with the Animator transition. Before, it snapped
            // 90 degrees the instant the state changed, which made him pop sideways at the start and end of every attack.
            // only the clown's own SLAM clip faces sideways; the zombie swipe ("Hell Slammer A" state) faces forward
            AnimatorStateInfo cur = enemyAnimator.GetCurrentAnimatorStateInfo(0);
            float weight = cur.IsName("Slam") ? 1f : 0f;
            if (enemyAnimator.IsInTransition(0))
            {
                AnimatorStateInfo next = enemyAnimator.GetNextAnimatorStateInfo(0);
                float k = Mathf.Clamp01(enemyAnimator.GetAnimatorTransitionInfo(0).normalizedTime);
                weight = Mathf.Lerp(weight, next.IsName("Slam") ? 1f : 0f, k);
            }
            enemyAnimator.transform.localRotation = Quaternion.Euler(0f, slamRotationOffset * weight, 0f);

            // Paon ko hawa mein janay se rokne ke liye position bhi lock rakhein
            enemyAnimator.transform.localPosition = new Vector3(0, groundOffset, 0);

            // BUG FIX: the slam clip itself walks two metres forward. He went right through the player, hit the air behind and flew back.
            // He strikes where he stands (the step towards the player is his own, see ChaseBehavior).
            if (weight > 0f && enemyAnimator.isHuman)
            {
                Transform hip = enemyAnimator.GetBoneTransform(HumanBodyBones.Hips);
                Vector3 off = hip.position - transform.position; off.y = 0f;
                hip.position -= off * Mathf.Clamp01(weight * 6f);
            }
        }
    }

    // --- NEW: HEARING SYSTEM (GRANNY STYLE) ---
    private Vector3 soundInvestigationPoint;
    private float soundInvestigateTimer;
    private float currentInvestigateDuration = 3f;

    /// <summary>
    /// Sounds may only pull him away from normal roaming. While asleep, stunned, teasing, chasing,
    /// vanishing or in the ending cinematic a noise must NOT change his state (that used to break the stun & cinematics).
    /// </summary>
    private bool CanBeDistractedByNoise()
    {
        return currentState == AIState.Patrol || currentState == AIState.Search || currentState == AIState.InvestigateSound;
    }

    private float nextListen;
    /// <summary>SPRINTING IS LOUD: running steps can be heard through the rooms around him (walking and crouching cannot).</summary>
    private void ListenForPlayer()
    {
        if (Time.time < nextListen || playerController == null) return;
        nextListen = Time.time + 0.5f;
        if (ignorePlayerTimer > 0f || playerController.isHidden || playerController.isCinematicPlaying || playerController.IsWakingUp) return;
        if (!playerController.IsSprinting || playerController.GetCurrentSpeed() < 4f) return;
        HearNoise(playerTransform.position, SprintHearing);
    }
    private const float SprintHearing = 13f;

    /// <summary>A noise that can only be heard within 'radius' metres.</summary>
    public void HearNoise(Vector3 noiseLocation, float radius)
    {
        if (Vector3.Distance(transform.position, noiseLocation) <= radius) HearNoise(noiseLocation);
    }

    public void HearNoise(Vector3 noiseLocation)
    {
        if (!CanBeDistractedByNoise() || Time.time < asideUntil) return;
        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh) return;

        // Ignore noises from a different floor (e.g. basement vs ground/upper floor)
        if (Mathf.Abs(transform.position.y - noiseLocation.y) > 2.8f) return;

        // Don't hear it if it's too far away
        if (Vector3.Distance(transform.position, noiseLocation) > detectionRange * 2f) return;

        Debug.Log("EnemyAI: Heard a noise! Investigating...");
        if (currentState != AIState.InvestigateSound && Time.time >= nextSearchLine && Time.time >= voiceMuteUntil) { Say(JokerVoice.Line.Search); nextSearchLine = Time.time + Random.Range(6f, 10f); }
        soundInvestigationPoint = noiseLocation;
        currentState = AIState.InvestigateSound;
        currentInvestigateDuration = 3f; // Default search time
        soundInvestigateTimer = 0f;

        NavMeshHit hit;
        if (NavMesh.SamplePosition(noiseLocation, out hit, 5f, NavMesh.AllAreas))
        {
            agent.SetDestination(hit.position);
            agent.speed = chaseSpeed * 0.8f; // Walk fast to the sound, but not full sprint
        }
    }

    public void ForceInvestigate(Vector3 noiseLocation, float searchTime = 15f)
    {
        if (!CanBeDistractedByNoise() || Time.time < asideUntil) return;

        Debug.Log("EnemyAI: FORCED to investigate loud noise!");
        soundInvestigationPoint = noiseLocation;
        currentState = AIState.InvestigateSound;
        currentInvestigateDuration = searchTime; // Custom search time
        soundInvestigateTimer = 0f;

        if (agent == null) agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            NavMeshHit hit;
            if (NavMesh.SamplePosition(noiseLocation, out hit, 5f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                agent.speed = chaseSpeed * 0.9f;
            }
        }
    }

    private float lookFrom;
    private void InvestigateSoundBehavior()
    {
        HandleFootsteps();

        if (CanSeePlayer())
        {
            BeginChase();
            return;
        }

        // Reached the sound location
        if (!agent.pathPending && (agent.remainingDistance < 1f || agent.pathStatus == UnityEngine.AI.NavMeshPathStatus.PathInvalid || !agent.hasPath))
        {
            soundInvestigateTimer += Time.deltaTime;

            // he stands over the place and looks to one side, then to the other
            if (soundInvestigateTimer <= Time.deltaTime * 1.5f) lookFrom = transform.eulerAngles.y;
            float swing = Mathf.Sin(Mathf.Clamp01(soundInvestigateTimer / Mathf.Min(3.4f, currentInvestigateDuration)) * Mathf.PI * 2f) * 75f;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, lookFrom + swing, 0f), 150f * Time.deltaTime);

            // Look around for the specified duration
            if (soundInvestigateTimer > currentInvestigateDuration)
            {
                soundInvestigateTimer = 0f;
                currentState = AIState.Patrol;
                GetNewPatrolTarget();
            }
        }
    }

    public void TakeStun(float duration)
    {
        if (currentState == AIState.Dormant || currentState == AIState.VanishAfterKill || currentState == AIState.CinematicEscape) return;
        if (!gameObject.activeInHierarchy) return;

        // Already stunned: just extend the stun instead of starting a second, conflicting coroutine
        if (currentState == AIState.Stunned)
        {
            stunEndTime = Mathf.Max(stunEndTime, Time.time + duration);
            return;
        }

        stunEndTime = Time.time + duration;
        StartCoroutine(StunRoutine());
    }

    private System.Collections.IEnumerator StunRoutine()
    {
        AIState previousState = currentState;
        currentState = AIState.Stunned;
        ResetAnimTriggers(); // a queued Attack/Tease must not fire the moment he stands up again
        StopAttackSwing();

        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
        agent.updateRotation = false;

        // 1. the current throws him back: he screams and staggers
        ShowShock(true);
        Say(JokerVoice.Line.Hurt, true);
        if (enemyAudioSource != null) { enemyAudioSource.Stop(); enemyAudioSource.clip = null; }
        if (enemyAnimator != null)
        {
            enemyAnimator.speed = 1f;
            enemyAnimator.CrossFadeInFixedTime("Light Hit", 0.05f, 0, 0.35f);
        }
        for (float t = 0f; t < 1.3f && currentState == AIState.Stunned; t += Time.deltaTime)
        {
            if (agent.isActiveAndEnabled && agent.isOnNavMesh) agent.Move(-transform.forward * (0.9f * (1f - t / 1.3f) * Time.deltaTime));
            yield return null;
        }

        // 2. bent double, holding his head, while the current runs through him
        const float bentFrom = 1.0f, bentTo = 4.9f, straighten = 1.6f;
        if (enemyAnimator != null && currentState == AIState.Stunned) enemyAnimator.CrossFadeInFixedTime("Agony", 0.3f, 0, bentFrom);
        float clipTime = bentFrom;
        while (Time.time < stunEndTime - straighten && currentState == AIState.Stunned)
        {
            clipTime += Time.deltaTime;
            if (clipTime > bentTo)
            {
                clipTime = bentFrom;
                if (enemyAnimator != null) enemyAnimator.CrossFadeInFixedTime("Agony", 0.45f, 0, bentFrom);
                Say(JokerVoice.Line.Hurt);
            }
            yield return null;
        }

        // Something else (e.g. the ending cinematic) took over while he was stunned - don't overwrite that state
        if (currentState != AIState.Stunned) { ShowShock(false); yield break; }

        // 3. the current is gone: he straightens up, slowly, and looks for the player
        ShowShock(false);
        if (enemyAnimator != null) enemyAnimator.CrossFadeInFixedTime("Agony", 0.5f, 0, 5.4f);
        Say(JokerVoice.Line.Rise, true);
        while (Time.time < stunEndTime + 0.3f)
        {
            yield return null;
            if (currentState != AIState.Stunned) yield break;
        }
        if (enemyAnimator != null) enemyAnimator.CrossFadeInFixedTime(IdleState, 0.25f, 0);
        agent.updateRotation = true;

        // After the stun he is furious: straight back on the hunt, faster for a few seconds
        if (playerTransform != null)
        {
            currentState = AIState.Chase;
            rageUntil = Time.time + 8f;
            lastKnownPosition = playerTransform.position;
            lostSightTimer = 0f;
            nextAttackTime = Time.time + 0.5f;
        }
        else
        {
            currentState = previousState;
        }

        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = false;
        }
    }

    /// <summary>Cancels a swing that is waiting for its hit moment (stun / cinematic).</summary>
    private void StopAttackSwing()
    {
        // AttackHitRoutine checks the state itself; nothing to stop - this exists so future swing effects can be cancelled here.
    }

    private void PatrolBehavior()
    {
        // far away he hurries (nobody sees it), near the player he takes his time
        bool farAway = playerTransform != null && Vector3.Distance(transform.position, playerTransform.position) > 18f;
        agent.speed = farAway && !StoryKeepsHimCalm ? UnseenSpeed : dashing ? DashSpeed : patrolSpeed;
        if (dashing && playerTransform != null && Vector3.Distance(transform.position, playerTransform.position) < 5f) dashing = false;
        HandleFootsteps();
        StrollVoice();

        ResetAudioToAmbient();

        if (CanSeePlayer())
        {
            Debug.Log("EnemyAI: Player nazar aa gaya, ab Chase karega!");
            BeginChase();
            return;
        }

        // --- STALKING PAUSE: kabhi kabhi ruk kar player ki disha mein ghoorta hai aur hansta hai ---
        if (StalkPause()) return;

        // --- NEVER LOST: if he has been far away / on another floor for too long, he comes to the player's area ---
        if (KeepNearPlayer()) return;

        // --- GRANNY-LIKE WANDER ---
        // Enemy ab har waqt player ke peeche nahi bhagega. Ye randomly patrol karega.

        if (Vector3.Distance(transform.position, lastStuckPosition) < 0.1f)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer > 2f)
            {
                Debug.LogWarning("EnemyAI: Enemy deewar me phans gaya tha (stuck), naya rasta dhoond raha hai.");
                GetNewPatrolTarget();
                stuckTimer = 0f;
            }
        }
        else
        {
            stuckTimer = 0f;
            lastStuckPosition = transform.position;
        }

        // Agar rasta khatam ho jaye, toot jaye, ya pahunch jaye, to naya rasta dhundo
        if (!agent.pathPending && (agent.remainingDistance < 0.5f || agent.pathStatus == NavMeshPathStatus.PathInvalid || !agent.hasPath))
        {
            GetNewPatrolTarget();
        }
    }

    /// <summary>
    /// What he does with his mouth while he strolls through the building: he whistles a few bars of "Pop Goes the Weasel"
    /// (always stopping before the last line), talks to himself, chuckles - then it is quiet for a while.
    /// </summary>
    private void StrollVoice()
    {
        if (Voice == null || voice.Speaking || Time.time < nextVoiceTime || Time.time < voiceMuteUntil) return;
        switch (strollTurn++ % 5)
        {
            case 0: voice.Say(JokerVoice.Line.Whistle); break;
            case 1: voice.Say(JokerVoice.Line.Stroll); break;
            case 2: voice.Say(JokerVoice.Line.Chuckle); break;
            case 3: voice.Say(JokerVoice.Line.Whistle); break;
            default: voice.Say(JokerVoice.Line.Stroll); break;
        }
        nextVoiceTime = Time.time + (voice.mouth != null && voice.mouth.clip != null ? voice.mouth.clip.length : 3f) + Random.Range(minVoiceDelay, maxVoiceDelay);
    }

    // ------------------------------------------------------------------ basement rule + smart escape + doors
    private const float BasementY = -1.5f;   // half way down the stairs: the basement floor is 4 m below the ground floor
    private static bool BasementLeft => SaveManager.instance != null && SaveManager.instance.HasEvent(ObjectiveTracker.DonePrefix + "Basement_Leave");
    private static bool IsInBasement(Vector3 p) => p.y < BasementY;
    private static bool BasementCleared => SaveManager.instance != null &&
        (SaveManager.instance.HasEvent(ObjectiveTracker.DonePrefix + "Basement_Leave") || SaveManager.instance.HasEvent(ObjectiveTracker.DonePrefix + "Generator_Basement"));

    private float trappedTimer;
    private float doorUntil, kickAt;
    private DoorController kickDoor;
    private bool kicked;

    // ------------------------------------------------------------------ basement fake-out
    // After the basement chapter, the FIRST time the player goes back down he stops at the top of the stairs, laughs
    // and walks off - the player thinks out loud that he must be afraid of the basement. It's a lie: from the next
    // visit on he comes down after the player, every single time.
    public const string FlagBasementFakeOut = "Basement_FakeOutDone";
    public const string FlagBasementInvaded = "Basement_Invaded";
    private static bool HasStoryFlag(string f) => SaveManager.instance != null && SaveManager.instance.HasFlag(f);
    private static void SetStoryFlag(string f) { if (SaveManager.instance != null) SaveManager.instance.SetFlag(f); }
    private bool fakeOutVisit;             // this basement visit is the one where he pretends he can't follow
    private Vector3 lastAboveBasement;     // where the player was before going down (the top of the stairs)
    private bool haveAboveBasement;
    private float playerDownTime;
    private Vector3 refuseGate;
    private int refusePhase;
    private float refuseTimer;
    private bool refuseStaged;

    /// <summary>May he go into the basement right now?</summary>
    public bool MayEnterBasement => BasementOpenToHim;
    private bool BasementOpenToHim => BasementCleared && HasStoryFlag(FlagBasementFakeOut) && !fakeOutVisit;

    private void BasementStory()
    {
        if (playerTransform == null) return;
        Vector3 pl = playerTransform.position;
        if (!IsInBasement(pl))
        {
            if (pl.y > 0.5f) { lastAboveBasement = pl; haveAboveBasement = true; }
            fakeOutVisit = false;
            playerDownTime = 0f;
            return;
        }
        playerDownTime += Time.deltaTime;
        if (!BasementLeft) return;   // the first basement chapter: the player has to get out of there once
        if (currentState == AIState.Dormant || currentState == AIState.Stunned || currentState == AIState.CinematicEscape ||
            currentState == AIState.VanishAfterKill || currentState == AIState.Tease || currentState == AIState.LeaveTease) return;

        if (!HasStoryFlag(FlagBasementFakeOut))
        {
            if (currentState == AIState.BasementRefuse) return;
            bool hunting = currentState == AIState.Chase || currentState == AIState.Search || currentState == AIState.InvestigateSound;
            if (hunting || playerDownTime > 6f) BeginBasementRefuse(!hunting);
            return;
        }

        // the second visit: he comes down
        if (!fakeOutVisit && !HasStoryFlag(FlagBasementInvaded) && IsInBasement(transform.position))
        {
            SetStoryFlag(FlagBasementInvaded);
            PlayerMonologue.Say(0.3f,
                "TLC_Player_Basement_Coming|No... no, no, no. He's coming down here!",
                "TLC_Player_Basement_Lied|He was never afraid... He was just playing with me.");
        }
    }

    private void BeginBasementRefuse(bool staged)
    {
        SetStoryFlag(FlagBasementFakeOut);
        fakeOutVisit = true;
        refuseStaged = staged;
        Vector3 pl = playerTransform.position;
        Vector3 gate = haveAboveBasement ? lastAboveBasement : new Vector3(pl.x, 0f, pl.z);
        NavMeshHit hit;
        bool ok = NavMesh.SamplePosition(gate, out hit, 4f, NavMesh.AllAreas) && !IsInBasement(hit.position);
        if (!ok) ok = NavMesh.SamplePosition(new Vector3(gate.x, Mathf.Max(gate.y, 0f), gate.z), out hit, 25f, NavMesh.AllAreas) && !IsInBasement(hit.position);
        refuseGate = ok ? hit.position : transform.position;

        // not around: he turns up (out of sight) a few metres from the stairs
        NavMeshPath path = new NavMeshPath();
        bool canWalk = agent.isOnNavMesh && agent.CalculatePath(refuseGate, path) && path.status == NavMeshPathStatus.PathComplete;
        if (ok && (!canWalk || Vector3.Distance(transform.position, refuseGate) > 30f))
        {
            for (int i = 0; i < 16; i++)
            {
                Vector2 c = Random.insideUnitCircle.normalized * Random.Range(5f, 10f);
                if (!NavMesh.SamplePosition(refuseGate + new Vector3(c.x, 0f, c.y), out NavMeshHit h2, 2.5f, NavMesh.AllAreas)) continue;
                if (IsInBasement(h2.position) || Mathf.Abs(h2.position.y - refuseGate.y) > 1.5f) continue;
                if (agent.Warp(h2.position)) break;
            }
        }

        currentState = AIState.BasementRefuse;
        refusePhase = 0;
        refuseTimer = 14f;
        agent.isStopped = false;
        agent.stoppingDistance = 0f;
        agent.updateRotation = true;
        agent.speed = staged ? patrolSpeed * 1.2f : chaseSpeed;
        agent.SetDestination(refuseGate);
        Debug.Log("EnemyAI: basement fake-out - he stops at the stairs and pretends he can't follow.");
    }

    private void BasementRefuseBehavior()
    {
        Vector3 pl = playerTransform.position;
        if (refusePhase == 0)
        {
            HandleFootsteps(refuseStaged ? -1f : 0.3f);
            refuseTimer -= Time.deltaTime;
            bool arrived = !agent.pathPending && (agent.remainingDistance < 1.2f || !agent.hasPath);
            if (arrived || refuseTimer <= 0f || IsInBasement(transform.position))
            {
                refusePhase = 1;
                refuseTimer = 5f;
                agent.isStopped = true;
                agent.ResetPath();
                Say(JokerVoice.Line.Laugh, true);
                voiceMuteUntil = Time.time + 25f;
                if (refuseStaged)
                    PlayerMonologue.Say(2.2f,
                        "TLC_Player_Basement_UpThere|He's up there... Why isn't he coming down?",
                        "TLC_Player_Basement_Afraid|It's like he's afraid of the basement... There's something down here.");
                else
                    PlayerMonologue.Say(1.6f,
                        "TLC_Player_Basement_Stopped|He stopped... He's not coming down.",
                        "TLC_Player_Basement_Afraid|It's like he's afraid of the basement... There's something down here.");
            }
            return;
        }

        // stands at the top of the stairs, staring down at the player
        if (!IsInBasement(pl)) refuseTimer = Mathf.Min(refuseTimer, 0.4f);   // the player came back up: the act is over
        Vector3 look = pl - transform.position; look.y = 0f;
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 4f);
        refuseTimer -= Time.deltaTime;
        if (refuseTimer <= 0f)
        {
            agent.isStopped = false;
            ignorePlayerTimer = 12f;
            currentState = AIState.Patrol;
            GetNewPatrolTarget();
        }
    }

    /// <summary>
    /// He is in a part of the level from which the player cannot be reached (old NavMesh islands, a blocked doorway...).
    /// Instead of standing and staring he leaves: as soon as the player is not looking at him he slips away and comes
    /// back through another way - a reachable spot near the player, out of the player's sight. Returns true when he moved.
    /// </summary>
    private bool EscapeTrap()
    {
        if (playerTransform == null) return false;
        Vector3 pl = playerTransform.position;
        if (IsInBasement(pl) && !BasementOpenToHim) return false;

        // never vanish in front of the player's eyes: only when the player is not looking at him
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 toMe = (transform.position + Vector3.up * 0.5f) - cam.transform.position;
            bool inView = Vector3.Dot(cam.transform.forward, toMe.normalized) > 0.55f;
            bool blocked = Physics.Linecast(cam.transform.position, transform.position + Vector3.up * 0.5f, ~0, QueryTriggerInteraction.Ignore);
            if (inView && !blocked) return false;
        }

        Vector3 eye = pl + Vector3.up * 0.7f;
        NavMeshPath path = new NavMeshPath();
        for (int i = 0; i < 24; i++)
        {
            Vector2 c = Random.insideUnitCircle.normalized * Random.Range(9f, 18f);
            Vector3 p = pl + new Vector3(c.x, 0f, c.y);
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
            if (Mathf.Abs(hit.position.y - pl.y) > 2.6f && Mathf.Abs(hit.position.y - (pl.y - 1f)) > 2.6f) continue;
            if (!Physics.Linecast(eye, hit.position + Vector3.up * 1.6f, ~0, QueryTriggerInteraction.Ignore)) continue; // out of sight
            if (!NavMesh.CalculatePath(hit.position, pl, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue; // must reach the player from there
            if (agent.Warp(hit.position))
            {
                currentState = AIState.Search;
                searchTimer = searchDuration;
                ResetSearchPlan();
                lastKnownPosition = pl;
                agent.SetDestination(pl);
                Debug.Log("EnemyAI: could not reach the player from that room - came round another way.");
                return true;
            }
        }
        return false;
    }

    /// <summary>Closed (unlocked) doors in front of him swing open, instead of him walking through them.</summary>
    private void OpenDoorsOnTheWay()
    {
        if (kickDoor != null)
        {
            // the foot hits the door - it flies open
            if (Time.time >= kickAt)
            {
                kickDoor.OpenByEnemy(true);
                kickDoor = null;
                if (playerTransform != null) PlayerFeel.Shake(0.5f * Mathf.Clamp01(1f - Vector3.Distance(playerTransform.position, transform.position) / 14f));
            }
        }
        if (Time.time < doorUntil) { if (agent.isOnNavMesh) agent.isStopped = true; if (doorUntil - Time.time < 0.12f && kicked) { kicked = false; if (body != null) body.Rest(0.12f); } return; }
        if (agent == null || agent.velocity.sqrMagnitude < 0.04f) return;
        // Every frame and only the door he is really running at. (It used to look every 0.2 s in a ball around him: fast as he is in a hunt
        // he was through the closed door before the foot came, and he opened doors he only passed.)
        Vector3 way = agent.velocity; way.y = 0f;
        float v = way.magnitude;
        if (v < 0.2f) return;
        way /= v;
        bool kick = currentState == AIState.Chase || v > 4f;
        const float legs = 1.0f;                                         // the leg's length: there he stops and kicks
        float look = kick ? legs + v * Time.deltaTime * 1.5f : 1.25f;
        Vector3 chest = transform.position + Vector3.up * 0.1f;
        int n = Physics.SphereCastNonAlloc(chest - way * 0.35f, 0.24f, way, doorHits, look + 0.35f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            DoorController d = doorHits[i].collider.GetComponentInParent<DoorController>();
            if (d == null || d.IsOpen || d.IsLocked || !d.PlayerDiscovered || string.IsNullOrEmpty(d.RoomName)) continue;
            if (!kick) { d.OpenByEnemy(); continue; }
            // a closed door costs him a moment - he kicks it in
            kicked = body != null && body.Do("Kick", 0.08f, 0.62f);
            kickDoor = d;
            kickAt = Time.time + 0.42f;
            doorUntil = Time.time + 0.85f;
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            // one long stride at this speed can already be too close
            float gap = doorHits[i].distance - 0.35f;
            if (gap < legs - 0.1f) agent.Move(-way * Mathf.Min(0.5f, legs - 0.1f - gap));
            break;
        }
    }
    private static readonly RaycastHit[] doorHits = new RaycastHit[12];

    // ------------------------------------------------------------------ presence: he never disappears for long
    [Header("Presence (never lost)")]
    [Tooltip("Seconds he may stay far from the player (or on another floor) before he comes to the player's area")]
    public float maxTimeAway = 20f;
    private float awayTimer;
    private float nextRelocateTime;

    /// <summary>
    /// He used to wander only around his own floor: once the player was in the basement or on another floor, the
    /// clown was never seen again. Now, after 'maxTimeAway' seconds far away he walks to the player's area
    /// (out of sight, 10-18 m away); if there is no walkable way there, he appears somewhere near but out of view.
    /// </summary>
    private bool KeepNearPlayer()
    {
        if (playerTransform == null || !agent.isOnNavMesh) return false;
        if (IsInBasement(playerTransform.position) && !BasementOpenToHim) { awayTimer = 0f; return false; } // the basement is the player's alone until he escapes it
        if (mind != null && mind.Backstage) { awayTimer = 0f; return false; }   // he is supposed to be away now
        Vector3 me = transform.position, pl = playerTransform.position;
        float dy = Mathf.Abs(pl.y - me.y);
        float flat = new Vector2(pl.x - me.x, pl.z - me.z).magnitude;
        bool away = flat > 28f || dy > 2.6f;
        awayTimer = away ? awayTimer + Time.deltaTime : 0f;
        // once he has broken into the basement, he comes down every time the player goes there - and quickly
        float limit = IsInBasement(pl) ? Mathf.Min(maxTimeAway, 8f) : maxTimeAway;
        if (awayTimer < limit || Time.time < nextRelocateTime) return false;

        awayTimer = 0f;
        nextRelocateTime = Time.time + limit + 10f;
        NavMeshPath path = new NavMeshPath();
        Vector3 eye = pl + Vector3.up * 0.7f;

        // 1. walk there (a point on the PLAYER's floor, 10-18 m from him)
        for (int i = 0; i < 14; i++)
        {
            Vector2 c = Random.insideUnitCircle.normalized * Random.Range(10f, 18f);
            Vector3 p = pl + new Vector3(c.x, 0f, c.y);
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
            if (Mathf.Abs(hit.position.y - (pl.y - 1f)) > 2.6f && Mathf.Abs(hit.position.y - pl.y) > 2.6f) continue;
            if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            patrolTarget = hit.position;
            agent.isStopped = false;
            agent.SetPath(path);
            Debug.Log("EnemyAI: was away from the player too long - heading to the player's area.");
            return false;
        }

        // 2. no walkable way (other floor not connected): appear near the player, but OUT OF SIGHT
        for (int i = 0; i < 20; i++)
        {
            Vector2 c = Random.insideUnitCircle.normalized * Random.Range(12f, 22f);
            Vector3 p = pl + new Vector3(c.x, 0f, c.y);
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
            if (Mathf.Abs(hit.position.y - (pl.y - 1f)) > 2.6f && Mathf.Abs(hit.position.y - pl.y) > 2.6f) continue;
            Vector3 head = hit.position + Vector3.up * 1.6f;
            if (!Physics.Linecast(eye, head, ~0, QueryTriggerInteraction.Ignore)) continue; // the player would see him pop in
            if (!NavMesh.CalculatePath(hit.position, pl, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue; // never inside a room the player has not opened
            if (agent.Warp(hit.position))
            {
                hasInitializedPatrol = true;
                GetNewPatrolTarget();
                Debug.Log("EnemyAI: no path to the player's floor - repositioned near the player, out of sight.");
                return true;
            }
        }
        return false;
    }

    /// <summary>Returns true while he is standing still, staring towards where the player is.</summary>
    private bool StalkPause()
    {
        if (!stalkPauses || playerTransform == null) return false;

        if (Time.time < stalkPauseUntil)
        {
            agent.isStopped = true;
            Vector3 dir = playerTransform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 2f);
            return true;
        }

        if (dashing) return false;
        if (stalkPauseUntil > 0f)
        {
            // pause just ended
            stalkPauseUntil = 0f;
            agent.isStopped = false;
        }

        if (nextStalkPauseTime <= 0f) nextStalkPauseTime = Time.time + Random.Range(15f, 30f);

        // Only when the player is somewhere nearby (he "senses" them) - never across the whole map
        if (Time.time >= nextStalkPauseTime && Vector3.Distance(transform.position, playerTransform.position) < 22f)
        {
            nextStalkPauseTime = Time.time + Random.Range(20f, 40f);
            stalkPauseUntil = Time.time + Random.Range(2.5f, 4f);
            if (Time.time >= voiceMuteUntil)
            {
                // sometimes he puts his hands to his mouth and calls into the dark
                if (Random.value < 0.5f && enemyAnimator != null)
                {
                    enemyAnimator.CrossFadeInFixedTime("Call Out", 0.35f, 0);
                    stalkPauseUntil = Time.time + 5.6f;
                    Say(JokerVoice.Line.Search);
                }
                else Say(JokerVoice.Line.Chuckle);
                nextVoiceTime = Time.time + 6f + Random.Range(minVoiceDelay, maxVoiceDelay);
            }
            return true;
        }
        return false;
    }

    private Vector3 runGoal;
    private float nextPath;
    private int runFrame = -10;
    /// <summary>Follows a moving goal. (A new path every single frame made him stutter: the agent never got to full speed.)</summary>
    public void RunTo(Vector3 goal)
    {
        // BUG FIX: did he do something else in between (stroll, search)? Then the path he has is not the one to this goal,
        // even if the player still stands where he stood before - he used to run on to his old patrol point.
        bool fresh = Time.frameCount - runFrame > 2;
        if (!fresh && (agent.pathPending || Time.time < nextPath)) { runFrame = Time.frameCount; return; }
        runFrame = Time.frameCount;
        if (!fresh && agent.hasPath && (goal - runGoal).sqrMagnitude < 0.02f) return;
        runGoal = goal;
        nextPath = Time.time + 0.06f;
        agent.SetDestination(goal);
    }

    private void ChaseBehavior()
    {
        float speedNow = chaseSpeed;
        if (Time.time < rageUntil) speedNow *= rageSpeedMultiplier;
        // BURSTS: he does not run evenly - every few seconds he throws himself forward
        if (Time.time >= nextBurst) { burstUntil = Time.time + Random.Range(1f, 1.5f); nextBurst = burstUntil + Random.Range(1.8f, 3.2f); }
        if (Time.time < burstUntil) speedNow *= 1.22f;
        agent.speed = Mathf.Min(speedNow, MaxHuntSpeed);
        // Stop a little in front of the player instead of walking INTO them (the model used to fill the camera)
        agent.stoppingDistance = chaseStandOffDistance;

        if (Savouring) { Savour(); return; }
        // Just spotted the player: stands still and screams first (gives a split second to run)
        if (Time.time < chaseYellUntil && playerTransform != null)
        {
            agent.isStopped = true;
            Vector3 toPlayer = playerTransform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer), Time.deltaTime * 8f);
            lastKnownPosition = playerTransform.position;
            return;
        }
        HandleFootsteps(0.3f); // Faster footsteps during chase
        if (Time.time >= nextTaunt)
        {
            nextTaunt = Time.time + Random.Range(3.5f, 7f);
            Say(Random.value < 0.2f ? JokerVoice.Line.Laugh : JokerVoice.Line.Chase);
        }

        if (enemyAudioSource != null && chaseMusic != null && enemyAudioSource.clip != chaseMusic)
        {
            enemyAudioSource.clip = chaseMusic;
            enemyAudioSource.Play();
        }

        // BUG FIX: pehle enemy chhupe hue player ko bhi seedha dhoond kar maar deta tha, aur deewar ke peeche bhi
        // hamesha player ki asal position jaanta tha. Ab sirf tab follow karta hai jab player nazar aa raha ho.
        // (just pulled out of the hiding spot: he is still climbing out, so 'isHidden' does not count)
        bool playerHidden = playerController != null && playerController.isHidden && Time.time >= pulledOutUntil;
        bool playerVisible = !playerHidden && HasLineOfSightToPlayer();

        if (playerVisible)
        {
            lostSightTimer = 0f;
            lastKnownPosition = playerTransform.position;
        }
        else
        {
            lostSightTimer += Time.deltaTime;
        }

        RunTo(playerVisible ? playerTransform.position : lastKnownPosition);

        float distanceToPlayer = Vector3.Distance(transform.position, playerTransform.position);

        // LUNGE: when the player is close and in view he bursts forward (the player cannot simply jog away)
        if (playerVisible && distanceToPlayer < 6f) agent.speed = Mathf.Min(speedNow * lungeSpeedMultiplier, MaxHuntSpeed);
        // a player who stands there is not run over: the last metres he brakes, to have room for the blow
        if (!Striking && playerVisible && distanceToPlayer < 4.2f && (playerController == null || playerController.GetCurrentSpeed() < 2.8f) && Mathf.Abs(playerTransform.position.y - transform.position.y) < 1f)
        {
            float most = Mathf.Lerp(1.6f, MaxHuntSpeed, (distanceToPlayer - BlowDistance) / 2.3f);
            agent.speed = Mathf.Min(agent.speed, distanceToPlayer < BlowDistance - 0.3f ? 0.05f : most);
            if (agent.velocity.magnitude > most) agent.velocity = agent.velocity.normalized * most;
        }
        // right behind a running player he keeps his pace, breathing down his neck (he used to rush, stop dead and rush again)
        bool tails = !Striking && playerVisible && distanceToPlayer < 3f && playerController != null && playerController.GetCurrentSpeed() >= 2.8f;
        agent.stoppingDistance = tails ? 0.3f : chaseStandOffDistance;
        if (tails)
        {
            float pace = Mathf.Max(0.5f, playerController.GetCurrentSpeed() + Mathf.Clamp((distanceToPlayer - 1.2f) * 3.5f, -2.5f, 6f));
            agent.speed = Mathf.Min(MaxHuntSpeed, pace);
            if (agent.velocity.magnitude > pace) agent.velocity = agent.velocity.normalized * pace;
        }
        // the swing has begun: one last step towards the player, then his feet stay
        // (an arm's length away: nearer, his coat would fill the whole picture and nobody would see the blow)
        if (Striking)
        {
            Vector3 to = playerTransform.position - transform.position; to.y = 0f;
            float gap = to.magnitude - BlowDistance;
            // only the first half second carries him along. Who runs away now has escaped the blow (he does not slide after him in his pose)
            float carry = Mathf.Lerp(4.5f, 0f, (Time.time - strikeFrom) / 0.5f);
            agent.speed = Mathf.Clamp(gap * 5f, 0.05f, Mathf.Max(0.05f, carry));
            agent.velocity = to.normalized * Mathf.Clamp(gap * 7f, -Mathf.Min(1.6f, carry), Mathf.Min(carry, agent.velocity.magnitude + 1f));
        }

        if (playerHidden || distanceToPlayer > detectionRange * 1.6f || lostSightTimer > loseSightTime)
        {
            // he only knows the hiding spot if he actually SAW the player slip into it (was in view a moment ago)
            sawPlayerHide = playerHidden && lostSightTimer < 0.75f && distanceToPlayer < detectionRange;
            currentState = AIState.Search;
            searchTimer = searchDuration;
            ResetSearchPlan();
            lostSightTimer = 0f;
            agent.updateRotation = true;

            // NEW: Player bach nikla! Darr ki wajah se saans phoolay gi
            if (playerStats != null)
            {
                playerStats.TriggerHeavyBreathing(6f);
            }

            return;
        }

        float heightDifference = Mathf.Abs(playerTransform.position.y - transform.position.y);
        if (playerVisible && distanceToPlayer <= attackRange && heightDifference <= maxAttackHeightDifference)
        {
            agent.updateRotation = false; // NavMesh ko ghumnay se roko!

            // Faza mein/Attack ke doran bilkul player ki taraf rukh kare (Face the player)
            Vector3 direction = (playerTransform.position - transform.position).normalized;
            direction.y = 0; // Sirf Y-axis par ghoomna chahiye (left/right)
            if (direction.sqrMagnitude > 0.01f)
            {
                Quaternion lookRot = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, Time.deltaTime * 15f); // Faster rotation
            }

            AttackPlayer();
        }
        else
        {
            agent.updateRotation = true; // Wapis NavMesh ko control de do
        }

        // SMART: he can see the player but there is no way to him from this room -> he does not stand there staring,
        // he gets out and comes round (see EscapeTrap)
        if (agent.hasPath && !agent.pathPending && agent.pathStatus != NavMeshPathStatus.PathComplete && distanceToPlayer > 2.5f)
        {
            trappedTimer += Time.deltaTime;
            if (trappedTimer > 2.5f && EscapeTrap()) { trappedTimer = 0f; return; }
        }
        else trappedTimer = 0f;

        // Failsafe: Agar rasta toota hua hai (NavMesh partial) aur player tak nahi pahunch pa raha
        if (agent.hasPath && agent.pathStatus == NavMeshPathStatus.PathPartial && Vector3.Distance(transform.position, playerTransform.position) > 3f)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer > 5f) // 5 second tak koshish kare, phir give up!
            {
                Debug.LogWarning("Player is unreachable (PathPartial). Enemy is giving up chase and returning to Patrol.");
                currentState = AIState.Patrol;
                GetNewPatrolTarget();
                stuckTimer = 0f;
                ignorePlayerTimer = 10f; // Ignore player so he actually walks away
                return;
            }
        }
        else if (agent.velocity.sqrMagnitude > 0.1f)
        {
            stuckTimer = 0f; // Agar sahi se chal raha hai to timer reset
        }
    }

    private float nextSearchLine;

    private void ResetSearchPlan()
    {
        nextSearchLine = Time.time + Random.Range(1.5f, 3.5f);
        searchPhase = 0;
        hideInspected = false;
        standing = false;
        favouriteChecked = false;
        spotLingerTimer = 0f;
    }

    /// <summary>
    /// SEARCH (adaptive): 1) walk to where the player was last seen, 2) at aggression 4+ also check the player's
    /// favourite hiding spot (the one they used most), 3) sweep random points around the area until the timer runs out.
    /// At aggression 5 a player hiding in that favourite spot is found and pulled out.
    /// (Old version set the destination to the last known position every frame, so the random sweep never happened.)
    /// </summary>
    private void SearchBehavior()
    {
        agent.speed = CreepSpeed;   // bent forward, faster than his stroll but still a walk
        if (searchPhase != 3 && Time.time >= nextSearchLine && Time.time >= voiceMuteUntil)
        {
            if (nextSearchLine > 0f) Say(JokerVoice.Line.Search);
            nextSearchLine = Time.time + Random.Range(7f, 12f);
        }
        HandleFootsteps();
        ResetAudioToAmbient();

        if (CanSeePlayer())
        {
            BeginChase();
            return;
        }

        bool arrived = !agent.pathPending && (agent.remainingDistance < 1f || agent.pathStatus == NavMeshPathStatus.PathInvalid || !agent.hasPath);

        if (searchPhase == 0)
        {
            if (!agent.hasPath || Vector3.Distance(agent.destination, lastKnownPosition) > 0.5f) agent.SetDestination(lastKnownPosition);
            if (arrived && WantsToInspectHiding())
            {
                hideInspected = true;
                searchPhase = 3;
                inspectTimer = InspectTime;
                inspectWalk = 8f;
                Vector3 exit = playerController.HideExitPoint, outDir = exit - playerTransform.position; outDir.y = 0f;
                bool locker = playerController.HidingIn != null && playerController.HidingIn.kind == HidingSpot.Kind.Locker;
                Vector3 spot = exit + outDir.normalized * (locker ? 0.45f : 0.8f);
                agent.SetDestination(NavMesh.SamplePosition(spot, out NavMeshHit ih, 2f, NavMesh.AllAreas) ? ih.position : exit);
                return;
            }
            if (arrived)
            {
                bool checkSpot = hasFavouriteSpot && !favouriteChecked && AggressionLevel >= 4 &&
                                 Vector3.Distance(transform.position, favouriteSpot) < 25f;
                searchPhase = checkSpot ? 1 : 2;
                if (checkSpot)
                {
                    NavMeshHit hit;
                    if (NavMesh.SamplePosition(favouriteSpot, out hit, 2.5f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
                    else searchPhase = 2;
                    spotLingerTimer = 2.5f;
                }
            }
            return;
        }

        if (searchPhase == 3) { InspectHidingSpot(arrived); return; }

        if (searchPhase == 1)
        {
            float d = Vector3.Distance(transform.position, favouriteSpot);
            if (arrived || d < 1.8f)
            {
                agent.isStopped = true;
                spotLingerTimer -= Time.deltaTime;
                Vector3 look = favouriteSpot - transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 4f);

                // HIDING FIX: a hidden player is safe unless the clown watched him hide there
                bool playerInSpot = sawPlayerHide && playerController != null && playerController.isHidden && playerTransform != null &&
                                    Vector3.Distance(playerTransform.position, favouriteSpot) < 2.0f;
                if (playerInSpot && AggressionLevel >= 5 && spotLingerTimer < 1.2f)
                {
                    // He knows this is where the player always hides
                    favouriteChecked = true;
                    FoundHidingPlayer();
                    return;
                }
                if (spotLingerTimer <= 0f)
                {
                    agent.isStopped = false;
                    favouriteChecked = true;
                    searchPhase = 2;
                }
            }
            return;
        }

        // phase 2: sweep around the last known position
        searchTimer -= Time.deltaTime;
        if (searchTimer <= 0)
        {
            currentState = AIState.Patrol;
            sawPlayerHide = false;
            if (Time.time >= voiceMuteUntil) Say(JokerVoice.Line.Lost);
            GetNewPatrolTarget();
            return;
        }
        if (arrived)
        {
            Vector3 randomSearchPoint = lastKnownPosition + Random.insideUnitSphere * searchRadius;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(randomSearchPoint, out hit, searchRadius, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
            }
        }
    }

    private HeadlampController playerLamp;

    // ------------------------------------------------------------------ inspecting the player's hiding spot
    // He lost the player near a hiding spot: sometimes he comes over and listens. The player survives by holding the
    // breath (HidingBreath). If he WATCHED the player go in, he does not need to listen (except for struggling players).
    private const float InspectTime = 4f;
    private bool hideInspected;
    private float inspectTimer, inspectWalk, pulledOutUntil;

    /// <summary>He is at (or just reaching) the hiding spot the player is in, listening.</summary>
    public bool InspectingHiding => currentState == AIState.Search && searchPhase == 3 && playerTransform != null &&
                                    Vector3.Distance(transform.position, playerTransform.position) < 4.5f && !pulling;

    private bool WantsToInspectHiding()
    {
        if (hideInspected || playerController == null || !playerController.isHidden) return false;
        if (Vector3.Distance(transform.position, playerTransform.position) > 14f) return false;
        if (Mathf.Abs(transform.position.y - playerTransform.position.y) > 2.8f) return false;
        if (sawPlayerHide) return true;
        hideInspected = true;   // one roll per search
        return Random.value < Mathf.Lerp(0.3f, 0.85f, (AggressionLevel - 1) / 4f);
    }

    private void InspectHidingSpot(bool arrived)
    {
        if (pulling) return;
        if (playerController == null || !playerController.isHidden) { EndLook(); agent.isStopped = false; searchPhase = 2; return; }
        HidingSpot spot = playerController.HidingIn;
        if (!standing)
        {
            inspectWalk -= Time.deltaTime;
            if (inspectWalk <= 0f) { searchPhase = 2; return; }   // cannot get there
            Vector3 way = playerController.HideExitPoint - transform.position; way.y = 0f;
            if (!arrived && way.sqrMagnitude > 1.2f) return;
            if (way.sqrMagnitude > 9f) { searchPhase = 2; return; }   // something is in the way
            standing = true;
            agent.isStopped = true;
            lookStep = 0;
            inspectLong = spot == null || spot.kind == HidingSpot.Kind.Nook ? InspectTime : 5.8f;
            inspectTimer = inspectLong;
            Say(JokerVoice.Line.Hiding, true);
        }
        float gone = inspectLong - inspectTimer;
        Vector3 at = playerTransform.position;
        if (spot != null && spot.kind == HidingSpot.Kind.Locker)
        {
            // he rips the locker next to it open, finds nothing - and then he looks at this one
            if (lookStep == 0 && gone > 1.3f)
            {
                bool rip = spot.neighbour != null && !spot.neighbour.IsOpen && !sawPlayerHide && Random.value < 0.7f;
                lookStep = rip ? 1 : 3;
                if (rip && body != null) body.Do("Kick", 0.1f, 0.62f);
                ripAt = Time.time + 0.42f;
            }
            if (lookStep == 1 && Time.time >= ripAt) { lookStep = 2; spot.neighbour.RipOpen(); PlayerFeel.Shake(0.6f); }
            if (lookStep == 2 && Time.time >= ripAt + 0.9f) lookStep = 3;
            if (lookStep == 3) { lookStep = 4; if (body != null) body.Do("Peek", 0.3f); }
            if ((lookStep == 1 || lookStep == 2) && spot.neighbour != null) at = spot.neighbour.GetComponent<Renderer>().bounds.center;
        }
        else if (spot != null && spot.kind == HidingSpot.Kind.Low && lookStep == 0 && gone > 1.6f)
        {
            // first only his shoes - then he bends down
            lookStep = 1;
            if (body != null) body.Do("Squat", 0.5f);
        }
        if (lookStep == 1 && spot != null && spot.kind == HidingSpot.Kind.Low)
        {
            // his face comes down into the gap, looks along the floor - and in the last moment at the player
            float down = Mathf.SmoothStep(0f, 1f, (gone - 2.1f) / 1.1f) * Mathf.SmoothStep(0f, 1f, (inspectTimer - 0.15f) / 0.5f);
            SeeUnder(down, gone > inspectLong - 1.6f ? playerTransform.position + Vector3.down * 0.7f : playerTransform.position + spot.transform.right * Mathf.Sin(gone * 1.9f) * 1.6f + Vector3.down * 0.7f);
        }
        Vector3 look = at - transform.position; look.y = 0f;
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 4f);
        inspectTimer -= Time.deltaTime;

        if (sawPlayerHide && AggressionLevel >= 3 && gone > 1.2f) { FoundHidingPlayer(); return; }
        if (inspectTimer > 0f) return;

        // nothing heard: he leaves
        EndLook();
        agent.isStopped = false;
        sawPlayerHide = false;
        searchPhase = 2;
        if (Random.value < 0.5f) PlayLaugh();
    }

    private int lookStep; private float inspectLong, ripAt; private bool pulling, standing;
    private void EndLook() { if (lookStep > 0 && body != null) body.Rest(0.3f); lookStep = 0; standing = false; SeeUnder(0f, Vector3.zero); }

    private Transform underLook;
    private void SeeUnder(float down, Vector3 at)
    {
        EnemyHorrorFX fx = GetComponent<EnemyHorrorFX>();
        if (fx == null || (down <= 0f && underLook == null)) return;
        if (underLook == null) underLook = new GameObject("Where he looks").transform;
        underLook.position = at;
        fx.bend = 74f * down;
        fx.stareAt = down > 0.05f ? underLook : null;
        if (down <= 0f) { Destroy(underLook.gameObject); underLook = null; }
    }

    /// <summary>He found the hidden player: drags him out and the chase is on (with a moment to run).</summary>
    public void FoundHidingPlayer()
    {
        if (pulling || playerController == null || !playerController.isHidden) return;
        HidingSpot spot = playerController.HidingIn;
        if (spot != null && spot.kind != HidingSpot.Kind.Nook && isActiveAndEnabled) { StartCoroutine(PullOut(spot)); return; }
        if (agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = false;
        pulledOutUntil = Time.time + 1f;
        playerController.ExitHiding();
        PlayerFeel.Shake(0.8f);
        AfterPull();
    }

    private void AfterPull()
    {
        lastKnownPosition = playerTransform.position;
        lostSightTimer = 0f;
        BeginChase(false);
        nextAttackTime = Time.time + 1.3f;
    }

    /// <summary>
    /// The door flies open (or his face comes under the bed) and he is THERE. Then he throws the player out behind himself -
    /// with bruises, and with a few steps of advantage.
    /// </summary>
    private System.Collections.IEnumerator PullOut(HidingSpot spot)
    {
        pulling = true;
        EnemyHorrorFX fx = GetComponent<EnemyHorrorFX>();
        Transform eye = playerController.GetComponentInChildren<Camera>().transform;
        Vector3 outward = spot.Outward, exit = spot.ExitPoint.position;
        bool low = spot.kind == HidingSpot.Kind.Low;
        if (agent.isActiveAndEnabled && agent.isOnNavMesh) { agent.isStopped = true; agent.updateRotation = false; agent.updatePosition = false; }

        SeeUnder(0f, Vector3.zero);
        // one step and he stands before it
        Vector3 from = transform.position, to = exit + outward * (low ? 0.75f : 0.12f); to.y = from.y;
        Quaternion r0 = transform.rotation, r1 = Quaternion.LookRotation(-outward);
        spot.TearOpen();
        PlayerFeel.Sound(Resources.Load<AudioClip>("HorrorAudio/TLC_Sting_02"), 0.85f);
        PlayerFeel.Shake(0.9f);
        if (body != null) body.Do(low ? "Squat" : "Mutant Roar", 0.06f, low ? 0f : 0.45f);
        playerController.HideStare(() => fx != null && fx.faceWeight > 0.5f ? fx.facePoint : transform.position + Vector3.up * 1.5f, 1.2f);
        for (float t = 0f; t < 0.95f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.15f);
            transform.SetPositionAndRotation(Vector3.Lerp(from, to, k), Quaternion.Slerp(r0, r1, k));
            if (fx != null)
            {
                fx.stareAt = eye;
                fx.faceWeight = Mathf.SmoothStep(0f, 1f, t / 0.16f);
                fx.facePoint = low ? new Vector3(exit.x, eye.position.y + 0.18f, exit.z) - outward * 0.02f + Random.insideUnitSphere * 0.008f
                                   : eye.position + outward * Mathf.Lerp(0.62f, 0.46f, t / 0.95f) + Vector3.up * 0.02f + Random.insideUnitSphere * 0.008f;
            }
            yield return null;
        }

        // out with him
        if (fx != null) { fx.faceWeight = 0f; fx.stareAt = null; }
        if (body != null) body.Do("Slam", 0.1f, 0.9f);
        pulledOutUntil = Time.time + 1.2f;
        playerController.ThrowOutOfHiding(ThrowPlace(exit, outward));
        PlayerFeel.Sound(Resources.Load<AudioClip>("HorrorAudio/TLC_DoorPound_01"), 0.8f);
        PlayerFeel.Shake(0.8f);
        if (playerStats != null && playerStats.GetHealth() > 30f) playerStats.TakeDamage(14f);
        yield return new WaitForSeconds(0.75f);
        if (body != null) body.Rest(0.25f);
        FreeAfterPull();
        AfterPull();
    }

    private void FreeAfterPull()
    {
        if (!pulling) return;
        pulling = false; standing = false;
        lookStep = 0;
        if (agent == null || !agent.isActiveAndEnabled) return;
        agent.Warp(transform.position);
        agent.updatePosition = true; agent.updateRotation = true;
        if (agent.isOnNavMesh) agent.isStopped = false;
    }

    /// <summary>A free place behind the clown, on the same floor - the one with the most room to run on.</summary>
    private Vector3 ThrowPlace(Vector3 exit, Vector3 outward)
    {
        Vector3 best = exit; float most = 0f;
        foreach (float a in new[] { 35f, -35f, 60f, -60f, 85f, -85f, 0f })
            foreach (float d in new[] { 2.6f, 2.0f, 1.5f })
            {
                Vector3 p = exit + Quaternion.Euler(0f, a, 0f) * outward * d;
                if (!NavMesh.SamplePosition(p, out NavMeshHit h, 1.2f, NavMesh.AllAreas) || new Vector2(h.position.x - p.x, h.position.z - p.z).magnitude > 0.35f || Mathf.Abs(h.position.y - exit.y) > 1.4f) continue;
                if (Blocked(Physics.OverlapCapsule(p + Vector3.down * 0.5f, p + Vector3.up * 0.5f, 0.28f, ~0, QueryTriggerInteraction.Ignore))) continue;
                if (Physics.Raycast(exit, (p - exit).normalized, out RaycastHit w, d, ~0, QueryTriggerInteraction.Ignore) && w.collider.GetComponentInParent<EnemyAI>() == null && w.collider.GetComponentInParent<PlayerController>() == null) continue;
                Vector3 on = p - exit; on.y = 0f;
                float free = Physics.SphereCast(p, 0.25f, on.normalized, out RaycastHit o, 8f, ~0, QueryTriggerInteraction.Ignore) ? o.distance : 8f;
                if (free > most + 0.3f) { most = free; best = p; }
            }
        return best;
    }

    private static bool Blocked(Collider[] hits)
    {
        foreach (Collider c in hits) if (c.GetComponentInParent<EnemyAI>() == null && c.GetComponentInParent<PlayerController>() == null) return true;
        return false;
    }

    public void PlayLaugh() => Say(JokerVoice.Line.Chuckle, true);

    /// <summary>The death scene takes over: no chase music, no queued swings.</summary>
    public void BeginKillScene()
    {
        ResetAnimTriggers();
        if (enemyAudioSource != null) { enemyAudioSource.Stop(); enemyAudioSource.clip = null; }
        if (Voice != null) voice.Hush();
        ShowShock(false);
    }

    private bool CanSeePlayer()
    {
        if (playerTransform == null) return false;
        if (ignorePlayerTimer > 0) return false; // Ignore player temporally!

        if (playerController != null && playerController.isHidden) return false; // Enemy cannot see hidden player

        // he "won't" follow into the basement (until his fake-out is over)
        if (BasementCleared && !BasementOpenToHim && IsInBasement(playerTransform.position) && !IsInBasement(transform.position)) return false;

        // Do not spot the player through floors/ceilings on a different level
        float heightDiff = Mathf.Abs(playerTransform.position.y - transform.position.y);
        if (heightDiff > 2.8f) return false;

        float distanceToPlayer = Vector3.Distance(transform.position, playerTransform.position);
        // DARKNESS HELPS: without the headlamp, and crouched, he notices the player much later
        bool crouched = playerController != null && playerController.IsCrouching;
        if (playerLamp == null) playerLamp = playerTransform.GetComponentInChildren<HeadlampController>(true);
        bool lit = playerLamp != null && playerLamp.IsOn;
        float seen = (lit ? 1f : 0.72f) * (crouched ? 0.8f : 1f);
        if (distanceToPlayer > detectionRange * seen) return false;

        // right behind / next to him: he feels the player even without looking (needs a clear line, no walls, same floor)
        if (distanceToPlayer < closeSenseRange * (crouched ? 0.5f : 1f) && heightDiff < 2.0f && HasLineOfSightToPlayer()) return true;

        Vector3 directionToPlayer = (playerTransform.position - transform.position).normalized;
        float angleToPlayer = Vector3.Angle(transform.forward, directionToPlayer);

        return angleToPlayer < fovAngle / 2f && HasLineOfSightToPlayer();
    }

    /// <summary>True when no wall (obstacleMask) is between the enemy's eyes and the player.</summary>
    private bool HasLineOfSightToPlayer()
    {
        if (playerTransform == null) return false;
        if (Mathf.Abs(playerTransform.position.y - transform.position.y) > 2.8f) return false;

        Vector3 eye = transform.position + Vector3.up;
        Vector3 playerEye = playerTransform.position + Vector3.up * 0.5f;
        Vector3 toPlayer = playerEye - eye;
        float distance = toPlayer.magnitude;
        if (distance < 0.01f) return true;

        Vector3 dir = toPlayer / distance;
        // Both ways, so one-sided floor/wall MeshColliders block the view from both sides.
        // BUG FIX: his own body does not count (when he bent forward his own collider blinded him right in front of the player)
        return !Blocked(eye, dir, distance) && !Blocked(playerEye, -dir, distance);
    }

    private static readonly RaycastHit[] sightHits = new RaycastHit[16];
    private bool Blocked(Vector3 from, Vector3 dir, float distance)
    {
        int n = Physics.RaycastNonAlloc(from, dir, sightHits, distance, obstacleMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Transform t = sightHits[i].transform;
            if (!t.IsChildOf(transform) && !t.IsChildOf(playerTransform)) return true;
        }
        return false;
    }

    private void AttackPlayer()
    {
        if (Time.time < nextAttackTime) return;

        // ANIMATION FIX: the attack clip is ~7.5 s long. Re-triggering it every 'attackRate' seconds restarted it over and over
        // (he never finished a swing), and the damage landed before the swing even started. Now: one full swing per attack,
        // damage at the moment of the slam, and the next attack only after the swing has ended.
        // TWO attacks, picked at random (never the same one three times in a row):
        //  - SLAM : the clown's own overhead slam (long, heavy)
        //  - SWIPE: the zombie claw swipe (fast)
        // the player is running away: he claws out of his own run, without stopping (JokerRun)
        if (run == null) run = GetComponent<JokerRun>();
        if (run != null && agent.velocity.magnitude > 3.5f && playerController != null && playerController.GetCurrentSpeed() > 2.8f && run.Claw())
        {
            nextAttackTime = Time.time + attackRate;
            StartCoroutine(AttackHitRoutine(JokerRun.ClawHit * Mathf.Max(0.5f, attackAnimSpeed), damageAmount * 0.75f));
            return;
        }
        bool slam = Random.value < 0.5f;
        if (sameAttackCount >= 2) slam = !lastAttackSlam;
        sameAttackCount = slam == lastAttackSlam ? sameAttackCount + 1 : 1;
        lastAttackSlam = slam;
        if (enemyAnimator != null)
        {
            enemyAnimator.ResetTrigger("Tease");
            if (slam) enemyAnimator.CrossFadeInFixedTime("Slam", 0.12f);
            else enemyAnimator.SetTrigger("Attack");
        }

        float len = slam ? attackAnimLength : SwipeLength;
        float hit = slam ? attackHitDelay : SwipeHitDelay;
        strikeFrom = Time.time;
        strikeUntil = Time.time + hit / Mathf.Max(0.5f, attackAnimSpeed) + 0.3f;
        nextAttackTime = Time.time + Mathf.Max(attackRate, len / Mathf.Max(0.5f, attackAnimSpeed));
        StartCoroutine(AttackHitRoutine(hit, slam ? damageAmount : damageAmount * 0.75f));     // the claws hurt less than the slam
    }

    private const float BlowDistance = 1.75f;
    private float strikeUntil = -9f, strikeFrom;
    private JokerRun run;
    /// <summary>He is in the middle of a blow: nothing may interrupt it.</summary>
    public bool Striking => currentState == AIState.Chase && Time.time < strikeUntil;
    private float nextBurst, burstUntil, savourUntil = -9f;
    private bool savourShown, mercyDue;
    private int hitsInARow;
    private float lastHitAt = -99f;
    private JokerBody body;
    private const float SavourTime = 2.6f;
    /// <summary>He throws himself forward (JokerBody drops him on all fours).</summary>
    public bool Bursting => currentState == AIState.Chase && Time.time < burstUntil && !Savouring;
    /// <summary>He has just hurt the player and stands there, laughing.</summary>
    public bool Savouring => currentState == AIState.Chase && Time.time < savourUntil;
    private void Savour()
    {
        if (agent.isOnNavMesh) { agent.isStopped = true; agent.velocity = Vector3.zero; }
        if (!savourShown && savourUntil - Time.time < SavourTime - 0.75f)
        {
            savourShown = true;
            if (mercyDue)
            {
                mercyDue = false; hitsInARow = 0;
                if (torment != null && torment.TryMercy()) { savourShown = false; savourUntil = 0f; return; }
            }
            if (body != null) body.Joy();
            Say(Random.value < 0.6f ? JokerVoice.Line.Laugh : JokerVoice.Line.Chase);
        }
        if (savourShown && savourUntil - Time.time < 0.12f && body != null) { savourShown = false; savourUntil = 0f; body.Rest(0.15f); }
        if (playerTransform == null) return;
        Vector3 d = playerTransform.position - transform.position; d.y = 0f;
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 6f);
        lastKnownPosition = playerTransform.position;
    }

    private bool lastAttackSlam;
    private int sameAttackCount;
    private float slamRotationOffset = 90f;
    private bool slamOffsetCaptured;
    private const float SwipeHitDelay = 1.0f;   // zombie swipe: the claws hit ~1 s into the clip
    private const float SwipeLength = 1.85f;    // and the swing is over after ~1.85 s

    private bool sawPlayerHide;

    private System.Collections.IEnumerator AttackHitRoutine(float hitDelay, float damage)
    {
        yield return new WaitForSeconds(hitDelay / Mathf.Max(0.5f, attackAnimSpeed));

        // Something else took over (stun, cinematic, he lost the player...) - the swing does nothing
        if (currentState != AIState.Chase || playerTransform == null || playerStats == null) yield break;
        if (playerStats.IsDead()) yield break;

        bool playerHidden = playerController != null && playerController.isHidden;
        float dist = Vector3.Distance(transform.position, playerTransform.position);
        float height = Mathf.Abs(playerTransform.position.y - transform.position.y);
        if (playerHidden || dist > attackRange * 1.5f || height > maxAttackHeightDifference) yield break; // player stepped away in time

        playerStats.TakeDamage(damage, DamageKind.Clown, transform);
        if (!playerStats.IsDead())
        {
            // twice in a row and the player is still alive: he lets him go this once (JokerTorment.Mercy)
            hitsInARow = Time.time - lastHitAt < 18f ? hitsInARow + 1 : 1;
            lastHitAt = Time.time;
            mercyDue = hitsInARow >= 2 && playerStats.GetHealth() > 15f;
            // he enjoys it: a moment to get away before he comes again
            savourUntil = Time.time + SavourTime;
            savourShown = false;
            // (out of the run: he comes to a stand, he does not freeze with one leg in the air)
            if (body != null && enemyAnimator != null && enemyAnimator.GetCurrentAnimatorStateInfo(0).IsName("Run")) { enemyAnimator.speed = 1f; body.Rest(0.35f); }
            nextAttackTime = Mathf.Max(nextAttackTime, savourUntil + 0.2f);
            if (playerController != null) playerController.Adrenaline(3.5f);
        }
        if (playerStats.IsDead() && currentState != AIState.VanishAfterKill)
        {
            StartCoroutine(VanishRoutine());
        }
    }

    /// <summary>Clears queued Attack/Tease triggers so they do not fire later (after a stun or a cinematic).</summary>
    private void ResetAnimTriggers()
    {
        if (enemyAnimator == null) return;
        enemyAnimator.ResetTrigger("Attack");
        enemyAnimator.ResetTrigger("Tease");
    }

    private System.Collections.IEnumerator VanishRoutine()
    {
        currentState = AIState.VanishAfterKill;
        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
        }

        // the death scene uses him; he vanishes when it is over
        yield return DeathScenes.WaitUntilDone();

        // Vanish!
        gameObject.SetActive(false);
    }

    private void GetNewPatrolTarget()
    {
        if (!agent.isOnNavMesh) return;
        dashing = false;
        if (mind != null && mind.Choose(out Vector3 chosen, out bool run))
        {
            patrolTarget = chosen;
            dashing = run;
            agent.isStopped = false;
            agent.SetDestination(chosen);
            return;
        }

        Vector3 searchCenter = transform.position;

        // Granny Sense: 40% chance hai ke enemy randomly wander karte hue player ki aam disha (general area) ki taraf aaye
        if (playerTransform != null && Random.value < 0.55f)
        {
            searchCenter = Vector3.Lerp(transform.position, playerTransform.position, Random.Range(0.2f, 0.7f));
        }

        // Use insideUnitCircle for X and Z to avoid picking a point high up in the air
        Vector2 randomCircle = Random.insideUnitCircle * 15f;
        Vector3 randomDirection = new Vector3(randomCircle.x, 0, randomCircle.y);
        randomDirection += searchCenter;


        NavMeshHit hit;
        if (!BasementOpenToHim && !IsInBasement(transform.position) && IsInBasement(randomDirection))
            randomDirection.y = transform.position.y;   // the player is in the basement: keep wandering upstairs
        // Search distance barha diya (30f) taake fail na ho
        if (NavMesh.SamplePosition(randomDirection, out hit, 30f, NavMesh.AllAreas) && (BasementOpenToHim || IsInBasement(transform.position) || !IsInBasement(hit.position)))
        {
            // only places he can really walk to (not inside a room the player has not opened yet)
            NavMeshPath p = new NavMeshPath();
            if (agent.CalculatePath(hit.position, p) && p.status == NavMeshPathStatus.PathComplete)
            {
                patrolTarget = hit.position;
                agent.SetPath(p);
            }
            else if (++patrolRetries < 6) { GetNewPatrolTarget(); patrolRetries = 0; return; }
            else { patrolRetries = 0; agent.SetDestination(hit.position); }
        }
        else
        {
            Debug.LogWarning("EnemyAI: NavMesh.SamplePosition fail ho gaya! Koi rasta nahi mila.");
        }
    }
    private int patrolRetries;
    private bool dashing;
    private bool StoryKeepsHimCalm => Time.time < voiceMuteUntil;

    private void HandleFootsteps(float customInterval = -1f)
    {
        if (Voice != null && voice.steps != null && voice.steps.Length > 0) return;   // EnemyHorrorFX plays them when a foot really lands
        if (agent.velocity.magnitude < 0.1f) return;

        stepTimer -= Time.deltaTime;
        float currentInterval = customInterval > 0 ? customInterval : stepInterval;

        if (stepTimer <= 0)
        {
            if (enemyAudioSource != null && footstepSounds != null && footstepSounds.Length > 0)
            {
                float loud = currentState == AIState.Chase ? 0.9f : 0.6f;
                enemyAudioSource.PlayOneShot(footstepSounds[Random.Range(0, footstepSounds.Length)], loud);
            }
            stepTimer = currentInterval;
        }
    }

    public void SetChaseSpeed(float speed)
    {
        chaseSpeed = speed;
    }

    public void SetDetectionRange(float range)
    {
        detectionRange = range;
    }

    /// <summary>
    /// ADAPTIVE AI: applied by PlayerBehaviorTracker after every confirmed evaluation.
    /// Level 3 = Inspector values. Each level up/down changes chase speed, detection range, search time and search area.
    /// </summary>
    public void ApplyAggression(int level, float chaseSpeedBonus, float detectionBonus)
    {
        if (BaseChaseSpeed <= 0f) // called before Awake (enemy object still inactive in the scene)
        {
            BaseChaseSpeed = chaseSpeed; BaseDetectionRange = detectionRange;
            BaseSearchDuration = searchDuration; BaseSearchRadius = searchRadius;
        }
        AggressionLevel = Mathf.Clamp(level, 1, 5);
        int step = AggressionLevel - 3;
        chaseSpeed = Mathf.Max(1.5f, BaseChaseSpeed + step * 0.35f + chaseSpeedBonus);
        detectionRange = Mathf.Max(5f, BaseDetectionRange + step * 2.5f + detectionBonus);
        searchDuration = Mathf.Max(2f, BaseSearchDuration * (1f + step * 0.25f));
        searchRadius = Mathf.Max(2f, BaseSearchRadius * (1f + step * 0.2f));
    }

    /// <summary>ADAPTIVE AI: the hiding spot the player uses most (the enemy checks it first when aggression is 4 or more).</summary>
    public void SetFavouriteHidingSpot(bool has, Vector3 spot)
    {
        hasFavouriteSpot = has;
        favouriteSpot = spot;
    }

    public float CurrentChaseSpeed => chaseSpeed;
    public float CurrentDetectionRange => detectionRange;

    public void ForceAwaken(Vector3 targetLocation)
    {
        if (currentState == AIState.Tease || currentState == AIState.LeaveTease)
        {
            Debug.Log("Enemy is teasing, ignoring ForceAwaken!");
            return; // Don't interrupt the cinematic tease!
        }

        // Don't break a running stun or the ending cinematic either
        if (currentState == AIState.Stunned || currentState == AIState.CinematicEscape || currentState == AIState.Torment) return;

        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (agent == null)
        {
            Debug.LogError("EnemyAI: NavMeshAgent is missing! Cannot awaken.");
            return;
        }

        Debug.Log("EnemyAI: FORCED AWAKEN! Hunting player directly!");
        currentState = AIState.Chase;
        // BUG FIX: he was sent hunting without being told where - he ran to the last place he had seen the player,
        // or (never seen him) to the middle of the map, and stood there at the main gate
        lastKnownPosition = playerTransform != null ? playerTransform.position : targetLocation;
        lostSightTimer = 0f;

        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = false;
            agent.speed = chaseSpeed * 1.2f; // Sprints even faster when awakened!
            rageUntil = Time.time + 6f;

            // Agar dushman bohat door hai, to usay thora qareeb teleport kar do taake chase mazedar ho
            if (playerTransform != null && Vector3.Distance(transform.position, playerTransform.position) > 25f)
            {
                NavMeshHit hit;
                if (NavMesh.SamplePosition(playerTransform.position - (playerTransform.forward * 15f), out hit, 10f, NavMesh.AllAreas))
                {
                    agent.Warp(hit.position);
                    Debug.Log("Enemy teleported closer for the awakening chase!");
                }
            }
        }

        // Ensure scary music plays
        if (enemyAudioSource != null && chaseMusic != null)
        {
            enemyAudioSource.clip = chaseMusic;
            enemyAudioSource.Play();
        }
    }

    public void ForcePatrol()
    {
        Debug.Log("EnemyAI: Forced to Patrol! Ending any teases.");
        currentState = AIState.Patrol;
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = false;
        }
        GetNewPatrolTarget();
    }

    // --- NEW: STAIRCASE TEASING (CINEMATIC) ---
    /// <param name="playTeasePose">Only the basement scene (he catches the player in the first room and drags him down) passes true.
    /// Everywhere else the tease pose is OFF: the request just makes sure he is awake and hunting normally.</param>
    public void StartTeasing(Transform targetToLookAt, float teaseDuration, Transform leaveTarget = null, bool playTeasePose = false)
    {
        if (agent == null) return;

        if (!playTeasePose)
        {
            if (currentState == AIState.Dormant)
            {
                currentState = AIState.Patrol;
                hasInitializedPatrol = false;
                if (agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = false;
            }
            return;
        }

        // BASEMENT SCENE: he says ONE thing - the tease line. Everything else he was playing (ambient loop, chase music,
        // a leftover laugh) is cut, and no laughs are allowed until well after he has dragged the player away.
        voiceMuteUntil = Time.time + teaseDuration + 30f;
        if (enemyAudioSource != null)
        {
            enemyAudioSource.Stop();
            enemyAudioSource.clip = null;
            enemyAudioSource.loop = false;
        }

        currentState = AIState.Tease;
        teaseTarget = targetToLookAt;
        teaseTimer = teaseDuration;
        teaseLeaveTarget = leaveTarget;

        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = true; // Stop moving!
        }

        // Tease animation chalayen (Jumpscare/Roar)
        if (enemyAnimator != null)
        {
            enemyAnimator.SetTrigger("Tease");
        }

        // the tease dialogue ("Peek-a-boo, I finally found you...")
        if (enemyAudioSource != null && teaseVoiceLines != null && teaseVoiceLines.Length > 0 && teaseVoiceLines[0] != null)
        {
            Say(teaseVoiceLines[0]);
            saidPeekaboo = true;
            Debug.Log("Enemy says his tease line.");
        }
    }

    private void TeaseBehavior()
    {
        // Keep looking at the player while standing still
        if (teaseTarget != null)
        {
            Vector3 direction = (teaseTarget.position - transform.position).normalized;
            direction.y = 0;
            if (direction.sqrMagnitude > 0.01f)
            {
                Quaternion lookRot = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, Time.deltaTime * 5f);
            }
        }

        teaseTimer -= Time.deltaTime;
        if (teaseTimer <= 0)
        {
            // Done teasing, go back to normal patrol and ignore player for 1 second so he doesn't instantly insta-kill you, but chases sooner.
            ignorePlayerTimer = 1f; // Pehle 10 seconds tha, ab 1 second kar diya!

            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                if (teaseLeaveTarget != null)
                {
                    NavMeshPath path = new NavMeshPath();
                    agent.CalculatePath(teaseLeaveTarget.position, path);

                    if (path.status == NavMeshPathStatus.PathComplete)
                    {
                        agent.SetDestination(teaseLeaveTarget.position);
                        hasSetLeaveDestination = true;
                        leaveStuckTimer = 0f;
                        currentState = AIState.LeaveTease; // Walk away normally
                    }
                    else
                    {
                        // NavMesh is broken at stairs! Warp him immediately so he doesn't freeze.
                        Debug.LogWarning("NavMesh path is broken to LeaveTarget! Warping immediately.");
                        agent.Warp(teaseLeaveTarget.position);
                        EndTeaseState();
                    }
                }
                else
                {
                    EndTeaseState();
                }
            }
        }
    }

    private void LeaveTeaseBehavior()
    {
        if (teaseLeaveTarget == null)
        {
            EndTeaseState();
            return;
        }

        agent.speed = patrolSpeed;
        if (!hasSetLeaveDestination)
        {
            agent.SetDestination(teaseLeaveTarget.position);
            hasSetLeaveDestination = true;
        }

        HandleFootsteps();
        ResetAudioToAmbient();

        // Safely ignore player during this state
        ignorePlayerTimer = 1f;

        // Agar pahunch gaya
        if (!agent.pathPending && agent.remainingDistance < 1f)
        {
            Debug.Log("Enemy reached LeaveTarget. Ending tease state.");
            EndTeaseState();
            return;
        }

        // Failsafe: Agar phir bhi phans gaya to 4 seconds baad teleport kar do
        leaveStuckTimer += Time.deltaTime;
        if (leaveStuckTimer > 4f)
        {
            Debug.LogWarning("Enemy stuck while trying to leave Tease. Warping to LeaveTarget!");
            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
            {
                agent.Warp(teaseLeaveTarget.position);
            }
            EndTeaseState();
            leaveStuckTimer = 0f;
        }
    }

    private void EndTeaseState()
    {
        ProgressionManager pm = FindAnyObjectByType<ProgressionManager>();
        if (pm != null && pm.currentPhase != ProgressionManager.GamePhase.Nightmare)
        {
            Debug.Log("Nightmare phase not active yet. Enemy is going back to sleep (Dormant) after tease.");
            currentState = AIState.Dormant;
            gameObject.SetActive(false); // Disappears!
        }
        else
        {
            Debug.Log("Nightmare phase is active. Enemy is returning to Patrol after tease.");
            currentState = AIState.Patrol;
            GetNewPatrolTarget();
        }
    }

    void OnGUI()
    {
        if (showDebugOverlay && agent != null && gameObject.activeInHierarchy)
        {
            GUI.color = Color.red;
            GUILayout.Label("--- ENEMY DEBUG ---");
            GUILayout.Label("State: " + currentState);
            GUILayout.Label("On NavMesh: " + agent.isOnNavMesh);
            GUILayout.Label("Has Path: " + agent.hasPath);
            GUILayout.Label("Path Status: " + agent.pathStatus);
            GUILayout.Label("Is Stopped: " + agent.isStopped);
            GUILayout.Label("Velocity: " + agent.velocity.magnitude);
            GUILayout.Label("Agent Speed: " + agent.speed);
            GUILayout.Label("Remaining Dist: " + agent.remainingDistance);

            if (playerTransform != null)
            {
                float dist = Vector3.Distance(transform.position, playerTransform.position);
                Vector3 dir = (playerTransform.position - transform.position).normalized;
                float angle = Vector3.Angle(transform.forward, dir);
                GUILayout.Label($"Dist to Player: {dist:F1} (Range: {detectionRange})");
                GUILayout.Label($"Angle to Player: {angle:F1} (FOV: {fovAngle})");

                RaycastHit hit;
                bool hitWall = Physics.Raycast(transform.position + Vector3.up, dir, out hit, dist, obstacleMask);
                string hitName = hitWall ? hit.transform.name : "None";
                GUILayout.Label($"Raycast Hit: {hitName}");
            }
            else
            {
                GUILayout.Label("Player Transform: NULL!");
            }

            GUILayout.Label("Ignore Timer: " + ignorePlayerTimer);

            if (enemyAnimator != null)
            {
                GUILayout.Label("Animator Speed: " + enemyAnimator.GetFloat("Speed"));
            }
            GUI.color = Color.white;
        }
    }

    private void ResetAudioToAmbient()
    {
        if (Time.time < voiceMuteUntil) return;   // quiet while the basement scene plays
        if (enemyAudioSource != null)
        {
            // Agar pehle se chase music baj raha tha to use band karo
            if (ambientSound != null)
            {
                if (enemyAudioSource.clip != ambientSound)
                {
                    enemyAudioSource.clip = ambientSound;
                    enemyAudioSource.Play();
                }
            }
            else if (enemyAudioSource.clip == chaseMusic)
            {
                enemyAudioSource.Stop();
                enemyAudioSource.clip = null;
            }
        }
    }
}
