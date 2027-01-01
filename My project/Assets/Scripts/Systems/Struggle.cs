using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// BREAK FREE: his hand is at the player's throat (JokerTorment.Grab). Whoever taps the use key fast enough tears himself away:
/// no fall, no wound, and a short lead. Who does nothing is dropped like a toy, as before.
/// </summary>
public class Struggle : MonoBehaviour
{
    private const float PerTap = 0.155f;     // how much one tap gives ...
    private const float Loss = 0.34f;        // ... and how much is lost in a second (about five taps a second are enough)

    private static Struggle one;
    private CanvasGroup group;
    private Text label;
    private Image fill;
    private RectTransform box;
    private float power, shown, kick;
    private bool on;

    /// <summary>Call every frame while he holds the player. True in the moment the player is free.</summary>
    public static bool Tick(float dt)
    {
        if (one == null) { GameObject g = new GameObject("TLC_Struggle"); one = g.AddComponent<Struggle>(); one.Build(); }
        Struggle s = one;
        if (!s.on) { s.on = true; s.power = 0f; }
        s.shown = Time.time;
        if (Pad.Down(KeyCode.E) || Pad.Down(KeyCode.Space))
        {
            s.power += PerTap; s.kick = 1f;
            PlayerFeel.Shake(0.35f);
        }
        s.power = Mathf.Max(0f, s.power - Loss * dt);
        if (s.power < 1f) return false;
        s.on = false;
        return true;
    }

    void Update()
    {
        bool live = on && Time.time - shown < 0.1f;
        if (!live) on = false;
        group.alpha = Mathf.MoveTowards(group.alpha, live ? 1f : 0f, Time.deltaTime * 6f);
        if (group.alpha <= 0f) return;
        kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 7f);
        label.text = Pad.Say("TAP  [ E ]  -  BREAK FREE");
        label.color = Color.Lerp(TLCUIFactory.Bone, TLCUIFactory.Blood, 0.5f + 0.5f * Mathf.Sin(Time.time * 16f));
        box.localScale = Vector3.one * (1f + 0.08f * kick);
        fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(power), 1f);
    }

    private void Build()
    {
        Canvas c = gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 491;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
        GameObject b = new GameObject("Box", typeof(RectTransform));
        b.transform.SetParent(transform, false);
        box = Place((RectTransform)b.transform, -250f, 900f, 80f);
        label = TLCUIFactory.Txt(box, "Label", "", 28, TLCUIFactory.Bone, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        Place(label.rectTransform, 16f, 900f, 42f);
        Image back = TLCUIFactory.Img(box, "Back", new Color(0f, 0f, 0f, 0.65f));
        Place(back.rectTransform, -18f, 380f, 10f);
        fill = TLCUIFactory.Img(back.transform, "Fill", TLCUIFactory.Blood);
        RectTransform r = fill.rectTransform;
        r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(0f, 1f); r.offsetMin = r.offsetMax = Vector2.zero;
    }

    private static RectTransform Place(RectTransform r, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = new Vector2(0f, y);
        return r;
    }
}
