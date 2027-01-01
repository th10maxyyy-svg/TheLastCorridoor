using UnityEngine;

/// <summary>
/// MEDKIT: press E to use it on the spot and get health back (not when health is already full).
/// Each medkit can be used once per game - it is remembered in the save (flag Medkit_&lt;id&gt;).
/// Placed by the menu: The Last Corridor / Setup Game Extras.
/// </summary>
public class Medkit : MonoBehaviour, IInteractable
{
    public float healAmount = 40f;
    public AudioClip useSound;

    private bool used;
    private string Flag => "Medkit_" + SaveManager.GetSceneObjectId(transform);

    void Start()
    {
        if (SaveManager.instance != null && SaveManager.instance.HasFlag(Flag)) Destroy(gameObject);
    }

    public string GetInteractPrompt()
    {
        if (used) return "";
        PlayerStats ps = FindAnyObjectByType<PlayerStats>();
        if (ps != null && ps.GetHealth() >= ps.MaxHealth - 0.5f) return "Medkit - not hurt";
        return "Press E to use the medkit   (+" + Mathf.RoundToInt(healAmount) + " health)";
    }

    public void Interact(PlayerStats playerStats)
    {
        if (used || playerStats == null || playerStats.IsDead()) return;
        if (playerStats.GetHealth() >= playerStats.MaxHealth - 0.5f)
        {
            InteractionRaycast.Notify(playerStats, "You are not hurt. Keep it for later.", 2f);
            return;
        }
        used = true;
        if (SaveManager.instance != null) SaveManager.instance.SetFlag(Flag);
        if (useSound != null) AudioSource.PlayClipAtPoint(useSound, transform.position, 0.8f);
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        StartCoroutine(Use(playerStats));
    }

    /// <summary>He takes it, holds it in front of him for a moment and the pain goes down - it does not just disappear.</summary>
    private System.Collections.IEnumerator Use(PlayerStats player)
    {
        Camera cam = Camera.main;
        Vector3 from = transform.position, size = transform.localScale; Quaternion turned = transform.rotation;
        bool healed = false;
        for (float t = 0f; t < 1.15f && cam != null; t += Time.deltaTime)
        {
            Transform c = cam.transform;
            float near = Mathf.SmoothStep(0f, 1f, (t - 0.12f) / 0.33f), away = Mathf.SmoothStep(0f, 1f, (t - 0.8f) / 0.33f);
            transform.position = Vector3.Lerp(from, c.TransformPoint(new Vector3(-0.15f, -0.27f - 0.4f * away, 0.5f)), near);
            transform.rotation = Quaternion.Slerp(turned, Quaternion.LookRotation(c.up + c.forward * 0.35f, c.up * 0.35f - c.forward + c.right * 0.15f), near);
            transform.localScale = size * Mathf.Lerp(1f, 0.6f, near);
            if (!healed && t > 0.5f) { healed = true; Heal(player); }
            yield return null;
        }
        if (!healed) Heal(player);
        Destroy(gameObject);
    }

    private void Heal(PlayerStats player)
    {
        if (player == null || player.IsDead()) return;
        player.Heal(healAmount);
        InteractionRaycast.Notify(player, "Used a medkit  (+" + Mathf.RoundToInt(healAmount) + " health)", 2.5f);
    }
}
