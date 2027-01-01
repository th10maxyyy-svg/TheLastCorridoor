using UnityEngine;

/// <summary>
/// The joker's feet belong to the floor. Runs after his animation and all other changes to his body:
///   HEIGHT   the clips come from different places and stand a little too high or too low: the hips are moved until the lower
///            foot touches the floor (flying moments of a run are left alone)
///   PLANT    a foot that touches the floor stays exactly there until the animation lifts it - no gliding
///   STEP     when he turns on the spot the foot does not twist along: it is lifted and put down again
///   TOES     bend instead of going through the tiles, hands on the floor (all fours) as well
/// Needs nothing but a human Animator; EnemyAI adds it by itself. 'seated' = the hips stay where they are (the chair in the menu).
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(150)]
public class JokerFeet : MonoBehaviour
{
    public Animator animator;
    [Tooltip("Sits on something: only the feet are put on the floor")]
    public bool seated;
    [Tooltip("The highest step up or down that a foot follows (stairs)")]
    public float stepHeight = 0.32f;
    [Range(0f, 1f)] public float weight = 1f;
    [Tooltip("Where there are no colliders (menu): the height of the floor")]
    public float flatFloor = float.NaN;
    /// <summary>His face is held somewhere: the hips stay where they are.</summary>
    [System.NonSerialized] public bool hold;
    /// <summary>Forget where the feet stood (he was put somewhere else in the dark).</summary>
    public void Fresh() { fresh = true; if (smooth != null) smooth.Fresh(); }
    private JokerSmooth smooth;
    /// <summary>Only for tests: false = the feet do not see the next step of the stairs.</summary>
    public static bool StepAhead = true;

    /// <summary>Gives feet to a double of him.</summary>
    public static JokerFeet On(GameObject g, Animator a)
    {
        JokerFeet f = g.GetComponent<JokerFeet>();
        if (f == null) f = g.AddComponent<JokerFeet>();
        f.animator = a; f.hips = null; f.fresh = true;
        return f;
    }

    // where his soles are, in the space of the foot and toe bone (measured from the mesh, metres)
    private static readonly Vector3 Heel = new Vector3(0f, 0.033f, -0.103f), Ball = new Vector3(0f, 0.205f, 0f), Tip = new Vector3(0f, 0.05f, 0f);
    private const float Skin = 0.012f;

    private class Leg
    {
        public Transform upper, lower, foot, toe;
        public bool planted;
        public Vector3 lockAt, offset, from, was;
        public float pace;                 // how fast the animation moves this foot over the floor
        public float step = 1f, ground, lift;
        public float drift;
        public Vector3 hinge; public float bent;       // the axis of the knee, in the space of the thigh (learned from the clip where it bends most)
    }

    private readonly Leg[] legs = { new Leg(), new Leg() };
    private readonly Transform[] arm = new Transform[2], fore = new Transform[2], hand = new Transform[2], finger = new Transform[2];
    private Transform hips;
    private float low, floor;
    private bool fresh = true;
    private Vector3 lastPlace;
    private EnemyHorrorFX fx;
    private EnemyAI brain;
    private float going, setPace = -1f;
    /// <summary>A scene that wants to play a walk faster or slower than he really moves.</summary>
    [System.NonSerialized] public bool freePace;
    private static readonly RaycastHit[] hits = new RaycastHit[16];

    /// <summary>How far the hips are moved right now (for tests).</summary>
    public float Shift => -low;

    void Start() { Find(); }
    void OnEnable() { fresh = true; }

    private bool Find()
    {
        if (animator == null)
        {
            EnemyAI ai = GetComponent<EnemyAI>();
            animator = ai != null ? ai.enemyAnimator : GetComponentInChildren<Animator>();
        }
        if (animator == null || !animator.isHuman) return false;
        fx = GetComponent<EnemyHorrorFX>();
        brain = GetComponent<EnemyAI>();
        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        for (int i = 0; i < 2; i++)
        {
            Leg l = legs[i];
            l.upper = animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            l.lower = animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            l.foot = animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            l.toe = animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            arm[i] = animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            fore[i] = animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            hand[i] = animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            finger[i] = animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal);
        }
        smooth = JokerSmooth.On(gameObject, animator);
        return hips != null && legs[0].foot != null && legs[1].foot != null;
    }

    // ------------------------------------------------------------------ every frame, after the animation
    void LateUpdate()
    {
        if (hips == null && !Find()) return;
        if (weight <= 0f || !animator.isActiveAndEnabled) { fresh = true; return; }
        float dt = Time.deltaTime;
        if (dt <= 0f && !fresh) dt = 0f;

        Vector3 place = animator.transform.position;
        if ((place - lastPlace).sqrMagnitude > 0.36f) fresh = true;             // he was put somewhere else
        Vector3 moved = place - lastPlace; moved.y = 0f;
        float speed = fresh || dt <= 0f ? 0f : moved.magnitude / dt;
        lastPlace = place;
        Pace(dt, speed);
        bool held = seated || hold || (fx != null && fx.isActiveAndEnabled && fx.faceWeight > 0.01f);
        if (fresh) smooth.Fresh();
        smooth.Body(held);

        floor = Ground(new Vector3(hips.position.x, 0f, hips.position.z), hips.position.y + 0.2f, 2.6f, float.NaN);
        if (float.IsNaN(floor)) { fresh = true; return; }                       // in the air, no floor known

        foreach (Leg l in legs)
        {
            l.ground = Ground(l.foot.position, floor + 1f, 2f, floor);
            BendToe(l);
        }
        float a = SoleOf(legs[0]) - legs[0].ground, b = SoleOf(legs[1]) - legs[1].ground;
        float m = Mathf.Min(a, b);

        // ---- height of the whole body
        bool pinned = held;
        if (m > 0.55f) { fresh = true; if (!pinned) return; }                   // lifted, thrown, falling: not our business
        if (pinned) low = Mathf.MoveTowards(low, 0f, dt * 0.8f);
        else if (fresh) low = Mathf.Clamp(m, -0.35f, 0.35f);
        else if (m < low) low = Mathf.MoveTowards(low, Mathf.Lerp(low, m, 1f - Mathf.Exp(-28f * dt)), dt * 1.4f);     // never a jump; the knees do the rest
        else low = Mathf.MoveTowards(low, m, dt * (speed > 2.4f ? 0.10f : speed > 0.3f ? 0.35f : 0.8f));
        low = Mathf.Clamp(low, -0.35f, 0.35f);
        hips.position += Vector3.up * (-low * weight);                          // also while it fades away: no jump when a scene takes his face

        // ---- each foot
        foreach (Leg l in legs) Foot(l, dt, speed);
        for (int i = 0; i < 2; i++) Hand(i);
        fresh = false;
    }

    /// <summary>
    /// Scenes, doubles, the film: the walk plays exactly as fast as he really moves. (While his brain is on, EnemyHorrorFX does this.)
    /// </summary>
    private void Pace(float dt, float speed)
    {
        if (freePace || dt <= 0f || seated || (brain != null && brain.isActiveAndEnabled)) { setPace = -1f; going = speed; return; }
        going = fresh ? going : Mathf.Lerp(going, speed, 1f - Mathf.Exp(-12f * dt));
        float natural = JokerBody.Natural(animator);
        if (natural <= 0f)
        {
            if (setPace >= 0f && Mathf.Abs(animator.speed - setPace) < 0.0001f) animator.speed = 1f;      // gestures at their own speed again
            setPace = -1f;
            return;
        }
        if (setPace < 0f && going < 0.1f) return;
        setPace = Mathf.Clamp(going / natural, 0.12f, 2.4f);
        animator.speed = setPace;
    }

    private void Foot(Leg l, float dt, float speed)
    {
        Vector3 anim = l.foot.position;
        float h = SoleOf(l) - l.ground;                                         // after the hips were moved
        Vector3 go = anim - l.was; go.y = 0f; l.was = anim;
        float now = fresh || dt <= 0f ? 0f : go.magnitude / dt;
        l.pace = l.planted ? Mathf.Lerp(l.pace, now, 0.7f) : now;
        // it stands when it is low AND still: a foot that swings forward just above the floor is not standing
        bool down = seated || (l.planted ? h < 0.06f && l.pace < Mathf.Max(1.1f, speed * 0.8f) : h < 0.035f && l.pace < Mathf.Max(0.6f, speed * 0.5f));

        if (fresh) { l.planted = false; l.offset = Vector3.zero; l.step = 1f; l.lift = 0f; }
        if (down && !l.planted)
        {
            l.planted = true; l.step = 1f;
            l.lockAt = anim + l.offset;                                         // it goes on from where it really is
        }
        else if (!down) l.planted = false;

        float up = 0f;
        if (l.planted)
        {
            Vector3 d = l.lockAt - anim; d.y = 0f;
            l.drift = d.magnitude;
            float reach = speed > 2.4f ? 0.34f : speed > 0.3f ? 0.24f : 0.13f;
            if (l.step >= 1f && l.drift > reach)
            {
                if (speed > 0.3f) { l.lockAt = anim + d.normalized * reach; d = l.lockAt - anim; d.y = 0f; }   // dragged along, never further than this
                else if (OtherStands(l)) { l.step = 0f; l.from = d; }           // turning on the spot: a small step
            }
            if (l.step < 1f)
            {
                l.step = Mathf.Min(1f, l.step + dt / 0.24f);
                float k = Mathf.SmoothStep(0f, 1f, l.step);
                d = Vector3.Lerp(l.from, Vector3.zero, k);
                up = Mathf.Sin(l.step * Mathf.PI) * 0.055f;
                if (l.step >= 1f) { l.lockAt = anim; d = Vector3.zero; }
            }
            l.offset = d;
        }
        else l.offset *= Mathf.Exp(-13f * dt);

        // the sole: exactly on the floor when it stands, never below it
        float want = l.planted ? -h + up : Mathf.Max(0f, -h), soft = 30f;
        // STAIRS: a foot that swings forward sees the next steps before it is above them and rises in time
        // (it was thrown up by the height of a step within one single picture)
        if (StepAhead && !fresh && !l.planted && !seated && speed > 0.3f && dt > 0f)
        {
            Vector3 ahead = go.sqrMagnitude > 0.000001f && Vector3.Dot(go, animator.transform.forward) > 0f ? go.normalized : animator.transform.forward;
            float far = Mathf.Clamp(now * 0.16f, 0.12f, 0.42f), sole = SoleOf(l);
            for (int i = 1; i <= 3; i++)
            {
                float g = Ground(anim + ahead * (far * i / 3f), floor + 1f, 2f, floor);
                if (g > l.ground + 0.03f) want = Mathf.Max(want, (g + 0.015f - sole) * (1.15f - 0.15f * i));
            }
            soft = 16f;
        }
        l.lift = fresh || want > l.lift && h + l.lift < -0.02f && l.planted ? want : Mathf.Lerp(l.lift, want, 1f - Mathf.Exp(-soft * dt));
        if (!l.planted) l.lift = Mathf.Max(l.lift, -h);
        l.lift = Mathf.Clamp(l.lift, -0.12f, 0.45f);

        Vector3 to = anim + (l.offset + Vector3.up * l.lift) * weight;
        if ((to - anim).sqrMagnitude < 0.0000004f) return;
        Quaternion keep = l.foot.rotation;
        Knee(l, to);
        l.foot.rotation = keep;
    }

    /// <summary>
    /// The foot goes to a point; the knee turns about its own hinge only.
    /// BUG FIX: a leg that is almost straight has no clear bending direction: the knee bent backwards for a frame, in every second step.
    /// </summary>
    private void Knee(Leg l, Vector3 to)
    {
        Vector3 ab = l.lower.position - l.upper.position, bc = l.foot.position - l.lower.position, ac = l.foot.position - l.upper.position;
        float l1 = ab.magnitude, l2 = bc.magnitude;
        if (l1 < 0.001f || l2 < 0.001f || ac.sqrMagnitude < 0.0001f) return;
        Vector3 cross = Vector3.Cross(ab / l1, bc / l2) * -1f;                       // its length = the sine of the bend; same side as thigh x knee
        float sin = cross.magnitude;
        if (sin > 0.3f && sin > l.bent) { l.bent = Mathf.Min(sin, 0.9f); l.hinge = (Quaternion.Inverse(l.upper.rotation) * cross).normalized; }
        Vector3 axis;
        if (l.bent > 0f) axis = l.upper.rotation * l.hinge;
        else
        {
            Vector3 ahead = l.toe != null ? l.toe.position - l.foot.position : animator.transform.forward;
            axis = Vector3.Cross(ac.normalized, ahead.normalized) + 0.35f * Vector3.Cross(ac.normalized, animator.transform.forward);
        }
        axis = Vector3.ProjectOnPlane(axis, ab);
        if (axis.sqrMagnitude < 0.0001f) return;
        axis.Normalize();
        float d = Mathf.Clamp((to - l.upper.position).magnitude, Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.9985f);
        float now = -Vector3.SignedAngle(ab, Vector3.ProjectOnPlane(bc, axis), axis);                                              // the bend, below zero = backwards
        float want = 180f - Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - d * d) / (2f * l1 * l2), -1f, 1f)) * Mathf.Rad2Deg;
        l.lower.rotation = Quaternion.AngleAxis(now - want, axis) * l.lower.rotation;
        l.upper.rotation = Quaternion.FromToRotation(l.foot.position - l.upper.position, to - l.upper.position) * l.upper.rotation;
    }

    private bool OtherStands(Leg l) { Leg o = l == legs[0] ? legs[1] : legs[0]; return o.step >= 1f || !o.planted; }

    /// <summary>Hands that reach the floor (all fours, crawling) stay on top of it.</summary>
    private void Hand(int i)
    {
        if (seated || hand[i] == null || arm[i] == null || fore[i] == null) return;
        Vector3 palm = finger[i] != null ? finger[i].position : hand[i].position;
        float y = Mathf.Min(palm.y, hand[i].position.y) - 0.025f;
        if (y > floor + 0.12f) return;
        float g = Ground(palm, floor + 0.9f, 2f, floor);
        if (y >= g) return;
        Quaternion keep = hand[i].rotation;
        Bend(arm[i], fore[i], hand[i], hand[i].position + Vector3.up * Mathf.Min(0.4f, g - y) * weight, animator.transform.right);
        hand[i].rotation = keep;
    }

    // ------------------------------------------------------------------ helpers
    private static float SoleOf(Leg l)
    {
        float y = Mathf.Min(l.foot.TransformPoint(Heel).y, l.foot.TransformPoint(Ball).y);
        return y - Skin;
    }

    private static void BendToe(Leg l)
    {
        if (l.toe == null) return;
        float tip = l.toe.TransformPoint(Tip).y, root = l.toe.position.y;
        float under = Mathf.Min(root, tip + 0.5f) - tip;                          // the toe points down by this much
        if (under <= 0.004f || tip - Skin > l.ground) return;
        Vector3 dir = l.toe.TransformPoint(Tip) - l.toe.position;
        Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
        if (flat.sqrMagnitude < 0.00001f) flat = Vector3.ProjectOnPlane(l.toe.position - l.foot.position, Vector3.up);
        if (flat.sqrMagnitude < 0.00001f) return;
        l.toe.rotation = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(dir, flat), 55f) * l.toe.rotation;
    }

    /// <summary>Height of the floor under a point. 'near' = the floor he stands on: chairs, beds and holes are not steps.</summary>
    private float Ground(Vector3 at, float fromY, float down, float near)
    {
        if (!float.IsNaN(flatFloor)) return flatFloor;
        int n = Physics.RaycastNonAlloc(new Vector3(at.x, fromY, at.z), Vector3.down, hits, down, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NaN;
        Transform own = transform;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = hits[i];
            if (h.normal.y < 0.5f || h.transform.IsChildOf(own) || h.collider is CharacterController || h.rigidbody != null) continue;
            if (!float.IsNaN(near) && Mathf.Abs(h.point.y - near) > stepHeight) continue;
            if (float.IsNaN(near) && h.point.y > animator.transform.position.y + 0.6f) continue;   // a table between the hips and the floor
            if (float.IsNaN(best) || h.point.y > best) best = h.point.y;
        }
        return float.IsNaN(best) ? near : best;
    }

    /// <summary>Two bones reach a point, the joint keeps pointing where it points now; 'side' = the axis it turns about when it is nearly straight.</summary>
    public static void Bend(Transform a, Transform b, Transform c, Vector3 to, Vector3 side)
    {
        Vector3 ab = b.position - a.position, bc = c.position - b.position, ac = c.position - a.position, at = to - a.position;
        float l1 = ab.magnitude, l2 = bc.magnitude, d = Mathf.Clamp(at.magnitude, Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.9985f);
        if (l1 < 0.001f || l2 < 0.001f || ac.sqrMagnitude < 0.0001f) return;
        Vector3 axis = Vector3.Cross(ac, ab);
        if (axis.sqrMagnitude < 0.00002f) axis = side; axis.Normalize();
        float now1 = Vector3.Angle(ac, ab), now2 = Vector3.Angle(-ab, bc);
        float new1 = Mathf.Acos(Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f)) * Mathf.Rad2Deg;
        float new2 = Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - d * d) / (2f * l1 * l2), -1f, 1f)) * Mathf.Rad2Deg;
        a.rotation = Quaternion.AngleAxis(new1 - now1, axis) * a.rotation;
        b.rotation = Quaternion.AngleAxis(new2 - now2, axis) * b.rotation;
        a.rotation = Quaternion.FromToRotation(c.position - a.position, to - a.position) * a.rotation;
    }
}
