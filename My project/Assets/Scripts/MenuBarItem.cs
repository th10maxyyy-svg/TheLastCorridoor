using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>One entry of the main menu: quiet bone-coloured letters; the chosen one is white, steps forward and has a dry stroke of blood behind it.</summary>
[RequireComponent(typeof(Button))]
public class MenuBarItem : MonoBehaviour, IPointerEnterHandler
{
    public Text label;
    public Image stroke;
    public Image mark;
    [TextArea] public string about = "";
    [Tooltip("RESUME: shows the time and progress of the last save")] public bool showsLastSave;
    [Tooltip("ACHIEVEMENTS: shows how many are unlocked")] public bool showsAchievements;
    [HideInInspector] public MenuBarController bar;
    [HideInInspector] public bool selected;

    private Button button;
    private float glow;
    private Vector2 home;
    private bool ready;
    private static readonly Color Idle = new Color(0.72f, 0.68f, 0.62f, 0.78f), Chosen = new Color(1f, 0.97f, 0.93f, 1f), Dead = new Color(0.6f, 0.57f, 0.53f, 0.25f);

    public bool Usable { get { if (button == null) button = GetComponent<Button>(); return button != null && button.interactable; } }

    public void Click() { if (Usable) button.onClick.Invoke(); }

    public void OnPointerEnter(PointerEventData e) { if (bar != null && Usable) bar.Select(this); }

    public string Hint()
    {
        if (showsLastSave)
        {
            SaveSlots.SlotInfo s = SaveSlots.GetInfo(0);
            return s.valid ? s.details : about;
        }
        if (showsAchievements) return GameProgress.UnlockedCount() + " of " + GameProgress.Achievements.Count + " found      Endings " + GameProgress.EndingsSeen() + " of " + GameProgress.EndingCount;
        return about;
    }

    void Update()
    {
        if (!ready) { ready = true; if (label != null) home = label.rectTransform.anchoredPosition; }
        bool usable = Usable;
        glow = Mathf.MoveTowards(glow, selected && usable ? 1f : 0f, Time.unscaledDeltaTime * 7f);
        float g = 1f - (1f - glow) * (1f - glow);
        if (label != null)
        {
            label.color = usable ? Color.Lerp(Idle, Chosen, g) : Dead;
            label.rectTransform.anchoredPosition = home + new Vector2(22f * g, 0f);
            label.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.07f, g);
        }
        if (stroke != null) { stroke.fillAmount = g; Color c = stroke.color; c.a = 0.62f * g; stroke.color = c; }
        if (mark != null) { mark.rectTransform.localScale = new Vector3(1f, g, 1f); }
    }
}
