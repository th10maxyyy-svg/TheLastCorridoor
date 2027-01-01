using UnityEngine;

/// <summary>
/// What makes the joker look alive, added ON TOP of his animation clips:
///   FEET   the walk / run clips play exactly as fast as he moves (no gliding), and every time a foot really touches
///          the floor in the animation his step is heard
///   HEAD   he looks at the player while hunting, looks around while strolling and searching, always with a crooked,
///          broken-doll tilt that sometimes jerks
///   SHOCK  while the taser current runs through him his body shakes
/// Added automatically by EnemyAI - no setup needed.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]   // after EnemyAI has placed the model
public class EnemyHorrorFX : MonoBehaviour
{
    [Header("Head")]
    [Tooltip("Kitni degree sar terha (sideways) jhuka rahe")]
    public float headTilt = 20f;
    [Tooltip("Achanak jhatke (twitch) ki taqat")]
    public float twitchStrength = 16f;
    [Tooltip("Player ki taraf sar ghuma kar ghoorne ki zyada se zyada degree")]
    public float maxStareAngle = 75f;

    [Header("Movement")]
    [Tooltip("Chalne ki raftaar mein be-tarteebi (0 = bilkul normal)")]
    public float gaitIrregularity = 0.25f;

    [Header("Ground speed of his clips at normal playback (metres per second, measured from the feet)")]
    public float walkClipSpeed = 1.24f;
    public float creepClipSpeed = 1.95f;
    public float runClipSpeed = 5.4f;

    /// <summary>Cinematics (AI switched off): he looks at this and nothing else. Null = normal behaviour.</summary>
    [System.NonSerialized] public Transform stareAt;
    /// <summary>Cinematics: how many degrees he bends forward at the waist.</summary>
    [System.NonSerialized] public float bend;
    /// <summary>JUMPSCARE: his face is held exactly here (his whole body is moved, whatever clip plays). Weight 0 = off.</summary>
    [System.NonSerialized] public Vector3 facePoint;
    [System.NonSerialized] public float faceWeight;
    /// <summary>Gestures play this fast (JokerTorment holds a pose by slowing it down). 1 = normal.</summary>
    [System.NonSerialized] public float gesturePace = 1f;
    /// <summary>Cinematics: his steps are heard although the AI is off.</summary>
    [System.NonSerialized] public bool stepsInScene;
    /// <summary>0 ... 1: he does not look at the player as usual, his head turns like an owl's by this much (below zero = off).</summary>
    [System.NonSerialized] public float owl = -1f;
    [System.NonSerialized] public float owlTilt, owlLift;
    private float owlSide;

    private EnemyAI ai;
    private JokerVoice voice;
    private UnityEngine.AI.NavMeshAgent agent;
    private JokerBody body;
    private Light glow;
    private Animator anim;
    private Transform head, neck, spine, hips, player;
    private readonly Transform[] foot = new Transform[2];
    private readonly float[] footLow = new float[2], footHigh = new float[2];
    private readonly bool[] footUp = new bool[2];

    private float tilt, tiltTarget, nextTiltChange;
    private float twitchStart = -9f, twitchLength = 0.2f, nextTwitch;
    private Vector3 twitchEuler;
    private Vector3 look = Vector3.forward;   // where the face points, in his own space
    private float lookWeight, seed;

    private static readonly int Walk = Animator.StringToHash("Walking"), Creep = Animator.StringToHash("Creep Walk"), RunState = Animator.StringToHash("Run"),
                                Swipe = Animator.StringToHash("Hell Slammer A"), Slam = Animator.StringToHash("Slam"),
                                LaughState = Animator.StringToHash("Laugh Big"), Dance = Animator.StringToHash("Twist"), BowState = Animator.StringToHash("Bow");

    void Start()
    {
        ai = GetComponent<EnemyAI>();
        voice = GetComponent<JokerVoice>();
        body = GetComponent<JokerBody>();
        agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
        anim = ai != null ? ai.enemyAnimator : GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman)
        {
            head = anim.GetBoneTransform(HumanBodyBones.Head);
            neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            spine = anim.GetBoneTransform(HumanBodyBones.Chest);
            hips = anim.GetBoneTransform(HumanBodyBones.Spine);
            foot[0] = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            foot[1] = anim.GetBoneTransform(HumanBodyBones.RightFoot);
        }

        if (GetComponent<JokerTalk>() == null) gameObject.AddComponent<JokerTalk>();      // hands and nods while he speaks
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc != null) player = pc.transform;

        seed = Random.Range(0f, 100f);
        tiltTarget = Random.Range(0.6f, 1f) * headTilt * (Random.value < 0.5f ? -1f : 1f);
        nextTwitch = Time.time + Random.Range(2f, 5f);
        for (int i = 0; i < 2; i++) { footLow[i] = 99f; footHigh[i] = -99f; }
    }

    // ------------------------------------------------------------------ legs
    void Update()
    {
        if (ai == null || anim == null) return;
        EnemyAI.AIState s = ai.State;
        if (s == EnemyAI.AIState.Stunned) return;
        if (s == EnemyAI.AIState.Dormant || !ai.isActiveAndEnabled) return;

        AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(0);
        int state = info.shortNameHash;
        // The attack clip plays faster (a quick lunge); everything else (yell...) keeps its normal speed.
        if ((state == Swipe || state == Slam) && s == EnemyAI.AIState.Chase) { anim.speed = ai.AttackAnimSpeed; return; }

        bool walk = state == Walk, creep = state == Creep, run = state == RunState;
        if (!walk && !creep && !run) { anim.speed = gesturePace; return; }

        // FEET MATCH THE GROUND: the clip plays exactly as fast as he really moves, so he never slides.
        float vel = agent != null ? agent.velocity.magnitude : 0f;
        float natural = run ? (body != null ? body.RunSpeed : runClipSpeed) : creep ? creepClipSpeed : body != null ? body.WalkSpeed : walkClipSpeed;
        float match = Mathf.Clamp(vel / natural, run ? 0.6f : 0.3f, body != null && body.Low ? 2.7f : 2f);
        float n = Mathf.PerlinNoise(Time.time * 0.6f, seed) - 0.5f;   // a tiny unevenness keeps it creepy
        anim.speed = match * (1f + n * gaitIrregularity * 0.3f);
    }

    /// <summary>A step is heard at the moment the foot comes down in the animation.</summary>
    private void Steps(EnemyAI.AIState s)
    {
        if (voice == null || agent == null || foot[0] == null) return;
        bool moving = stepsInScene || (agent.enabled && agent.velocity.sqrMagnitude > 0.05f);
        float ground = transform.position.y;
        for (int i = 0; i < 2; i++)
        {
            float h = foot[i].position.y - ground;
            // the range slowly forgets old values, so it fits whatever clip is playing
            footLow[i] = Mathf.Min(Mathf.Lerp(footLow[i], footHigh[i], Time.deltaTime * 0.15f), h);
            footHigh[i] = Mathf.Max(Mathf.Lerp(footHigh[i], footLow[i], Time.deltaTime * 0.15f), h);
            float range = footHigh[i] - footLow[i];
            if (range < 0.03f) continue;
            float k = (h - footLow[i]) / range;
            if (k > 0.45f) footUp[i] = true;
            else if (footUp[i] && k < 0.22f)
            {
                footUp[i] = false;
                if (!moving) continue;
                bool running = agent.enabled && agent.velocity.magnitude > 2.6f;
                voice.Step(foot[i].position, running ? 1f : s == EnemyAI.AIState.Search ? 0.4f : 0.62f);
                if (running && player != null)
                {
                    float d = Vector3.Distance(player.position, transform.position);
                    if (d < 8f) PlayerFeel.Shake(0.16f * (1f - d / 8f));   // the floor trembles when he is close
                }
            }
        }
    }

    /// <summary>
    /// When he is close he must be SEEN: a weak, cold light from below, only on his face (the oldest trick of the theatre).
    /// Far away or on his stroll he stays a shadow.
    /// </summary>
    private void FaceLight()
    {
        float want = 0f;
        if (player != null && stareAt == null && ai.isActiveAndEnabled)
        {
            float d = Vector3.Distance(player.position, head.position);
            EnemyAI.AIState s = ai.State;
            if (s == EnemyAI.AIState.Torment || s == EnemyAI.AIState.Chase || s == EnemyAI.AIState.Tease) want = Mathf.Clamp01((7f - d) / 4f) * (s == EnemyAI.AIState.Chase ? 0.3f : 0.42f);
            else if (ai.InspectingHiding) want = bend > 5f ? 0.55f : 0.7f;             // the hidden player must see WHO is standing there
        }
        if (glow == null)
        {
            if (want <= 0f && faceWeight <= 0f) return;
            GameObject g = new GameObject("Face Light");
            g.transform.SetParent(transform, false);
            glow = g.AddComponent<Light>();
            glow.type = LightType.Point; glow.range = 2.4f; glow.shadows = LightShadows.None; glow.color = new Color(0.86f, 0.92f, 0.95f); glow.intensity = 0f;
        }
        glow.intensity = Mathf.MoveTowards(glow.intensity, HorrorLights.Dark && PlayerFeel.IsBlackout ? 0f : want, Time.deltaTime * 3f);
        glow.transform.position = head.position + head.forward * 0.72f - Vector3.up * 0.42f + transform.right * 0.3f;
        if (faceWeight > 0f && Camera.main != null) FootLight(glow, Camera.main.transform, faceWeight);
    }

    // ------------------------------------------------------------------ head
    void LateUpdate()
    {
        if (ai == null || head == null) return;
        FaceLight();
        bool directed = stareAt != null;
        if (bend > 0.1f && hips != null)
        {
            // shared by the lower and the upper back, the head stays free to look
            Quaternion b = Quaternion.AngleAxis(bend * 0.5f, transform.right);
            hips.rotation = b * hips.rotation;
            if (spine != null) spine.rotation = b * spine.rotation;
        }
        if (owl >= 0f)
        {
            if (Camera.main != null) OwlTurn(anim, head, Camera.main.transform.position, owl, owlTilt, ref owlSide, owlLift);
            look = transform.InverseTransformDirection(head.forward);           // from here he goes on, no jump
            if (faceWeight > 0f) PinFace(anim, head, facePoint, faceWeight);
            return;
        }
        owlSide = 0f;
        if (stepsInScene) Steps(EnemyAI.AIState.Patrol);
        if (!ai.isActiveAndEnabled && !directed) return;

        EnemyAI.AIState s = ai.State;
        if (!directed)
        {
            if (!stepsInScene) Steps(s);
            if (s == EnemyAI.AIState.Stunned) { Shock(); return; }
            if (s == EnemyAI.AIState.Dormant) return;
        }

        int state = anim != null ? anim.GetCurrentAnimatorStateInfo(0).shortNameHash : 0;
        bool attacking = state == Swipe || state == Slam;   // don't fight the attack animation

        bool hunting = s == EnemyAI.AIState.Chase || s == EnemyAI.AIState.Tease || s == EnemyAI.AIState.Torment;
        Transform target = directed ? stareAt : player;
        bool stares = directed || (player != null && (hunting || s == EnemyAI.AIState.CinematicEscape || s == EnemyAI.AIState.BasementRefuse));
        float weight = attacking && !directed ? 0f : 1f;
        if (!directed && !attacking && (state == LaughState || state == Dance || state == BowState)) weight = 0.3f;   // the whole body plays: only a hint of the stare
        Vector3 want;   // in his own space
        if (stares && target != null)
        {
            Vector3 at = directed ? target.position : target.position + Vector3.up * 0.6f;
            want = transform.InverseTransformDirection((at - head.position).normalized);
            want = Vector3.RotateTowards(Vector3.forward, want, maxStareAngle * Mathf.Deg2Rad, 0f);
        }
        else
        {
            // looks around slowly; while searching wider, and a little upwards from his bent back
            bool search = s == EnemyAI.AIState.Search || s == EnemyAI.AIState.InvestigateSound;
            float wide = search ? 60f : 26f, rate = search ? 0.45f : 0.22f;
            float yaw = (Mathf.PerlinNoise(Time.time * rate, seed + 5f) - 0.5f) * 2f * wide;
            float pitch = (Mathf.PerlinNoise(Time.time * rate, seed + 9f) - 0.5f) * 18f;
            want = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
            if (!search) weight *= 0.75f;
        }
        lookWeight = Mathf.MoveTowards(lookWeight, weight, Time.deltaTime * 3.5f);
        look = Vector3.RotateTowards(look, want, (directed ? 10f : hunting ? 4.5f : 2.2f) * Time.deltaTime, 1f);
        Vector3 dir = transform.TransformDirection(look);

        // Broken-doll tilt that slowly drifts from one side to the other
        if (Time.time >= nextTiltChange)
        {
            nextTiltChange = Time.time + Random.Range(3f, 7f);
            tiltTarget = Random.Range(0.3f, 1f) * headTilt * (Random.value < 0.5f ? -1f : 1f);
        }
        tilt = Mathf.Lerp(tilt, tiltTarget, 1f - Mathf.Exp(-(hunting ? 3f : 1.2f) * Time.deltaTime));

        // A jerk of the head: quick in, slower out (it used to jump there and back within one frame, which looked like a bug)
        if (Time.time >= nextTwitch)
        {
            nextTwitch = Time.time + (hunting ? Random.Range(1.6f, 3.5f) : Random.Range(3.5f, 8f));
            twitchStart = Time.time;
            twitchLength = Random.Range(0.22f, 0.38f);
            twitchEuler = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.7f, 0.7f), Random.value < 0.5f ? -1f : 1f) * twitchStrength;
        }
        float tw = (Time.time - twitchStart) / twitchLength;
        float jerk = tw < 0f || tw > 1f ? 0f : tw < 0.2f ? Mathf.SmoothStep(0f, 1f, tw / 0.2f) : Mathf.SmoothStep(1f, 0f, (tw - 0.2f) / 0.8f);

        // the turn is shared by neck and head, so it never breaks at one joint
        if (neck != null) neck.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(head.forward, dir), 0.4f * lookWeight) * neck.rotation;
        Quaternion turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(head.forward, dir), lookWeight);
        Quaternion lean = Quaternion.AngleAxis(tilt * lookWeight * (directed ? 0.6f : 1f), dir);
        head.rotation = lean * turn * head.rotation * Quaternion.Euler(twitchEuler * jerk * lookWeight);
        if (faceWeight > 0f) PinFace(anim, head, facePoint, faceWeight);
    }

    /// <summary>Moves the body so that the face is at this point.</summary>
    public static void PinFace(Animator a, Transform head, Vector3 at, float weight)
    {
        Transform root = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.Hips) : null;
        if (root != null && head != null) root.position += (at - (head.position + Vector3.up * 0.06f)) * Mathf.Clamp01(weight);
    }

    /// <summary>
    /// His face is held at a point AND looks straight at somebody. (stareAt turns the head from his full height; when the face is then
    /// brought down to the other one's face he would look at the floor, one sees his bald head only.)
    /// </summary>
    public static void FaceToFace(Animator a, Transform head, Vector3 at, Vector3 eyes, float tilt)
    {
        if (a == null || head == null || !a.isHuman) return;
        PinFace(a, head, at, 1f);
        LookStraight(a, head, eyes, tilt);
        PinFace(a, head, at, 1f);
    }

    /// <summary>Whatever the body does: neck and head turn until the face looks exactly at a point.</summary>
    public static void LookStraight(Animator a, Transform head, Vector3 eyes, float tilt, float weight = 1f)
    {
        Transform neck = a.GetBoneTransform(HumanBodyBones.Neck);
        // the crown of the head: up when he looks ahead, forward when he looks down at the floor (without a jump in between)
        Vector3 to = (eyes - head.position).normalized;
        Vector3 up = Vector3.up * Mathf.Sqrt(Mathf.Max(0.0001f, 1f - to.y * to.y)) - a.transform.forward * to.y;
        for (int k = 0; k < 2; k++)
        {
            Transform b = k == 0 ? neck : head;
            if (b == null) continue;
            Vector3 d = eyes - head.position;
            d -= Vector3.ProjectOnPlane(up, d).normalized * 0.04f;
            Quaternion q = Quaternion.LookRotation(d, up) * Quaternion.Euler(JokerTalk.NodOf(a) * 0.6f, 0f, tilt) * Quaternion.Inverse(Quaternion.LookRotation(head.forward, head.up));
            b.rotation = Quaternion.Slerp(Quaternion.identity, q, (k == 0 ? 0.6f : 1f) * weight) * b.rotation;
        }
    }

    /// <summary>
    /// Like an owl: the body stays as it is, only back, neck and head turn - much further than a man could - until he looks at 'eyes'.
    /// k = 0 not at all ... 1 completely. 'side' keeps the direction once it is chosen (start with 0).
    /// </summary>
    public static void OwlTurn(Animator a, Transform head, Vector3 eyes, float k, float tilt, ref float side, float lift = 0f)
    {
        if (a == null || head == null || k <= 0f) return;
        if (lift != 0f)
        {
            // he raises his back first (kneeling over something his face is near the floor)
            Transform low = a.GetBoneTransform(HumanBodyBones.Spine), mid = a.GetBoneTransform(HumanBodyBones.Chest);
            Quaternion up = Quaternion.AngleAxis(-lift * 0.5f * k * k * (3f - 2f * k), a.transform.right);
            if (low != null) low.rotation = up * low.rotation;
            if (mid != null) mid.rotation = up * mid.rotation;
        }
        Vector3 to = Vector3.ProjectOnPlane(eyes - head.position, Vector3.up);
        float need = Vector3.SignedAngle(a.transform.forward, to, Vector3.up);
        if (side == 0f) side = need < 0f ? -1f : 1f;
        if (Mathf.Abs(need) > 120f && Mathf.Sign(need) != side) need += 360f * side;
        float s = k * k * (3f - 2f * k);
        HumanBodyBones[] b = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck };
        float[] part = { 0.13f, 0.17f, 0.13f, 0.24f };
        for (int i = 0; i < b.Length; i++) { Transform t = a.GetBoneTransform(b[i]); if (t != null) t.rotation = Quaternion.AngleAxis(need * part[i] * s, Vector3.up) * t.rotation; }
        LookStraight(a, head, eyes, tilt * s, s);
    }

    /// <summary>A face right in front of the eyes is lit hard from below, like by the foot lights of a stage.</summary>
    public static void FootLight(Light l, Transform eye, float weight)
    {
        if (PlayerFeel.IsBlackout) { l.intensity = 0f; return; }
        l.transform.position = Vector3.Lerp(l.transform.position, eye.position + eye.forward * 0.06f + eye.right * 0.17f - eye.up * 0.3f, weight);
        l.intensity = Mathf.Lerp(l.intensity, 0.72f, weight);
    }

    /// <summary>The point where a face fills the picture.</summary>
    public static Vector3 BeforeTheEyes(Transform eye, float distance)
    {
        Vector3 f = Vector3.Lerp(eye.forward, Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized, 0.5f).normalized;
        // not through a wall behind him
        if (Physics.Raycast(eye.position, f, out RaycastHit h, distance + 0.2f, ~0, QueryTriggerInteraction.Ignore) && h.collider.GetComponentInParent<EnemyAI>() == null && h.collider.GetComponentInParent<PlayerController>() == null)
            distance = Mathf.Max(0.3f, h.distance - 0.2f);
        return eye.position + f * distance - Vector3.up * 0.03f;
    }

    /// <summary>The current makes every muscle cramp: short, hard jolts through back and head.</summary>
    private void Shock()
    {
        if (ai.shockEffect == null || !ai.shockEffect.activeSelf) return;
        float burst = Mathf.Clamp01(Mathf.PerlinNoise(Time.time * 3.1f, seed) * 2.2f - 0.7f);
        float a = Mathf.Sin(Time.time * 71f) * 3.2f * burst, b = Mathf.Sin(Time.time * 53f + 1f) * 4.5f * burst;
        if (spine != null) spine.localRotation *= Quaternion.Euler(a, b * 0.4f, b * 0.5f);
        head.localRotation *= Quaternion.Euler(b, a, a);
    }
}
