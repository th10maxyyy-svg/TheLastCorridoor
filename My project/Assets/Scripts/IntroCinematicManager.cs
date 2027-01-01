using UnityEngine;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// The opening of a new game: the player comes round in front of a film projector, watches the reels (VideoPlaylist), sees himself
/// on the screen in the last one (TheatreFilm) and passes out. He wakes up on the floor and the game starts.
/// </summary>
public class IntroCinematicManager : MonoBehaviour
{
    [Header("Player References")]
    public PlayerController playerController;
    public PlayerStats playerStats; // ADDED: For breathing
    public Camera playerCamera;
    public GameObject uiCanvas; // Reference to the canvas holding Health/Stamina

    [Header("Cinematic Settings")]
    public Image blinkOverlay; // A black UI image that covers the screen
    public TheatreFilm theatre;
    public float restrictedLookSpeed = 0.5f; // Slower speed
    public float lookSmoothness = 2f; // Sluggish feel
    public float maxLookAngleH = 20f;
    public float maxLookAngleV = 12f;
    [Tooltip("Field of view: at the beginning / when he is caught by the film")]
    public float wideView = 60f, closeView = 42f;

    private bool isCinematicActive = false;
    private float currentRotX = 0f;
    private float currentRotY = 0f;
    private float normalView = 60f, sway;
    private Coroutine blinkRoutine;
    private bool endRequested = false;

    /// <summary>True from the first moment of the level until he wakes up on the floor (the interface stays away that long).</summary>
    public static bool Playing { get; private set; }

    void Awake() { Playing = !IntroState.skipIntro; }
    void OnDestroy() { Playing = false; }

    void Start()
    {
        // If the player died and the scene was reloaded, skip the intro entirely
        if (IntroState.skipIntro)
        {
            if (blinkOverlay != null) SetAlpha(blinkOverlay, 0f);

            if (playerController == null) playerController = FindAnyObjectByType<PlayerController>();
            if (playerController != null)
            {
                playerController.isCinematicPlaying = false;
                playerController.enabled = true;
            }
            if (uiCanvas != null) uiCanvas.SetActive(true);

            Destroy(gameObject);
            return;
        }

        // Try auto-assigning if left empty
        if (playerController == null) playerController = FindAnyObjectByType<PlayerController>();
        if (playerStats == null && playerController != null) playerStats = playerController.GetComponent<PlayerStats>();
        if (playerCamera == null && playerController != null) playerCamera = playerController.GetComponentInChildren<Camera>();
        if (theatre == null) theatre = FindAnyObjectByType<TheatreFilm>();

        SetAlpha(blinkOverlay, 1f);
        blinkRoutine = StartCoroutine(StartCinematicRoutine());
    }

    IEnumerator StartCinematicRoutine()
    {
        // BUG FIX: Wait 1 frame to ensure PlayerController's Start() method runs first!
        // Otherwise playerCamera remains null in PlayerController!
        yield return null;

        // The intro is now running. From here on, ANY reload of this scene in the same session
        // (death respawn, restart, etc.) must skip the intro + projector video.
        // Set a frame later so every Start() of this load has already read the flag.
        IntroState.skipIntro = true;

        isCinematicActive = true;

        // Disable regular player movement and hide UI
        if (playerController != null)
        {
            playerController.isCinematicPlaying = true;
            playerController.enabled = false;
        }
        if (uiCanvas != null) uiCanvas.SetActive(false);

        if (playerCamera != null)
        {
            normalView = playerCamera.fieldOfView;
            playerCamera.fieldOfView = wideView;
            if (theatre != null) theatre.SitDown(playerController, playerCamera);
            playerCamera.transform.rotation = ScreenLook() * Quaternion.Euler(22f, 6f, 14f);      // his head hangs down
        }

        // Video already finished (empty playlist / skipped) before we got here - end right away instead of waiting forever
        if (endRequested) { StartCoroutine(FaintAndWakeUpRoutine()); yield break; }

        // --- HE COMES ROUND: heavy eyelids, only the noise of the projector ---
        PlayerFeel.Eyes = 1f;
        yield return new WaitForSeconds(1.6f);
        SetAlpha(blinkOverlay, 0f);
        yield return Lids(1f, 0.62f, 0.9f);
        yield return Lids(0.62f, 1f, 0.35f);
        yield return new WaitForSeconds(0.45f);
        yield return Lids(1f, 0.38f, 0.8f);
        yield return Lids(0.38f, 1f, 0.22f);
        yield return new WaitForSeconds(0.2f);
        if (playerStats != null) playerStats.TriggerHeavyBreathing(14f);
        PlayerFeel.Sound(ProcAudio.Gasp, 0.7f);
        yield return Lids(1f, 0f, 1.5f);

        // he watches; from time to time his eyes fall shut
        while (isCinematicActive)
        {
            yield return new WaitForSeconds(Random.Range(5f, 8f));
            if (theatre != null && theatre.LookAside > 0f) continue;      // not while he looks into the clown's face
            yield return Lids(0f, 1f, 0.09f);
            yield return Lids(1f, 0f, 0.2f);
        }
    }

    private Quaternion ScreenLook()
    {
        Vector3 to = (theatre != null ? theatre.ScreenCentre : playerCamera.transform.position + playerCamera.transform.forward) - playerCamera.transform.position;
        return Quaternion.LookRotation(to);
    }

    void LateUpdate()
    {
        if (!isCinematicActive || playerCamera == null) return;

        // he can turn his head only a little
        // (in the last reel he may look round: is somebody behind me?)
        float free = theatre != null ? theatre.FreeLook : 0f, wide = Mathf.Lerp(maxLookAngleH, 105f, free), high = Mathf.Lerp(maxLookAngleV, 28f, free);
        currentRotY = Mathf.Clamp(currentRotY + Pad.Axis("Mouse X") * restrictedLookSpeed * (1f + free), -wide, wide);
        currentRotX = Mathf.Clamp(currentRotX - Pad.Axis("Mouse Y") * restrictedLookSpeed, -high, high);

        float aside = theatre != null ? theatre.LookAside : 0f;
        sway += Time.deltaTime;
        Quaternion tired = Quaternion.Euler(Mathf.Sin(sway * 0.7f) * 1.1f, Mathf.Sin(sway * 0.43f) * 0.9f, Mathf.Sin(sway * 0.55f) * 1.4f);
        Quaternion want = ScreenLook() * Quaternion.Euler(currentRotX * (1f - aside), currentRotY * (1f - aside), 0f) * tired;
        if (aside > 0f) want = Quaternion.Slerp(want, Quaternion.LookRotation(theatre.AsidePoint - playerCamera.transform.position), aside);
        playerCamera.transform.rotation = Quaternion.Slerp(playerCamera.transform.rotation, want, 1f - Mathf.Exp(-Mathf.Lerp(lookSmoothness, 9f, aside) * Time.deltaTime));

        // the film draws him in; the face next to him pushes him back
        float view = Mathf.Lerp(Mathf.Lerp(wideView, closeView, Mathf.SmoothStep(0f, 1f, sway / 24f)), 50f, aside);
        // the last reel fills his sight as long as he looks at it
        if (theatre != null && theatre.Pull > 0f) view = Mathf.Lerp(view, 21f, theatre.Pull * (1f - aside) * Mathf.InverseLerp(34f, 12f, Mathf.Abs(currentRotY)));
        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, view, 1f - Mathf.Exp(-3f * Time.deltaTime));
    }

    // Call this from the VideoPlaylist's OnPlaylistFinished event!
    public void EndCinematicAndFaint()
    {
        if (endRequested) return;
        endRequested = true;
        if (isCinematicActive) StartCoroutine(FaintAndWakeUpRoutine());
    }

    IEnumerator FaintAndWakeUpRoutine()
    {
        VideoPlaylist list = FindAnyObjectByType<VideoPlaylist>();
        bool skipped = list != null && list.Skipped;

        // 1. the last reel: himself, from behind (holding SPACE ends it, like the other films)
        if (theatre != null && !skipped)
        {
            yield return theatre.LastReel(() => skipped || (skipped = FilmSkip.Ask()));
        }
        if (blinkRoutine != null) StopCoroutine(blinkRoutine);
        isCinematicActive = false; // Stop the sluggish mouse look

        // 2. the lamp bursts, he falls
        PlayerFeel.Sound(ProcAudio.Zap, 0.45f);
        if (theatre != null) theatre.StartCoroutine(theatre.LampOut());
        if (theatre != null && !skipped) yield return theatre.OnceMore();
        if (playerCamera != null)
        {
            Vector3 p0 = playerCamera.transform.localPosition; Quaternion r0 = playerCamera.transform.localRotation;
            for (float t = 0f; t < 0.75f; t += Time.deltaTime)
            {
                float k = t / 0.75f; k *= k;
                playerCamera.transform.localPosition = Vector3.Lerp(p0, new Vector3(0.1f, -0.7f, 0.2f), k);
                playerCamera.transform.localRotation = Quaternion.Slerp(r0, Quaternion.Euler(12f, 0f, 78f), k);
                PlayerFeel.Eyes = Mathf.Clamp01(k * 1.6f);
                yield return null;
            }
        }
        PlayerFeel.Eyes = 1f;
        SetAlpha(blinkOverlay, 1f);
        PlayerFeel.Sound(ProcAudio.Thud, 0.8f);

        // 3. black. He counts, his steps go away
        yield return new WaitForSeconds(skipped ? 0.8f : 1.5f);
        if (theatre != null)
        {
            if (!skipped) yield return theatre.CountInTheDark(7.2f);
            theatre.Finish();
        }

        // 4. he wakes up on the floor and the game begins
        if (playerCamera != null) { playerCamera.fieldOfView = normalView; playerCamera.transform.localRotation = Quaternion.identity; }
        Playing = false;
        if (uiCanvas != null) uiCanvas.SetActive(true); // Re-enable health/stamina bars
        if (playerController != null)
        {
            playerController.enabled = true; // Make sure script is on
            playerController.isCinematicPlaying = false; // Release the strict lock
            playerController.TriggerRespawnWakeUp(); // the same careful get-up as after a death
        }
        SetAlpha(blinkOverlay, 0f);      // from here his eyelids do it

        // Destroy this manager, its job is done
        Destroy(gameObject);
    }

    private static IEnumerator Lids(float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            PlayerFeel.Eyes = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        PlayerFeel.Eyes = to;
    }

    void SetAlpha(Image img, float alpha)
    {
        if (img != null)
        {
            Color c = img.color;
            c.a = alpha;
            img.color = c;
        }
    }
}
