using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement Speeds")]
    [SerializeField] private float walkSpeed = 4.0f;
    [SerializeField] private float sprintSpeed = 7.0f;
    [SerializeField] private float crouchSpeed = 2.0f;
    [SerializeField] private float gravity = -9.81f;
    [SerializeField] private float jumpHeight = 0.45f;     // (1.2 m: he jumped onto the refrigerator)

    [Header("Crouch Settings")]
    [SerializeField] private float standingHeight = 2.0f;
    [SerializeField] private float crouchingHeight = 1.0f;
    [SerializeField] private float timeToCrouch = 0.2f;
    [SerializeField] private Vector3 standingCameraPosition = new Vector3(0, 0.8f, 0);
    [SerializeField] private Vector3 crouchingCameraPosition = new Vector3(0, 0.3f, 0);

    private const float EyeHeight = 0.74f;   // above the middle of the body = 1.72 m above the floor

    [Header("Look Settings")]
    [SerializeField] private float mouseSensitivity = 2.0f;
    [SerializeField] private float upperLookLimit = -80.0f;
    [SerializeField] private float lowerLookLimit = 50.0f; // Restrict downward look to avoid neck clipping

    [Header("Headbob & Footsteps")]
    [SerializeField] private float walkBobSpeed = 14f;
    [SerializeField] private float walkBobAmount = 0.05f;
    [SerializeField] private float sprintBobSpeed = 18f;
    [SerializeField] private float sprintBobAmount = 0.1f;
    [SerializeField] private float crouchBobSpeed = 8f;
    [SerializeField] private float crouchBobAmount = 0.02f;
    [SerializeField] private AudioSource footstepAudioSource;
    [SerializeField] private AudioClip[] footstepSounds;
    [SerializeField] private float baseStepSpeed = 0.5f;
    [SerializeField] private float crouchStepMultiplier = 1.5f;
    [SerializeField] private float sprintStepMultiplier = 0.6f;

    [Header("Immersive Audio (Muttering)")]
    [SerializeField] private AudioSource mutteringAudioSource;
    [SerializeField] private AudioClip[] mutteringSounds;
    [SerializeField] private float minMutterDelay = 60f;
    [SerializeField] private float maxMutterDelay = 120f;

    [Header("First Person Body")]
    [SerializeField] private Animator bodyAnimator;

    [Header("Cinematic")]
    [SerializeField] private bool playWakeUpCinematic = false;
    [SerializeField] private UnityEngine.UI.Image fadeImage;

    private CharacterController characterController;
    private bool isWakingUp = false;
    private Camera playerCamera;
    private PlayerStats playerStats;

    private Vector3 moveDirection;
    private Vector2 currentInput;
    private float rotationX = 0;
    private float currentSpeed;
    private bool isCrouching;
    private bool isSprinting;

    // Headbob & Footstep variables
    private float defaultYPos = 0;
    private float timer = 0;
    private float footstepTimer = 0;
    private float mutterTimer = 0f;

    public bool isHidden { get; private set; }
    private Transform currentExitPos;
    public bool isDead { get; private set; }
    [HideInInspector] public bool isCinematicPlaying = false;
    /// <summary>Until this moment a room plays its great scene (ovens, clock). He can walk, but nothing else may frighten him now.</summary>
    [System.NonSerialized] public float showUntil;
    public bool InShow => Time.time < showUntil;



    void Start()
    {
        characterController = GetComponent<CharacterController>();
        // Ensure player is thin enough to pass through doors easily!
        if (characterController != null) characterController.radius = 0.3f;
        if (GetComponent<WallGuard>() == null) gameObject.AddComponent<WallGuard>();

        playerCamera = GetComponentInChildren<Camera>();
        playerStats = GetComponent<PlayerStats>();

        // GUARANTEED FIX: Agar 'remy' ya uske parts ghalti se disable ho gaye hain to unhe automatically on karo
        Transform remyTransform = transform.Find("remy");
        if (remyTransform != null)
        {
            remyTransform.gameObject.SetActive(true);
            SkinnedMeshRenderer[] meshes = remyTransform.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (SkinnedMeshRenderer smr in meshes)
            {
                smr.gameObject.SetActive(true);
                smr.enabled = true;
            }
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        currentSpeed = walkSpeed;
        if (playerCamera != null)
        {
            // FORCE CAMERA FIXES OVERRIDING INSPECTOR
            Vector3 camPos = playerCamera.transform.localPosition;
            camPos.z = 0.35f; // Aagay push karo taake chhaati bilkul cross ho jaye
            camPos.y = EyeHeight; // the eyes were 1.98 m above the floor (doors are 2.1 m): the clown looked small and the rooms like a doll's house
            playerCamera.transform.localPosition = camPos;
            playerCamera.nearClipPlane = 0.01f; // Clipping theek karo
            playerCamera.farClipPlane = Mathf.Min(playerCamera.farClipPlane, GraphicsQuality.Active == GraphicsQuality.Level.Low ? 48f : 65f); // the black fog hides everything after ~45 m - do not draw it

            // Camera ki Editor wali height ko hi standing height bana dein
            standingCameraPosition.y = camPos.y;
            defaultYPos = camPos.y;
        }

        // he must stand up again exactly as tall as he was (the controller is 1.8 m, this value said 2.0: he grew 10 cm after crouching)
        if (characterController != null) standingHeight = characterController.height;

        // he can look down at himself: arms, legs and shoes are there (it was 50 degrees, his body was never seen)
        lowerLookLimit = 78f;

        // AUTO-FIX: Automatically add AudioSource for footsteps if not assigned
        if (footstepAudioSource == null)
        {
            footstepAudioSource = gameObject.AddComponent<AudioSource>();
            footstepAudioSource.spatialBlend = 0f; // 2D sound for first person
        }

        if (playWakeUpCinematic)
        {
            if (fadeImage != null) fadeImage.raycastTarget = false; // GUARANTEED FIX: Fade UI ko click block karne se roko
            StartCoroutine(WakeUpSequence());
        }

        mutterTimer = Time.time + Random.Range(minMutterDelay, maxMutterDelay);
    }

    private float hideTime;

    // a hurt leg / cramped muscles: slower for a moment (traps)
    // fear gives strength: a little faster, no stamina used
    private float adrenalineUntil;
    public void Adrenaline(float seconds)
    {
        adrenalineUntil = Mathf.Max(adrenalineUntil, Time.time + seconds);
        slowUntil = 0f;
        if (playerStats != null) playerStats.LoadStats(playerStats.GetHealth(), playerStats.MaxStamina);
    }

    // the eyes are drawn to something terrible (the mouse still works, it only pulls)
    private System.Func<Vector3> lookTarget;
    private float lookUntil, lookPull;
    public void LookAt(System.Func<Vector3> point, float seconds, float pull)
    {
        lookTarget = point; lookUntil = Time.time + seconds; lookPull = pull;
    }

    private float slowMultiplier = 1f, slowUntil;
    public void SlowFor(float multiplier, float seconds)
    {
        slowMultiplier = Mathf.Clamp(multiplier, 0.2f, 1f);
        slowUntil = Time.time + seconds;
    }

    /// <summary>Where the player is hiding and the point in front of it (used by the clown when he inspects hiding spots).</summary>
    public Vector3 HideExitPoint => currentExitPos != null ? currentExitPos.position : transform.position;

    void Update()
    {
        if (isDead)
        {
            if (backBody) ShowBackBody(true);
            HandleDeathSway();
            return;
        }

        if (isWakingUp || isCinematicPlaying) { if (backBody) ShowBackBody(true); back = 0f; UpdateBodyAnimations(); return; } // Paralyze player during cinematic

        if (isHidden)
        {
            if (!HideBusy && Time.time > hideTime + 0.6f && Pad.Down(KeyCode.E))
            {
                ExitHiding();
            }
            if (!hideMoving) HandleHidingLook(); // looks around a little, through the gap - never out of the hiding spot
            return;
        }

        HandleMovementInput();
        HandleMouseLook();
        HandleCrouch();
        ApplyMovement();
        HandleHeadBob();
        HandleFootsteps();
        HandleMuttering();
        UpdateBodyAnimations();
    }

    // ------------------------------------------------------------------ HIDING
    // HIDING FIX: the player used to be teleported in standing up (head out of the locker, body clipping through it)
    // and could turn round freely. Now he slides in, crouches down low, faces out through the gap, his own body is hidden
    // and he can only look around a little. The clown cannot see a hidden player (EnemyAI checks isHidden).
    [Header("Hiding")]
    [Tooltip("Camera height while hidden. -1 = the normal crouch height (he sits down in the hiding spot)")]
    [SerializeField] private float hideCameraHeight = -1f;
    private float HideCamY => spot != null && spot.kind != HidingSpot.Kind.Nook ? spot.eyeHeight - PivotHeight : hideCameraHeight >= 0f ? hideCameraHeight : crouchingCameraPosition.y;
    private const float PivotHeight = 0.98f;                   // of his transform over the floor
    private HidingSpot spot;
    /// <summary>The place he hides in (null = he does not).</summary>
    public HidingSpot HidingIn => isHidden ? spot : null;
    /// <summary>He is on his way in or out, or the clown has him: the key does nothing now.</summary>
    public bool HideBusy => isHidden && (hideMoving || Time.time < stareUntil);
    private System.Func<Vector3> stareAt; private float stareUntil;

    /// <summary>He cannot look away (the clown has found him).</summary>
    public void HideStare(System.Func<Vector3> point, float seconds) { stareAt = point; stareUntil = Time.time + seconds; }

    public void EnterHiding(HidingSpot place)
    {
        if (isHidden || place == null) return;
        if (backBody) ShowBackBody(true);
        back = 0f;
        spot = place;
        EnterHiding(place.HidePoint, place.ExitPoint);
    }
    [SerializeField] private float hideLookYaw = 55f;          // how far he can turn his head left / right while hidden
    private bool hideMoving;
    private float hideYawCenter, hideYaw;
    private Vector3 hideSavedCamPos;
    private Coroutine hideRoutine;
    private readonly System.Collections.Generic.List<Renderer> hiddenBody = new System.Collections.Generic.List<Renderer>();

    public void EnterHiding(Transform hidePos, Transform exitPos)
    {
        if (isHidden) return;
        isHidden = true;
        hideTime = Time.time;
        currentExitPos = exitPos;
        characterController.enabled = false;
        if (crouchRoutine != null) { StopCoroutine(crouchRoutine); crouchRoutine = null; }

        // face OUT of the hiding spot (towards where he came in)
        Vector3 outDir = exitPos != null ? exitPos.position - hidePos.position : -transform.forward;
        outDir.y = 0f;
        if (outDir.sqrMagnitude < 0.0001f) outDir = transform.forward;
        hideYawCenter = Quaternion.LookRotation(outDir.normalized).eulerAngles.y;
        hideYaw = 0f;

        // his own body would poke through the locker walls
        hiddenBody.Clear();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            if (r.enabled && (playerCamera == null || !r.transform.IsChildOf(playerCamera.transform))) { r.enabled = false; hiddenBody.Add(r); }

        if (playerCamera != null) hideSavedCamPos = playerCamera.transform.localPosition;
        if (hideRoutine != null) StopCoroutine(hideRoutine);
        stareAt = null;
        hideRoutine = StartCoroutine(spot != null && spot.kind != HidingSpot.Kind.Nook ? HideInRoutine(hidePos.position, Quaternion.Euler(0f, hideYawCenter, 0f))
                                                                                      : HideMoveRoutine(hidePos.position, Quaternion.Euler(0f, hideYawCenter, 0f), HideCamY, 0.45f, false));
        InteractionRaycast.Notify(playerStats, "Hidden. Stay quiet...  (E to come out)", 2.5f);
    }

    /// <summary>One piece of the way in or out: the body, the head and where he looks, all in one soft move.</summary>
    private System.Collections.IEnumerator Glide(Vector3 pos, Quaternion rot, float camY, float pitch, float time, bool eyeInside)
    {
        // standing, his eyes are a hand before his body; in a narrow place he turns only his head, so they must be on the axis
        Vector3 e = eyeInside ? new Vector3(0f, camY, 0f) : new Vector3(hideSavedCamPos.x, camY, hideSavedCamPos.z);
        Vector3 p0 = transform.position; Quaternion r0 = transform.rotation;
        Vector3 c0 = playerCamera.transform.localPosition; float pitch0 = rotationX;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / time);
            transform.SetPositionAndRotation(Vector3.Lerp(p0, pos, k), Quaternion.Slerp(r0, rot, k));
            playerCamera.transform.localPosition = Vector3.Lerp(c0, e, k) - Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.03f);
            rotationX = Mathf.Lerp(pitch0, pitch, k);
            playerCamera.transform.localRotation = Quaternion.Euler(rotationX, 0f, Mathf.Sin(k * Mathf.PI) * -2.5f);
            yield return null;
        }
        transform.SetPositionAndRotation(pos, rot);
        playerCamera.transform.localPosition = e;
        rotationX = pitch; playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private HeadlampController lamp;
    private void CoverLamp(bool on) { if (lamp == null) lamp = GetComponentInChildren<HeadlampController>(true); if (lamp != null) lamp.Covered = on; }

    // the way into a locker / under a bed. Out is the same way back.
    private System.Collections.IEnumerator HideInRoutine(Vector3 hide, Quaternion outRot)
    {
        hideMoving = true;
        Vector3 front = currentExitPos.position;
        Quaternion inRot = outRot * Quaternion.Euler(0f, 180f, 0f);
        HidingSpot s = spot;
        if (s.kind == HidingSpot.Kind.Locker)
        {
            s.MoveDoor(1f, 0.45f);
            yield return Glide(front, inRot, standingCameraPosition.y, 4f, 0.42f, false);
            CoverLamp(true);
            yield return Glide(hide, outRot, HideCamY, 2f, 0.62f, true);
            s.MoveDoor(0f, 0.42f);
            yield return new WaitForSeconds(0.44f);
        }
        else
        {
            PlayerFeel.Sound(ClothSound, 0.5f);
            yield return Glide(front, inRot, HideCamY + 0.10f, 6f, 0.46f, true);
            CoverLamp(true);
            yield return Glide(hide, inRot * Quaternion.Euler(0f, 60f, 0f), HideCamY, 0f, 0.46f, true);
            yield return Glide(hide, outRot, HideCamY, 0f, 0.42f, true);
        }
        s.Inside(true);
        hideRoutine = null;
        hideMoving = false;
        hideTime = Time.time - 0.4f;
    }

    private System.Collections.IEnumerator HideOutRoutine(Vector3 front, float camY, Vector3? thrownTo)
    {
        hideMoving = true;
        HidingSpot s = spot;
        Quaternion outRot = Quaternion.Euler(0f, hideYawCenter, 0f);
        if (thrownTo.HasValue)
        {
            CoverLamp(false);
            yield return Glide(front, transform.rotation, HideCamY + 0.05f, rotationX, 0.16f, true);
            // he stumbles away from him, his back to the clown: run!
            Vector3 on = thrownTo.Value - front; on.y = 0f;
            yield return Glide(thrownTo.Value, on.sqrMagnitude > 0.04f ? Quaternion.LookRotation(on) : transform.rotation, camY, 4f, 0.55f, false);
            front = thrownTo.Value;
        }
        else if (s.kind == HidingSpot.Kind.Locker)
        {
            s.Inside(false);
            s.MoveDoor(1f, 0.34f);
            yield return new WaitForSeconds(0.2f);
            CoverLamp(false);
            yield return Glide(front, outRot, camY, 2f, 0.5f, false);
        }
        else
        {
            s.Inside(false);
            PlayerFeel.Sound(ClothSound, 0.4f);
            yield return Glide(front, outRot, HideCamY + 0.12f, 0f, 0.45f, true);
            CoverLamp(false);
            yield return Glide(front, outRot, camY, 0f, 0.45f, false);
        }
        s.Leave();
        hideRoutine = null;
        FinishExitHiding(front, camY);
    }

    private AudioClip clothSound;
    private AudioClip ClothSound { get { if (clothSound == null) clothSound = Resources.Load<AudioClip>("Life/TLC_Life_Cloth_01"); return clothSound; } }

    /// <summary>The clown pulls him out and throws him behind himself.</summary>
    public void ThrowOutOfHiding(Vector3 to) { ExitHiding(to); }

    public void ExitHiding() { ExitHiding(null); }

    private void ExitHiding(Vector3? thrownTo)
    {
        if (!isHidden) return;
        if (hideRoutine != null) { StopCoroutine(hideRoutine); hideRoutine = null; }
        Vector3 target = currentExitPos != null ? currentExitPos.position : transform.position;
        currentExitPos = null;
        float camY = isCrouching ? crouchingCameraPosition.y : standingCameraPosition.y;
        if (spot != null && spot.kind != HidingSpot.Kind.Nook && gameObject.activeInHierarchy) { hideRoutine = StartCoroutine(HideOutRoutine(target, camY, thrownTo)); return; }
        if (thrownTo.HasValue) target = thrownTo.Value;
        if (gameObject.activeInHierarchy) hideRoutine = StartCoroutine(HideMoveRoutine(target, transform.rotation, camY, 0.35f, true));
        else FinishExitHiding(target, camY);
    }

    private System.Collections.IEnumerator HideMoveRoutine(Vector3 pos, Quaternion rot, float camY, float time, bool exiting)
    {
        hideMoving = true;
        Vector3 p0 = transform.position; Quaternion r0 = transform.rotation;
        Vector3 c0 = playerCamera != null ? playerCamera.transform.localPosition : Vector3.zero;
        float pitch0 = rotationX;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / time);
            transform.SetPositionAndRotation(Vector3.Lerp(p0, pos, k), Quaternion.Slerp(r0, rot, k));
            if (playerCamera != null)
            {
                Vector3 c = c0; c.y = Mathf.Lerp(c0.y, camY, k);
                playerCamera.transform.localPosition = c;
                rotationX = Mathf.Lerp(pitch0, exiting ? pitch0 : 5f, k);
                playerCamera.transform.localRotation = Quaternion.Euler(rotationX, 0f, 0f);
            }
            yield return null;
        }
        hideRoutine = null;
        hideMoving = false;
        if (exiting) FinishExitHiding(pos, camY);
        else
        {
            transform.SetPositionAndRotation(pos, rot);
            if (playerCamera != null) { Vector3 c = playerCamera.transform.localPosition; c.y = camY; playerCamera.transform.localPosition = c; }
        }
    }

    private void FinishExitHiding(Vector3 pos, float camY)
    {
        transform.position = pos;
        if (playerCamera != null) { Vector3 c = playerCamera.transform.localPosition; c.y = camY; playerCamera.transform.localPosition = c; }
        defaultYPos = camY;
        foreach (Renderer r in hiddenBody) if (r != null) r.enabled = true;
        hiddenBody.Clear();
        characterController.enabled = true;
        isHidden = false;
        hideMoving = false;
        spot = null;
    }

    private void HandleHidingLook()
    {
        if (playerCamera == null) return;
        float sens = mouseSensitivity * GameSettings.MouseSensitivity;
        bool own = spot != null && spot.kind != HidingSpot.Kind.Nook;
        float yawMax = own ? spot.lookYaw : hideLookYaw;
        hideYaw = Mathf.Clamp(hideYaw + Pad.Axis("Mouse X") * sens, -yawMax, yawMax);
        rotationX = Mathf.Clamp(rotationX - Pad.Axis("Mouse Y") * sens, own ? -spot.lookUp : -35f, own ? spot.lookDown : 35f);
        if (stareAt != null && Time.time < stareUntil)
        {
            Vector3 d = stareAt() - playerCamera.transform.position;
            float f = 1f - Mathf.Exp(-14f * Time.deltaTime);
            hideYaw = Mathf.Lerp(hideYaw, Mathf.DeltaAngle(hideYawCenter, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg), f);
            rotationX = Mathf.Lerp(rotationX, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, f);
        }
        transform.rotation = Quaternion.Euler(0f, hideYawCenter + hideYaw, 0f);
        playerCamera.transform.localRotation = Quaternion.Euler(rotationX, 0f, 0f);
        // calm, slow breathing sway while hiding
        Vector3 c = playerCamera.transform.localPosition;
        c.y = HideCamY + Mathf.Sin(Time.time * 1.4f) * 0.006f;
        playerCamera.transform.localPosition = c;
    }

    private void HandleMovementInput()
    {
        float moveDirectionY = moveDirection.y;
        currentInput = new Vector2(Pad.Axis("Vertical"), Pad.Axis("Horizontal"));

        // Bina stamina ke sprint nahi (warna footsteps/headbob/DDA sab "sprint" samajhte the jab ke player chal raha tha)
        isSprinting = Pad.Held(KeyCode.LeftShift) && !isCrouching && currentInput.x > 0 && (playerStats == null || playerStats.HasStamina());

        if (isCrouching)
        {
            currentSpeed = crouchSpeed;
        }
        else if (isSprinting)
        {
            currentSpeed = sprintSpeed;
            if (Time.time >= adrenalineUntil) playerStats.UseStamina(Time.deltaTime);
        }
        else
        {
            currentSpeed = walkSpeed;
        }

        if (Time.time < slowUntil) currentSpeed *= slowMultiplier;
        else if (Time.time < adrenalineUntil) currentSpeed *= 1.1f;

        Vector3 moveForward = transform.TransformDirection(Vector3.forward) * currentInput.x;
        Vector3 moveRight = transform.TransformDirection(Vector3.right) * currentInput.y;

        moveDirection = (moveForward + moveRight).normalized * (currentSpeed * Pad.Pace(currentInput));
        moveDirection.y = moveDirectionY;
    }

    private void HandleMouseLook()
    {
        if (playerCamera == null) return;

        // BUG FIX: the Mouse Sensitivity slider in SETTINGS was never applied
        float sens = mouseSensitivity * GameSettings.MouseSensitivity;
        transform.Rotate(Vector3.up * Pad.Axis("Mouse X") * sens);

        rotationX -= Pad.Axis("Mouse Y") * sens;
        if (lookTarget != null && Time.time < lookUntil)
        {
            Vector3 d = lookTarget() - playerCamera.transform.position;
            float k = 1f - Mathf.Exp(-lookPull * Time.deltaTime);
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            transform.Rotate(Vector3.up * Mathf.DeltaAngle(transform.eulerAngles.y, yaw) * k);
            rotationX = Mathf.Lerp(rotationX, pitch, k);
        }
        // crouched or pressed against a wall his eyes are right over his own shoulders: there he cannot look down so far
        float low = Mathf.Min(Mathf.Lerp(lowerLookLimit, 50f, Mathf.InverseLerp(standingCameraPosition.y, crouchingCameraPosition.y, playerCamera.transform.localPosition.y)),
                              Mathf.Lerp(50f, lowerLookLimit, Mathf.InverseLerp(0.16f, HeadForward - 0.03f, playerCamera.transform.localPosition.z)));
        rotationX = Mathf.Clamp(rotationX, upperLookLimit, rotationX > low ? Mathf.MoveTowards(rotationX, low, 240f * Time.deltaTime) : low);

        playerCamera.transform.localRotation = Quaternion.Euler(rotationX, 0, 0);
        LookBack();
    }

    // ------------------------------------------------------------------ over the shoulder (hold Q): he runs on and sees what is behind him
    private float back;
    private bool backBody;
    private readonly System.Collections.Generic.List<Renderer> backHidden = new System.Collections.Generic.List<Renderer>();
    /// <summary>0..1, how far he has turned his head round.</summary>
    public float LookingBack => back;

    private void LookBack()
    {
        bool want = Pad.Held(KeyCode.Q) && !isCrouching && (lookTarget == null || Time.time >= lookUntil);
        back = Mathf.MoveTowards(back, want ? 1f : 0f, Time.deltaTime / (want ? 0.24f : 0.20f));
        // his own head and shoulders are in the way as soon as he looks through them
        bool hide = back > 0.30f;
        if (hide != backBody) ShowBackBody(!hide);
        if (back <= 0f) return;
        float k = back * back * (3f - 2f * back);
        playerCamera.transform.localRotation = Quaternion.Euler(Mathf.Lerp(rotationX, 6f, k), 164f * k, -7f * Mathf.Sin(k * Mathf.PI) - 2f * k);
    }

    private void ShowBackBody(bool show)
    {
        backBody = !show;
        if (show) { foreach (Renderer r in backHidden) if (r != null) r.enabled = true; backHidden.Clear(); return; }
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            if (r.enabled && !r.transform.IsChildOf(playerCamera.transform)) { r.enabled = false; backHidden.Add(r); }
    }

    private void HandleCrouch()
    {
        if (Pad.Down(KeyCode.LeftControl))
        {
            // Neechi chhat ke neeche khare nahi ho sakte (warna player chhat mein phans jata tha)
            if (isCrouching && !CanStandUp()) return;

            isCrouching = !isCrouching;
            // Purana crouch coroutine rok do taake jaldi jaldi Ctrl dabane par do coroutines aapas mein na larein
            if (crouchRoutine != null) StopCoroutine(crouchRoutine);
            crouchRoutine = StartCoroutine(CrouchStandRoutine());
        }
    }

    private Coroutine crouchRoutine;

    private bool CanStandUp()
    {
        if (characterController == null) return true;
        float radius = characterController.radius * 0.9f;
        Vector3 origin = transform.position + characterController.center;
        float distance = standingHeight * 0.5f - radius + 0.05f;

        foreach (RaycastHit hit in Physics.SphereCastAll(origin, radius, Vector3.up, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(transform)) return false; // something solid above the head
        }
        return true;
    }

    private System.Collections.IEnumerator CrouchStandRoutine()
    {
        float targetHeight = isCrouching ? crouchingHeight : standingHeight;
        float targetCamY = isCrouching ? crouchingCameraPosition.y : standingCameraPosition.y;
        float currentHeight = characterController.height;
        Vector3 currentCamPos = playerCamera.transform.localPosition;

        // CAMERA KI X aur Z position wohi rakho jo editor mein set ki thi (Sirf Y change karo)
        Vector3 targetCamPos = new Vector3(currentCamPos.x, targetCamY, currentCamPos.z);

        float elapsedTime = 0f;

        while (elapsedTime < timeToCrouch)
        {
            characterController.height = Mathf.Lerp(currentHeight, targetHeight, elapsedTime / timeToCrouch);
            playerCamera.transform.localPosition = Vector3.Lerp(currentCamPos, targetCamPos, elapsedTime / timeToCrouch);
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        characterController.height = targetHeight;
        playerCamera.transform.localPosition = targetCamPos;

        // Update defaultYPos for headbob base calculation
        defaultYPos = targetCamY;
        crouchRoutine = null;
    }

    private void ApplyMovement()
    {
        if (characterController == null || !characterController.enabled) return;

        if (!characterController.isGrounded)
        {
            moveDirection.y += gravity * Time.deltaTime;
        }
        else
        {
            if (moveDirection.y < 0)
                moveDirection.y = -2.0f;

            if (!isCrouching && Pad.Down(KeyCode.Space))
            {
                moveDirection.y = Mathf.Sqrt(jumpHeight * -2.0f * gravity);
            }
        }

        // BUG FIX: on a slow computer one frame of running is more than one stair - he got stuck on the stairs. Long frames are walked in short pieces.
        Vector3 before = transform.position;
        float way = new Vector2(moveDirection.x, moveDirection.z).magnitude * Time.deltaTime;
        int parts = Mathf.Clamp(Mathf.CeilToInt(way / 0.2f), 1, 6);
        for (int i = 0; i < parts; i++)
        {
            characterController.stepOffset = StepFor(characterController, moveDirection);
            characterController.Move(moveDirection * (Time.deltaTime / parts));
        }
        walked = Time.deltaTime > 0f ? (transform.position - before) / Time.deltaTime : Vector3.zero;
        walkedAt = Time.frameCount;
    }

    /// <summary>Where the keys want him to go (m/s).</summary>
    public Vector3 Wish => moveDirection;
    private Vector3 walked; private int walkedAt = -9;
    /// <summary>His real speed over the last frame (the CharacterController only knows its last piece of way).</summary>
    public Vector3 Velocity => Time.frameCount - walkedAt <= 1 ? walked : Vector3.zero;

    /// <summary>After a scene: the nearest place behind him (along "away") where nothing touches him; "safe" is where he stood before the scene.</summary>
    public static Vector3 RoomBehind(CharacterController cc, Vector3 at, Vector3 away, Vector3 safe)
    {
        away.y = 0f; away.Normalize();
        for (float d = 0f; d <= 0.9f; d += 0.05f) if (HasRoom(cc, at + away * d)) return at + away * d;
        return safe;
    }

    public static bool HasRoom(CharacterController cc, Vector3 pivot)
    {
        if (cc == null) return true;
        Vector3 c = pivot + cc.center; float r = cc.radius + 0.04f, half = cc.height * 0.5f;
        foreach (Collider k in Physics.OverlapCapsule(c + Vector3.up * (r + 0.1f - half), c + Vector3.up * (half - r), r, ~0, QueryTriggerInteraction.Ignore))
            if (k != cc && !k.transform.IsChildOf(cc.transform)) return false;
        return true;
    }

    private const float StairStep = 0.3f;
    private static readonly RaycastHit[] stepHits = new RaycastHit[12];
    /// <summary>
    /// BUG FIX: he walked up stretchers, chairs and tables in small steps (frame, wheel, mattress...). Stairs, kerbs and rubble are
    /// stepped on as before; anything that is furniture and taller than one step is a wall for his feet.
    /// </summary>
    public static float StepFor(CharacterController cc, Vector3 move)
    {
        move.y = 0f;
        if (cc == null || move.sqrMagnitude < 0.01f) return StairStep;
        Vector3 c = cc.transform.TransformPoint(cc.center);
        float feet = c.y - cc.height * 0.5f - cc.skinWidth;
        Vector3 from = new Vector3(c.x, feet + 0.22f, c.z);
        int n = Physics.SphereCastNonAlloc(from, 0.16f, move.normalized, stepHits, cc.radius + 0.35f, ~0, QueryTriggerInteraction.Ignore);
        float low = 99f;
        for (int i = 0; i < n; i++)
        {
            if (stepHits[i].collider == cc || stepHits[i].collider.transform.IsChildOf(cc.transform)) continue;
            if (Tall(stepHits[i].collider, cc, feet)) return 0.02f;
            low = Mathf.Min(low, stepHits[i].distance);
        }
        if (low > 90f) return StairStep;
        // straight up from the foot to the knee: a wall (its wooden panel has a ledge he got onto). The next stairs stand further back.
        from.y = feet + 0.62f;
        n = Physics.SphereCastNonAlloc(from, 0.16f, move.normalized, stepHits, Mathf.Min(low + 0.16f, cc.radius + 0.35f), ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (stepHits[i].collider != cc && !stepHits[i].collider.transform.IsChildOf(cc.transform)) return 0.02f;
        return StairStep;
    }

    private static bool Tall(Collider k, CharacterController cc, float feet)
    {
        if (k == null || k == cc || k.transform.IsChildOf(cc.transform)) return false;
        Bounds b = k.bounds;
        if (b.max.y < feet + StairStep + 0.03f) return false;                       // low enough to step on
        if (Mathf.Max(b.size.x, b.size.z) > 4.5f) return false;                     // the house itself: floors, walls, stairs
        return k.name.IndexOf("stair", System.StringComparison.OrdinalIgnoreCase) < 0;
    }

    private const float HeadForward = 0.35f;        // how far the eyes are in front of the neck
    /// <summary>The eyes must never go into a wall he is pressed against (low frame rate, tight corners): the head is held back a little.</summary>
    private float HeadRoom()
    {
        Transform t = playerCamera.transform; Vector3 l = t.localPosition;
        Vector3 neck = transform.TransformPoint(new Vector3(l.x * 0.5f, l.y, 0f));
        float want = HeadForward;
        int n = Physics.SphereCastNonAlloc(neck, 0.05f, transform.forward, stepHits, HeadForward + 0.04f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider k = stepHits[i].collider;
            if (k == null || k == characterController || k.transform.IsChildOf(transform) || k.attachedRigidbody != null) continue;
            if (stepHits[i].distance > 0f) want = Mathf.Min(want, Mathf.Max(0.12f, stepHits[i].distance - 0.01f));
        }
        return want;
    }

    // ------------------------------------------------------------------ walking: every step moves the head and is heard
    private float stepPhase, bobWeight;
    private int lastStepClip = -1;
    /// <summary>Metres per step at this speed (fast steps are longer).</summary>
    private static float StepLength(float speed) => 0.45f + 0.2f * speed;

    private void HandleHeadBob()
    {
        if (playerCamera == null) return;
        Vector3 v = Velocity;
        float speed = new Vector2(v.x, v.z).magnitude;
        bool walking = characterController.isGrounded && speed > 0.25f;
        bobWeight = Mathf.MoveTowards(bobWeight, walking ? 1f : 0f, Time.deltaTime * 5f);

        if (walking)
        {
            float before = stepPhase;
            stepPhase += speed / StepLength(speed) * Time.deltaTime;      // 1 = one step
            if (Mathf.Floor(stepPhase) > Mathf.Floor(before)) Footstep(speed);
        }
        else if (bobWeight <= 0f) stepPhase = Mathf.Floor(stepPhase) + 0.55f;   // the first step is heard soon after he starts to walk

        // the head is lowest when a foot lands and swings from one leg to the other
        float amount = (isCrouching ? 0.014f : isSprinting ? 0.042f : 0.021f) * bobWeight * GameSettings.EffectsIntensity;
        float up = -Mathf.Cos(stepPhase * 2f * Mathf.PI) * amount, side = Mathf.Sin(stepPhase * Mathf.PI) * amount * 0.7f;
        Vector3 p = playerCamera.transform.localPosition;
        float k = 1f - Mathf.Exp(-18f * Time.deltaTime), room = HeadRoom();
        playerCamera.transform.localPosition = new Vector3(Mathf.Lerp(p.x, side, k), Mathf.Lerp(p.y, defaultYPos + up, k), room < p.z ? room : Mathf.Lerp(p.z, room, k));
    }

    /// <summary>One foot lands: a different step sound every time, quiet when he crouches, hard when he runs.</summary>
    private void Footstep(float speed)
    {
        if (footstepAudioSource == null || footstepSounds == null || footstepSounds.Length == 0) return;
        int i = Random.Range(0, footstepSounds.Length);
        if (i == lastStepClip) i = (i + 1) % footstepSounds.Length;
        lastStepClip = i;
        if (footstepSounds[i] == null || footstepSounds[i].length > 2f) return;   // the old 9 s recording of many steps
        footstepAudioSource.pitch = Random.Range(0.93f, 1.06f) * (isCrouching ? 0.92f : 1f);
        footstepAudioSource.PlayOneShot(footstepSounds[i], isCrouching ? 0.22f : isSprinting ? 0.95f : 0.5f);
    }

    private void HandleFootsteps()
    {
        // with single step sounds HandleHeadBob plays them; this is only for the old loop
        if (footstepSounds == null || footstepSounds.Length != 1 || footstepSounds[0] == null || footstepSounds[0].length <= 2f) return;
        bool walking = characterController.isGrounded && new Vector2(Velocity.x, Velocity.z).magnitude >= 0.1f;
        if (!walking) { if (footstepAudioSource.isPlaying) footstepAudioSource.Stop(); return; }
        if (footstepAudioSource.clip != footstepSounds[0]) { footstepAudioSource.clip = footstepSounds[0]; footstepAudioSource.loop = true; }
        if (!footstepAudioSource.isPlaying) footstepAudioSource.Play();
        footstepAudioSource.pitch = isSprinting ? 1.8f : (isCrouching ? 0.7f : 1.0f);
    }

    private void HandleMuttering()
    {
        if (mutteringAudioSource == null || mutteringSounds == null || mutteringSounds.Length == 0) return;

        if (Time.time >= mutterTimer)
        {
            AudioClip mutter = mutteringSounds[Random.Range(0, mutteringSounds.Length)];
            mutteringAudioSource.PlayOneShot(mutter);
            mutterTimer = Time.time + Random.Range(minMutterDelay, maxMutterDelay);
        }
    }

    private static readonly int Stride = Animator.StringToHash("Stride");
    private void UpdateBodyAnimations()
    {
        if (bodyAnimator == null) return;

        // (moveDirection also holds the fall of 2 m/s that keeps him on the floor: with it he "walked" all the time)
        bool still = isWakingUp || isCinematicPlaying || isHidden || isDead;
        Vector3 v = Velocity;
        float speed = still ? 0f : new Vector2(v.x, v.z).magnitude;
        bodyAnimator.SetBool("IsMoving", speed > 0.25f);
        bodyAnimator.SetBool("IsSprinting", isSprinting && speed > 0.25f);
        bodyAnimator.SetBool("IsCrouching", isCrouching);
        // the walk follows the steps that are heard: a foot of the body lands exactly when the sound plays (two steps = one round of the clip)
        bodyAnimator.SetFloat(Stride, Mathf.Repeat(stepPhase * 0.5f + 0.73f, 1f));
    }

    public void TriggerInteractAnimation()
    {
        if (bodyAnimator != null)
        {
            bodyAnimator.SetTrigger("InteractTrigger");
        }
    }

    public Animator BodyAnimator => bodyAnimator;
    public bool IsSprinting => isSprinting && currentInput.magnitude > 0;
    public bool IsCrouching => isCrouching;
    public bool IsWakingUp => isWakingUp;
    public float GetCurrentSpeed() => Velocity.magnitude;

    /// <summary>
    /// Failsafe used after a death-respawn scene reload: guarantees the player is never left frozen
    /// by a cinematic flag/controller state.
    /// </summary>
    public void ForceUnlock()
    {
        StopAllCoroutines();
        crouchRoutine = null;
        isWakingUp = false;
        isCinematicPlaying = false;
        if (isHidden && spot != null) { spot.Leave(); if (playerCamera != null) playerCamera.transform.localPosition = new Vector3(hideSavedCamPos.x, playerCamera.transform.localPosition.y, hideSavedCamPos.z); }
        spot = null;
        CoverLamp(false);
        isHidden = false;
        hideMoving = false;
        hideRoutine = null;
        foreach (Renderer r in hiddenBody) if (r != null) r.enabled = true;
        hiddenBody.Clear();
        enabled = true;
        if (characterController == null) characterController = GetComponent<CharacterController>();
        if (characterController != null) characterController.enabled = true;
        if (fadeImage != null)
        {
            Color c = fadeImage.color;
            c.a = 0f;
            fadeImage.color = c;
            fadeImage.raycastTarget = false;
            fadeImage.gameObject.SetActive(false);
        }
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void TriggerWakeUpSequence()
    {
        if (fadeImage != null) fadeImage.raycastTarget = false;
        StartCoroutine(WakeUpSequence());
    }

    /// <summary>After a death: the player comes round on the floor, looks at the ceiling, sits up and gets on his feet (about 5 s).</summary>
    /// <param name="lookAt">When he sits up his eyes fall on this point (null = towards the open side of the room).</param>
    public void TriggerRespawnWakeUp(Vector3? lookAt = null) { StartCoroutine(RespawnWakeUp(lookAt)); }

    private System.Collections.IEnumerator RespawnWakeUp(Vector3? lookAt = null)
    {
        isWakingUp = true;
        PlayerFeel.Eyes = 1f;
        if (fadeImage != null) { fadeImage.raycastTarget = false; fadeImage.gameObject.SetActive(false); }
        // stand exactly on the floor before the scene starts (otherwise he pops up at the end of it)
        if (characterController != null && !characterController.enabled)
            foreach (RaycastHit h in Physics.RaycastAll(transform.position + Vector3.up * 0.5f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.transform.IsChildOf(transform) && h.normal.y > 0.7f && h.point.y < transform.position.y) { Vector3 p = transform.position; p.y = Mathf.Max(h.point.y + 0.98f, p.y); transform.position = p; break; }
        if (lookAt.HasValue)
        {
            Vector3 to = lookAt.Value - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.05f) transform.rotation = Quaternion.LookRotation(to);
        }
        else FaceOpenSpace();
        SetBodyVisible(false);   // the head is on the floor: never look out of his own chest

        Transform cam = playerCamera.transform;
        Vector3 standing = new Vector3(0f, defaultYPos, 0.35f);
        float floor = -0.78f;
        foreach (RaycastHit h in Physics.RaycastAll(transform.position + Vector3.up * 0.3f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.transform.IsChildOf(transform)) { floor = Mathf.Max(transform.InverseTransformPoint(h.point).y + 0.2f, -1.2f); break; }

        // places of the head: lying on his back, turned to the side, sitting, on his feet
        Vector3[] pos = { new Vector3(0f, floor, 0f), new Vector3(0f, floor + 0.02f, 0f), new Vector3(0f, Mathf.Lerp(floor, defaultYPos, 0.45f), 0.12f), new Vector3(0f, Mathf.Lerp(floor, defaultYPos, 0.8f), 0.32f), standing };
        Quaternion[] rot = { Quaternion.Euler(-68f, 0f, 12f), Quaternion.Euler(-18f, -28f, 38f), Quaternion.Euler(24f, -8f, 9f), Quaternion.Euler(30f, 6f, -5f), Quaternion.identity };
        float[] time = { 1.5f, 1.0f, 0.9f, 1.0f };
        // on his feet again he still looks at the thing on the floor, not at the wall above it
        float gaze = 0f;
        if (lookAt.HasValue)
        {
            Vector3 to = lookAt.Value - transform.TransformPoint(standing);
            gaze = Mathf.Clamp(Mathf.Atan2(-to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, 0f, 64f);
            rot[rot.Length - 1] = Quaternion.Euler(gaze, 0f, 0f);
        }
        cam.localPosition = pos[0];
        cam.localRotation = rot[0];

        yield return new WaitForSeconds(0.7f);
        PlayerFeel.Sound(ProcAudio.Gasp, 0.9f);
        if (playerStats != null) playerStats.TriggerHeavyBreathing(6f);
        // two slow blinks before the eyes stay open
        for (float t = 0f; t < 1.7f; t += Time.deltaTime)
        {
            float open = t < 0.5f ? Mathf.Sin(t / 0.5f * Mathf.PI) * 0.45f : Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 1.1f);
            PlayerFeel.Eyes = 1f - open;
            cam.localRotation = rot[0] * Quaternion.Euler(Mathf.Sin(t * 1.6f) * 2f, 0f, Mathf.Sin(t * 1.1f) * 3f);
            yield return null;
        }
        PlayerFeel.Eyes = 0f;
        Quaternion from = cam.localRotation;
        for (int i = 1; i < pos.Length; i++)
        {
            float d = time[i - 1] * 0.95f;
            for (float t = 0f; t < d; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / d);
                float effort = Mathf.Sin(k * Mathf.PI) * (i >= 2 ? 2.2f : 0.8f);
                cam.localPosition = Vector3.Lerp(pos[i - 1], pos[i], k);
                cam.localRotation = Quaternion.Slerp(from, rot[i], k) * Quaternion.Euler(effort, 0f, -effort);
                yield return null;
            }
            from = rot[i];
        }
        cam.localPosition = standing;
        cam.localRotation = Quaternion.Euler(gaze, 0f, 0f);
        rotationX = gaze;
        SetBodyVisible(true);
        isWakingUp = false;
        if (characterController != null) characterController.enabled = true;
    }

    /// <summary>Turns the player away from a wall right in front of him, towards the most open direction.</summary>
    private void FaceOpenSpace()
    {
        Vector3 eye = transform.position + Vector3.up * 0.5f;
        float Reach(Vector3 d)
        {
            float best = 12f;
            foreach (RaycastHit h in Physics.SphereCastAll(eye, 0.2f, d, 12f, ~0, QueryTriggerInteraction.Ignore))
                if (h.distance > 0f && !h.transform.IsChildOf(transform)) best = Mathf.Min(best, h.distance);
            return best;
        }
        // the door of the room is what he wants to see first
        DoorController way = null; float near = 6.5f;
        foreach (DoorController d in FindObjectsByType<DoorController>(FindObjectsSortMode.None))
        {
            Collider c = d.IsRoomDoor ? d.GetComponent<Collider>() : null;
            if (c == null) continue;
            Vector3 at = c.bounds.center - eye;
            float l = new Vector2(at.x, at.z).magnitude;
            if (Mathf.Abs(at.y) > 1.6f || l > near || l < 1f) continue;
            bool clear = true;
            foreach (RaycastHit h in Physics.RaycastAll(eye, at.normalized, Mathf.Max(0.1f, at.magnitude - 0.5f), ~0, QueryTriggerInteraction.Ignore))
                if (!h.transform.IsChildOf(transform) && h.collider.bounds.size.y > 1.4f) { clear = false; break; }
            if (clear) { near = l; way = d; }
        }
        if (way != null)
        {
            Vector3 at = way.GetComponent<Collider>().bounds.center - transform.position; at.y = 0f;
            transform.rotation = Quaternion.LookRotation(at);
            return;
        }
        if (Reach(transform.forward) > 3f) return;
        Vector3 to = transform.forward; float far = 0f;
        for (int i = 0; i < 16; i++)
        {
            Vector3 d = Quaternion.Euler(0f, i * 22.5f, 0f) * transform.forward;
            float r = Reach(d);
            if (r > far) { far = r; to = d; }
        }
        transform.rotation = Quaternion.LookRotation(to);
    }

    // --- NEW: WAKE UP CINEMATIC ---
    private System.Collections.IEnumerator WakeUpSequence()
    {
        isWakingUp = true;

        // Start heavy breathing immediately upon waking up
        if (playerStats != null)
        {
            playerStats.TriggerHeavyBreathing(7f);
        }

        // 1. Initial State: Lying on the floor, head tilted
        playerCamera.transform.localPosition = new Vector3(0, 0.2f, 0);
        playerCamera.transform.localRotation = Quaternion.Euler(0, 0, 75f);

        if (fadeImage != null)
        {
            fadeImage.gameObject.SetActive(true);
            fadeImage.color = new Color(0, 0, 0, 1f); // Pitch black
        }

        // Wait in darkness for 2 seconds
        yield return new WaitForSeconds(2f);

        // Blink 1: Open slightly
        yield return FadeScreen(1f, 0.4f, 0.5f);
        // Blink 1: Close
        yield return FadeScreen(0.4f, 1f, 0.3f);

        yield return new WaitForSeconds(0.5f);

        // Blink 2: Open fully while starting to get up
        StartCoroutine(FadeScreen(1f, 0f, 2f));

        // Dheeray dheeray khara hona (Stand up animation via code - MORE REALISTIC)

        // Phase 1: Zameen se uth kar ghutnon (knees) par aana aur neechay dekhna
        float duration1 = 2f;
        float elapsed = 0f;
        Vector3 startPos = playerCamera.transform.localPosition;
        Quaternion startRot = playerCamera.transform.localRotation;

        Vector3 midPos = new Vector3(0, defaultYPos * 0.4f, 0.35f); // FIX Z
        Quaternion midRot = Quaternion.Euler(40f, 0, 10f); // Looking down at the floor, slightly tilted

        while (elapsed < duration1)
        {
            float t = elapsed / duration1;
            t = t * t * (3f - 2f * t); // SmoothStep for natural movement
            playerCamera.transform.localPosition = Vector3.Lerp(startPos, midPos, t);
            playerCamera.transform.localRotation = Quaternion.Lerp(startRot, midRot, t);
            elapsed += Time.deltaTime;
            yield return null;
        }

        // Take a deep breath (Pause)
        yield return new WaitForSeconds(1f);

        // Phase 2: Poori tarah khara hona (Stand up fully with a slight wobble/struggle)
        float duration2 = 2.5f;
        elapsed = 0f;
        startPos = playerCamera.transform.localPosition;
        startRot = playerCamera.transform.localRotation;

        Vector3 targetPos = new Vector3(0, defaultYPos, 0.35f); // FIX Z
        Quaternion targetRot = Quaternion.Euler(0, 0, 0); // Straight head

        while (elapsed < duration2)
        {
            float t = elapsed / duration2;
            float smoothT = t * t * (3f - 2f * t); // SmoothStep

            // Camera wobble effect to simulate struggling to stand
            float wobble = Mathf.Sin(t * Mathf.PI * 3f) * (1f - t) * 3f;

            playerCamera.transform.localPosition = Vector3.Lerp(startPos, targetPos, smoothT);
            playerCamera.transform.localRotation = Quaternion.Lerp(startRot, targetRot, smoothT) * Quaternion.Euler(wobble, 0, wobble);

            elapsed += Time.deltaTime;
            yield return null;
        }

        playerCamera.transform.localPosition = targetPos;
        playerCamera.transform.localRotation = targetRot;

        if (fadeImage != null) fadeImage.gameObject.SetActive(false);

        isWakingUp = false; // Player can now move!
        if (characterController != null) characterController.enabled = true; // RE-ENABLE THE CONTROLLER SO THEY CAN WALK!
    }

    private System.Collections.IEnumerator FadeScreen(float startAlpha, float targetAlpha, float duration)
    {
        if (fadeImage == null) yield break;

        float elapsed = 0f;
        Color color = Color.black;      // BUG FIX: the colour of the image in the scene is grey, the "blackout" of the drag scene was a grey wall

        while (elapsed < duration)
        {
            color.a = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
            fadeImage.color = color;
            elapsed += Time.deltaTime;
            yield return null;
        }

        color.a = targetAlpha;
        fadeImage.color = color;
    }

    // --- the player's own body is hidden during the basement jumpscare + drag (you only see the clown) ---
    private readonly System.Collections.Generic.List<Renderer> hiddenBodyRenderers = new System.Collections.Generic.List<Renderer>();
    public void SetBodyVisible(bool visible)
    {
        if (!visible)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
                if (r.enabled && !hiddenBodyRenderers.Contains(r)) { r.enabled = false; hiddenBodyRenderers.Add(r); }
        }
        else
        {
            foreach (Renderer r in hiddenBodyRenderers) if (r != null) r.enabled = true;
            hiddenBodyRenderers.Clear();
        }
    }

    // --- NEW: DRAG TO BASEMENT CINEMATIC ---
    public void TriggerDragToBasementCinematic(Transform spawnPoint, GameObject dragger = null, Transform laneFrom = null, Transform laneTo = null)
    {
        if (spawnPoint == null)
        {
            Debug.LogError("PlayerController: Basement Spawn Point missing! Drag sequence failed.");
            return;
        }
        StartCoroutine(DragToBasementSequence(spawnPoint, dragger, laneFrom, laneTo));
    }

    private System.Collections.IEnumerator DragToBasementSequence(Transform spawnPoint, GameObject dragger, Transform laneFrom, Transform laneTo)
    {
        isWakingUp = true; // Paralyze player Update loop immediately!
        SetBodyVisible(false); // never show the player's own legs/arms while he is being dragged
        if (characterController != null) characterController.enabled = false;
        if (playerStats != null) playerStats.TriggerHeavyBreathing(10f);

        // he takes me down (JokerScenes gives him back to his AI on the ground floor)
        EnemyAI clown = dragger != null ? dragger.GetComponent<EnemyAI>() : null;
        if (clown != null) yield return JokerScenes.DragAway(clown, this, laneFrom, laneTo);
        PlayerFeel.Eyes = 1f;

        // 3. Teleport to Basement
        transform.position = spawnPoint.position;
        transform.rotation = spawnPoint.rotation;

        // SAVE RIGHT NOW: the player is in the basement. If the game is closed at any moment from here on,
        // Resume puts him back in the basement (before, the last autosave was still upstairs).
        // The drop point is at floor level - RespawnManager adds +1 m when it places the player, exactly as for this point.
        if (SaveManager.instance != null) SaveManager.instance.SavePlayerTransform(spawnPoint.position, spawnPoint.rotation);

        // Reset stats!
        if (playerStats != null)
        {
            playerStats.LoadStats(100f, 100f);
        }
        isDead = false;

        // 4. Wake Up Sequence! (the body is shown again once he is in the basement)
        // his eyes fall on the headlamp that lies in the cell (if he has not got it yet)
        HeadlampPickup lampOnFloor = null;
        foreach (HeadlampPickup h in FindObjectsByType<HeadlampPickup>(FindObjectsInactive.Exclude))
            if (Vector3.Distance(h.transform.position, transform.position) < 5f) lampOnFloor = h;
        if (fadeImage != null) fadeImage.gameObject.SetActive(false);     // from here his eyelids do it
        PlayerFeel.Eyes = 1f;
        StartCoroutine(RespawnWakeUp(lampOnFloor != null ? lampOnFloor.transform.position : (Vector3?)null));
    }

    // --- NEW: DEATH CINEMATIC ---
    public void TriggerDeathCinematic()
    {
        if (!isDead)
        {
            isDead = true;
            StartCoroutine(DeathSequence());
        }
    }

    private Quaternion deathCamTargetRot;

    private void HandleDeathSway()
    {
        if (playerCamera == null || DeathScenes.IsPlaying) return;
        // Subtle mouse sway while lying on the floor
        float swayX = Pad.Axis("Mouse X") * 0.2f; // Low sensitivity
        float swayY = Pad.Axis("Mouse Y") * 0.2f;

        // Temporarily apply input
        playerCamera.transform.Rotate(Vector3.up * swayX, Space.World);
        playerCamera.transform.Rotate(Vector3.right * -swayY, Space.Self);

        // Gently pull camera back to the resting position so it doesn't drift away infinitely
        playerCamera.transform.rotation = Quaternion.Slerp(playerCamera.transform.rotation, deathCamTargetRot, Time.deltaTime * 2f);
    }

    private System.Collections.IEnumerator DeathSequence()
    {
        if (characterController != null) characterController.enabled = false;

        // every cause of death has its own scene (see DeathScenes)
        if (playerCamera != null)
            yield return DeathScenes.Play(this, playerCamera,
                playerStats != null ? playerStats.LastDamageKind : DamageKind.Generic,
                playerStats != null ? playerStats.LastDamageSource : null);

        // Save the world rotation for sway return
        if (playerCamera != null) deathCamTargetRot = playerCamera.transform.rotation;
    }
}
