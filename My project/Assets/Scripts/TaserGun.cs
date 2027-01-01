using UnityEngine;
using System.Collections;

public class TaserGun : MonoBehaviour, IInteractable
{
    [Header("Taser Settings")]
    [SerializeField] private float range = 15f;
    [SerializeField] private float stunDuration = 10f;
    [SerializeField] private Vector3 equippedPosition = new Vector3(0.5f, -0.4f, 1f); // Bottom right of camera
    [SerializeField] private Vector3 equippedRotation = new Vector3(0, -90, 0); // Adjust based on your gun model

    [Header("Effects")]
    [SerializeField] private AudioClip pickupSound;
    [SerializeField] private AudioClip zapSound;
    [SerializeField] private AudioClip emptyClickSound;
    [SerializeField] private ParticleSystem sparkVFX; // Optional

    [Header("Model (children of the taser)")]
    [Tooltip("The two arcs that jump to the target")]
    [SerializeField] private LineRenderer[] arcs;
    [SerializeField] private Light flash;
    [Tooltip("Where the current comes out")]
    [SerializeField] private Transform muzzle;
    [Tooltip("The cartridge at the front: gone while the player changes it")]
    [SerializeField] private Renderer cartridge;
    [Tooltip("Small lamps on the back, one per shot")]
    [SerializeField] private Renderer[] chargeLamps;
    [SerializeField] private Material lampOn, lampOff;
    [SerializeField] private AudioClip reloadSound;

    /// <summary>Shots left: one in the taser when it is found, one more for every cartridge.</summary>
    public static int Shots
    {
        get
        {
            SaveManager m = SaveManager.instance;
            if (m == null) return Mathf.Max(0, 1 + looseGot - looseFired);
            return Mathf.Max(0, 1 + Count(m, "Taser_Got_") - Count(m, "Taser_Shot_"));
        }
    }
    private const int Most = 12;
    private static int looseGot, looseFired;
    private static int Count(SaveManager m, string flag) { int n = 0; while (n < Most && m.HasFlag(flag + (n + 1))) n++; return n; }
    private static void Add(string flag, ref int loose)
    {
        loose++;
        SaveManager m = SaveManager.instance;
        if (m != null) m.SetFlag(flag + (Count(m, flag) + 1));
    }
    /// <summary>A cartridge was found.</summary>
    public static void AddCartridge()
    {
        Add("Taser_Got_", ref looseGot);
        if (Equipped != null) Equipped.ShowCharge();
    }

    private bool isEquipped = false;
    private float busyUntil, kick, dip;
    private AudioSource audioSource;
    private Rigidbody rb;
    private Collider col;
    private PlayerController owner;
    private string saveId;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();

        // WORLD STATE: respawn ke baad taser haath mein hi rahe (aur agar shot chal chuka hai to khali hi rahe)
        saveId = "Taser_" + SaveManager.GetSceneObjectId(transform);
        if (SaveManager.instance != null)
        {
            if (SaveManager.instance.HasFlag(saveId + "_Equipped")) EquipTaser(true);
        }
        if (arcs != null) foreach (LineRenderer l in arcs) if (l != null) l.enabled = false;
        if (flash != null) flash.enabled = false;
        ShowCharge();
    }

    public string GetInteractPrompt()
    {
        if (!isEquipped)
            return "Press E to take the taser   (" + (Shots == 1 ? "1 shot" : Shots + " shots") + ")";
        return "";
    }

    public void Interact(PlayerStats playerStats)
    {
        if (isEquipped) return; // Already picked up

        EquipTaser(false);
        InteractionRaycast.Notify(playerStats, "LEFT CLICK: fire the taser.  Look for cartridges: every one is another shot.", 5f);
    }

    private void EquipTaser(bool silent)
    {
        // Find the main camera to attach the gun to
        Camera mainCam = Camera.main;
        if (mainCam == null) return;

        isEquipped = true;
        owner = mainCam.GetComponentInParent<PlayerController>();
        transform.SetParent(mainCam.transform);

        // Disable physics so it doesn't fall out of hand
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }
        if (col != null) col.enabled = false;

        // Move to hand position: low on the right, close enough for the real right hand to hold it (see LateUpdate)
        transform.localPosition = HoldPoint;
        transform.localRotation = HeldRotation();
        renderers = GetComponentsInChildren<Renderer>(true);
        ShowCharge();
        Equipped = this;

        if (!silent && pickupSound != null) audioSource.PlayOneShot(pickupSound);
        if (SaveManager.instance != null) SaveManager.instance.SetFlag(saveId + "_Equipped");
    }

    // ------------------------------------------------------------------ held in the player's real right hand
    // The taser used to float in front of the camera while the empty hand hung beside it. Now the right arm reaches for
    // it and the fingers close around the grip (index finger on top, along the barrel). While the hand holds another
    // item (key, fuse...) the taser is put away and can not fire.
    [Tooltip("Tick/untick if the taser is held upside down")]
    [SerializeField] private bool flipGripUp = true;
    private static readonly Vector3 HoldPoint = new Vector3(0.165f, -0.125f, 0.42f);
    private Renderer[] renderers;
    private bool holstered;
    private HandGrip grip;
    private ArmIK ik;
    private Inventory inv;
    private float ikBlend;
    private bool palmKnown;
    private Vector3 palmC, palmAlong, palmAcross, palmN;

    /// <summary>The taser the player is holding right now (null if none).</summary>
    public static TaserGun Equipped { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEquipped() { Equipped = null; looseGot = looseFired = 0; }

    /// <summary>G: the taser is put down on the floor in front of the player (it can be picked up again).</summary>
    public void Drop()
    {
        if (!isEquipped) return;
        isEquipped = false;
        if (Equipped == this) Equipped = null;
        if (ik != null && ik.owner == this) { ik.weight = 0f; ik.useHandPose = false; ik.owner = null; }
        if (grip != null) grip.ExternalGrip = false;
        ikBlend = 0f;
        holstered = false;
        if (renderers != null) foreach (Renderer r in renderers) if (r != null && !(r is LineRenderer) && !(r is ParticleSystemRenderer)) r.enabled = true;
        ShowCharge();

        Camera cam = Camera.main;
        Vector3 from = cam != null ? cam.transform.position : transform.position;
        Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 spot = from + fwd * 0.6f;
        if (Physics.Linecast(from, spot, out RaycastHit wall, ~0, QueryTriggerInteraction.Ignore)) spot = wall.point - fwd * 0.15f;
        transform.SetParent(null, true);
        float y = spot.y - 1.2f;
        if (Physics.Raycast(spot, Vector3.down, out RaycastHit floor, 3f, ~0, QueryTriggerInteraction.Ignore)) y = floor.point.y;
        // lying on its side on the floor
        transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, 90f) * HeldRotation();
        transform.position = new Vector3(spot.x, y, spot.z);
        Bounds wb = WorldBounds();
        transform.position += Vector3.up * (y + 0.005f - wb.min.y);

        if (col != null) col.enabled = true;
        if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }
        if (audioSource != null && emptyClickSound != null) audioSource.PlayOneShot(emptyClickSound, 0.4f);
        if (SaveManager.instance != null) SaveManager.instance.ClearFlag(saveId + "_Equipped");
    }

    private Bounds WorldBounds()
    {
        Bounds b = new Bounds(transform.position, Vector3.zero); bool any = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is LineRenderer || r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    void LateUpdate()
    {
        if (!isEquipped || owner == null) return;
        if (inv == null) inv = owner.GetComponent<Inventory>();
        if (grip == null) grip = owner.GetComponent<HandGrip>();
        bool busy = inv != null && inv.HasItem();
        if (busy != holstered)
        {
            holstered = busy;
            if (renderers != null) foreach (Renderer r in renderers) if (r != null && !(r is LineRenderer) && !(r is ParticleSystemRenderer)) r.enabled = !busy;
            ShowCharge();
        }
        bool canHold = !busy && grip != null && grip.Ready && !owner.isCinematicPlaying && !owner.isHidden;
        if (ik == null && grip != null && grip.Ready) ik = ArmIK.For(owner.gameObject, grip.Hand);
        if (ik == null) return;

        if (!canHold)
        {
            if (ik.owner == this) { ikBlend = 0f; ik.weight = 0f; ik.useHandPose = false; ik.owner = null; }
            if (grip != null) grip.ExternalGrip = false;
            return;
        }
        if (ik.owner != null && ik.owner != this) return;   // a scene is using the arm
        ik.owner = this;
        if (!palmKnown) palmKnown = grip.PalmInHand(out palmC, out palmAlong, out palmAcross, out palmN);
        if (!palmKnown) return;

        // the grip: rear-bottom part of the taser, in camera space
        Transform cam = transform.parent;
        if (cam == null) return;
        // held like a real one: it follows the camera softly, kicks up when it fires, sinks while the cartridge is changed
        kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-9f * Time.deltaTime));
        dip = Mathf.Lerp(dip, Time.time < busyUntil ? 1f : 0f, 1f - Mathf.Exp(-10f * Time.deltaTime));
        Vector3 soft = HeldItemView.Instance != null ? HeldItemView.Instance.Sway : Vector3.zero;
        transform.localPosition = HoldPoint + soft + new Vector3(0f, kick * 0.02f - dip * 0.07f, -kick * 0.05f);
        transform.localRotation = Quaternion.Euler(-kick * 14f + dip * 22f, 0f, dip * 14f) * HeldRotation();
        Bounds lb = LocalBounds(cam);
        Vector3 gripCam = new Vector3(lb.center.x, lb.min.y + lb.size.y * 0.3f, lb.min.z + lb.size.z * 0.28f);
        Vector3 fwd = cam.forward, up = cam.up, right = cam.right;
        // hand frame wanted: fingers forward along the barrel, index finger on top, palm against the grip from the right
        Quaternion want = Quaternion.LookRotation(fwd, up) * Quaternion.Inverse(Quaternion.LookRotation(palmAlong, palmAcross));
        Vector3 palmTarget = cam.TransformPoint(gripCam) + right * (lb.size.x * 0.5f + 0.012f);
        ik.useHandPose = true;
        ik.useShoulder = true;
        ik.shoulder = HeldItemView.Shoulder(cam);
        ik.handRotation = want;
        ik.handPosition = palmTarget - want * Vector3.Scale(palmC, grip.Hand.lossyScale);
        ik.tremble = 0.0008f;
        ik.poleHint = owner.transform.position + Vector3.down * 0.5f + right * 0.6f;
        ikBlend = Mathf.MoveTowards(ikBlend, 1f, Time.deltaTime * 4f);
        ik.weight = ikBlend;
        grip.ExternalGrip = true;
    }

    /// <summary>Barrel straight ahead, grip down - worked out from the model (ItemTip), else the old Inspector angles.</summary>
    private Quaternion HeldRotation()
    {
        if (this.muzzle != null) return Quaternion.Euler(3f, -4f, 0f);   // the taser model: z = barrel, y = up
        if (ItemTip.TryGetLocal(gameObject, out Vector3 tip))
        {
            // the measured 'up' of this revolver points through the grip (tested in game: it came out grip-up) -> flip it
            Vector3 up = ItemTip.TryGetUp(gameObject, out Vector3 u) ? (flipGripUp ? -u : u) : Vector3.zero;
            if (up == Vector3.zero || Mathf.Abs(Vector3.Dot(up, tip)) > 0.5f)
                up = Mathf.Abs(tip.y) < 0.5f ? Vector3.up : Vector3.forward;
            // camera space: forward = (0,0,1), up = (0,1,0); a slight cant inwards and down, like a real grip
            return Quaternion.Euler(4f, -3f, 0f) * Quaternion.Inverse(Quaternion.LookRotation(tip, up));
        }
        return Quaternion.Euler(equippedRotation);
    }

    private Bounds LocalBounds(Transform space)
    {
        Bounds b = new Bounds(transform.localPosition, Vector3.one * 0.05f); bool any = false;
        if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            if (r is LineRenderer || r is ParticleSystemRenderer) continue;
            MeshFilter mf = r != null ? r.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = space.InverseTransformPoint(mf.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        return b;
    }

    void Update()
    {
        // Only allow shooting if equipped, and NOT while a UI (keypad) has the mouse, or during cinematics/death
        if (isEquipped && Pad.Fire && CanFire())
        {
            ShootTaser();
        }
    }

    private bool CanFire()
    {
        if (KeypadController.IsAnyKeypadOpen || Time.timeScale <= 0f) return false;
        if (holstered) return false;   // the hand is holding something else
        if (owner == null) return true;
        return owner.enabled && !owner.isDead && !owner.isCinematicPlaying && !owner.isHidden;
    }

    private void ShootTaser()
    {
        if (Time.time < busyUntil) return;
        if (Shots <= 0)
        {
            if (emptyClickSound != null) audioSource.PlayOneShot(emptyClickSound, 0.6f);
            InteractionRaycast.Notify(owner, "The taser is empty. Find a cartridge.", 2f);
            return;
        }
        Add("Taser_Shot_", ref looseFired);
        GameProgress.TaserFired(); // ENDINGS: fighting back is remembered (the "Ghost" ending needs a run without the taser)

        if (zapSound != null) audioSource.PlayOneShot(zapSound);
        if (sparkVFX != null) sparkVFX.Play();
        kick = 1f;
        PlayerFeel.Shake(0.35f);

        Transform cam = Camera.main != null ? Camera.main.transform : transform;
        EnemyAI enemy = FindTarget(cam, out Vector3 end);
        if (enemy != null) enemy.TakeStun(stunDuration);
        StartCoroutine(Discharge(enemy, end));
    }

    /// <summary>
    /// What the shot hits: the first solid thing in the middle of the screen. The two darts fly apart, so passing him by a
    /// hand's width is still a hit - but never through a wall. Triggers and the player himself are ignored
    /// (an invisible trigger zone used to swallow the only shot).
    /// </summary>
    private EnemyAI FindTarget(Transform cam, out Vector3 end)
    {
        Ray ray = new Ray(cam.position, cam.forward);
        float reach = range;
        EnemyAI found = null;
        foreach (RaycastHit h in Physics.RaycastAll(ray, range, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= reach || Mine(h.transform)) continue;
            reach = h.distance;
            found = h.collider.GetComponentInParent<EnemyAI>();
        }
        end = ray.GetPoint(reach);
        if (found != null) return found;
        foreach (RaycastHit h in Physics.SphereCastAll(ray, 0.35f, range, ~0, QueryTriggerInteraction.Ignore))
        {
            EnemyAI e = h.collider.GetComponentInParent<EnemyAI>();
            if (e == null || h.distance > reach + 0.4f) continue;
            Vector3 chest = e.transform.position + Vector3.up * 0.35f;
            if (Physics.Linecast(cam.position, chest, out RaycastHit wall, ~0, QueryTriggerInteraction.Ignore) && !Mine(wall.transform) && !wall.transform.IsChildOf(e.transform)) continue;
            end = chest;
            return e;
        }
        return null;
    }

    private bool Mine(Transform t) => t.IsChildOf(transform) || (owner != null && t.IsChildOf(owner.transform));

    /// <summary>The visible current: two arcs that jump about for half a second, blue light, then the next cartridge goes in.</summary>
    private IEnumerator Discharge(EnemyAI enemy, Vector3 end)
    {
        busyUntil = Time.time + 0.55f + (Shots > 0 ? 0.75f : 0f);
        float hold = busyUntil;
        busyUntil = Time.time + 0.55f;
        Vector3 local = enemy != null ? enemy.transform.InverseTransformPoint(end) : Vector3.zero;
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            if (Time.deltaTime > 0f)
            {
                Vector3 from = muzzle != null ? muzzle.position : transform.position, to = enemy != null ? enemy.transform.TransformPoint(local) : end;
                bool on = Random.value > 0.18f + t * 0.8f;
                if (arcs != null) for (int i = 0; i < arcs.Length; i++) if (arcs[i] != null) Arc(arcs[i], from, to, i, on);
                if (flash != null) { flash.enabled = on; flash.intensity = Random.Range(1.2f, 3f); }
            }
            yield return null;
        }
        if (arcs != null) foreach (LineRenderer l in arcs) if (l != null) l.enabled = false;
        if (flash != null) flash.enabled = false;

        if (Shots > 0)
        {
            busyUntil = hold;
            if (cartridge != null) cartridge.enabled = false;
            yield return new WaitForSeconds(0.38f);
            if (reloadSound != null) audioSource.PlayOneShot(reloadSound, 0.8f);
            if (cartridge != null) cartridge.enabled = !holstered;
        }
        ShowCharge();
    }

    private static void Arc(LineRenderer l, Vector3 a, Vector3 b, int which, bool on)
    {
        l.enabled = on;
        if (!on) return;
        const int n = 30;
        if (l.positionCount != n) l.positionCount = n;
        Vector3 dir = b - a, side = Vector3.Cross(dir, Vector3.up).normalized, up = Vector3.Cross(side, dir).normalized;
        float wild = Mathf.Min(0.045f, dir.magnitude * 0.016f), apart = which == 0 ? -0.05f : 0.05f;
        for (int i = 0; i < n; i++)
        {
            float k = i / (n - 1f), m = Mathf.Sin(k * Mathf.PI);
            Vector3 p = a + dir * k + side * (apart * k);
            if (i > 0 && i < n - 1) p += (side * Random.Range(-1f, 1f) + up * Random.Range(-1f, 1f)) * (wild * (0.3f + m));
            l.SetPosition(i, p);
        }
    }

    private void ShowCharge()
    {
        if (chargeLamps == null || lampOn == null || lampOff == null) return;
        int n = Shots;
        for (int i = 0; i < chargeLamps.Length; i++) if (chargeLamps[i] != null) chargeLamps[i].sharedMaterial = i < n ? lampOn : lampOff;
        if (cartridge != null && !holstered) cartridge.enabled = n > 0;
    }
}
