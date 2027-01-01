using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using TMPro;

/// <summary>
/// THE GRAND ESCAPE - the ending at the main gate.
/// This script starts it (the last key turns in the gate, or the trigger in front of it), locks the player, and after the scene shows
/// THE END, the summary of the run and the credits. The scene itself - his hand on the gate, the throw, the morning light, the bow -
/// is JokerScenes.Gate; the things it needs (door leaves, daylight, smoke) hang on the GateStage object in the level.
/// </summary>
public class EscapeCinematicManager : MonoBehaviour
{
    [Tooltip("Door leaves, daylight, smoke (made by The Last Corridor / Setup Gate Scene)")]
    [SerializeField] private GateStage stage;
    public CanvasGroup fadeCanvasGroup;
    public TextMeshProUGUI endingText;
    public EnemyAI enemyAI;
    [Tooltip("Where he appears (only used to know which way the hall is)")]
    public Transform enemyTeleportPoint;
    [Tooltip("Small line shown under THE END")]
    public string finalMessage = "The Nightmare is over... for now.";

    // (not used any more - the ending is seen through the player's own eyes; kept for the old editor tool FixEscapeCameraTool)
    [HideInInspector] public Camera cinematicCamera;
    [HideInInspector] public Transform cameraStartPoint, cameraEndPoint, enemyDoorPoint, enemyRetreatPoint;

    private bool hasTriggered = false;

    private Vector3 gatePos, inward;
    private Transform player;
    private Camera playerCam;
    private PlayerController playerController;
    private PlayerStats playerStats;
    private CanvasGroup flash;
    private Image flashImage;
    private AudioSource sfx;

    // ------------------------------------------------------------------ setup
    private void Start()
    {
        if (cinematicCamera != null) cinematicCamera.gameObject.SetActive(false);      // an old camera in the level: it must never draw over the player's eyes
        if (endingText != null) endingText.text = "";

        ComputeGeometry();
        ExtendTriggerBackwards();
    }

    private void ComputeGeometry()
    {
        gatePos = transform.position;

        Vector3 inDir = Vector3.zero;
        if (enemyTeleportPoint != null) inDir = enemyTeleportPoint.position - gatePos;
        inDir.y = 0f;
        inward = inDir.sqrMagnitude < 0.01f ? transform.forward : inDir.normalized;
    }

    /// <summary>Add a trigger volume in front of the gate (inside the building) so the cinematic starts a little early.</summary>
    private void ExtendTriggerBackwards()
    {
        const float depth = 3f, width = 3.4f, height = 3f;
        BoxCollider bc = gameObject.AddComponent<BoxCollider>();
        bc.isTrigger = true;

        Vector3 localIn = transform.InverseTransformDirection(inward);
        Vector3 s = transform.lossyScale;
        float sx = Mathf.Approximately(s.x, 0f) ? 1f : Mathf.Abs(s.x);
        float sy = Mathf.Approximately(s.y, 0f) ? 1f : Mathf.Abs(s.y);
        float sz = Mathf.Approximately(s.z, 0f) ? 1f : Mathf.Abs(s.z);

        if (Mathf.Abs(localIn.z) >= Mathf.Abs(localIn.x))
        {
            float dir = Mathf.Sign(localIn.z);
            bc.size = new Vector3(width / sx, height / sy, depth / sz);
            bc.center = new Vector3(0f, 1f / sy, dir * (depth * 0.5f) / sz);
        }
        else
        {
            float dir = Mathf.Sign(localIn.x);
            bc.size = new Vector3(depth / sx, height / sy, width / sz);
            bc.center = new Vector3(dir * (depth * 0.5f) / sx, 1f / sy, 0f);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasTriggered) return;
        if (!MainGateLock.AllowEscape) return;          // the main gate still needs its 5 keys
        if (!(other.CompareTag("Player") || other.GetComponent<PlayerController>() != null)) return;

        PlayerStats ps = other.GetComponent<PlayerStats>();
        if (ps != null && ps.IsDead()) return;

        hasTriggered = true;
        StartCoroutine(PlayCinematicSequence(other.gameObject));
    }

    // ------------------------------------------------------------------ test button (menu: The Last Corridor / Play Escape Cinematic)
    /// <summary>True while the cinematic runs from the editor test button: nothing is saved, the save file is kept,
    /// and Play mode stops after THE END (no summary, no main menu).</summary>
    public static bool TestRun { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTestRun() { TestRun = false; }

    /// <summary>Plays the Grand Escape right now (editor test button).</summary>
    public static void PlayNow()
    {
        EscapeCinematicManager m = FindAnyObjectByType<EscapeCinematicManager>(FindObjectsInactive.Include);
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (m == null || pc == null) { Debug.LogWarning("[TLC] Escape cinematic test: no 'escape triger' or no Player in this scene."); return; }
        if (m.hasTriggered) { Debug.LogWarning("[TLC] The escape cinematic is already playing."); return; }
        TestRun = true;
        m.gameObject.SetActive(true);
        Debug.Log("[TLC] TEST: Grand Escape cinematic (nothing is saved, Play mode stops at the end).");
        m.BeginEscape(pc.gameObject, 0f);
    }

    /// <summary>Started by the MainGateLock when the last key goes in (the player is already standing at the gate).</summary>
    public void BeginEscape(GameObject playerObj, float delay)
    {
        if (hasTriggered || playerObj == null) return;
        hasTriggered = true;
        StartCoroutine(BeginAfter(playerObj, delay));
    }

    private IEnumerator BeginAfter(GameObject playerObj, float delay)
    {
        yield return new WaitForSeconds(delay);
        yield return PlayCinematicSequence(playerObj);
    }

    // ------------------------------------------------------------------ main sequence
    private IEnumerator PlayCinematicSequence(GameObject playerObj)
    {
        Debug.Log("Starting Grand Escape Cinematic!");
        player = playerObj.transform;
        playerController = playerObj.GetComponent<PlayerController>();
        playerStats = playerObj.GetComponent<PlayerStats>();
        playerCam = playerObj.GetComponentInChildren<Camera>();
        if (playerCam == null) playerCam = Camera.main;

        // ---- 1. lock everything down ----
        if (playerController != null)
        {
            playerController.isCinematicPlaying = true;
            playerController.enabled = false;
        }
        if (playerStats != null)
        {
            playerStats.isInvulnerable = true;
            playerStats.muteBreathing = true;   // no player breathing in this ending - only the joker is heard
        }
        if (playerCam != null)
        {
            InteractionRaycast ir = playerCam.GetComponent<InteractionRaycast>();
            if (ir != null) ir.enabled = false;
        }

        HideGameplayHud();
        CreateFx();
        StartCoroutine(DuckWorldAudio(0.8f)); // only the ending's own sounds may be heard

        ProgressionManager pm = FindAnyObjectByType<ProgressionManager>();
        if (pm != null) pm.StartEscapePhase();

        // ---- 2. the scene ----
        yield return FadeFlash(Color.black, 0f, 1f, 0.25f);
        foreach (Renderer r in player.GetComponentsInChildren<Renderer>()) r.enabled = false;
        enemyAI.EnsureActive();
        PlayerFeel.Eyes = 1f;
        flash.alpha = 0f;
        flashImage.color = new Color(1f, 0.97f, 0.9f);
        yield return JokerScenes.Gate(stage, enemyAI, playerController, w => flash.alpha = w);
        enemyAI.enabled = false;
        enemyAI.gameObject.SetActive(false);
        flash.alpha = 1f;
        PlayerFeel.Eyes = 0f;
        yield return new WaitForSeconds(0.5f);

        // ---- 3. black + THE END ----
        // ENDINGS (FR_54 - FR_56): decide which ending this run earned from the player's choices, BEFORE the save is wiped
        GameProgress.RunSummary runSummary = null;
        if (TestRun) finalMessage = "TEST RUN - nothing was saved";
        else
        {
            ObjectiveTracker.MarkEscaped();
            runSummary = GameProgress.FinishRun(true);
            finalMessage = runSummary.tagline;
        }

        float startVolume = AudioListener.volume;
        if (fadeCanvasGroup != null)
        {
            fadeCanvasGroup.gameObject.SetActive(true);
            fadeCanvasGroup.alpha = 1f;
        }
        yield return FadeFlash(new Color(1f, 0.97f, 0.9f), 1f, 0f, 1.0f);   // white -> black, quickly

        // the end card: the same letters as in the film at the beginning - first the two words, then what became of him
        for (float t = 0f; t < 3.4f; t += Time.unscaledDeltaTime)
        {
            EndCard(Mathf.Clamp01(t / 1.8f), Mathf.Clamp01((t - 1.7f) / 1.5f));
            AudioListener.volume = Mathf.Lerp(startVolume, 0.25f, t / 2f);
            yield return null;
        }
        EndCard(1f, 1f);
        yield return new WaitForSecondsRealtime(3.2f);

        // ---- 4. the words go out... and in the dark he has finished counting (he began in the film room, at the start of the game)
        AudioClip ten = enemyAI != null && enemyAI.Voice != null ? enemyAI.Voice.Named("Joker_End_Ten") : null;
        if (ten != null)
        {
            for (float t = 0f; t < 1.2f; t += Time.unscaledDeltaTime) { EndCard(1f - t / 1.2f, 1f - t / 1.2f); yield return null; }
            EndCard(0f, 0f);
            AudioListener.volume = startVolume;
            yield return new WaitForSecondsRealtime(0.9f);
            sfx.PlayOneShot(ten);
            Subtitles.ForClip(ten);
            yield return new WaitForSecondsRealtime(ten.length + 1.3f);
        }
        else { yield return new WaitForSecondsRealtime(1.8f); EndCard(0f, 0f); }

        if (TestRun)
        {
            // editor test: keep the save, stop here
            AudioListener.volume = startVolume;
            Time.timeScale = 1f;
            TestRun = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            SceneLoader.Load("main menue");   // in a build (presentation mode test): back to the main menu
#endif
            yield break;
        }

        // ---- 5. ending summary: which ending, why, and the run statistics (FR_56) ----
        GameUI.ShowEndingSummary(runSummary);
        while (GameUI.IsSummaryOpen) yield return null;

        bool rolled = false;
        CreditsRoll.Play(() => rolled = true);
        while (!rolled) yield return null;

        // ---- 6. game complete: wipe save, back to main menu ----
        if (SaveManager.instance != null) SaveManager.instance.DeleteSave();
        IntroState.ResetForNewGame();

        AudioListener.volume = startVolume;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneLoader.Load("main menue");
    }

    private void EndCard(float words, float line)
    {
        TLCCanvas ui = TLCCanvas.Ensure();
        if (ui == null || ui.cinematic == null) return;
        bool on = words > 0f || line > 0f;
        TLCCanvas.SetActive(ui.cinematic, on);
        if (!on) return;
        ui.cineBlack.color = ui.cineRed.color = new Color(0f, 0f, 0f, 0f);
        ui.cineBlood.color = new Color(1f, 1f, 1f, 0f);
        ui.lidTop.rectTransform.sizeDelta = ui.lidBottom.rectTransform.sizeDelta = Vector2.zero;
        TLCCanvas.SetText(ui.cineSubtitle, "");
        TLCCanvas.SetText(ui.cineTitle, "THE END");
        TLCCanvas.SetText(ui.cineTitleLine, finalMessage);
        ui.cineTitle.color = new Color(0.93f, 0.89f, 0.82f, words);
        ui.cineTitleLine.color = new Color(0.84f, 0.16f, 0.12f, line);
    }

    private void CreateFx()
    {
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        sfx.playOnAwake = false;

        // full-screen overlay used for blinks, the white-out and the walk into the light
        GameObject go = new GameObject("EscapeFlash");
        Canvas cv = go.AddComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 400;
        flash = go.AddComponent<CanvasGroup>();
        flash.alpha = 0f;
        flash.blocksRaycasts = false;
        flash.interactable = false;

        GameObject img = new GameObject("Overlay");
        img.transform.SetParent(go.transform, false);
        flashImage = img.AddComponent<Image>();
        flashImage.color = Color.black;
        flashImage.raycastTarget = false;
        RectTransform rt = flashImage.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    private IEnumerator FadeFlash(Color color, float from, float to, float duration)
    {
        if (flash == null) yield break;
        if (flashImage != null) flashImage.color = color;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            flash.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        flash.alpha = to;
    }

    /// <summary>Fades out the level's own sounds (ambience, music, loops) so they do not mix with the ending.
    /// Kept: the player's breathing, the enemy's own source and the distance-based heartbeat of AudioManager (it rises as he charges).</summary>
    private IEnumerator DuckWorldAudio(float fade)
    {
        AudioManager am = FindAnyObjectByType<AudioManager>();
        AudioSource keep = am != null ? am.HeartbeatSource : null;

        List<AudioSource> targets = new List<AudioSource>();
        List<float> volumes = new List<float>();
        foreach (AudioSource a in FindObjectsByType<AudioSource>())
        {
            if (a == null || a == keep || !a.isPlaying || a.gameObject == gameObject) continue;
            if (enemyAI != null && a.transform.IsChildOf(enemyAI.transform)) continue;
            if (player != null && a.transform.IsChildOf(player)) continue;
            targets.Add(a);
            volumes.Add(a.volume);
        }

        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Clamp01(t / fade);
            for (int i = 0; i < targets.Count; i++) if (targets[i] != null) targets[i].volume = volumes[i] * k;
            yield return null;
        }
        for (int i = 0; i < targets.Count; i++) if (targets[i] != null) targets[i].volume = 0f;
    }

    private void HideGameplayHud()
    {
        Transform keepA = fadeCanvasGroup != null ? fadeCanvasGroup.transform : null;
        Transform keepB = endingText != null ? endingText.transform : null;

        foreach (Canvas c in FindObjectsByType<Canvas>())
        {
            if (c == null || !c.isRootCanvas) continue;
            if (!(c.name == "Canvas" || c.name.Contains("UI"))) continue;
            if (c.GetComponent<TLCCanvas>() != null) continue;      // it hides its own HUD in cinematics; the subtitles must stay

            bool holdsEnding = (keepA != null && keepA.IsChildOf(c.transform)) || (keepB != null && keepB.IsChildOf(c.transform));
            if (!holdsEnding)
            {
                c.gameObject.SetActive(false);
                continue;
            }

            foreach (Transform child in c.transform)
            {
                bool keep = (keepA != null && keepA.IsChildOf(child)) || (keepB != null && keepB.IsChildOf(child));
                if (!keep) child.gameObject.SetActive(false);
            }
        }

        // The death picture shares the black screen - it must never pop up during the ending
        if (RespawnManager.instance != null && RespawnManager.instance.deathImage != null)
        {
            RespawnManager.instance.deathImage.gameObject.SetActive(false);
        }

        if (fadeCanvasGroup != null)
        {
            fadeCanvasGroup.gameObject.SetActive(true);
            fadeCanvasGroup.alpha = 0f;
            fadeCanvasGroup.blocksRaycasts = false;
        }
        if (endingText != null) endingText.text = "";
    }

    private void OnDisable()
    {
        // never leave the game stuck in slow-mo
        if (Time.timeScale != 1f) Time.timeScale = 1f;
    }
}
