using UnityEngine;

public class InteractionRaycast : MonoBehaviour
{
    [Header("Interaction Settings")]
    [SerializeField] private float rayDistance = 3.0f;
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [Header("Audio Settings")]
    [SerializeField] private AudioSource interactionAudioSource;
    [SerializeField] private AudioClip pickupSound;

    /// <summary>The player has just used something (read, picked up, turned...).</summary>
    public static System.Action<IInteractable> Used;

    private PlayerStats playerStats;
    private PlayerController playerController;
    private string currentPrompt = "";
    private string currentRoom = "";
    private string currentFloor = "";
    [SerializeField] private float roomNameDistance = 7f;
    private string notificationMessage = "";
    private float notificationTimer = 0f;

    public void ShowNotification(string message, float duration = 3f)
    {
        notificationMessage = message;
        notificationTimer = duration;
    }

    /// <summary>Shows a message on the player's screen. Safe to call even if Camera.main is missing.</summary>
    public static void Notify(Component player, string message, float duration = 3f)
    {
        InteractionRaycast ir = player != null ? player.GetComponentInChildren<InteractionRaycast>() : null;
        if (ir == null && Camera.main != null) ir = Camera.main.GetComponent<InteractionRaycast>();
        if (ir == null) ir = FindAnyObjectByType<InteractionRaycast>();
        if (ir != null) ir.ShowNotification(Pad.Say(message), duration);
    }

    void Start()
    {
        TLCCanvas.Ensure();
        playerStats = GetComponentInParent<PlayerStats>();
        if (playerStats != null) playerController = playerStats.GetComponent<PlayerController>();
    }

    void Update()
    {
        CheckForInteractable();

        if (notificationTimer > 0)
        {
            notificationTimer -= Time.deltaTime;
            if (notificationTimer <= 0)
            {
                notificationMessage = "";
            }
        }
    }

    private void CheckForInteractable()
    {
        if (turningKey) return;
        if (KeypadController.IsAnyKeypadOpen || NoteView.Open)
        {
            currentPrompt = ""; // the keypad panel is on screen - no "Press E" text over it
            currentRoom = "";
            return;
        }

        if (playerController != null)
        {
            // No interacting while dead or during a cinematic
            if (playerController.isDead || playerController.isCinematicPlaying || playerController.IsWakingUp)
            {
                currentPrompt = "";
                currentRoom = "";
                return;
            }

            if (playerController.isHidden)
            {
                currentPrompt = playerController.HideBusy || HidingBreath.Listening ? "" : "Press E to come out";
                currentRoom = "";
                return;
            }
        }

        // ROOM NAME: looking at a room door (also from a few metres away) shows which room it is
        DoorController lookedDoor = FindInteractable(roomNameDistance) as DoorController;
        currentRoom = lookedDoor != null ? lookedDoor.RoomName : "";
        currentFloor = lookedDoor != null ? lookedDoor.FloorName : "";

        IInteractable interactable = FindInteractable(rayDistance) ?? NearMiss(rayDistance);
        if (interactable == null)
        {
            currentPrompt = "";
            return;
        }

        currentPrompt = interactable.GetInteractPrompt();

        if (Pad.Down(interactKey))
        {
            UseSound(interactable);
            GameObject before = Carried();
            Vector3 at = PointOf(interactable);
            if (interactable is DoorController dc && dc.IsLocked && !dc.IsTrapLocked && before != null && GameProgress.InHand(dc.RequiredKey))
            {
                StartCoroutine(TurnKey(dc, at));
                return;
            }
            interactable.Interact(playerStats);
            Hands(interactable, at, before);
            Used?.Invoke(interactable);
        }
    }

    private bool turningKey;
    /// <summary>First the key goes into the lock and turns, then the door opens.</summary>
    private System.Collections.IEnumerator TurnKey(DoorController door, Vector3 at)
    {
        turningKey = true;
        currentPrompt = "";
        HeldItemView.Reach(LockOf(door, at), true);
        float end = Time.time + HeldItemView.KeyTime;
        while (Time.time < end) yield return null;
        turningKey = false;
        if (door == null || playerController == null || playerController.isDead || playerController.isCinematicPlaying || playerController.isHidden) yield break;
        if ((transform.position - at).sqrMagnitude > 3.6f * 3.6f || !GameProgress.InHand(door.RequiredKey)) yield break;
        door.Interact(playerStats);
        Used?.Invoke(door);
    }

    /// <summary>The lock plate: at the edge away from the hinges, a little below the middle, on his side of the door.</summary>
    private Vector3 LockOf(DoorController door, Vector3 at)
    {
        Collider leaf = null;
        foreach (Collider c in door.GetComponentsInChildren<Collider>())
            if (!c.isTrigger && (leaf == null || c.bounds.size.y > leaf.bounds.size.y)) leaf = c;
        if (leaf == null) return at;
        Vector3 hinge = door.Hinge, mid = leaf.bounds.center, across = mid - hinge; across.y = 0f;
        if (across.magnitude < 0.25f) return at;
        Vector3 p = hinge + across * 1.84f; p.y = mid.y - 0.06f;
        Vector3 face = Vector3.Cross(across.normalized, Vector3.up);
        if (Vector3.Dot(face, transform.position - p) < 0f) face = -face;
        p += face * 0.05f;
        return (p - at).sqrMagnitude < 1.2f * 1.2f ? p : at;
    }

    private Inventory bag;
    private GameObject Carried()
    {
        if (bag == null && playerStats != null) bag = playerStats.GetComponent<Inventory>();
        return bag != null ? bag.GetCurrentItem() : null;
    }

    /// <summary>The place on it he looks at.</summary>
    private Vector3 PointOf(IInteractable i)
    {
        Component c = i as Component;
        foreach (RaycastHit h in Physics.RaycastAll(transform.position, transform.forward, rayDistance, ~0, QueryTriggerInteraction.Collide))
            if (h.collider.GetComponentInParent<IInteractable>() == i) return h.point;
        return c != null ? c.transform.position : transform.position + transform.forward;
    }

    /// <summary>His hands do what he does: take a thing, put a key in and turn it, push a door, reach for a button.</summary>
    private void Hands(IInteractable i, Vector3 at, GameObject before)
    {
        if (playerController != null && (playerController.isHidden || playerController.HideBusy || playerController.isCinematicPlaying || playerController.isDead)) return;
        GameObject now = Carried();
        if (i is KeyItem && now != null && now != before) { HeldItemView.Take(at); return; }
        if (before != null && now == null) { HeldItemView.Reach(at, false); return; }
        if (i is HidingSpot || i is TaserGun || i is DeadBodyPuzzle || i is BrokenElevator) return;      // (these have their own pictures)
        FirstPersonBody.Touch(at, i is DoorController || i is SlidingDoorController);
    }

    /// <summary>Every thing sounds like what it is: a bunch of keys, a locked door that rattles, a gun that is taken up.</summary>
    private void UseSound(IInteractable i)
    {
        switch (i)
        {
            case TaserGun _:
            case TaserCartridge _:
                if (interactionAudioSource != null && pickupSound != null) interactionAudioSource.PlayOneShot(pickupSound);
                break;
            case KeyItem k:
                bool key = (k.GetKeyName() ?? "").ToLowerInvariant().Contains("key");
                PlayerFeel.Sound(key ? ProcAudio.Keys : ProcAudio.Take, key ? 0.4f : 0.45f);
                break;
            case HeadlampPickup _:
            case Medkit _:
                PlayerFeel.Sound(ProcAudio.Take, 0.45f);
                break;
            case DoorController d:
                if (d.IsTrapLocked || (d.IsLocked && !GameProgress.InHand(d.RequiredKey))) PlayerFeel.Sound(ProcAudio.LockedDoor, 0.55f);
                else if (d.IsLocked) PlayerFeel.Sound(ProcAudio.Keys, 0.5f);
                break;
        }
    }

    /// <summary>
    /// Nearest interactable in front of the camera. Invisible trigger volumes don't block the ray any more,
    /// the player's own colliders are skipped, and clicking a child mesh still finds the script on its parent.
    /// </summary>
    private IInteractable FindInteractable(float distance)
    {
        RaycastHit[] hits = Physics.RaycastAll(new Ray(transform.position, transform.forward), distance, ~0, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        Transform playerRoot = playerStats != null ? playerStats.transform : null;
        if (playerRoot != null && BehindAWall(playerRoot)) return null;

        foreach (RaycastHit hit in hits)
        {
            if (playerRoot != null && hit.transform.IsChildOf(playerRoot)) continue;

            IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
            if (interactable != null && DoorController.BlockedBySafe(interactable as Component)) continue;   // inside a closed safe
            if (interactable is KeypadController pad && pad.IsUnlocked)
            {
                // the open drawer: what lies in it can be taken without looking straight down into it
                KeyItem inside = pad.GetComponentInChildren<KeyItem>();
                if (inside != null)
                {
                    Vector3 to = inside.transform.position - transform.position;
                    if (to.magnitude < distance + 0.3f && Vector3.Cross(transform.forward, to).magnitude < 0.28f) return inside;
                }
            }
            if (interactable is DoorController)
            {
                // the fuse on top of the fridge: its door was in the way of the eyes by a finger's breadth
                foreach (RaycastHit h2 in hits)
                {
                    if (h2.distance <= hit.distance || h2.distance > hit.distance + 0.6f) continue;
                    KeyItem onTop = h2.collider.GetComponentInParent<KeyItem>();
                    if (onTop != null && h2.collider.bounds.min.y > hit.collider.bounds.max.y - 0.06f && !DoorController.BlockedBySafe(onTop)) return onTop;
                }
            }
            if (interactable is HidingSpot && hit.collider.isTrigger)
            {
                // BUG FIX: a key under the bed comes before hiding under that bed
                foreach (RaycastHit h2 in hits)
                {
                    if (h2.distance <= hit.distance || (playerRoot != null && h2.transform.IsChildOf(playerRoot))) continue;
                    IInteractable under = h2.collider.GetComponentInParent<IInteractable>();
                    if (under != null && !(under is HidingSpot)) return under;
                    if (!h2.collider.isTrigger) break;
                }
            }
            if (interactable != null) return interactable;

            // A solid wall/object blocks everything behind it; a plain trigger volume doesn't.
            // Exception: a small item lying ON that surface (scalpel on a shelf) whose box starts just behind the hit point.
            if (!hit.collider.isTrigger)
            {
                foreach (RaycastHit h2 in hits)
                {
                    if (h2.distance <= hit.distance || h2.distance > hit.distance + 0.2f) continue;
                    KeyItem item = h2.collider.GetComponentInParent<KeyItem>();
                    if (item != null && !DoorController.BlockedBySafe(item)) return item;
                }
                return null;
            }
        }
        return null;
    }

    private static readonly RaycastHit[] near = new RaycastHit[24];
    /// <summary>
    /// He looked a finger's breadth past a small thing (a fuse, a key, a button): it still counts, as long as nothing stands between.
    /// Doors and hiding places are big enough to be looked at.
    /// </summary>
    private IInteractable NearMiss(float distance)
    {
        Transform me = playerStats != null ? playerStats.transform : null;
        if (me != null && BehindAWall(me)) return null;
        Vector3 eye = transform.position, f = transform.forward;
        int n = Physics.SphereCastNonAlloc(eye - f * 0.1f, 0.15f, f, near, distance, ~0, QueryTriggerInteraction.Collide);
        IInteractable best = null; float least = 0.24f;
        for (int i = 0; i < n; i++)
        {
            Collider c = near[i].collider;
            if (me != null && c.transform.IsChildOf(me)) continue;
            IInteractable t = c.GetComponentInParent<IInteractable>();
            if (t == null || t is DoorController || t is HidingSpot || DoorController.BlockedBySafe(t as Component)) continue;
            Vector3 to = c.bounds.center - eye; float l = to.magnitude;
            if (l > distance || l < 0.05f) continue;
            float off = Vector3.Cross(f, to).magnitude - Mathf.Min(0.3f, c.bounds.extents.magnitude * 0.6f);    // how far past its edge
            if (off >= least) continue;
            if (Physics.Linecast(eye, c.bounds.center, out RaycastHit wall, ~0, QueryTriggerInteraction.Ignore) && wall.collider.GetComponentInParent<IInteractable>() != t
                && !(me != null && wall.transform.IsChildOf(me)) && wall.distance < l - c.bounds.extents.magnitude - 0.05f) continue;
            least = off; best = t;
        }
        return best;
    }

    /// <summary>BUG FIX: pressed against a wall the eyes could come out on its other side - and he worked a machine in the locked room next door.</summary>
    private bool BehindAWall(Transform player)
    {
        Vector3 eye = transform.position, neck = player.position; neck.y = eye.y;
        Vector3 d = eye - neck; float l = d.magnitude;
        if (l < 0.05f || l > 0.6f) return false;
        foreach (RaycastHit h in Physics.RaycastAll(neck, d / l, l, ~0, QueryTriggerInteraction.Ignore))
            if (!h.transform.IsChildOf(player) && Mathf.Max(h.collider.bounds.size.x, h.collider.bounds.size.z) > 4f) return true;
        return false;
    }

    /// <summary>The HUD texts are real objects on the TLC_UI canvas (HUD/RoomName, HUD/InteractPrompt, ...); this fills them in.</summary>
    void LateUpdate()
    {
        TLCCanvas ui = TLCCanvas.Instance;
        if (ui == null) return;
        bool blocked = playerController != null && (playerController.isDead || playerController.isCinematicPlaying || playerController.IsWakingUp);
        TLCCanvas.SetText(ui.notification, notificationMessage);
        TLCCanvas.SetText(ui.roomName, string.IsNullOrEmpty(currentRoom) ? "" : currentRoom.ToUpper());
        TLCCanvas.SetText(ui.floorName, string.IsNullOrEmpty(currentRoom) || string.IsNullOrEmpty(currentFloor) ? "" : currentFloor.ToUpper());
        TLCCanvas.SetText(ui.prompt, blocked ? "" : UIPolish.SplitPrompt(currentPrompt));   // "Press E to ..." is shown as a key cap + text
        if (ui.crosshair != null) ui.crosshair.enabled = !KeypadController.IsAnyKeypadOpen && !NoteView.Open && !blocked && !(playerController != null && playerController.isHidden);
    }

    void OnDisable()
    {
        turningKey = false;
        TLCCanvas ui = TLCCanvas.Instance;
        if (ui == null) return;
        TLCCanvas.SetText(ui.notification, ""); TLCCanvas.SetText(ui.roomName, ""); TLCCanvas.SetText(ui.floorName, ""); TLCCanvas.SetText(ui.prompt, "");
        if (ui.crosshair != null) ui.crosshair.enabled = false;
    }
}
