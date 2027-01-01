using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The credits: they roll over the dark, from the main menu (CREDITS) and after the player has escaped.
/// The text is in Assets/Resources/Credits.txt - add names there:
///   "# ..." the big title    "= ..." a small red heading    "~ ..." a quiet last line    anything else: a name
/// SPACE (hold) = faster, ESC / ENTER / click = close.
/// </summary>
public class CreditsRoll : MonoBehaviour
{
    public static bool Open { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Open = false; }

    private const float Speed = 82f, Height = 1080f;
    private System.Action done;
    private CanvasGroup group;
    private RectTransform column;
    private float length, y, shown, last;
    private readonly System.Collections.Generic.List<Text> lines = new System.Collections.Generic.List<Text>();
    private bool closing;

    /// <summary>Rolls the credits, then calls 'whenDone' (also when they are closed early).</summary>
    public static void Play(System.Action whenDone)
    {
        if (Open) return;
        TextAsset file = Resources.Load<TextAsset>("Credits");
        if (file == null) { whenDone?.Invoke(); return; }
        CreditsRoll c = new GameObject("TLC_Credits").AddComponent<CreditsRoll>();
        c.done = whenDone;
        c.Build(file.text);
        Open = true;
        UISound.Open();
    }

    private void Build(string text)
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 6000;
        CanvasScaler s = gameObject.AddComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920f, Height); s.matchWidthOrHeight = 1f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f;

        Image back = TLCUIFactory.Img(transform, "Dark", new Color(0f, 0f, 0f, 0.965f), true);
        TLCUIFactory.Stretch(back.rectTransform);
        column = TLCUIFactory.Make("Column", transform);
        column.anchorMin = column.anchorMax = new Vector2(0.5f, 0f); column.pivot = new Vector2(0.5f, 1f);

        float at = 0f;
        foreach (string raw in text.Replace("\r", "").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) { at += 58f; continue; }
            char kind = line[0];
            bool marked = kind == '#' || kind == '=' || kind == '~';
            if (marked) line = line.Substring(1).Trim();
            int size = kind == '#' ? 104 : kind == '=' ? 22 : kind == '~' ? 30 : 42;
            Color color = kind == '=' ? TLCUIFactory.Blood : kind == '~' ? new Color(0.62f, 0.58f, 0.53f) : TLCUIFactory.Bone;
            Text t = TLCUIFactory.Txt(column, "Line", line, size, color, TextAnchor.MiddleCenter);
            lines.Add(t);
            float h = size * 1.5f;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = new Vector2(0.5f, 1f);
            t.rectTransform.sizeDelta = new Vector2(1700f, h);
            t.rectTransform.anchoredPosition = new Vector2(0f, -at);
            at += h + (kind == '#' ? 60f : kind == '=' ? 4f : 0f);
        }
        length = at;
        column.sizeDelta = new Vector2(1700f, length);

        Text keys = TLCUIFactory.Txt(transform, "Keys", "SPACE  faster        ESC  back", 18, new Color(0.62f, 0.58f, 0.53f, 0.55f), TextAnchor.LowerRight);
        Pad.Label(keys, true);
        keys.rectTransform.anchorMin = keys.rectTransform.anchorMax = keys.rectTransform.pivot = new Vector2(1f, 0f);
        keys.rectTransform.sizeDelta = new Vector2(700f, 26f); keys.rectTransform.anchoredPosition = new Vector2(-64f, 46f);
        y = Height * 0.62f;             // the title is on the screen at once
        Move();
    }

    private void Move() { column.anchoredPosition = new Vector2(0f, y); }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        shown += dt;
        group.alpha = Mathf.MoveTowards(group.alpha, closing ? 0f : 1f, dt * 2.2f);
        if (closing)
        {
            if (group.alpha <= 0f) Finish();
            return;
        }
        // the last two lines stay in the middle of the picture, alone, and then they go out
        float stopAt = Height * 0.5f + length - 45f;
        if (y >= stopAt)
        {
            last += dt;
            for (int i = 0; i < lines.Count - 2; i++) { Color c = lines[i].color; c.a = Mathf.Clamp01(1f - last / 0.9f); lines[i].color = c; }
        }
        else if (shown > 1.4f) y = Mathf.Min(stopAt, y + Speed * dt * (Pad.Held(KeyCode.Space) || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 5f : 1f));
        Move();
        bool stop = Pad.Down(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0);
        if (shown > 0.4f && stop || last > 4.6f) closing = true;
    }

    private void Finish()
    {
        Open = false;
        System.Action d = done; done = null;
        Destroy(gameObject);
        d?.Invoke();
    }

    void OnDestroy() { Open = false; }
}
