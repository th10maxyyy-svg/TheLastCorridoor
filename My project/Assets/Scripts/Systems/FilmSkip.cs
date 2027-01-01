using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Hold SPACE to skip" for every film of the game. The film asks every frame: if (FilmSkip.Ask()) ...
/// The hint only shows after the player touched a key, and a film is never lost by accident: the key has to be held for a moment.
/// </summary>
public class FilmSkip : MonoBehaviour
{
    private const float HoldTime = 0.9f;
    private static FilmSkip me;
    private CanvasGroup group;
    private RectTransform fill;
    private float held, hint;
    private int askedAt = -10;
    private bool armed;                 // the key must be let go once first (a jump from the last scene does not count)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { me = null; }

    /// <summary>True in the moment the player has held the key long enough. Call it every frame while the film may be skipped.</summary>
    public static bool Ask()
    {
        if (me == null) { me = new GameObject("[Film Skip]").AddComponent<FilmSkip>(); me.Build(); }
        return me.Step();
    }

    // ------------------------------------------------------------------ scenes that can not simply stop: in the dark they run to their end very fast
    private System.Func<bool> film;
    private bool fast;

    /// <summary>The same key for a scene that has to clean up after itself (a death): black, and a moment later it is over.</summary>
    public static void Hurry(System.Func<bool> running)
    {
        Ask();
        me.film = running; me.fast = false;
    }

    void Update()
    {
        if (film == null) return;
        if (!film()) Ended();
        else if (Step()) fast = true;
    }

    private void Ended()
    {
        film = null;
        if (!fast) return;
        fast = false;
        Time.timeScale = 1f; PlayerFeel.Blackout = 0f;
    }

    void OnDestroy() { Ended(); }

    private bool Step()
    {
        if (Time.frameCount - askedAt > 5) { held = 0f; armed = false; }      // a new film
        if (askedAt == Time.frameCount) return held >= HoldTime;
        askedAt = Time.frameCount;
        bool key = Pad.Held(KeyCode.Space);
        if (!key) armed = true;
        if (Pad.AnyDown) hint = 2.6f;
        held = key && armed ? held + Time.unscaledDeltaTime : Mathf.Max(0f, held - Time.unscaledDeltaTime * 3f);
        return held >= HoldTime;
    }

    private void Build()
    {
        Canvas c = gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 600;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 1f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;

        RectTransform box = TLCUIFactory.Make("Hint", transform);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(1f, 0f);
        box.anchoredPosition = new Vector2(-70f, 46f); box.sizeDelta = new Vector2(230f, 40f);
        Text t = TLCUIFactory.Txt(box, "Text", "HOLD  <color=#ffffff>SPACE</color>  TO SKIP", 22, new Color(0.72f, 0.68f, 0.62f), TextAnchor.MiddleRight, FontStyle.Normal, true);
        t.font = UIPolish.Heading;
        Pad.Label(t);
        TLCUIFactory.Stretch(t.rectTransform);
        Image line = TLCUIFactory.Img(box, "Line", new Color(1f, 1f, 1f, 0.16f));
        line.rectTransform.anchorMin = Vector2.zero; line.rectTransform.anchorMax = new Vector2(1f, 0f);
        line.rectTransform.sizeDelta = new Vector2(0f, 2f); line.rectTransform.anchoredPosition = new Vector2(0f, -4f);
        Image f = TLCUIFactory.Img(line.transform, "Fill", new Color(0.86f, 0.14f, 0.10f));
        fill = f.rectTransform;
        fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f); fill.offsetMin = fill.offsetMax = Vector2.zero;
    }

    void LateUpdate()
    {
        if (fast) { Time.timeScale = 10f; PlayerFeel.Blackout = 1f; }
        bool film = Time.frameCount - askedAt <= 2;
        hint = Mathf.Max(0f, hint - Time.unscaledDeltaTime);
        float want = film && (hint > 0f || held > 0f) ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, want, Time.unscaledDeltaTime * (want > 0f ? 5f : 3f));
        fill.anchorMax = new Vector2(Mathf.Clamp01(held / HoldTime), 1f);
        if (!film && group.alpha <= 0f && Time.frameCount - askedAt > 30) { me = null; Destroy(gameObject); }
    }
}
