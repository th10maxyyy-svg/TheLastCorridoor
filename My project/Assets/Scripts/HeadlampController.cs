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

    /// <summary>
    /// The eye gets used to the light: looking down a long corridor the beam seems stronger, right in front of a wall weaker.
    /// (With one fixed strength the end of a corridor was black and a wall at arm's length was pure white.)
    /// </summary>
    private void Adapt()
    {
        if (headlampLight == null || !headlampLight.enabled) return;
        Transform t = headlampLight.transform;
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
        float want = Mathf.Clamp(beam * Mathf.Pow(d, 1.7f), nearBrightness, farBrightness);
        brightness = brightness <= 0f ? want : Mathf.Lerp(brightness, want, 1f - Mathf.Exp(-4f * Time.deltaTime));
        headlampLight.intensity = brightness * Nervous();
        headlampLight.range = 24f;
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
