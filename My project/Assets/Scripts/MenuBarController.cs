using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The list of the main menu (RESUME / START GAME / LOAD GAME / ACHIEVEMENTS / OPTIONS / QUIT): mouse, W / S, arrow keys, gamepad and
/// Enter. Under the list it says in one line what the chosen entry does. (Mouse hover is handled by each MenuBarItem.)
/// </summary>
public class MenuBarController : MonoBehaviour
{
    public List<MenuBarItem> items = new List<MenuBarItem>();
    [Tooltip("The list takes no keys until this group has faded in")]
    public CanvasGroup fadeGroup;
    [Tooltip("One line about the chosen entry")]
    public Text hint;
    [Tooltip("This panel asks before the old progress is thrown away")]
    public GameObject question;

    private int index = -1;
    private float hintAlpha, stickAt;
    private string wanted = "";

    void Awake()
    {
        foreach (MenuBarItem it in items) if (it != null) it.bar = this;
        if (fadeGroup == null) fadeGroup = GetComponentInParent<CanvasGroup>();
    }

    public void Select(MenuBarItem item)
    {
        int i = items.IndexOf(item);
        if (i >= 0 && !Asking) SetIndex(i);
    }

    private bool Asking => question != null && question.activeSelf;

    private void SetIndex(int i)
    {
        if (index >= 0 && index != i) UISound.Hover();
        index = i;
        for (int k = 0; k < items.Count; k++) if (items[k] != null) items[k].selected = k == index;
        wanted = items[i] != null ? items[i].Hint() : "";
    }

    private void Step(int dir)
    {
        for (int n = 0, i = index; n < items.Count; n++)
        {
            i = (i + dir + items.Count) % items.Count;
            if (items[i] != null && items[i].Usable) { SetIndex(i); return; }
        }
    }

    void Update()
    {
        // RESUME when there is a save, otherwise the next usable entry
        if (index < 0 || items[index] == null || !items[index].Usable)
            for (int k = 0; k < items.Count; k++)
                if (items[k] != null && items[k].Usable) { SetIndex(k); break; }

        if (hint != null)
        {
            hintAlpha = Mathf.MoveTowards(hintAlpha, hint.text == wanted ? 1f : 0f, Time.unscaledDeltaTime * 7f);
            if (hintAlpha <= 0f) hint.text = wanted;
            Color c = hint.color; c.a = hintAlpha * 0.8f; hint.color = c;
        }

        if (fadeGroup != null && fadeGroup.alpha < 0.95f) return;
        if (GameUI.IsMenuPanelOpen || CreditsRoll.Open || Asking || SceneLoader.IsLoading) return;

        bool down = Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow) || Pad.Dir.y < 0f, up = Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || Pad.Dir.y > 0f;
        if (down) Step(1);
        if (up) Step(-1);
        if ((Pad.Down(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && index >= 0 && items[index] != null)
            items[index].Click();
    }
}
