using UnityEngine;

/// <summary>
/// The player SEES what he is carrying: while something is in the right hand the arm comes up and holds it in the lower
/// right corner of the view (before, the arm hung down and a key, crank or scalpel in the hand was never on the screen).
///   - the hand sways a little behind the camera, bobs with the steps, sinks while running and gives way in front of walls
///   - a very small light makes the hand readable in the dark; weaker when the headlamp is off
/// Short scenes that need the arm (cutting, taser) take it over through ArmIK.owner. Added automatically by Inventory.
/// </summary>
[DefaultExecutionOrder(1500)]   // after the animation and the first person body, before ArmIK
public class HeldItemView : MonoBehaviour
{
    [Tooltip("Where the palm is, in camera space (right, up, forward)")]
    public Vector3 palmPoint = new Vector3(0.21f, -0.205f, 0.42f);
    [Tooltip("Turn of the hand (degrees): x = forward / back, y = inwards, z = tilt")]
    public Vector3 handTurn = new Vector3(-22f, -28f, 12f);

    public static HeldItemView Instance { get; private set; }

    private PlayerController player;
    private CharacterController body;
    private Inventory inventory;
    private HandGrip grip;
    private HeadlampController lamp;
    private Camera cam;
    private ArmIK ik;
    private Light fill;
    private float blend, bob, lower;
    private Vector3 sway;
    private Quaternion lastCam;
    private bool palmKnown;
    private Vector3 palmC, palmAlong, palmAcross, palmN;

    void Awake() { Instance = this; }

    void Start()
    {
        player = GetComponent<PlayerController>();
        body = GetComponent<CharacterController>();
        inventory = GetComponent<Inventory>();
        grip = GetComponent<HandGrip>();
        cam = GetComponentInChildren<Camera>();
        lamp = GetComponentInChildren<HeadlampController>(true);
        if (cam == null) { enabled = false; return; }
        lastCam = cam.transform.rotation;

        GameObject g = new GameObject("Hand Light");
        g.transform.SetParent(cam.transform, false);
        g.transform.localPosition = new Vector3(0.02f, 0.06f, 0.06f);
        fill = g.AddComponent<Light>();
        fill.type = LightType.Point; fill.range = 0.85f; fill.intensity = 0f; fill.color = new Color(1f, 0.95f, 0.88f); fill.shadows = LightShadows.None;
        fill.enabled = false;
    }

    /// <summary>Where the arm comes from: right below and beside the eyes, turned with the head but not nodding with it.</summary>
    public static Vector3 Shoulder(Transform cam)
    {
        Quaternion yaw = Quaternion.Euler(0f, cam.eulerAngles.y, 0f);
        return cam.position + yaw * new Vector3(0.23f, -0.33f, -0.1f);
    }

    // ------------------------------------------------------------------ taking things and putting them in
    private Vector3 reachAt;
    private float reachedAt = -9f;
    private bool taking, turning;

    /// <summary>He has just taken something from this place: the hand comes back from there with it.</summary>
    public static void Take(Vector3 from) { if (Instance != null) { Instance.reachAt = from; Instance.reachedAt = Time.time; Instance.taking = true; Instance.turning = false; } }
    /// <summary>So long the key takes to go into the lock and turn; then the door opens.</summary>
    public const float KeyTime = 0.44f;
    /// <summary>The hand with the thing goes forward to this place (a keyhole, a fuse box) and comes back. "turn" = a key.</summary>
    public static void Reach(Vector3 to, bool turn) { if (Instance != null) { Instance.reachAt = to; Instance.reachedAt = Time.time; Instance.taking = false; Instance.turning = turn; } }

    /// <summary>The soft movement of anything held in front of the camera (camera space). Also used by the taser.</summary>
    public Vector3 Sway { get; private set; }

    private readonly Collider[] near = new Collider[8];
    /// <summary>Free room in front of the eyes (up to 0.8 m); door = it is a door that stands there.</summary>
    private float Clear(out bool door)
    {
        Transform t = cam.transform; float best = 0.8f; door = false;
        int n = Physics.OverlapSphereNonAlloc(t.position, 0.14f, near, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (HeadlampController.IsDoor(near[i])) { door = true; return 0.14f; }
        for (int i = 0; i < 5; i++)
        {
            Vector3 side = i == 0 ? Vector3.zero : i == 1 ? t.right : i == 2 ? -t.right : i == 3 ? t.up : -t.up;
            if (Physics.Raycast(t.position, (t.forward + side * 0.6f).normalized, out RaycastHit h, best, ~0, QueryTriggerInteraction.Ignore) && !h.transform.IsChildOf(transform)) { best = h.distance; door = HeadlampController.IsDoor(h.collider); }
        }
        return best;
    }

    void LateUpdate()
    {
        if (cam == null || Time.deltaTime <= 0f) return;
        Movement();

        bool item = inventory != null && inventory.HasItem() && grip != null && grip.Ready && grip.Held != null;
        bool free = player != null && player.enabled && !player.isDead && !player.isCinematicPlaying && !player.isHidden && !player.IsWakingUp;
        bool taser = TaserGun.Equipped != null && !item && free;

        float light = (item || taser) && free ? (lamp != null && lamp.IsOn ? 0.32f : 0.09f) : 0f;
        // a little of the headlamp falls on his own hands when he looks down (they were black against the lit floor)
        if (light == 0f && free && lamp != null && lamp.IsOn) light = 0.15f * Mathf.Max(player.IsSprinting ? 0.8f : 0f, Mathf.InverseLerp(6f, 32f, Mathf.DeltaAngle(0f, cam.transform.eulerAngles.x)));
        if (light < 0.16f && free && FirstPersonBody.Touching) light = lamp != null && lamp.IsOn ? 0.16f : 0.05f;
        fill.range = item || taser ? 0.85f : 2.4f;      // (down to his shoes)
        if (light > 0f || fill.intensity > 0f)   // close to a door (and a little: a wall) it made everything white
        {
            float room = Mathf.Pow(Mathf.Clamp01(Clear(out bool atDoor) / 0.8f), 2.2f);
            light *= atDoor ? room : Mathf.Max(0.5f, room);
        }
        fill.intensity = light < fill.intensity ? Mathf.Lerp(fill.intensity, light, 1f - Mathf.Exp(-18f * Time.deltaTime)) : Mathf.MoveTowards(fill.intensity, light, Time.deltaTime * (FirstPersonBody.Touching ? 2.5f : 1f));
        HeadlampController.Hand = Vector3.one * 999f;
        fill.enabled = fill.intensity > 0.005f;

        if (ik == null && item) ik = ArmIK.For(gameObject, grip.Hand);
        if (ik == null) return;
        if (ik.owner != null && ik.owner != this) { blend = 0f; return; }      // a scene or the taser has the arm

        float since = Time.time - reachedAt, reach = 0f, turn = 0f;
        if (taking) reach = since < 0.5f ? 1f - Mathf.SmoothStep(0f, 1f, (since - 0.05f) / 0.42f) : 0f;
        else if (turning && since < 0.68f)
        {
            reach = since < 0.18f ? Mathf.SmoothStep(0f, 1f, since / 0.18f) : since < KeyTime ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (since - KeyTime) / 0.24f);
            turn = Mathf.SmoothStep(0f, 1f, (since - 0.2f) / 0.2f) * reach;
        }
        else if (!turning && since < 0.5f)
            reach = since < 0.08f ? Mathf.SmoothStep(0f, 1f, since / 0.08f) : since < 0.16f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (since - 0.16f) / 0.34f);
        bool busy = item || reach > 0f && !taking;
        if (taking && item && reach > 0.5f) blend = 1f;                    // the thing lies there in this moment: the hand is already around it
        blend = Mathf.MoveTowards(blend, busy && free ? 1f : 0f, Time.deltaTime * (busy ? 3.2f : 5f));
        if (blend <= 0f)
        {
            if (ik.owner == this) { ik.weight = 0f; ik.useHandPose = false; ik.owner = null; }
            return;
        }
        if (!palmKnown) palmKnown = grip.PalmInHand(out palmC, out palmAlong, out palmAcross, out palmN);
        if (!palmKnown) return;

        Transform c = cam.transform;
        // fist with the thumb on top: fingers forward, index finger up, so the item stands up out of the hand
        Quaternion frame = c.rotation * Quaternion.Euler(handTurn);
        if (turn > 0f) frame = Quaternion.AngleAxis(-75f * turn, c.forward) * frame;
        Quaternion want = frame * Quaternion.Inverse(Quaternion.LookRotation(palmAlong, palmAcross));
        Vector3 p = palmPoint + Sway;
        // in front of a wall the arm bends instead of going through it
        if (Physics.SphereCast(c.position, 0.05f, c.forward, out RaycastHit wall, 0.75f, ~0, QueryTriggerInteraction.Ignore) && !wall.transform.IsChildOf(transform))
            p.z = Mathf.Max(0.27f, Mathf.Min(p.z, wall.distance - 0.16f));

        ik.shoulder = Shoulder(c);
        if (reach > 0f)
        {
            Vector3 at = c.InverseTransformPoint(reachAt);
            at = at.normalized * Mathf.Clamp(at.magnitude - 0.14f, 0.2f, 0.66f);
            p = Vector3.Lerp(p, at + new Vector3(0.03f, -0.03f, 0f), reach);
            ik.shoulder += c.TransformDirection(at.normalized) * (0.22f * reach);      // he leans in
            HeadlampController.Hand = c.TransformPoint(p);
            fill.intensity = Mathf.Min(fill.intensity, Mathf.Lerp(0.32f, 0.13f, reach) * HeadlampController.Spare(fill.transform.position, 0.48f));
        }

        ik.owner = this;
        ik.useHandPose = true;
        ik.useShoulder = true;
        ik.handRotation = want;
        ik.handPosition = c.TransformPoint(p) - want * Vector3.Scale(palmC, grip.Hand.lossyScale);
        ik.tremble = 0.0008f;
        ik.poleHint = transform.position + Vector3.down * 0.4f + c.right * 0.7f;
        ik.weight = Mathf.SmoothStep(0f, 1f, blend);
    }

    private void Movement()
    {
        Quaternion d = Quaternion.Inverse(lastCam) * cam.transform.rotation;
        lastCam = cam.transform.rotation;
        Vector3 e = d.eulerAngles;
        float yaw = Mathf.DeltaAngle(0f, e.y), pitch = Mathf.DeltaAngle(0f, e.x);
        Vector3 push = new Vector3(Mathf.Clamp(-yaw * 0.006f, -0.05f, 0.05f), Mathf.Clamp(pitch * 0.006f, -0.04f, 0.04f), 0f);
        sway = Vector3.Lerp(sway + push * 0.35f, Vector3.zero, 1f - Mathf.Exp(-9f * Time.deltaTime));
        sway = Vector3.ClampMagnitude(sway, 0.06f);

        Vector3 v = body != null && body.enabled ? body.velocity : Vector3.zero; v.y = 0f;
        float speed = v.magnitude;
        bob += Time.deltaTime * Mathf.Lerp(1.6f, 9.5f, Mathf.Clamp01(speed / 3.5f));
        float amp = Mathf.Lerp(0.0025f, 0.011f, Mathf.Clamp01(speed / 3.5f));
        lower = Mathf.Lerp(lower, speed > 3.6f ? 1f : 0f, 1f - Mathf.Exp(-5f * Time.deltaTime));
        float fear = PlayerFeel.Terror, q = Time.time * 15f;
        Vector3 shiver = new Vector3(Mathf.PerlinNoise(q, 1f) - 0.5f, Mathf.PerlinNoise(q, 7f) - 0.5f, 0f) * 0.022f * fear;
        Sway = sway + shiver + new Vector3(Mathf.Sin(bob * 0.5f) * amp, -Mathf.Abs(Mathf.Sin(bob * 0.5f)) * amp - lower * 0.035f, -lower * 0.03f);
    }

    void OnDisable()
    {
        if (ik != null && ik.owner == this) { ik.weight = 0f; ik.useHandPose = false; ik.owner = null; }
        if (fill != null) fill.enabled = false;
        HeadlampController.Hand = Vector3.one * 999f;
    }
}
