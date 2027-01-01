using UnityEngine;

public class HeadlampPickup : MonoBehaviour, IInteractable
{
    public const string SaveFlag = "Headlamp_Acquired";

    [Header("Pickup Settings")]
    [SerializeField] private string promptMessage = "Press E to equip Headlamp";
    
    [Header("Audio")]
    [SerializeField] private AudioClip pickupSound;

    void Start()
    {
        // WORLD STATE: headlamp pehle hi mil chuka hai to zameen par dobara na dikhe
        if (SaveManager.instance != null && SaveManager.instance.HasFlag(SaveFlag))
        {
            Destroy(gameObject);
            return;
        }
        LeftOn();
    }

    // ------------------------------------------------------------------ somebody left it on: its weak beam lies on the floor, so he finds it in the dark
    private Light beam, glimmer;
    private float seed;

    private void LeftOn()
    {
        Renderer r = GetComponentInChildren<Renderer>();
        Vector3 at = (r != null ? r.bounds.center : transform.position) + Vector3.up * 0.06f;
        // along the floor, to where the room is open
        Vector3 to = transform.forward; float far = 0f;
        for (int i = 0; i < 12; i++)
        {
            Vector3 d = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
            float l = Physics.Raycast(at + d * 0.2f, d, out RaycastHit h, 4f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 4f;
            if (l > far && l < 3.9f) { far = l; to = d; }
        }
        seed = Random.value * 50f;
        beam = Lit("Beam", LightType.Spot, at + to * 0.08f, 4.5f);
        beam.transform.rotation = Quaternion.LookRotation(to - Vector3.up * 0.10f);
        beam.spotAngle = 64f; beam.innerSpotAngle = 12f;
        glimmer = Lit("Glimmer", LightType.Point, at + Vector3.up * 0.16f - to * 0.05f, 0.9f);
    }

    private Light Lit(string n, LightType type, Vector3 at, float range)
    {
        GameObject g = new GameObject(n); g.transform.SetParent(transform, true); g.transform.position = at;
        Light l = g.AddComponent<Light>();
        l.type = type; l.range = range; l.color = new Color(1f, 0.93f, 0.80f); l.shadows = LightShadows.None; l.intensity = 0f;
        return l;
    }

    void Update()
    {
        if (beam == null) return;
        // a tired battery: mostly steady, now and then it nearly dies
        float t = Time.time + seed, k = 0.85f + 0.15f * Mathf.PerlinNoise(t * 3f, 1f);
        if (Mathf.PerlinNoise(t * 0.7f, 7f) > 0.66f) k *= Mathf.PerlinNoise(t * 23f, 3f) > 0.5f ? 0.25f : 1f;
        beam.intensity = 1.5f * k; glimmer.intensity = 0.14f * k;
    }

    public string GetInteractPrompt()
    {
        return "Press E to put the headlamp on";
    }

    public void Interact(PlayerStats playerStats)
    {
        // Find the HeadlampController on the Player
        HeadlampController headlampController = playerStats.GetComponentInChildren<HeadlampController>();
        
        if (headlampController != null)
        {
            headlampController.PickupHeadlamp();
            
            // Play sound at the location before destroying
            if (pickupSound != null)
            {
                AudioSource.PlayClipAtPoint(pickupSound, transform.position);
            }

            // Destroy the pickup object from the floor
            Destroy(gameObject);
        }
        else
        {
            Debug.LogWarning("HeadlampController script not found on Player!");
        }
    }
}
