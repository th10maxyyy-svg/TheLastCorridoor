using UnityEngine;

public class FirstPersonBody : MonoBehaviour
{
    [Header("Visual Fixes")]
    public Transform headBone;
    public Transform neckBone;

    // FPP Arms Bones
    private Transform leftArm, leftForeArm, leftHand;
    private Transform rightArm, rightForeArm, rightHand;
    private Transform spine2;
    private Vector3 leftRest, rightRest;      // where the shoulders belong

    private static FirstPersonBody me;
    private Transform playerCamera;
    private PlayerController player;
    private float crouch;            // 0 = he stands, 1 = he is down

    void Start()
    {
        if (Camera.main != null) playerCamera = Camera.main.transform;
        player = GetComponentInParent<PlayerController>();
        me = this;

        // Automatically find all required bones
        Transform[] allBones = GetComponentsInChildren<Transform>();
        foreach (Transform bone in allBones)
        {
            if (bone.name.EndsWith("LeftArm")) leftArm = bone;
            if (bone.name.EndsWith("LeftForeArm")) leftForeArm = bone;
            if (bone.name.EndsWith("LeftHand")) leftHand = bone;
            
            if (bone.name.EndsWith("RightArm")) rightArm = bone;
            if (bone.name.EndsWith("RightForeArm")) rightForeArm = bone;
            if (bone.name.EndsWith("RightHand")) rightHand = bone;

            if (bone.name.EndsWith("Spine2")) spine2 = bone;
        }
        if (leftArm != null) leftRest = leftArm.localPosition;
        LearnHand();
        if (rightArm != null) rightRest = rightArm.localPosition;
    }

    void LateUpdate()
    {
        // 1. Hide the head and neck to prevent camera clipping
        if (headBone != null) headBone.localScale = Vector3.zero;
        if (neckBone != null) neckBone.localScale = Vector3.zero;

        if (leftArm != null) leftArm.localPosition = leftRest;
        if (rightArm != null) rightArm.localPosition = rightRest;

        // 2. the arms are lifted so that they are seen when he looks down. The crouched animation already holds them high:
        //    lifted once more the left hand lay in the middle of the picture, right over the crosshair.
        crouch = Mathf.MoveTowards(crouch, player != null && player.IsCrouching ? 1f : 0f, Time.deltaTime * 6f);
        run = Mathf.MoveTowards(run, player != null && player.IsSprinting ? 1f : 0f, Time.deltaTime * 4f);
        float lift = (1f - Mathf.SmoothStep(0f, 1f, crouch)) * Mathf.Lerp(Lift, 1f, run);
        if (lift > 0.001f)
        {
            if (leftArm != null && leftForeArm != null)
            {
                leftArm.Rotate(transform.right, -35f * lift, Space.World);
                leftForeArm.Rotate(transform.right, -60f * lift, Space.World);
            }
            if (rightArm != null && rightForeArm != null)
            {
                rightArm.Rotate(transform.right, -35f * lift, Space.World);
                rightForeArm.Rotate(transform.right, -60f * lift, Space.World);
            }
        }
        if (playerCamera == null || player == null) return;
        // crouched: the hands stay low; running: they swing up into the lower corners of the view
        sideMin = Mathf.Lerp(Mathf.Lerp(0.18f, 0.20f, run), 0.21f, crouch);
        handTop = Mathf.Lerp(Mathf.Lerp(-0.26f, -0.18f, run), -0.40f, crouch);
        // he breathes: without it the hands of a crouched man who waits are made of stone
        float breath = Mathf.Sin(Time.time * 1.7f) * 0.5f + Mathf.PerlinNoise(Time.time * 0.6f, 3f) - 0.5f;
        Vector3 rest = new Vector3((Mathf.PerlinNoise(Time.time * 0.5f, 9f) - 0.5f) * 0.012f, breath * 0.007f, 0f);
        if (run > 0f)        // the head of a running man is in front of his chest: the shoulders follow it, or his arms would never be seen
        {
            Vector3 reach = Quaternion.Euler(0f, playerCamera.eulerAngles.y, 0f) * new Vector3(0f, 0.07f, 0.27f) * run;
            if (leftArm != null) leftArm.position += reach * 1.35f;      // (in this clip the left arm swings less far forward)
            if (rightArm != null) rightArm.position += reach;
        }
        KeepAside(leftArm, leftHand, -1f, rest);
        KeepAside(rightArm, rightHand, 1f, rest);
        DoTouch();
    }

    // ------------------------------------------------------------------ the left hand touches what he uses
    private Vector3 touchAt;
    private float touchedAt = -9f, armLength;
    private float free = 1f;
    private static readonly RaycastHit[] hits = new RaycastHit[12];
    private bool pushing, handKnown;
    private Quaternion handFrame;                 // fingers and thumb side in the hand bone's own space

    /// <summary>The left hand goes out to this point and comes back. "push" = the open palm (doors), otherwise the fingers reach for it.</summary>
    public static void Touch(Vector3 at, bool push)
    {
        if (me == null || me.playerCamera == null || Time.time - me.touchedAt < 0.3f) return;
        if ((at - me.playerCamera.position).sqrMagnitude < 0.55f * 0.55f) return;          // no room to lift an arm
        me.free = 1f;
        me.touchAt = at; me.pushing = push; me.touchedAt = Time.time;
    }

    public static bool Touching => me != null && Time.time - me.touchedAt < 0.6f;

    private void LearnHand()
    {
        if (leftArm == null || leftForeArm == null || leftHand == null) return;
        armLength = Vector3.Distance(leftArm.position, leftForeArm.position) + Vector3.Distance(leftForeArm.position, leftHand.position);
        Transform index = null, middle = null, little = null;
        foreach (Transform t in leftHand.GetComponentsInChildren<Transform>())
        {
            if (t.name.EndsWith("LeftHandIndex1")) index = t;
            if (t.name.EndsWith("LeftHandMiddle1")) middle = t;
            if (t.name.EndsWith("LeftHandPinky1")) little = t;
        }
        if (index == null || little == null) return;
        if (middle == null) middle = index;
        Vector3 across = leftHand.InverseTransformDirection(index.position - little.position).normalized;
        Vector3 along = Vector3.ProjectOnPlane(leftHand.InverseTransformDirection(middle.position - leftHand.position), across).normalized;
        handFrame = Quaternion.Inverse(Quaternion.LookRotation(along, across));
        handKnown = true;
    }

    private void DoTouch()
    {
        float t = Time.time - touchedAt;
        if (t > 0.62f || !handKnown || playerCamera == null || player == null || player.isHidden || player.isDead || player.isCinematicPlaying || player.IsWakingUp) return;
        float w = t < 0.14f ? Mathf.SmoothStep(0f, 1f, t / 0.14f) : t < 0.25f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.25f) / 0.37f);
        Transform c = playerCamera;
        Quaternion yaw = Quaternion.Euler(0f, c.eulerAngles.y, 0f);
        Vector3 shoulder = c.position + yaw * new Vector3(-0.24f, -0.3f, 0.02f);
        Vector3 dir = (touchAt - c.position).normalized;
        // (a little to the left of the crosshair: he must see what he opens)
        Vector3 goal = touchAt - dir * (pushing ? 0.12f : 0.17f) - c.right * 0.07f - c.up * (pushing ? 0.09f : 0.03f);
        // a door that comes towards him pushes the hand back instead of going through it
        Vector3 way = goal - c.position; float far = way.magnitude; way /= Mathf.Max(0.01f, far);
        int n = Physics.SphereCastNonAlloc(c.position, 0.06f, way, hits, far + 0.1f, ~0, QueryTriggerInteraction.Ignore);
        float clear = far;
        for (int i = 0; i < n; i++)
            if (!hits[i].transform.IsChildOf(player.transform) && hits[i].distance > 0f) clear = Mathf.Min(clear, hits[i].distance - (pushing ? 0.1f : 0.14f));
        free = Mathf.MoveTowards(free, clear < 0.34f ? 0f : 1f, Time.deltaTime * 8f);
        w *= free;
        if (w < 0.01f) return;
        goal = c.position + way * Mathf.Max(0.3f, clear);
        Vector3 reach = goal - shoulder;
        float most = armLength * 0.97f;
        if (reach.magnitude > most)
        {
            shoulder += reach.normalized * Mathf.Min(reach.magnitude - most, 0.16f);          // he leans in
            goal = shoulder + Vector3.ClampMagnitude(goal - shoulder, most);
        }
        Quaternion u = leftArm.rotation, l = leftForeArm.rotation, h = leftHand.rotation;
        leftArm.position = Vector3.Lerp(leftArm.position, shoulder, w);
        Vector3 from = leftHand.position;
        ArmIK.Solve(leftArm, leftForeArm, leftHand, Vector3.Lerp(from, goal, w), shoulder + yaw * new Vector3(-0.5f, -0.6f, 0f));
        Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up).normalized;
        if (flat.sqrMagnitude < 0.1f) flat = yaw * Vector3.forward;
        Vector3 fingers = pushing ? (Vector3.up * 0.95f + flat * 0.25f).normalized : dir;
        Vector3 thumb = Vector3.ProjectOnPlane(c.right + (pushing ? Vector3.zero : Vector3.up * 0.5f), fingers).normalized;
        leftHand.rotation = Quaternion.Slerp(leftHand.rotation, Quaternion.LookRotation(fingers, thumb) * handFrame, w);
    }

    /// <summary>A hand stays low and on its own side of the view: seen when he looks down, never in front of the crosshair.</summary>
    private void KeepAside(Transform upper, Transform hand, float side, Vector3 rest)
    {
        if (upper == null || hand == null) return;
        Quaternion yaw = Quaternion.Euler(0f, playerCamera.eulerAngles.y, 0f);
        for (int i = 0; i < 2; i++)
        {
            Vector3 p = Quaternion.Inverse(yaw) * (hand.position - playerCamera.position);
            Vector3 q = new Vector3(side * Mathf.Clamp(side * p.x, sideMin, SideMax), Mathf.Min(p.y, handTop), p.z);
            if (i == 0)
            {
                q += rest;
                q.y = Mathf.Min(q.y + 0.10f * run, handTop); q.z += 0.10f * run;      // running: the arms pump in front of him
                goal = q;
            }
            else q = goal;
            if ((q - p).sqrMagnitude < 1e-7f) return;
            Vector3 t = playerCamera.position + yaw * q;
            upper.rotation = Quaternion.FromToRotation(hand.position - upper.position, t - upper.position) * upper.rotation;
        }
    }

    private const float SideMax = 0.42f, Lift = 0.5f;
    private float run, sideMin, handTop;
    private Vector3 goal;
}
