using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// NOBODY PUSHES THE PLAYER THROUGH A WALL.
/// BUG FIX: when the joker pressed him against a locked door, Unity's character controller freed itself on the OTHER side of the
/// door - and he was a prisoner in a room that he had no key for. This looks at every step: if his body has crossed something solid
/// he is back where he was, and the joker's body gives way for a moment.
/// The same for half the way: pressed against a cupboard by the joker he sank INTO it and could not move in any direction - the game was over.
/// Now he is never further in than the last place where he stood free, and if a scene leaves him inside something he is put beside it.
/// Added to the player by PlayerController.
/// </summary>
[DefaultExecutionOrder(900)]
public class WallGuard : MonoBehaviour
{
    private CharacterController cc;
    private PlayerController pc;
    private EnemyAI joker;
    private Collider[] jokerBody;
    private Vector3 last, free;
    private bool known, freeKnown, soft;
    private float softUntil, heldFor, jammed;
    private static readonly Collider[] touching = new Collider[24];
    private static readonly RaycastHit[] hits = new RaycastHit[16];

    void Awake() { cc = GetComponent<CharacterController>(); pc = GetComponent<PlayerController>(); }

    void LateUpdate()
    {
        if (soft && Time.time > softUntil && !Touches()) Soft(false);
        if (cc == null || !cc.enabled || pc == null || pc.isDead || pc.isHidden || pc.isCinematicPlaying || pc.IsWakingUp) { known = false; heldFor = 0f; return; }

        Vector3 now = transform.position, way = now - last;
        bool near = known && way.sqrMagnitude < 6.25f;         // (more than that in one frame is a scene or a saved game that puts him somewhere else)
        bool inside = Inside(now);
        if (near && way.sqrMagnitude > 1e-6f && (inside || Crossed(last, now)) && !Inside(last))
        {
            heldFor += Time.deltaTime;
            Put(last);
            Soft(true);
            if (heldFor > 1.5f) { heldFor = 0f; Rescue(last); }      // pressed for so long: out of there, beside it
            return;
        }
        heldFor = Mathf.Max(0f, heldFor - Time.deltaTime);
        if (inside || Jammed()) { Rescue(now); return; }
        last = now; known = true;
        free = now; freeKnown = true;
    }

    private void Put(Vector3 p) { cc.enabled = false; transform.position = p; cc.enabled = true; }

    /// <summary>The middle of his body (not the skin: he may lean against everything) is in something that does not move.</summary>
    private bool Inside(Vector3 p)
    {
        Vector3 c = p + cc.center; float half = cc.height * 0.5f; const float r = 0.16f;
        float low = Mathf.Min(0.36f + r, cc.height * 0.6f);
        int n = Physics.OverlapCapsuleNonAlloc(c + Vector3.up * (low - half), c + Vector3.up * Mathf.Max(low - half, half - r - 0.08f), r, touching, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (Solid(touching[i])) return true;
        return false;
    }

    private bool Solid(Collider c)
    {
        if (c == null || c == cc || c is CharacterController || c.transform.IsChildOf(transform) || c.attachedRigidbody != null) return false;   // (chairs, balls, things on wheels)
        return c.GetComponentInParent<DoorController>() == null && c.GetComponentInParent<EnemyAI>() == null && c.GetComponentInParent<Animator>() == null;
    }

    /// <summary>He wants to walk, does not get anywhere, and there is no way out in any direction.</summary>
    private bool Jammed()
    {
        Vector3 v = pc.Wish; v.y = 0f;
        bool stands = v.sqrMagnitude > 1f && new Vector2(transform.position.x - last.x, transform.position.z - last.z).sqrMagnitude < 1e-6f;
        jammed = stands ? jammed + Time.deltaTime : 0f;
        if (jammed < 0.8f) return false;
        jammed = 0f;
        Vector3 c = transform.position + cc.center, up = Vector3.up * (cc.height * 0.5f - 0.27f);
        for (int i = 0; i < 12; i++)
        {
            bool way = true;
            int n = Physics.CapsuleCastNonAlloc(c + up, c - up + Vector3.up * 0.3f, 0.24f, Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward, hits, 0.3f, ~0, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < n; k++) if (hits[k].collider != cc && !hits[k].collider.transform.IsChildOf(transform)) { way = false; break; }
            if (way) return false;
        }
        return true;
    }

    /// <summary>The nearest free floor on this side of the wall.</summary>
    private void Rescue(Vector3 at)
    {
        Vector3 from = freeKnown && (free - at).sqrMagnitude < 9f ? free : at;
        float lift = cc.height * 0.5f + cc.skinWidth - cc.center.y;
        for (int pass = 0; pass < 2; pass++)
            for (float d = 0f; d < 2.1f; d += 0.15f)
                for (int i = 0; i < (d == 0f ? 1 : 16); i++)
                {
                    Vector3 p = from + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * d;
                    if (!NavMesh.SamplePosition(p + Vector3.down * lift, out NavMeshHit h, 1.1f, NavMesh.AllAreas)) continue;
                    if (new Vector2(h.position.x - p.x, h.position.z - p.z).sqrMagnitude > 0.04f) continue;
                    p = h.position + Vector3.up * lift;
                    if (Inside(p) || !PlayerController.HasRoom(cc, p)) continue;
                    if (pass == 0 && freeKnown && Crossed(from, p)) continue;       // (first only places that he can see from where he stood)
                    Put(p); last = free = p; known = freeKnown = true; Soft(true);
                    Debug.Log("WallGuard: put the player beside it, " + at.ToString("F2") + " -> " + p.ToString("F2"));
                    return;
                }
        last = at; known = true;
    }

    private bool Crossed(Vector3 a, Vector3 b)
    {
        Vector3 chest = Vector3.up * (cc.height > 1.5f ? 0.4f : 0.1f);
        return Blocked(a, b) && Blocked(a + chest, b + chest);
    }

    private bool Blocked(Vector3 a, Vector3 b) => Hit(a, b) || Hit(b, a);      // (a wall is solid from one side only)

    private bool Hit(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a; float l = d.magnitude;
        if (l < 1e-4f) return false;
        int n = Physics.RaycastNonAlloc(a, d / l, hits, l, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c == cc || c.transform.IsChildOf(transform) || c is CharacterController) continue;
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;      // a chair, a ball
            if (c.GetComponentInParent<EnemyAI>() != null) continue;
            DoorController door = c.GetComponentInParent<DoorController>();
            if (door != null && door.IsOpen) continue;                                          // (a leaf that swings past him)
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ the joker's body gives way
    private void Soft(bool on)
    {
        if (on) softUntil = Time.time + 0.7f;
        if (soft == on) return;
        if (joker == null) { joker = FindAnyObjectByType<EnemyAI>(); jokerBody = joker != null ? joker.GetComponentsInChildren<Collider>(true) : null; }
        if (jokerBody == null) return;
        soft = on;
        foreach (Collider c in jokerBody) if (c != null && !c.isTrigger && c.enabled && c.gameObject.activeInHierarchy) Physics.IgnoreCollision(cc, c, on);
    }

    private bool Touches()
    {
        if (joker == null || !joker.gameObject.activeInHierarchy) return false;
        Vector3 d = joker.transform.position - transform.position; d.y = 0f;
        return d.sqrMagnitude < 0.72f;
    }
}
