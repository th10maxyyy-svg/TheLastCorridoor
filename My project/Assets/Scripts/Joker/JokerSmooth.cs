using UnityEngine;

/// <summary>
/// No jerks. Whatever changes his pose from one frame to the next (another clip without a fade, a scene that takes over his arm,
/// a hand that turns the short way round) - the body does not jump there: the difference is remembered and melts away in a
/// quarter of a second ("inertialization", as big games do it). Normal fast movement is left alone.
/// First half: hips, back, legs, called by JokerFeet before the feet are put on the floor. Second half: arms, after everything.
/// JokerFeet adds it by itself.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(176)]
public class JokerSmooth : MonoBehaviour
{
    [Tooltip("A bone may turn this much faster or slower than in the frame before (degrees a second)")]
    public float suddenTurn = 640f;
    [Tooltip("The longest time a jump needs to melt away")]
    public float longest = 0.3f;

    private class Part
    {
        public Transform t; public bool torso;
        public Quaternion was, shown, step = Quaternion.identity, off;
        public float age, length;               // length > 0: a difference is melting away
        public float usual;                     // how fast this bone moves lately (degrees a second)
    }

    private Animator animator;
    private Part[] body, arms;
    private Transform hips;
    private Vector3 hipWas, hipShown, hipStep, hipOff; private float hipAge, hipLength, hipUsual;
    private int bodyFrame = -9, armFrame = -9;
    private float bodyDt = 0.02f, armDt = 0.02f;
    /// <summary>How many jumps were caught (for tests).</summary>
    public int Caught { get; private set; }

    private static readonly HumanBodyBones[] Torso = { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head };
    private static readonly HumanBodyBones[] Legs = { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };
    private static readonly HumanBodyBones[] Arms = { HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand };

    public static JokerSmooth On(GameObject g, Animator a)
    {
        JokerSmooth s = g.GetComponent<JokerSmooth>();
        if (s == null) s = g.AddComponent<JokerSmooth>();
        if (s.animator != a)
        {
            s.animator = a;
            s.hips = a.GetBoneTransform(HumanBodyBones.Hips);
            s.body = Collect(a, Torso, true, Collect(a, Legs, false, null));
            s.arms = Collect(a, Arms, false, null);
        }
        return s;
    }

    private static Part[] Collect(Animator a, HumanBodyBones[] set, bool torso, Part[] more)
    {
        System.Collections.Generic.List<Part> l = new System.Collections.Generic.List<Part>();
        foreach (HumanBodyBones b in set) { Transform t = a.GetBoneTransform(b); if (t != null) l.Add(new Part { t = t, torso = torso }); }
        if (more != null) l.AddRange(more);
        return l.ToArray();
    }

    /// <summary>He was put somewhere else in the dark: the next pose is a new beginning.</summary>
    public void Fresh() { bodyFrame = armFrame = -9; }

    /// <summary>Called by JokerFeet, before the feet are put on the floor. held = his face is kept in one place, the back is not touched.</summary>
    public void Body(bool held)
    {
        if (body == null || hips == null) return;
        float dt = Time.deltaTime;
        bool begin = bodyFrame != Time.frameCount - 1; bodyFrame = Time.frameCount;
        foreach (Part p in body) Melt(p, dt, bodyDt, begin, held && p.torso);
        Hips(dt, begin, held);
        if (dt > 0f) bodyDt = dt;
    }

    void LateUpdate()
    {
        if (arms == null || animator == null || !animator.isActiveAndEnabled) return;
        float dt = Time.deltaTime;
        bool begin = armFrame != Time.frameCount - 1; armFrame = Time.frameCount;
        foreach (Part p in arms) Melt(p, dt, armDt, begin, false);
        if (dt > 0f) armDt = dt;
    }

    private void Melt(Part p, float dt, float before, bool begin, bool leave)
    {
        Quaternion now = p.t.localRotation;
        if (begin) { p.was = p.shown = now; p.step = Quaternion.identity; p.length = 0f; p.usual = 0f; return; }
        if (p.length > 0f && Quaternion.Angle(now, p.shown) < 0.02f) return;         // the animation did not write this bone (it stands still)
        if (dt > 0f)
        {
            Quaternion going = Quaternion.SlerpUnclamped(Quaternion.identity, p.step, Mathf.Min(2f, dt / before)) * p.was;
            float jump = Mathf.Min(Quaternion.Angle(now, going), Quaternion.Angle(now, p.was));
            // the back has many joints: a small jump in each of them is a big one for the head
            float limit = Mathf.Max(p.torso ? Mathf.Max(8f, 280f * dt) : Mathf.Max(20f, suddenTurn * dt), 2.4f * p.usual * dt);      // running arms and legs are fast: no jump
            p.usual = Mathf.Lerp(p.usual, Mathf.Min(1600f, Quaternion.Angle(now, p.was) / dt), 1f - Mathf.Exp(-dt / 0.3f));
            if (!leave && jump > limit)
            {
                p.off = p.shown * Quaternion.Inverse(now);
                p.age = 0f; p.length = Mathf.Clamp(Quaternion.Angle(p.shown, now) / 330f, 0.12f, longest);
                p.step = Quaternion.identity;
                Caught++;
            }
            else p.step = now * Quaternion.Inverse(p.was);
        }
        p.was = now;
        if (p.length > 0f)
        {
            p.age += dt;
            float k = Mathf.Clamp01(p.age / p.length);
            if (k >= 1f) p.length = 0f;
            else { now = Quaternion.Slerp(p.off, Quaternion.identity, k * k * (3f - 2f * k)) * now; p.t.localRotation = now; }
        }
        p.shown = now;
    }

    // the hips also travel inside the clips
    private void Hips(float dt, bool begin, bool leave)
    {
        Vector3 now = hips.localPosition;
        float scale = Mathf.Max(0.0001f, hips.parent != null ? hips.parent.lossyScale.y : 1f);
        if (begin) { hipWas = hipShown = now; hipStep = Vector3.zero; hipLength = 0f; return; }
        if (hipLength > 0f && (now - hipShown).sqrMagnitude * scale * scale < 1e-10f) return;
        if (dt > 0f)
        {
            float jump = Mathf.Min((now - hipWas - hipStep * Mathf.Min(2f, dt / bodyDt)).magnitude, (now - hipWas).magnitude) * scale;
            float limit = Mathf.Max(Mathf.Max(0.07f, 2.4f * dt), 2.4f * hipUsual * dt);
            hipUsual = Mathf.Lerp(hipUsual, Mathf.Min(6f, (now - hipWas).magnitude * scale / dt), 1f - Mathf.Exp(-dt / 0.3f));
            if (!leave && jump > limit)
            {
                hipOff = hipShown - now; hipAge = 0f;
                hipLength = Mathf.Clamp(hipOff.magnitude * scale / 1.6f, 0.14f, longest + 0.1f);
                hipStep = Vector3.zero;
                Caught++;
            }
            else hipStep = now - hipWas;
        }
        hipWas = now;
        if (hipLength > 0f)
        {
            hipAge += dt;
            float k = Mathf.Clamp01(hipAge / hipLength);
            if (k >= 1f) hipLength = 0f;
            else { now += hipOff * (1f - k * k * (3f - 2f * k)); hips.localPosition = now; }
        }
        hipShown = now;
    }
}
