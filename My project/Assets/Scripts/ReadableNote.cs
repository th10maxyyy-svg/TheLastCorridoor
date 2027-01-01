using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class ReadableNote : MonoBehaviour, IInteractable
{
    [TextArea(3, 10)]
    public string noteText = "This is a note.";
    [Tooltip("Shown when looked at (empty = Press E to read)")] public string prompt = "";
    
    public void Interact(PlayerStats playerStats)
    {
        // the sheet itself comes up in his hand; things that are no paper (the watch) speak with a line of text, as long as it takes to read it
        InteractionRaycast raycast = playerStats.GetComponentInChildren<InteractionRaycast>();
        if (!NoteView.Show(this, playerStats) && raycast != null) raycast.ShowNotification(noteText, Mathf.Max(5f, 2f + noteText.Length * 0.055f));

        // JOURNAL: remember the note so it can be re-read later (TAB) and counted for the endings / achievements
        GameProgress.NoteRead(this);
    }

    public string GetInteractPrompt()
    {
        return string.IsNullOrEmpty(prompt) ? "Press E to read" : prompt;
    }
}
