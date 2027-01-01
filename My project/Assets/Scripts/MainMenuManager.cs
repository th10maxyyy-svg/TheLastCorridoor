using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    [Tooltip("Game wale scene ka naam")]
    public string gameSceneName = "neww";

    [Tooltip("Asks before an existing game is thrown away")]
    public GameObject newGameQuestion;

    /// <summary>START GAME: with an old game on the disk the player is asked first.</summary>
    public void StartGame()
    {
        PlayClickSound();
        if (newGameQuestion != null && !newGameQuestion.activeSelf && System.IO.File.Exists(SaveManager.SaveFilePath)) { newGameQuestion.SetActive(true); return; }
        ConfirmNewGame();
    }

    public void ConfirmNewGame()
    {
        if (newGameQuestion != null) newGameQuestion.SetActive(false);
        if (MenuShow.Instance != null) MenuShow.Instance.Answer(MenuShow.Choice.NewGame, BeginNewGame); else BeginNewGame();
    }

    public void CancelNewGame() { PlayClickSound(); if (newGameQuestion != null) newGameQuestion.SetActive(false); }

    private void BeginNewGame()
    {
        IntroState.ResetForNewGame(); // fresh game = intro plays again
#if UNITY_EDITOR
        // a NEW GAME is a real game: the "unlock all doors" testing switch is turned off
        if (UnityEditor.EditorPrefs.GetBool(TestDoorUnlock.PrefKey, false))
        {
            UnityEditor.EditorPrefs.SetBool(TestDoorUnlock.PrefKey, false);
            TestDoorUnlock.SetNow(false);
            Debug.Log("[TEST] 'Unlock All Doors' was on - turned off for the new game.");
        }
#endif

        // Nayi game shuru karte hue purani save delete kar do taake fresh start ho
        // (SaveManager memory mein bhi zinda ho sakta hai, us ka data bhi reset karo)
        if (SaveManager.instance != null)
        {
            SaveManager.instance.DeleteSave();
        }

        // The game scene's SaveManager falls back to the .bak backup when the main save file is missing, so a "new game" that
        // deleted only the main file still came back as the OLD game (it behaved like RESUME). Remove every copy.
        string main = SaveManager.SaveFilePath;
        string[] files = { main, SaveManager.BackupPathFor(main), main + ".tmp" };
        foreach (string f in files)
        {
            try { if (System.IO.File.Exists(f)) System.IO.File.Delete(f); }
            catch (System.Exception e) { Debug.LogWarning("Could not delete old save file " + f + ": " + e.Message); }
        }
        IntroState.skipIntro = false;
        EnemyRestore.RestoreOnNextLoad = false;   // a new game never restores the enemy's old position
        Debug.Log("Old save deleted for New Game.");

        SceneLoader.Load(gameSceneName);
    }

    [Header("UI Screens")]
    public GameObject mainMenuScreen;
    public GameObject settingsScreen;

    [Header("UI Buttons")]
    public UnityEngine.UI.Button resumeButton;

    [Header("Audio Settings")]
    [Tooltip("Is dabbe mein menu wala canvas ya koi bhi game object daalein jis par AudioSource ho")]
    public AudioSource uiAudioSource;
    [Tooltip("Isme click ki sound daalein")]
    public AudioClip clickSound;

    private void PlayClickSound()
    {
        if (uiAudioSource != null && clickSound != null)
        {
            uiAudioSource.PlayOneShot(clickSound);
        }
    }

    void Start()
    {
        // Menu mein cursor hamesha nazar aaye (game se wapas aane par locked reh jata tha)
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;

        // Shuru mein sirf Main Menu nazar aana chahiye
        if (mainMenuScreen != null) mainMenuScreen.SetActive(true);
        if (settingsScreen != null) settingsScreen.SetActive(false);

        if (resumeButton != null)
        {
            resumeButton.interactable = System.IO.File.Exists(SaveManager.SaveFilePath);
        }
        if (newGameQuestion != null) newGameQuestion.SetActive(false);
        UIPolish.Question = newGameQuestion;          // (keyboard and controller walk through its two buttons)
    }

    void Update()
    {
        if (newGameQuestion != null && newGameQuestion.activeSelf && Pad.Down(KeyCode.Escape)) CancelNewGame();
    }

    // Ye function Quit button ke liye hai
    public void QuitGame()
    {
        PlayClickSound();
        if (MenuShow.Instance != null) MenuShow.Instance.Answer(MenuShow.Choice.Quit, Quit); else Quit();
    }

    private void Quit()
    {
        Debug.Log("Quit Game command received!");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;   // Application.Quit() does nothing inside the Unity Editor
#else
        Application.Quit();
#endif
    }

    // Ye function Resume button ke liye hai
    public void ResumeGame()
    {
        if (!System.IO.File.Exists(SaveManager.SaveFilePath))
        {
            StartGame(); // nothing to resume
            return;
        }

        PlayClickSound();
        if (MenuShow.Instance != null) MenuShow.Instance.Answer(MenuShow.Choice.Resume, Resume); else Resume();
    }

    private void Resume()
    {
        Debug.Log("Resume Game command received! Loading last save...");

        // BUG FIX: Resume par intro cinematic / projector video dobara nahi chalna chahiye
        IntroState.skipIntro = true;
        EnemyRestore.RestoreOnNextLoad = true; // FR_40: the enemy comes back where he was at the last checkpoint

        // Make sure the save is (re)read from disk
        if (SaveManager.instance != null)
        {
            SaveManager.instance.LoadGame();
            if (!SaveManager.instance.HasPlayerPosition) IntroState.skipIntro = false;      // he left during the film: it starts again
        }

        SceneLoader.Load(gameSceneName);
    }

    // LOAD GAME / ACHIEVEMENTS / OPTIONS buttons (they open the panels of GameUI)
    public void OpenLoadGame() { PlayClickSound(); GameUI.OpenFromMenu(0); }
    public void OpenAchievements() { PlayClickSound(); GameUI.OpenFromMenu(1); }
    public void OpenOptions() { PlayClickSound(); GameUI.OpenFromMenu(2); }

    public void OpenCredits() { PlayClickSound(); CreditsRoll.Play(null); }

    // Ye function Settings kholne ke liye hai
    public void OpenSettings()
    {
        PlayClickSound();
        if (mainMenuScreen != null) mainMenuScreen.SetActive(false);
        if (settingsScreen != null) settingsScreen.SetActive(true);
    }

    // Ye function wapas Main Menu jane ke liye (Back Button)
    public void CloseSettings()
    {
        PlayClickSound();
        if (settingsScreen != null) settingsScreen.SetActive(false);
        if (mainMenuScreen != null) mainMenuScreen.SetActive(true);
    }
}
