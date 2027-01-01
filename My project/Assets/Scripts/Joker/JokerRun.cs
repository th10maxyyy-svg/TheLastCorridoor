using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The weight in his running. The clip only moves his legs and arms; this makes him a body with mass:
///   he throws himself forward when he starts and sits back when he brakes, he leans into the curve,
///   and when the player is nearly in his reach his hands come forward and snatch at him, one after the other.
/// Runs before he turns his head (EnemyHorrorFX) and before his feet find the floor (JokerFeet).
/// </summary>
[DefaultExecutionOrder(45)]
public class JokerRun : MonoBehaviour
{
    [Tooltip("Degrees he leans forward per m/s2 of acceleration")] public float push = 0.8f;
    [Tooltip("How much of the real banking angle of a curve he shows")] [Range(0f, 1f)] public float bank = 0.42f;
    [Tooltip("Metres from which he snatches at the player")] public float reachFrom = 4.6f;

    private static readonly int RunState = Animator.StringToHash("Run");
    private EnemyAI ai;
    private NavMeshAgent agent;
    private Animator anim;
    private JokerBody body;
    private Transform hips, player;
    private Vector3 was, facing;
    private float speed, pitch, roll, pitchV, rollV, accel;
    private float grab = -1f, rest;
    private bool left;

    /// <summary>Seconds from Claw() until the claws are in the player.</summary>
    public const float ClawHit = 0.33f;
    private bool claw;
    /// <summary>A real blow out of the run: wide, across the player's back (EnemyAI). False if he does not run on two legs.</summary>
    public bool Claw()
    {
        if (anim == null || hips == null || (body != null && body.Low)) return false;
        AnimatorStateInfo i = anim.IsInTransition(0) ? anim.GetNextAnimatorStateInfo(0) : anim.GetCurrentAnimatorStateInfo(0);
        if (i.shortNameHash != RunState) return false;
        Side(); grab = 0f; claw = true;
        return true;
    }
    // the hand that swings forward anyway goes on - towards the player
    private void Side()
    {
        Transform l = anim.GetBoneTransform(HumanBodyBones.LeftHand), r = anim.GetBoneTransform(HumanBodyBones.RightHand);
        left = Vector3.Dot(l.position - r.position, transform.forward) > 0f;
    }

    void Awake() { ai = GetComponent<EnemyAI>(); agent = GetComponent<NavMeshAgent>(); body = GetComponent<JokerBody>(); }
    void OnEnable() { was = transform.position; facing = transform.forward; speed = accel = pitch = roll = 0f; grab = -1f; }

    void LateUpdate()
    {
        if (ai == null || agent == null) return;
        if (anim == null || anim != ai.enemyAnimator) { anim = ai.enemyAnimator; if (anim == null || !anim.isHuman) return; hips = anim.GetBoneTransform(HumanBodyBones.Hips); }
        float dt = Time.deltaTime;
        if (dt <= 0f || hips == null) return;

        Vector3 step = transform.position - was; step.y = 0f;
        float turn = Vector3.SignedAngle(facing, transform.forward, Vector3.up) / dt;
        was = transform.position; facing = transform.forward;
        bool jumped = step.magnitude > 1.2f;                              // he was put somewhere else
        float now = jumped ? speed : step.magnitude / dt;
        if (jumped) turn = 0f;
        float smooth = 1f - Mathf.Exp(-dt * 11f);
        float before = speed;
        speed = Mathf.Lerp(speed, now, smooth);
        accel = Mathf.Lerp(accel, Mathf.Clamp((speed - before) / dt, -26f, 26f), smooth);

        AnimatorStateInfo i = anim.IsInTransition(0) ? anim.GetNextAnimatorStateInfo(0) : anim.GetCurrentAnimatorStateInfo(0);
        bool runs = ai.enabled && agent.enabled && i.shortNameHash == RunState && ai.State != EnemyAI.AIState.Stunned;
        bool low = body != null && body.Low;

        float toPitch = 0f, toRoll = 0f;
        if (runs)
        {
            toPitch = Mathf.Clamp(accel * push, -11f, 13f) * (low ? 0.3f : 1f);
            toRoll = -Mathf.Clamp(Mathf.Atan(turn * Mathf.Deg2Rad * speed / 9.81f) * Mathf.Rad2Deg * bank, -17f, 17f) * (low ? 0.4f : 1f);
        }
        pitch = Mathf.SmoothDamp(pitch, toPitch, ref pitchV, 0.13f, 400f, dt);
        roll = Mathf.SmoothDamp(roll, toRoll, ref rollV, 0.16f, 400f, dt);
        if (Mathf.Abs(pitch) + Mathf.Abs(roll) > 0.1f)
        {
            // about the point where he stands, like a real body: the feet stay, the head goes
            Vector3 floor = transform.position - Vector3.up * agent.baseOffset;
            Quaternion q = Quaternion.AngleAxis(roll, transform.forward) * Quaternion.AngleAxis(pitch, transform.right);
            hips.position = floor + q * (hips.position - floor);
            hips.rotation = q * hips.rotation;
        }
        Snatch(runs && !low && ai.State == EnemyAI.AIState.Chase, dt);
    }

    private void Snatch(bool may, float dt)
    {
        if (player == null) { GameObject p = GameObject.FindGameObjectWithTag("Player"); if (p == null) return; player = p.transform; }
        Vector3 to = player.position + Vector3.up * 0.25f - hips.position;
        float d = new Vector2(to.x, to.z).magnitude;
        bool ahead = Vector3.Dot(transform.forward, to) > 0.6f * to.magnitude;
        rest -= dt;
        if (grab < 0f)
        {
            if (!may || !ahead || d > reachFrom || rest > 0f) return;
            Side();
            grab = 0f; claw = false;
        }
        const float Up = 0.2f, Hold = 0.34f, Down = 0.3f;
        grab += dt;
        if (!may && grab < Up + Hold) grab = Mathf.Max(grab, Up + Hold);
        if (grab >= Up + Hold + Down) { grab = -1f; rest = Random.Range(0.12f, 0.5f); return; }
        float w = grab < Up ? Mathf.SmoothStep(0f, 1f, grab / Up) : grab < Up + Hold ? 1f : Mathf.SmoothStep(1f, 0f, (grab - Up - Hold) / Down);
        w *= claw ? 1f : 0.82f;
        Transform shoulder = anim.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        float side = left ? -1f : 1f, length = JokerArms.Length(anim, left);
        Vector3 aim = (player.position + Vector3.up * 0.45f - shoulder.position).normalized;
        aim = Vector3.RotateTowards(transform.forward, aim, 50f * Mathf.Deg2Rad, 0f);
        // a snatch: from the side towards the middle
        aim = Quaternion.AngleAxis(side * (claw ? Mathf.Lerp(58f, -34f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, Up + Hold, grab))) : Mathf.Lerp(16f, -7f, Mathf.Clamp01(grab / (Up + Hold)))), Vector3.up) * aim;
        Vector3 wrist = shoulder.position + aim * length * 0.93f;
        JokerArms.Reach(anim, left, wrist, (aim + Vector3.up * 0.12f).normalized, Vector3.down, (transform.right * side - Vector3.up * 0.7f).normalized, w);
        float bend = Mathf.Lerp(6f, 46f, Mathf.InverseLerp(Up, Up + Hold, grab));
        for (int f = 1; f < 5; f++) JokerArms.Finger(anim, left, f, bend, (f - 2.5f) * 7f, w);
    }
}
