using UnityEngine;

public class HeadlampController : MonoBehaviour
{
    [Header("Headlamp Settings")]
    [SerializeField] private Light headlampLight; // Drag the Spotlight here
    [SerializeField] private KeyCode toggleKey = KeyCode.F;
    [SerializeField] private bool hasHeadlamp = false; // Will be true when picked up
    [SerializeField] private bool isOn = false;

    [Header("The eye adapts: strength of the beam in front of a wall / down a corridor")]
    [SerializeField] private float beam = 1.15f;
    [SerializeField] private float nearBrightness = 0.12f;
    [SerializeField] private float farBrightness = 17f;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clickSound; // Sound when pressing F

    /// <summary>The lamp is shining (the clown sees a lit lamp from further away).</summary>
    public bool IsOn => hasHeadlamp && isOn && !covered;

    /// <summary>He hides: the lamp is switched off for that time (its light would give him away), and comes back afterwards.</summary>
    public bool Covered { get => covered; set { covered = value; if (headlampLight != null) headlampLight.enabled = isOn && hasHeadlamp && !covered; } }
    private bool covered;

    /// <summary>The spot light itself (LightShadowBudget gives it its shadow).</summary>
    public Light Lamp => headlampLight;

    void Start()
    {
        // RENDER FIX: a spot light that sits EXACTLY on the camera plane breaks the light tiles of Forward+ (the beam was cut
        // into square blocks). It must always be a little in front of the camera.
        if (headlampLight != null && headlampLight.transform.parent != null && Mathf.Abs(headlampLight.transform.localPosition.z) < 0.02f)
            headlampLight.transform.localPosition += Vector3.forward * 0.05f;

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        // Start with light off
        if (headlampLight != null)
        {
            headlampLight.enabled = isOn;
        }

        // WORLD STATE: respawn ke baad bhi headlamp player ke paas rahe
        if (SaveManager.instance != null && SaveManager.instance.HasFlag(HeadlampPickup.SaveFlag))
        {
            hasHeadlamp = true;
            isOn = true;
            if (headlampLight != null) headlampLight.enabled = true;
        }
    }

    private float brightness;

    private Transform self;

    /// <summary>How far the beam gets. The own body does not count: lying on the floor the eyes are behind it, and the lamp took it for a wall.</summary>
    private float Reach(Transform t, Vector3 dir)
    {
        if (self == null) { PlayerController p = GetComponentInParent<PlayerController>(); self = p != null ? p.transform : transform; }
        Vector3 from = t.position; float gone = 0f;
        for (int i = 0; i < 3; i++)
        {
            if (!Physics.Raycast(from, dir, out RaycastHit h, 16f - gone, ~0, QueryTriggerInteraction.Ignore)) return 16f;
            if (!h.transform.IsChildOf(self)) return gone + h.distance;
            gone += h.distance + 0.05f;
            from = t.position + dir * gone;
        }
        return 16f;
    }

    private readonly Collider[] touch = new Collider[12];
    /// <summary>A door that swings open right into his face: the lamp is then INSIDE its collider, where no ray finds it - the beam stayed at full
    /// strength and the whole picture was white for three seconds.</summary>
    private bool Touching(Transform t)
    {
        int n = Physics.OverlapSphereNonAlloc(t.position + t.forward * 0.1f, 0.16f, touch, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (IsDoor(touch[i])) return true;
        // the lamp sits in front of the eyes: it can already be behind the door that he has in his face
        Vector3 eye = t.parent != null ? t.parent.position : t.position, to = t.position - eye;
        return to.sqrMagnitude > 0.0004f && Physics.Raycast(eye, to.normalized, out RaycastHit h, to.magnitude, ~0, QueryTriggerInteraction.Ignore) && IsDoor(h.collider);
    }
    /// <summary>Only doors swing into his face. (For everything he bends over himself - the X-ray machine, a body - the lamp must stay on: it was pitch dark there.)</summary>
    public static bool IsDoor(Collider c) => c != null && (c.GetComponentInParent<DoorController>() != null || c.GetComponentInParent<SlidingDoorController>() != null);

    [Tooltip("Weakest light on things he bends over (he looks down at them).")]
    [SerializeField] private float bendBrightness = 0.7f;
    /// <summary>A black machine swallows the light: set every frame by the thing he works on (2 - 3).</summary>
    public static float WorkLight;
    /// <summary>Where his hand is while it reaches out (set by HeldItemView, otherwise far away).</summary>
    public static Vector3 Hand = Vector3.one * 999f;
    /// <summary>Light falls off with the square of the distance: a hand 20 cm in front of a lamp was pure white. Gives the part of the light it may still get.</summary>
    public static float Spare(Vector3 light, float full) => Mathf.Clamp((Hand - light).sqrMagnitude / (full * full), 0.03f, 1f);
    private Vector3 mount; private bool mounted; private float pulled = 1f;
    /// <summary>The lamp sits on his forehead, 40 cm above the eyes of the camera. When he bends over a machine that point is INSIDE the machine and
    /// everything in front of him was pitch black: then the lamp is pulled in towards the eyes until it is free again.</summary>
    private void Mount(Transform t)
    {
        if (t.parent == null) return;
        if (!mounted) { mounted = true; mount = t.localPosition; }
        Vector3 eye = t.parent.position, way = t.parent.TransformPoint(mount) - eye;
        float len = way.magnitude, k = 1f;
        if (len > 0.05f && Physics.SphereCast(eye, 0.05f, way / len, out RaycastHit h, len + 0.1f, ~0, QueryTriggerInteraction.Ignore) && !h.transform.IsChildOf(transform.root))
            k = Mathf.Clamp01((h.distance - 0.1f) / len);
        pulled = k < pulled ? k : Mathf.MoveTowards(pulled, k, Time.deltaTime * 1.5f);
        t.localPosition = Vector3.Lerp(new Vector3(0f, 0.04f, 0.05f), mount, pulled);
    }

    /// <summary>
    /// The eye gets used to the light: looking down a long corridor the beam seems stronger, right in front of a wall weaker.
    /// (With one fixed strength the end of a corridor was black and a wall at arm's length was pure white.)
    /// </summary>
    private void Adapt()
    {
        if (headlampLight == null || !headlampLight.enabled) return;
        Transform t = headlampLight.transform;
        Mount(t);
        float d = Reach(t, t.forward), near = d;
        for (int i = 0; i < 4; i++)                                         // a table edge or a wall at the side of the beam blinds too
        {
            Vector3 side = i == 0 ? t.right : i == 1 ? -t.right : i == 2 ? t.up : -t.up;
            near = Mathf.Min(near, Reach(t, (t.forward + side * 0.3f).normalized));
        }
        d = Mathf.Lerp(d, Mathf.Min(d, near), 0.45f);
        // his white face right in the beam: without this it was a white patch without eyes and scars
        if (joker != null && joker.isActiveAndEnabled)
        {
            Vector3 to = joker.transform.position + Vector3.up * 0.55f - t.position;
            float m = to.magnitude;
            if (m < 7f) d = Mathf.Min(d, Mathf.Lerp(Mathf.Max(1f, m) * 1.35f, d, Mathf.InverseLerp(14f, 30f, Vector3.Angle(t.forward, to))));
        }
        if (Touching(t)) d = Mathf.Min(d, 0.35f);
        float want = Mathf.Clamp(beam * Mathf.Pow(d, 1.7f), nearBrightness, farBrightness);
        want = Mathf.Max(want, Mathf.Max(bendBrightness, WorkLight) * Mathf.InverseLerp(18f, 42f, Mathf.DeltaAngle(0f, t.eulerAngles.x)));
        // dazzled for a blink only, used to the dark slowly
        brightness = brightness <= 0f ? want : Mathf.Lerp(brightness, want, 1f - Mathf.Exp(-(want < brightness ? 16f : 4f) * Time.deltaTime));
        headlampLight.intensity = brightness * Nervous() * Spare(t.position, 0.5f);
        headlampLight.range = 24f;
        WorkLight = 0f;
    }

    // ------------------------------------------------------------------ the lamp feels him before the player sees him
    private EnemyAI joker;
    private float lookAgain, stutterEnd, stutterNext, glow = 1f;

    /// <summary>When the joker is near (also behind a wall) the lamp stutters now and then. Never long enough to take the player's sight.</summary>
    private float Nervous()
    {
        if (joker == null)
        {
            if (Time.time < lookAgain) return 1f;
            lookAgain = Time.time + 2f;
            joker = FindAnyObjectByType<EnemyAI>();
            if (joker == null) return 1f;
        }
        if (Time.time > stutterNext)
        {
            stutterNext = Time.time + 0.25f;
            if (joker.isActiveAndEnabled)
            {
                Vector3 to = joker.transform.position - transform.position;
                float close = Mathf.Abs(to.y) > 2.6f ? 0f : Mathf.InverseLerp(11f, 3f, to.magnitude);
                if (close > 0f && Random.value < 0.03f + 0.13f * close)
                {
                    stutterEnd = Time.time + Random.Range(0.08f, 0.16f + 0.2f * close);
                    stutterNext = stutterEnd + Random.Range(0.3f, 1.4f);
                }
            }
        }
        float want = Time.time < stutterEnd ? (Random.value < 0.5f ? 0.12f : 0.65f) : 1f;
        glow = want < 1f ? Mathf.Lerp(glow, want, 0.7f) : Mathf.MoveTowards(glow, 1f, Time.deltaTime * 7f);
        return glow;
    }

    void Update()
    {
        Adapt();
        // Only allow toggle if player has picked it up
        if (hasHeadlamp && !covered && Pad.Down(toggleKey))
        {
            ToggleHeadlamp();
        }
    }

    private void ToggleHeadlamp()
    {
        isOn = !isOn;

        if (headlampLight != null)
        {
            headlampLight.enabled = isOn;
        }

        if (audioSource != null && clickSound != null)
        {
            audioSource.PlayOneShot(clickSound);
        }
    }

    // Called by the Pickup script
    public void PickupHeadlamp()
    {
        hasHeadlamp = true;
        if (SaveManager.instance != null) SaveManager.instance.SetFlag(HeadlampPickup.SaveFlag);

        // Optionally turn it on immediately when picked up
        if (!isOn)
        {
            ToggleHeadlamp();
        }

        Debug.Log("Headlamp Acquired! Press F to toggle.");
    }
}
