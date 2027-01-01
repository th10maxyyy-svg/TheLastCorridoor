using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class GlassShardTrap : MonoBehaviour
{
    [Header("Trap Settings")]
    [SerializeField] private float damageAmount = 15f;
    [SerializeField] private float noiseRadius = 25f;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip glassBreakSound;

    private float lastTriggerTime = 0f;
    private float cooldownTime = 1f; // 1 second cooldown

    void Start()
    {
        BoxCollider col = GetComponent<BoxCollider>();
        col.isTrigger = true; // Ensure it acts as a trigger zone

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1f; // 3D Sound
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (Time.time < lastTriggerTime + cooldownTime) return; // Cooldown check

        if (other.CompareTag("Player") || other.GetComponent<PlayerController>() != null)
        {
            TriggerTrap(other.gameObject);
        }
    }

    private void TriggerTrap(GameObject player)
    {
        lastTriggerTime = Time.time;
        EnemyAI enemyAI = FindAnyObjectByType<EnemyAI>();

        // CAREFUL STEPS: crouching over the glass only makes a small crunch - no cut, and it can only be heard close by
        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc != null && pc.IsCrouching)
        {
            if (glassBreakSound != null) audioSource.PlayOneShot(glassBreakSound, 0.25f);
            if (enemyAI != null) enemyAI.HearNoise(transform.position, 5f);
            return;
        }
        Debug.Log("Player stepped on glass shards!");

        // 1. Play Sound
        if (glassBreakSound != null)
        {
            audioSource.PlayOneShot(glassBreakSound);
        }

        // 2. Deal Damage
        PlayerStats stats = player.GetComponent<PlayerStats>();
        if (stats != null)
        {
            stats.TakeDamage(damageAmount, DamageKind.Glass, transform);
            if (pc != null && !stats.IsDead())
            {
                pc.SlowFor(0.65f, 2.5f);   // limps for a moment
                InteractionRaycast.Notify(stats, "Glass! Crouch (Ctrl) to step over it carefully.", 3.5f);
            }
        }

        // 3. Alert Enemy (Noise Event)
        if (enemyAI != null)
        {
            enemyAI.HearNoise(transform.position, noiseRadius);
        }

        // Removed the line that disabled the collider, so it can be triggered again!
    }
}
