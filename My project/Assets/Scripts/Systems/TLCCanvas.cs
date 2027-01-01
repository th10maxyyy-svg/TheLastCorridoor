using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// THE GAME'S UI CANVAS ("TLC_UI") - a real uGUI Canvas that sits in the Hierarchy of the game level, the main menu and the intro.
/// Every screen of the game is a child object here, so it can be seen and edited in the Scene view:
///   HUD            crosshair, room name, interaction prompt, notifications
///   TopRight       current objective + pop-ups (new objective / achievement)
///   Panels         Pause, Save/Load, Settings, Achievements, Journal (Objectives / Items / Notes / Statistics), Confirm
///   Summary        ending summary (FR_56)
///   Keypad         security keypad
///   DeathMessage   1st / 2nd death text
///   AIPanel        adaptive AI live values (F8)
///   Cinematic      letterbox, subtitles, title card, blood and eyelids of the ending cinematic
/// The prefab is Assets/Resources/UI/TLC_UI.prefab (menu: The Last Corridor / Build UI In Hierarchy).
/// Scripts only fill in texts and switch objects on/off; the look is in the prefab.
/// </summary>
public class TLCCanvas : MonoBehaviour
{
    public static TLCCanvas Instance { get; private set; }

    [Header("HUD")]
    public GameObject hud;
    public Image crosshair;
    public Text notification, roomName, floorName, prompt;

    [Header("Vitals (bottom-left health / stamina monitor)")]
    public CanvasGroup vitals;
    public RawImage vitalsEcg;
    public Text vitalsBpm, vitalsHp, vitalsLabel;
    public RectTransform hpFill, hpGhost, stFill;
    public Image hpFillImage, hpFrame;
    public CanvasGroup staminaGroup;

    [Header("Overlays")]
    public RawImage dangerVignette;
    public Text hiddenLabel;
    public CanvasGroup subtitleGroup;
    public Image subtitleBack;
    public Text subtitleText;

    [Header("Controls screen")]
    public GameObject controlsKeyRow;          // "F1 - this screen": not there for a controller, it has no such button
    public GameObject controlsPanel;
    public Button controlsContinue;

    [Header("Journal map")]
    public Text[] mapColumns;
    public Text mapLegend;

    [Header("Top-right: objective + pop-ups")]
    public RectTransform topRight;
    public GameObject objectivePanel;
    public Text objHeader, objBody, objKeys;
    public GameObject toastTemplate;

    [Header("Panels")]
    public GameObject panels;
    public GameObject pausePanel;
    public Button[] pauseButtons;
    public Text pauseObjective;

    public GameObject slotsPanel, headingSave, headingLoad;
    public SlotRow[] slotRows;
    public Text slotsNote, slotsMessage;
    public Button slotsBack;

    public GameObject settingsPanel;
    public SettingRow[] settingRows;
    public Button settingsReset, settingsBack;
    public OptionRow[] graphicsRows;
    public Text graphicsInfo;

    public GameObject achievementsPanel;
    public Text achSummary;
    public RectTransform achBarFill, achContent;
    public GameObject achTemplate;
    public Button achBack;

    public GameObject journalPanel;
    public Button[] journalTabs;
    public GameObject[] journalPages;
    public Button journalBack;
    public RectTransform jObjContent; public GameObject jObjTemplate; public Text jObjMore;
    public Text jItemsInHand, jItemsEmpty, jItemName, jItemDesc, jItemFoot; public RectTransform jItemsContent; public GameObject jItemTemplate;
    public Text jNotesCounts, jNotesEmpty, jNoteHeading, jNoteText; public RectTransform jNotesContent; public GameObject jNoteTemplate;
    public RectTransform jStatsContent; public GameObject jStatTemplate;
    public RawImage jCardBig; public RawImage[] jCardSlots; public Button[] jCardButtons; public Text jCardName, jCardHint;

    public GameObject confirmPanel;
    public Text confirmQuestion, confirmInfo;
    public Button confirmYes, confirmNo;

    [Header("Ending summary")]
    public GameObject summaryPanel;
    public Text sumTitle, sumTagline, sumDesc, sumReason, sumNewAch;
    public RectTransform sumRows; public GameObject sumRowTemplate;
    public Button sumContinue;

    [Header("Keypad")]
    public GameObject keypadPanel;
    public Text keypadDisplay;
    public Button[] keypadButtons;   // 1 2 3 4 5 6 7 8 9 C 0 ENT
    public Button keypadExit;

    [Header("Death message")]
    public CanvasGroup deathGroup;
    public Text deathTitle, deathLine, deathLives;

    [Header("Adaptive AI panel (F8)")]
    public GameObject aiPanel;
    public Text aiText;

    [Header("Cinematic overlay")]
    public GameObject cinematic;
    public Image cineBlack, cineRed;
    public RawImage cineBlood, lidTop, lidBottom;
    public Text cineSubtitle, cineTitle, cineTitleLine;

    [System.Serializable] public class SlotRow { public GameObject root; public TLCCard card; public Text badge, label, details, buttonLabel; public Button button; }
    [System.Serializable] public class SettingRow { public Text label, value; public Slider slider; }
    [System.Serializable] public class OptionRow { public Text label, value; public Button prev, next; }

    // ------------------------------------------------------------------ lifetime
    /// <summary>The canvas of the current scene. Uses the one in the Hierarchy; only if it is missing a copy of the prefab is created.</summary>
    public static TLCCanvas Ensure()
    {
        if (Instance != null) return Instance;
        TLCCanvas found = FindAnyObjectByType<TLCCanvas>(FindObjectsInactive.Include);
        if (found == null)
        {
            GameObject prefab = Resources.Load<GameObject>("UI/TLC_UI");
            GameObject go = prefab != null ? Instantiate(prefab) : TLCUIFactory.Build();
            go.name = "TLC_UI";
            found = go.GetComponent<TLCCanvas>();
        }
        found.gameObject.SetActive(true);
        found.Init();
        return found;
    }

    private bool initDone;
    void Awake() { Init(); }
    void OnDestroy() { if (Instance == this) Instance = null; }

    public void Init()
    {
        Instance = this;
        if (initDone) return;
        initDone = true;
        HideAll();
        if (FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        if (cineBlood != null && cineBlood.texture == null) cineBlood.texture = BloodTexture();
        if (lidTop != null && lidTop.texture == null) lidTop.texture = LidTexture();
        if (lidBottom != null && lidBottom.texture == null) lidBottom.texture = LidTexture();
        if (Application.isPlaying && GetComponent<UIPolish>() == null) gameObject.AddComponent<UIPolish>().Setup(this);
    }

    public void HideAll()
    {
        SetActive(hud, false);
        SetActive(panels, false);
        SetActive(summaryPanel, false);
        SetActive(keypadPanel, false);
        SetActive(aiPanel, false);
        SetActive(cinematic, false);
        SetActive(objectivePanel, false);
        SetActive(controlsPanel, false);
        if (subtitleGroup != null) subtitleGroup.alpha = 0f;
        if (deathGroup != null) deathGroup.gameObject.SetActive(false);
        SetText(notification, ""); SetText(roomName, ""); SetText(floorName, ""); SetText(prompt, "");
    }

    // ------------------------------------------------------------------ helpers for the scripts
    public static void SetActive(GameObject g, bool on) { if (g != null && g.activeSelf != on) g.SetActive(on); }

    /// <summary>Sets a text and hides it when empty.</summary>
    public static void SetText(Text t, string s)
    {
        if (t == null) return;
        bool on = !string.IsNullOrEmpty(s);
        if (on && t.text != s) t.text = s;
        if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
    }

    /// <summary>Removes every child of a list except its (inactive) template.</summary>
    public static void Clear(Transform content, GameObject template, GameObject keep = null)
    {
        if (content == null) return;
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            GameObject c = content.GetChild(i).gameObject;
            if (c == template || c == keep) continue;
            c.SetActive(false);
            Destroy(c);
        }
    }

    /// <summary>Copies a list template. Returns null (and leaves nothing behind) if the template is broken.</summary>
    public static T Spawn<T>(GameObject template, Transform parent) where T : Component
    {
        if (template == null || parent == null || template.GetComponent<T>() == null) return null;
        GameObject g = Instantiate(template, parent, false);
        g.name = template.name.Replace("Template", "");
        g.SetActive(true);
        return g.GetComponent<T>();
    }

    // ------------------------------------------------------------------ procedural textures (cinematic)
    private static Texture2D bloodTex, lidTex;

    public static Texture2D LidTexture()
    {
        if (lidTex != null) return lidTex;
        lidTex = new Texture2D(1, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < 128; y++) lidTex.SetPixel(0, y, new Color(0f, 0f, 0f, y >= 40 ? 1f : Mathf.SmoothStep(0f, 1f, y / 40f)));
        lidTex.Apply();
        return lidTex;
    }

    public static Texture2D BloodTexture()
    {
        if (bloodTex != null) return bloodTex;
        const int S = 256;
        bloodTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        float[] a = new float[S * S];
        System.Random r = new System.Random(1337);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float ex = Mathf.Min(x, S - 1 - x) / (float)S, ey = Mathf.Min(y, S - 1 - y) / (float)S;
                float edge = Mathf.Clamp01(1f - Mathf.Min(ex, ey) / 0.22f);
                a[y * S + x] = Mathf.Pow(edge, 1.6f) * (0.55f + 0.45f * Mathf.PerlinNoise(x * 0.05f, y * 0.05f));
            }
        for (int k = 0; k < 34; k++)
        {
            float cx = (float)r.NextDouble() * S, cy = (float)r.NextDouble() * S;
            if (r.NextDouble() < 0.75) { if (r.NextDouble() < 0.5) cx = r.NextDouble() < 0.5 ? cx * 0.25f : S - cx * 0.25f; else cy = r.NextDouble() < 0.5 ? cy * 0.25f : S - cy * 0.25f; }
            float rad = 3f + (float)r.NextDouble() * (k < 8 ? 26f : 9f);
            for (int y = (int)(cy - rad - 2); y <= cy + rad + 2; y++)
                for (int x = (int)(cx - rad - 2); x <= cx + rad + 2; x++)
                {
                    if (x < 0 || y < 0 || x >= S || y >= S) continue;
                    float dd = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) / rad;
                    if (dd < 0.85f + 0.3f * Mathf.PerlinNoise(x * 0.3f + k, y * 0.3f)) a[y * S + x] = Mathf.Max(a[y * S + x], 0.95f);
                }
        }
        for (int k = 0; k < 14; k++)
        {
            int x0 = r.Next(S), w = 1 + r.Next(3), len = 20 + r.Next(110);
            for (int i = 0; i < len; i++)
                for (int dx = -w; dx <= w; dx++)
                {
                    int x = x0 + dx, y = S - 1 - i;
                    if (x < 0 || x >= S || y < 0) continue;
                    a[y * S + x] = Mathf.Max(a[y * S + x], 0.9f * (1f - i / (float)len * 0.4f));
                }
        }
        Color32[] px = new Color32[S * S];
        for (int i = 0; i < px.Length; i++)
        {
            float v = a[i];
            px[i] = new Color32((byte)(95 + 80 * v), (byte)(4 + 6 * v), (byte)(6 + 4 * v), (byte)(255 * Mathf.Clamp01(v)));
        }
        bloodTex.SetPixels32(px); bloodTex.Apply();
        return bloodTex;
    }
}

/// <summary>
/// Builds the TLC_UI hierarchy. Used by the editor (menu "The Last Corridor / Build UI In Hierarchy" saves it as a prefab
/// and puts it into the scenes) and, only as a safety net, at runtime if the prefab is missing.
/// Layout is in a 1920 x 1080 reference space (the Canvas Scaler scales it to any screen).
/// </summary>
public static class TLCUIFactory
{
    // one hand with the main menu: black, bone, blood
    public static readonly Color Blood = new Color(0.84f, 0.16f, 0.12f);
    public static readonly Color Bone = new Color(0.91f, 0.88f, 0.83f);
    public static readonly Color Dim = new Color(0.60f, 0.57f, 0.53f);
    public static readonly Color Gold = new Color(0.95f, 0.80f, 0.52f);
    public static readonly Color Black82 = new Color(0f, 0f, 0f, 0.82f);
    public static readonly Color PanelBg = new Color(0.012f, 0.010f, 0.010f, 0.62f);
    public static readonly Color Red = new Color(0.62f, 0.09f, 0.06f, 0.97f);
    public static readonly Color RedDark = new Color(1f, 1f, 1f, 0.003f);
    public static readonly Color Gray = new Color(1f, 1f, 1f, 0.010f);
    public static readonly Color CardBg = new Color(1f, 1f, 1f, 0.008f);
    public static readonly Color CardHi = new Color(0.60f, 0.05f, 0.04f, 0.085f);
    public static readonly Color Rust = new Color(0.66f, 0.10f, 0.07f, 0.85f);

    private static Sprite Pic(string name) => Resources.Load<Sprite>("UI/" + name);

    private static Font font;
    public static Font UIFont
    {
        get
        {
            if (font == null) font = Resources.Load<Font>("Intro/Oswald");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }
    }

    // ================================================================== building blocks
    public static RectTransform Make(string name, Transform parent)
    {
        GameObject g = new GameObject(name, typeof(RectTransform));
        g.layer = 5; // UI
        RectTransform rt = (RectTransform)g.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    /// <summary>Position like a GUI rect: x, y from the parent's top-left corner.</summary>
    public static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    public static void Center(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    public static Image Img(Transform p, string name, Color c, bool raycast = false)
    {
        RectTransform rt = Make(name, p);
        Image i = rt.gameObject.AddComponent<Image>();
        i.color = c;
        i.raycastTarget = raycast;
        return i;
    }

    public static Text Txt(Transform p, string name, string s, int size, Color c, TextAnchor a = TextAnchor.UpperLeft, FontStyle fs = FontStyle.Normal, bool shadow = false)
    {
        RectTransform rt = Make(name, p);
        Text t = rt.gameObject.AddComponent<Text>();
        t.font = UIFont; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.fontStyle = fs;
        t.supportRichText = true; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        if (shadow) { Shadow sh = rt.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.85f); sh.effectDistance = new Vector2(2f, -2f); }
        return t;
    }

    public static Button Btn(Transform p, string name, string label, int size, out Text lbl, bool listItem = false)
    {
        RectTransform rt = Make(name, p);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = Color.white;
        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        TLCButtonFX fx = rt.gameObject.AddComponent<TLCButtonFX>();
        // a dry stroke of blood, drawn from the left behind a list entry / from the middle behind a single button
        fx.stroke = Img(rt, "Stroke", new Color(0.86f, 0.12f, 0.08f, 0f));
        fx.stroke.sprite = Pic(listItem ? "Menu_Stroke" : "Menu_Stroke_Mid");
        Stretch(fx.stroke.rectTransform);
        if (listItem)
        {
            fx.stroke.type = Image.Type.Filled; fx.stroke.fillMethod = Image.FillMethod.Horizontal;
            fx.mark = Img(rt, "Mark", Blood);
            fx.mark.rectTransform.anchorMin = Vector2.zero; fx.mark.rectTransform.anchorMax = new Vector2(0f, 1f);
            fx.mark.rectTransform.sizeDelta = new Vector2(3f, 0f); fx.mark.rectTransform.anchoredPosition = Vector2.zero;
            fx.step = 10f;
        }
        lbl = Txt(rt, "Label", label, size, new Color(0.72f, 0.68f, 0.62f), listItem ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
        Stretch(lbl.rectTransform);
        if (listItem) { lbl.rectTransform.offsetMin = new Vector2(16f, 0f); lbl.rectTransform.offsetMax = new Vector2(-10f, 0f); lbl.horizontalOverflow = HorizontalWrapMode.Overflow; }
        fx.label = lbl;
        SetButtonColors(b, false);
        return b;
    }

    /// <summary>The "selected" look (tab that is open / list item that is chosen) or the normal one. The stroke is drawn by TLCButtonFX.</summary>
    public static void SetButtonColors(Button b, bool on)
    {
        TLCButtonFX fx = b.GetComponent<TLCButtonFX>();
        if (fx != null) fx.chosen = on;
        ColorBlock cb = b.colors;
        cb.normalColor = cb.highlightedColor = cb.pressedColor = cb.selectedColor = cb.disabledColor = new Color(0f, 0f, 0f, 0f);
        cb.colorMultiplier = 1f; cb.fadeDuration = 0f;
        b.colors = cb;
    }

    /// <summary>A key of a machine: a real dark plate instead of loose letters (keypad, small arrows).</summary>
    private static void Plate(Button b, float light)
    {
        ColorBlock cb = b.colors;
        cb.normalColor = new Color(light, light * 0.97f, light * 0.94f, 1f);
        cb.highlightedColor = new Color(light * 1.7f, light * 1.5f, light * 1.4f, 1f);
        cb.pressedColor = new Color(0.42f, 0.06f, 0.04f, 1f);
        cb.selectedColor = cb.normalColor;
        cb.disabledColor = new Color(light * 0.5f, light * 0.5f, light * 0.5f, 1f);
        cb.fadeDuration = 0.06f;
        b.colors = cb;
        TLCButtonFX fx = b.GetComponent<TLCButtonFX>();
        if (fx.stroke != null) { Object.DestroyImmediate(fx.stroke.gameObject); fx.stroke = null; }
    }

    private static Image Edge(Transform p, string name, Color c, Vector2 aMin, Vector2 aMax, Vector2 size, Vector2 pos)
    {
        Image i = Img(p, name, c);
        RectTransform rt = i.rectTransform;
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size; rt.anchoredPosition = pos;
        return i;
    }

    public static TLCCard Card(Transform p, string name)
    {
        Image bg = Img(p, name, CardBg);
        TLCCard card = bg.gameObject.AddComponent<TLCCard>();
        card.background = bg;
        card.lines = new[]
        {
            Edge(bg.transform, "LineTop", Color.white, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -0.5f)),
            Edge(bg.transform, "LineBottom", Color.white, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(0, 0.5f)),
            Edge(bg.transform, "LineRight", Color.white, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0), new Vector2(-0.5f, 0)),
        };
        card.stripe = Edge(bg.transform, "Stripe", Color.white, new Vector2(0, 0), new Vector2(0, 1), new Vector2(5, 0), new Vector2(2.5f, 0));
        card.Set(false);
        return card;
    }

    /// <summary>The game goes dark, a sheet of black with a thin red line above and below. No boxes, no frames. Returns the sheet.</summary>
    public static RectTransform Window(Transform panel, float w, float h)
    {
        Image dim = Img(panel, "Dim", new Color(0f, 0f, 0f, 0.87f), true);
        Stretch(dim.rectTransform);
        Image win = Img(panel, "Window", PanelBg, true);
        RectTransform r = win.rectTransform;
        Center(r, 0f, 0f, w, h);
        Edge(r, "LineTop", Rust, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 2), Vector2.zero);
        Edge(r, "LineBottom", Rust, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 2), Vector2.zero);
        return r;
    }

    /// <summary>Big bone-coloured letters on the left with a hairline under them (the first part of the line is blood).</summary>
    public static GameObject Heading(Transform p, string key, string text, float x, float y, float w, float h, int size)
    {
        RectTransform box = Make("Heading_" + key, p);
        Place(box, x + 40f, y, w - 80f, h);
        Text tx = Txt(box, "Text", text, size, Bone, TextAnchor.LowerLeft);
        Stretch(tx.rectTransform); tx.rectTransform.offsetMin = new Vector2(0f, 6f);
        tx.horizontalOverflow = HorizontalWrapMode.Overflow;
        Image line = Img(box, "Line", new Color(1f, 1f, 1f, 0.14f));
        line.rectTransform.anchorMin = Vector2.zero; line.rectTransform.anchorMax = new Vector2(1f, 0f); line.rectTransform.sizeDelta = new Vector2(0f, 1.5f); line.rectTransform.anchoredPosition = Vector2.zero;
        Image red = Img(box, "LineRed", Blood);
        red.rectTransform.anchorMin = red.rectTransform.anchorMax = Vector2.zero; red.rectTransform.pivot = new Vector2(0f, 0.5f); red.rectTransform.sizeDelta = new Vector2(72f, 3f); red.rectTransform.anchoredPosition = Vector2.zero;
        return box.gameObject;
    }

    public static ScrollRect Scroll(Transform p, string name, float x, float y, float w, float h, out RectTransform content, int gridColumns = 0, Vector2 cell = default, float spacing = 6f)
    {
        RectTransform rt = Make(name, p);
        Place(rt, x, y, w, h);
        Image hit = rt.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        ScrollRect sr = rt.gameObject.AddComponent<ScrollRect>();
        sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f; sr.inertia = false;

        RectTransform vp = Make("Viewport", rt);
        vp.anchorMin = Vector2.zero; vp.anchorMax = Vector2.one; vp.pivot = new Vector2(0f, 1f);
        vp.offsetMin = Vector2.zero; vp.offsetMax = new Vector2(-18f, 0f);
        vp.gameObject.AddComponent<RectMask2D>();

        content = Make("Content", vp);
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero; content.anchoredPosition = Vector2.zero;
        if (gridColumns > 0)
        {
            GridLayoutGroup g = content.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = cell; g.spacing = new Vector2(10f, 10f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = gridColumns;
        }
        else
        {
            VerticalLayoutGroup v = content.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing; v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        }
        ContentSizeFitter f = content.gameObject.AddComponent<ContentSizeFitter>();
        f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.viewport = vp; sr.content = content;

        RectTransform sbRt = Make("Scrollbar", rt);
        sbRt.anchorMin = new Vector2(1f, 0f); sbRt.anchorMax = new Vector2(1f, 1f); sbRt.pivot = new Vector2(1f, 0.5f);
        sbRt.sizeDelta = new Vector2(5f, 0f); sbRt.anchoredPosition = Vector2.zero;
        Image sbBg = sbRt.gameObject.AddComponent<Image>(); sbBg.color = new Color(1f, 1f, 1f, 0.02f);
        Scrollbar sb = sbRt.gameObject.AddComponent<Scrollbar>();
        sb.direction = Scrollbar.Direction.BottomToTop;
        RectTransform area = Make("Sliding Area", sbRt); Stretch(area);
        Image handle = Img(area, "Handle", Red, true); Stretch(handle.rectTransform);
        sb.handleRect = handle.rectTransform; sb.targetGraphic = handle;
        sb.navigation = new Navigation { mode = Navigation.Mode.None };
        sr.verticalScrollbar = sb;
        sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return sr;
    }

    public static Slider MakeSlider(Transform p, float x, float y, float w, float h)
    {
        RectTransform rt = Make("Slider", p);
        Place(rt, x, y, w, h);
        Slider s = rt.gameObject.AddComponent<Slider>();
        Image bg = Img(rt, "Background", new Color(1f, 1f, 1f, 0.05f));
        bg.rectTransform.anchorMin = new Vector2(0f, 0.5f); bg.rectTransform.anchorMax = new Vector2(1f, 0.5f); bg.rectTransform.sizeDelta = new Vector2(0f, 3f);
        RectTransform fillArea = Make("Fill Area", rt);
        fillArea.anchorMin = new Vector2(0f, 0.5f); fillArea.anchorMax = new Vector2(1f, 0.5f); fillArea.sizeDelta = new Vector2(0f, 3f);
        Image fill = Img(fillArea, "Fill", Blood);
        fill.rectTransform.sizeDelta = Vector2.zero;
        RectTransform handleArea = Make("Handle Slide Area", rt);
        Stretch(handleArea); handleArea.offsetMin = new Vector2(9f, 0f); handleArea.offsetMax = new Vector2(-9f, 0f);
        Image handle = Img(handleArea, "Handle", Bone, true);
        handle.rectTransform.sizeDelta = new Vector2(8f, 26f);
        s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle;
        s.direction = Slider.Direction.LeftToRight;
        ColorBlock cb = s.colors; cb.normalColor = new Color(0.8f, 0.8f, 0.8f, 1f); cb.highlightedColor = Color.white; cb.pressedColor = new Color(1f, 0.45f, 0.38f, 1f); cb.colorMultiplier = 1f; s.colors = cb;
        s.navigation = new Navigation { mode = Navigation.Mode.None };
        return s;
    }

    private static Button WindowButton(Transform win, string name, string label, float x, float y, float w, float h, int size = 26)
    {
        Button b = Btn(win, name, label, size, out _);
        Place((RectTransform)b.transform, x, y, w, h);
        return b;
    }

    private static Button BackButton(RectTransform win, float w, float h)
    {
        Button b = Btn(win, "BackButton", "BACK", 28, out _, true);
        Place((RectTransform)b.transform, 40f, h - 78f, 240f, 50f);
        return b;
    }

    private static RectTransform Panel(Transform parent, string name)
    {
        RectTransform rt = Make(name, parent);
        Stretch(rt);
        return rt;
    }

    // ================================================================== the whole canvas
    public static GameObject Build()
    {
        GameObject root = new GameObject("TLC_UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.layer = 5;
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler cs = root.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        cs.matchWidthOrHeight = 1f;
        TLCCanvas ui = root.AddComponent<TLCCanvas>();
        Transform t = root.transform;

        BuildHud(ui, t);
        BuildSubtitles(ui, t);
        BuildTopRight(ui, t);
        BuildAIPanel(ui, t);
        RectTransform panels = Panel(t, "Panels");
        ui.panels = panels.gameObject;
        BuildPause(ui, panels);
        BuildSlots(ui, panels);
        BuildSettings(ui, panels);
        BuildAchievements(ui, panels);
        BuildJournal(ui, panels);
        BuildConfirm(ui, panels);
        BuildControls(ui, panels);
        Text hints = Txt(panels, "KeyHints", "<color=#d8d2c8>W S</color>  select        <color=#d8d2c8>ENTER</color>  confirm        <color=#d8d2c8>ESC</color>  back", 20, Dim, TextAnchor.MiddleRight, FontStyle.Normal, true);
        hints.rectTransform.anchorMin = hints.rectTransform.anchorMax = hints.rectTransform.pivot = new Vector2(1f, 0f);
        hints.rectTransform.sizeDelta = new Vector2(600f, 30f); hints.rectTransform.anchoredPosition = new Vector2(-70f, 14f);
        BuildSummary(ui, t);
        BuildKeypad(ui, t);
        BuildDeath(ui, t);
        BuildCinematic(ui, t);
        ui.HideAll();
        return root;
    }

    // ------------------------------------------------------------------ HUD (screen centre)
    private static void BuildHud(TLCCanvas ui, Transform t)
    {
        RectTransform hud = Panel(t, "HUD");
        ui.hud = hud.gameObject;
        ui.crosshair = Img(hud, "Crosshair", Color.white);
        Center(ui.crosshair.rectTransform, 0f, 0f, 5f, 5f);
        ui.notification = Txt(hud, "Notification", "", 24, Color.yellow, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        Center(ui.notification.rectTransform, 0f, -175f, 900f, 80f);      // (below the middle: it must never cover his face)
        ui.roomName = Txt(hud, "RoomName", "", 46, new Color(0.93f, 0.89f, 0.82f), TextAnchor.MiddleCenter, FontStyle.Bold, true);
        Center(ui.roomName.rectTransform, 0f, 330f, 1000f, 60f);
        ui.floorName = Txt(hud, "FloorName", "", 19, new Color(0.86f, 0.24f, 0.19f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Normal, true);
        Center(ui.floorName.rectTransform, 0f, 290f, 800f, 26f);
        ui.prompt = Txt(hud, "InteractPrompt", "", 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        Center(ui.prompt.rectTransform, 0f, -70f, 700f, 40f);

        // danger / hiding vignette (texture made at runtime) - behind everything else on the HUD
        RectTransform vg = Make("DangerVignette", hud);
        Stretch(vg);
        ui.dangerVignette = vg.gameObject.AddComponent<RawImage>();
        ui.dangerVignette.raycastTarget = false;
        ui.dangerVignette.color = new Color(1f, 1f, 1f, 0f);
        vg.SetAsFirstSibling();

        ui.hiddenLabel = Txt(hud, "HiddenLabel", "HIDDEN", 18, new Color(0.75f, 0.72f, 0.68f, 0.85f), TextAnchor.MiddleCenter, FontStyle.Bold, true);
        RectTransform hl = ui.hiddenLabel.rectTransform;
        hl.anchorMin = hl.anchorMax = new Vector2(0.5f, 0f); hl.pivot = new Vector2(0.5f, 0f);
        hl.sizeDelta = new Vector2(500f, 30f); hl.anchoredPosition = new Vector2(0f, 150f);
        ui.hiddenLabel.gameObject.SetActive(false);

        BuildVitals(ui, hud);
    }

    // ------------------------------------------------------------------ VITALS: heart monitor + health + stamina (bottom-left)
    private static Font vitalsFont;
    private static Font VitalsFont { get { if (vitalsFont == null) vitalsFont = Resources.Load<Font>("Intro/Oswald"); return vitalsFont != null ? vitalsFont : UIFont; } }

    private static RectTransform BL(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    private static void BuildVitals(TLCCanvas ui, Transform hud)
    {
        RectTransform root = BL(Make("Vitals", hud), 34f, 30f, 452f, 104f);
        ui.vitals = root.gameObject.AddComponent<CanvasGroup>();
        ui.vitals.interactable = false; ui.vitals.blocksRaycasts = false;

        // no box: only a soft shadow so the letters can be read on bright walls
        Image bg = Img(root, "Panel", new Color(0f, 0f, 0f, 0.75f));
        bg.sprite = Pic("Soft_Shade");
        BL(bg.rectTransform, -90f, -60f, 640f, 220f);

        // heart monitor screen
        Image scr = Img(root, "MonitorScreen", new Color(0f, 0f, 0f, 0f));
        BL(scr.rectTransform, 12f, 12f, 120f, 80f);
        RectTransform ecg = BL(Make("ECG", scr.transform), 2f, 2f, 116f, 76f);
        ui.vitalsEcg = ecg.gameObject.AddComponent<RawImage>();
        ui.vitalsEcg.raycastTarget = false;

        ui.vitalsLabel = Txt(root, "Label", "VITALS", 17, Dim, TextAnchor.LowerLeft, FontStyle.Normal, true);
        ui.vitalsLabel.font = VitalsFont;
        BL(ui.vitalsLabel.rectTransform, 146f, 62f, 90f, 26f);
        ui.vitalsBpm = Txt(root, "BPM", "72 BPM", 17, new Color(0.90f, 0.24f, 0.19f), TextAnchor.LowerLeft, FontStyle.Normal, true);
        ui.vitalsBpm.font = VitalsFont;
        BL(ui.vitalsBpm.rectTransform, 222f, 62f, 110f, 26f);

        // health bar: track, "damage ghost" (shows what was just lost), fill with a highlight, segment marks, a frame
        Image track = Img(root, "HealthTrack", new Color(0.06f, 0.01f, 0.01f, 0.9f));
        BL(track.rectTransform, 146f, 48f, 290f, 8f);
        Image ghost = Img(track.transform, "Ghost", new Color(0.95f, 0.62f, 0.35f, 0.75f));
        ui.hpGhost = ghost.rectTransform; FillRect(ui.hpGhost);
        Image fill = Img(track.transform, "Fill", new Color(0.62f, 0.04f, 0.04f, 1f));
        ui.hpFill = fill.rectTransform; FillRect(ui.hpFill); ui.hpFillImage = fill;
        Image shine = Img(fill.transform, "Shine", new Color(1f, 0.55f, 0.5f, 0.18f));
        RectTransform sh = shine.rectTransform; sh.anchorMin = new Vector2(0f, 0.55f); sh.anchorMax = Vector2.one; sh.offsetMin = sh.offsetMax = Vector2.zero;
        Image dark = Img(fill.transform, "Shade", new Color(0f, 0f, 0f, 0.25f));
        RectTransform dk = dark.rectTransform; dk.anchorMin = Vector2.zero; dk.anchorMax = new Vector2(1f, 0.25f); dk.offsetMin = dk.offsetMax = Vector2.zero;
        ui.hpFrame = Img(track.transform, "Frame", new Color(0f, 0f, 0f, 0f));
        Stretch(ui.hpFrame.rectTransform);
        Outline fo = ui.hpFrame.gameObject.AddComponent<Outline>(); fo.effectColor = new Color(0.75f, 0.68f, 0.6f, 0.22f); fo.effectDistance = new Vector2(1f, -1f);
        ui.vitalsHp = Txt(root, "Value", "100", 34, Bone, TextAnchor.LowerRight, FontStyle.Normal, true);
        ui.vitalsHp.font = VitalsFont;
        BL(ui.vitalsHp.rectTransform, 336f, 56f, 100f, 46f);

        // stamina: thin pale bar, fades away when full
        RectTransform st = BL(Make("Stamina", root), 146f, 30f, 290f, 14f);
        ui.staminaGroup = st.gameObject.AddComponent<CanvasGroup>();
        Image sl = Img(st, "Label", new Color(0, 0, 0, 0));
        Stretch(sl.rectTransform);
        Image strack = Img(st, "Track", new Color(0.05f, 0.05f, 0.06f, 0.85f));
        BL(strack.rectTransform, 0f, 4f, 290f, 4f);
        Image sfill = Img(strack.transform, "Fill", new Color(0.78f, 0.82f, 0.86f, 0.95f));
        ui.stFill = sfill.rectTransform; FillRect(ui.stFill);
        Image sshine = Img(sfill.transform, "Shine", new Color(1f, 1f, 1f, 0.25f));
        RectTransform ss = sshine.rectTransform; ss.anchorMin = new Vector2(0f, 0.5f); ss.anchorMax = Vector2.one; ss.offsetMin = ss.offsetMax = Vector2.zero;
    }

    private static void FillRect(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0f, 0.5f);
        r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
    }

    // ------------------------------------------------------------------ subtitles (bottom centre, also shown during cinematics)
    private static void BuildSubtitles(TLCCanvas ui, Transform t)
    {
        RectTransform root = Make("Subtitles", t);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f); root.pivot = new Vector2(0.5f, 0f);
        root.sizeDelta = new Vector2(1300f, 60f); root.anchoredPosition = new Vector2(0f, 96f);
        ui.subtitleGroup = root.gameObject.AddComponent<CanvasGroup>();
        ui.subtitleGroup.alpha = 0f; ui.subtitleGroup.interactable = false; ui.subtitleGroup.blocksRaycasts = false;
        ui.subtitleBack = Img(root, "Back", new Color(0f, 0f, 0f, 0.8f));
        ui.subtitleBack.sprite = Pic("Soft_Shade");
        ui.subtitleBack.rectTransform.anchorMin = ui.subtitleBack.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        ui.subtitleBack.rectTransform.sizeDelta = new Vector2(600f, 52f);
        ui.subtitleText = Txt(root, "Text", "", 31, new Color(0.96f, 0.93f, 0.88f), TextAnchor.MiddleCenter, FontStyle.Normal, true);
        Stretch(ui.subtitleText.rectTransform);
    }

    // ------------------------------------------------------------------ controls screen (first start + F1)
    private static void BuildControls(TLCCanvas ui, Transform panels)
    {
        RectTransform p = Panel(panels, "ControlsPanel");
        ui.controlsPanel = p.gameObject;
        const float W = 1100f, H = 852f;
        RectTransform win = Window(p, W, H);
        Heading(win, "controls", "CONTROLS", 0f, 14f, W, 70f, 50);
        string[,] keys =
        {
            { "W A S D", "Walk" }, { "SHIFT", "Run (uses stamina)" }, { "CTRL", "Crouch" }, { "SPACE", "Jump" }, { "MOUSE", "Look around" }, { "Q", "Look behind you while you run" },
            { "E", "Use / open / pick up / hide" }, { "G", "Drop the item in your hand" }, { "F", "Headlamp on / off" },
            { "LEFT CLICK", "Taser (when you have it)" }, { "TAB", "Journal: objectives, items, notes, map" },
            { "ESC", "Pause menu: save, load, settings" }, { "F1", "This screen" },
        };
        float y = 110f;
        for (int i = 0; i < keys.GetLength(0); i++)
        {
            Image row = Img(win, "Row_" + i, i % 2 == 0 ? Gray : new Color(0f, 0f, 0f, 0f));
            Place(row.rectTransform, 80f, y, W - 160f, 44f);
            Text k = Txt(row.transform, "Key", keys[i, 0], 25, Bone, TextAnchor.MiddleLeft);
            Place(k.rectTransform, 20f, 0f, 260f, 44f);
            Text d = Txt(row.transform, "What", keys[i, 1], 24, Dim, TextAnchor.MiddleLeft);
            Place(d.rectTransform, 300f, 0f, W - 160f - 320f, 44f);
            if (keys[i, 0] == "F1") ui.controlsKeyRow = row.gameObject;
            y += 46f;
        }
        Text tip = Txt(win, "Tip", "Hide in lockers, under beds and tables when you hear him. A hidden player cannot be seen - unless he watched you hide.", 20, Dim, TextAnchor.MiddleLeft);
        Place(tip.rectTransform, 100f, y + 8f, W - 140f, 30f);
        ui.controlsContinue = Btn(win, "ContinueButton", "CONTINUE", 30, out _, true);
        Place((RectTransform)ui.controlsContinue.transform, 40f, H - 78f, 300f, 52f);
    }

    // ------------------------------------------------------------------ objective + toasts (top-right)
    private static void BuildTopRight(TLCCanvas ui, Transform t)
    {
        RectTransform tr = Make("TopRight", t);
        tr.anchorMin = tr.anchorMax = new Vector2(1f, 1f); tr.pivot = new Vector2(1f, 1f);
        tr.anchoredPosition = new Vector2(-24f, -24f); tr.sizeDelta = new Vector2(600f, 1000f);
        VerticalLayoutGroup v = tr.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 14f; v.childAlignment = TextAnchor.UpperRight;
        v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        ui.topRight = tr;

        // (wider than its words: the shade is soft on the left, and white walls in the light of the headlamp swallowed the first word)
        Image obj = Img(tr, "ObjectivePanel", new Color(0f, 0f, 0f, 0.94f));
        obj.sprite = Pic("Side_Shade");
        VerticalLayoutGroup ov = obj.gameObject.AddComponent<VerticalLayoutGroup>();
        ov.padding = new RectOffset(190, 18, 12, 14); ov.spacing = 1f;
        ov.childControlWidth = true; ov.childControlHeight = true; ov.childForceExpandWidth = true; ov.childForceExpandHeight = false;
        Image accent = Edge(obj.transform, "Accent", Blood, new Vector2(1, 0), new Vector2(1, 1), new Vector2(3, 0), new Vector2(-1.5f, 0));
        accent.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        ui.objectivePanel = obj.gameObject;
        ui.objHeader = Txt(obj.transform, "Header", "OBJECTIVE", 19, Blood, TextAnchor.UpperRight, FontStyle.Normal, true);
        ui.objBody = Txt(obj.transform, "Objective", "Survive.", 25, Bone, TextAnchor.UpperRight, FontStyle.Normal, true);
        ui.objKeys = Txt(obj.transform, "Keys", "TAB  journal      ESC  menu", 19, Dim, TextAnchor.UpperRight, FontStyle.Normal, true);

        Image toast = Img(tr, "ToastTemplate", new Color(0f, 0f, 0f, 0.80f));
        toast.sprite = Pic("Side_Shade");
        toast.gameObject.AddComponent<CanvasGroup>();
        VerticalLayoutGroup tv = toast.gameObject.AddComponent<VerticalLayoutGroup>();
        tv.padding = new RectOffset(190, 18, 9, 11); tv.spacing = 1f;
        tv.childControlWidth = true; tv.childControlHeight = true; tv.childForceExpandWidth = true; tv.childForceExpandHeight = false;
        Image stripe = Edge(toast.transform, "Stripe", Blood, new Vector2(1, 0), new Vector2(1, 1), new Vector2(3, 0), new Vector2(-1.5f, 0));
        stripe.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        TLCRefs refs = toast.gameObject.AddComponent<TLCRefs>();
        refs.texts = new[] { Txt(toast.transform, "Title", "TITLE", 19, Blood, TextAnchor.UpperRight, FontStyle.Normal, true), Txt(toast.transform, "Text", "Text", 24, Bone, TextAnchor.UpperRight, FontStyle.Normal, true) };
        Image photo = Img(toast.transform, "Picture", Color.white);       // the photograph of an achievement
        photo.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        photo.rectTransform.anchorMin = photo.rectTransform.anchorMax = photo.rectTransform.pivot = new Vector2(0f, 0.5f);
        photo.rectTransform.sizeDelta = new Vector2(104f, 104f); photo.rectTransform.anchoredPosition = new Vector2(130f, 0f);
        photo.gameObject.SetActive(false);
        toast.gameObject.AddComponent<LayoutElement>();
        refs.images = new[] { stripe, photo };
        toast.gameObject.SetActive(false);
        ui.toastTemplate = toast.gameObject;
    }

    private static void BuildAIPanel(TLCCanvas ui, Transform t)
    {
        Image bg = Img(t, "AIPanel", new Color(0f, 0f, 0f, 0.75f));
        Place(bg.rectTransform, 10f, 10f, 430f, 300f);
        ui.aiPanel = bg.gameObject;
        ui.aiText = Txt(bg.transform, "Text", "", 17, Bone);
        Stretch(ui.aiText.rectTransform);
        ui.aiText.rectTransform.offsetMin = new Vector2(12f, 8f); ui.aiText.rectTransform.offsetMax = new Vector2(-8f, -8f);
    }

    // ------------------------------------------------------------------ pause
    private static void BuildPause(TLCCanvas ui, Transform panels)
    {
        RectTransform p = Panel(panels, "PausePanel");
        ui.pausePanel = p.gameObject;
        Image dim = Img(p, "Dim", new Color(0f, 0f, 0f, 0.42f), true);
        Stretch(dim.rectTransform);
        Image shade = Img(p, "Shade", new Color(1f, 1f, 1f, 0.96f));
        shade.sprite = Pic("Menu_Shade");
        Stretch(shade.rectTransform);
        RectTransform win = Make("Window", p);
        win.anchorMin = new Vector2(0f, 0f); win.anchorMax = new Vector2(0f, 1f); win.pivot = new Vector2(0f, 0.5f);
        win.sizeDelta = new Vector2(900f, 0f); win.anchoredPosition = new Vector2(125f, 0f);

        Text title = Txt(win, "Title", "PAUSED", 92, Bone, TextAnchor.LowerLeft, FontStyle.Normal, true);
        title.horizontalOverflow = HorizontalWrapMode.Overflow;
        Place(title.rectTransform, 0f, 96f, 700f, 120f);
        Image red = Img(win, "LineRed", Blood); Place(red.rectTransform, 4f, 224f, 72f, 3f);
        Image line = Img(win, "Line", new Color(1f, 1f, 1f, 0.16f)); Place(line.rectTransform, 76f, 225f, 480f, 1.5f);
        ui.pauseObjective = Txt(win, "Objective", "", 25, Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
        Place(ui.pauseObjective.rectTransform, 4f, 242f, 620f, 80f);

        string[] labels = { "RESUME", "SAVE GAME", "LOAD GAME", "JOURNAL", "ACHIEVEMENTS", "OPTIONS", "MAIN MENU", "QUIT" };
        ui.pauseButtons = new Button[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            ui.pauseButtons[i] = Btn(win, "Button_" + labels[i].Replace(' ', '_'), labels[i], 40, out Text l, true);
            l.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            Place((RectTransform)ui.pauseButtons[i].transform, -12f, 372f + i * 66f, 560f, 58f);
            ui.pauseButtons[i].GetComponent<TLCButtonFX>().step = 20f;
        }
    }

    // ------------------------------------------------------------------ save / load
    private static void BuildSlots(TLCCanvas ui, Transform panels)
    {
        RectTransform p = Panel(panels, "SaveLoadPanel");
        ui.slotsPanel = p.gameObject;
        const float W = 1000f, H = 760f;
        RectTransform win = Window(p, W, H);
        ui.headingSave = Heading(win, "save_game", "SAVE GAME", 0f, 20f, W, 70f, 50);
        ui.headingLoad = Heading(win, "load_game", "LOAD GAME", 0f, 20f, W, 70f, 50);

        RectTransform list = Make("Slots", win);
        Place(list, 40f, 110f, W - 80f, 430f);
        VerticalLayoutGroup v = list.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 12f; v.childControlWidth = true; v.childControlHeight = false; v.childForceExpandWidth = true; v.childForceExpandHeight = false;

        ui.slotRows = new TLCCanvas.SlotRow[SaveSlots.SlotCount + 1];
        for (int s = 0; s <= SaveSlots.SlotCount; s++)
        {
            TLCCard card = Card(list, s == 0 ? "Slot_Autosave" : "Slot_" + s);
            RectTransform row = card.GetComponent<RectTransform>();
            row.sizeDelta = new Vector2(0f, 92f);
            Image badgeBg = Img(row, "Badge", new Color(0f, 0f, 0f, 0f));
            Place(badgeBg.rectTransform, 22f, 16f, 60f, 60f);
            Text badge = Txt(badgeBg.transform, "Number", s == 0 ? "A" : s.ToString(), 44, Blood, TextAnchor.MiddleCenter);
            Stretch(badge.rectTransform);
            Text label = Txt(row, "Label", "Empty slot", 30, Bone, TextAnchor.UpperLeft, FontStyle.Bold);
            Place(label.rectTransform, 100f, 8f, 600f, 36f);
            Text details = Txt(row, "Details", "", 19, Dim);
            Place(details.rectTransform, 100f, 48f, 600f, 36f);
            Button b = Btn(row, "Button", "SAVE", 26, out Text bl);
            RectTransform br = (RectTransform)b.transform;
            br.anchorMin = br.anchorMax = new Vector2(1f, 0.5f); br.pivot = new Vector2(1f, 0.5f);
            br.sizeDelta = new Vector2(180f, 56f); br.anchoredPosition = new Vector2(-20f, 0f);
            ui.slotRows[s] = new TLCCanvas.SlotRow { root = card.gameObject, card = card, badge = badge, label = label, details = details, button = b, buttonLabel = bl };
        }
        ui.slotsNote = Txt(win, "Note", "Loading discards anything you have not saved.", 19, Dim);
        Place(ui.slotsNote.rectTransform, 40f, 560f, W - 80f, 30f);
        ui.slotsMessage = Txt(win, "Message", "", 24, Gold, TextAnchor.MiddleRight);
        Place(ui.slotsMessage.rectTransform, 320f, H - 84f, W - 360f, 60f);
        ui.slotsBack = BackButton(win, W, H);
    }

    // ------------------------------------------------------------------ settings
    private static void BuildSettings(TLCCanvas ui, Transform panels)
    {
        RectTransform p = Panel(panels, "SettingsPanel");
        ui.settingsPanel = p.gameObject;
        const float W = 900f, H = 950f;
        RectTransform win = Window(p, W, H);
        Heading(win, "settings", "OPTIONS", 0f, 14f, W, 70f, 50);
        string[] names = { "Master Volume", "Brightness", "Camera Effects (head-bob)", "Mouse Sensitivity" };
        float x = 60f, y = 100f, lw = 300f, sw = W - 120f - lw - 110f;
        ui.settingRows = new TLCCanvas.SettingRow[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            TLCCard card = Card(win, "Row_" + names[i].Split(' ')[0] + (i == 2 ? "Effects" : ""));
            Place((RectTransform)card.transform, x - 20f, y - 8f, lw + sw + 140f, 58f);
            Text label = Txt(card.transform, "Label", names[i], 24, Bone, TextAnchor.MiddleLeft);
            Place(label.rectTransform, 20f, 8f, lw, 40f);
            Slider s = MakeSlider(card.transform, 20f + lw, 14f, sw, 30f);
            Text value = Txt(card.transform, "Value", "", 24, Bone, TextAnchor.MiddleLeft);
            Place(value.rectTransform, 20f + lw + sw + 20f, 8f, 100f, 40f);
            ui.settingRows[i] = new TLCCanvas.SettingRow { label = label, slider = s, value = value };
            y += 66f;
        }

        // ---- GRAPHICS: quality level, FPS limit, VSync, display mode, resolution  ( <  value  > )
        Text gHead = Txt(win, "GraphicsHeading", "GRAPHICS", 28, Blood, TextAnchor.MiddleLeft, FontStyle.Bold);
        Place(gHead.rectTransform, x - 10f, y + 2f, 400f, 40f);
        y += 48f;
        string[] gNames = { "Graphics Quality", "FPS Limit", "VSync", "Display Mode", "Resolution", "Subtitles" };
        ui.graphicsRows = new TLCCanvas.OptionRow[gNames.Length];
        float rowW = lw + sw + 140f;
        for (int i = 0; i < gNames.Length; i++)
        {
            TLCCard card = Card(win, "Gfx_" + gNames[i].Replace(" ", ""));
            Place((RectTransform)card.transform, x - 20f, y - 8f, rowW, 58f);
            Text label = Txt(card.transform, "Label", gNames[i], 24, Bone, TextAnchor.MiddleLeft);
            Place(label.rectTransform, 20f, 8f, lw, 40f);
            Button prev = Btn(card.transform, "Prev", "<", 30, out _);
            Place((RectTransform)prev.transform, 20f + lw, 6f, 56f, 44f);
            Text value = Txt(card.transform, "Value", "", 23, Gold, TextAnchor.MiddleCenter);
            Place(value.rectTransform, 20f + lw + 62f, 8f, rowW - lw - 20f - 62f * 2f - 20f, 40f);
            Button next = Btn(card.transform, "Next", ">", 30, out _);
            Place((RectTransform)next.transform, rowW - 20f - 56f, 6f, 56f, 44f);
            ui.graphicsRows[i] = new TLCCanvas.OptionRow { label = label, value = value, prev = prev, next = next };
            y += 64f;
        }
        ui.graphicsInfo = Txt(win, "GraphicsInfo", "", 19, Dim, TextAnchor.MiddleLeft);
        Place(ui.graphicsInfo.rectTransform, 40f, y - 4f, W - 80f, 28f);
        y += 30f;

        ui.settingsReset = WindowButton(win, "ResetButton", "RESET TO DEFAULT", W - 340f, H - 78f, 300f, 50f, 26);
        Text info = Txt(win, "Info", "Settings are saved automatically.  AUTO quality adjusts itself if the game runs slowly.", 19, Dim, TextAnchor.MiddleLeft);
        Place(info.rectTransform, 40f, y + 6f, W - 80f, 28f);
        ui.settingsBack = BackButton(win, W, H);
    }

    // ------------------------------------------------------------------ achievements
    private static void BuildAchievements(TLCCanvas ui, Transform panels)
    {
        RectTransform p = Panel(panels, "AchievementsPanel");
        ui.achievementsPanel = p.gameObject;
        const float W = 1240f, H = 900f;
        RectTransform win = Window(p, W, H);
        Heading(win, "achievements", "ACHIEVEMENTS", 0f, 16f, W, 70f, 50);
        ui.achSummary = Txt(win, "Summary", "", 24, Dim, TextAnchor.LowerRight);
        Place(ui.achSummary.rectTransform, W * 0.4f, 40f, W * 0.6f - 40f, 40f);
        Image barBg = Img(win, "ProgressBar", new Color(1f, 1f, 1f, 0f));
        Place(barBg.rectTransform, 40f, 84f, W - 80f, 3f);
        Image fill = Img(barBg.transform, "Fill", Blood);
        fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        ui.achBarFill = fill.rectTransform;
        float vwid = W - 60f, colW = (vwid - 34f) * 0.5f;
        Scroll(win, "List", 40f, 112f, vwid - 20f, H - 212f, out RectTransform content, 2, new Vector2(colW - 8f, 112f));
        ui.achContent = content;

        TLCCard cell = Card(content, "AchievementTemplate");
        RectTransform c = (RectTransform)cell.transform;
        TLCRefs refs = cell.gameObject.AddComponent<TLCRefs>();
        Image pic = Img(c, "Picture", Color.white); Place(pic.rectTransform, 3f, 0f, 112f, 112f);      // a photograph of the thing (Resources/Achievements)
        pic.preserveAspect = true;
        colW -= 8f;
        Text title = Txt(c, "Title", "Title", 28, Bone); Place(title.rectTransform, 132f, 9f, colW - 150f, 36f);
        Text desc = Txt(c, "Description", "", 20, Dim); Place(desc.rectTransform, 132f, 45f, colW - 150f, 30f);
        desc.verticalOverflow = VerticalWrapMode.Truncate;
        Text chip = Txt(c, "State", "LOCKED", 17, Dim, TextAnchor.MiddleLeft); Place(chip.rectTransform, 132f, 78f, 120f, 24f);
        Text date = Txt(c, "Date", "", 17, Dim, TextAnchor.MiddleRight); Place(date.rectTransform, colW - 170f, 78f, 154f, 24f);
        Image pb = Img(c, "ProgressBar", new Color(1f, 1f, 1f, 0.14f)); Place(pb.rectTransform, 232f, 89f, colW - 332f, 3f);
        Image pf = Img(pb.transform, "Fill", Blood);
        pf.rectTransform.anchorMin = Vector2.zero; pf.rectTransform.anchorMax = new Vector2(0.5f, 1f); pf.rectTransform.offsetMin = pf.rectTransform.offsetMax = Vector2.zero;
        Text pt = Txt(c, "ProgressText", "", 18, Dim, TextAnchor.MiddleRight); Place(pt.rectTransform, colW - 90f, 78f, 74f, 24f);
        refs.texts = new[] { title, chip, desc, date, pt };
        refs.images = new[] { pb, pic };
        refs.rects = new[] { pf.rectTransform };
        refs.card = cell;
        cell.gameObject.SetActive(false);
        ui.achTemplate = cell.gameObject;
        ui.achBack = BackButton(win, W, H);
    }

    // ------------------------------------------------------------------ journal
    private static void BuildJournal(TLCCanvas ui, Transform panels)
    {
        RectTransform p = Panel(panels, "JournalPanel");
        ui.journalPanel = p.gameObject;
        const float W = 1400f, H = 900f;
        RectTransform win = Window(p, W, H);
        Heading(win, "journal", "JOURNAL", 0f, 10f, W, 70f, 50);
        string[] tabs = { "OBJECTIVES", "ITEMS", "NOTES", "STATISTICS", "MAP", "HIS CARDS" };
        float tw = 210f, tx = (W - tabs.Length * (tw + 10f)) * 0.5f;
        ui.journalTabs = new Button[tabs.Length];
        for (int i = 0; i < tabs.Length; i++)
            ui.journalTabs[i] = WindowButton(win, "Tab_" + tabs[i], tabs[i], tx + i * (tw + 10f), 92f, tw, 48f, 26);

        float bx = 40f, by = 160f, bw = W - 80f, bh = H - 260f;
        ui.journalPages = new GameObject[6];

        // objectives
        RectTransform po = Make("Page_Objectives", win); Place(po, bx, by, bw, bh);
        ui.journalPages[0] = po.gameObject;
        Scroll(po, "List", 0f, 0f, bw, bh, out RectTransform oc, 0, default, 6f);
        ui.jObjContent = oc;
        Image orow = Img(oc, "ObjectiveTemplate", Gray);
        orow.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;
        TLCRefs orefs = orow.gameObject.AddComponent<TLCRefs>();
        Text ost = Txt(orow.transform, "State", "OPEN", 18, Blood, TextAnchor.MiddleLeft, FontStyle.Bold);
        ost.fontSize = 20; ost.rectTransform.anchorMin = new Vector2(0f, 0f); ost.rectTransform.anchorMax = new Vector2(0f, 1f); ost.rectTransform.pivot = new Vector2(0f, 0.5f);
        ost.rectTransform.sizeDelta = new Vector2(110f, 0f); ost.rectTransform.anchoredPosition = new Vector2(16f, 0f);
        Text otx = Txt(orow.transform, "Title", "", 24, Bone, TextAnchor.MiddleLeft);
        Stretch(otx.rectTransform); otx.rectTransform.offsetMin = new Vector2(130f, 0f); otx.rectTransform.offsetMax = new Vector2(-16f, 0f);
        orefs.texts = new[] { ost, otx }; orefs.images = new[] { orow };
        orow.gameObject.SetActive(false);
        ui.jObjTemplate = orow.gameObject;
        ui.jObjMore = Txt(oc, "MoreToDiscover", "", 19, Dim);
        ui.jObjMore.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

        // items
        RectTransform pi = Make("Page_Items", win); Place(pi, bx, by, bw, bh);
        ui.journalPages[1] = pi.gameObject;
        ui.jItemsInHand = Txt(pi, "InHand", "", 24, Bone); Place(ui.jItemsInHand.rectTransform, 0f, 0f, bw, 36f);
        BuildListAndDetail(pi, bw, bh, "Items", out ui.jItemsContent, out ui.jItemTemplate, out ui.jItemsEmpty, out ui.jItemName, out ui.jItemDesc, out ui.jItemFoot);

        // notes
        RectTransform pn = Make("Page_Notes", win); Place(pn, bx, by, bw, bh);
        ui.journalPages[2] = pn.gameObject;
        ui.jNotesCounts = Txt(pn, "Counts", "", 24, Bone); Place(ui.jNotesCounts.rectTransform, 0f, 0f, bw, 36f);
        BuildListAndDetail(pn, bw, bh, "Notes", out ui.jNotesContent, out ui.jNoteTemplate, out ui.jNotesEmpty, out ui.jNoteHeading, out ui.jNoteText, out _);

        // statistics
        RectTransform ps = Make("Page_Statistics", win); Place(ps, bx, by, bw, bh);
        ui.journalPages[3] = ps.gameObject;
        Scroll(ps, "List", 0f, 0f, bw, bh, out RectTransform sc, 0, default, 4f);
        ui.jStatsContent = sc;
        ui.jStatTemplate = StatRow(sc, "StatTemplate", 520f, 42f);

        // map: the three floors side by side, every room with its state
        RectTransform pm = Make("Page_Map", win); Place(pm, bx, by, bw, bh);
        ui.journalPages[4] = pm.gameObject;
        string[] floors = { "FIRST FLOOR", "GROUND FLOOR", "BASEMENT" };
        float cw = (bw - 40f) / 3f;
        ui.mapColumns = new Text[3];
        for (int i = 0; i < 3; i++)
        {
            Image col = Img(pm, "Floor_" + i, CardBg);
            Place(col.rectTransform, i * (cw + 20f), 0f, cw, bh - 50f);
            Image bar = Img(col.transform, "Bar", Rust);
            Place(bar.rectTransform, 0f, 0f, cw, 2f);
            Text head = Txt(col.transform, "Title", floors[i], 24, Blood, TextAnchor.UpperLeft, FontStyle.Bold);
            Place(head.rectTransform, 18f, 14f, cw - 36f, 34f);
            ui.mapColumns[i] = Txt(col.transform, "Rooms", "", 23, Bone);
            Place(ui.mapColumns[i].rectTransform, 18f, 58f, cw - 36f, bh - 120f);
        }
        ui.mapLegend = Txt(pm, "Legend", "", 18, Dim);
        Place(ui.mapLegend.rectTransform, 0f, bh - 40f, bw, 34f);

        // the joker's cards: the hand on the right, the chosen one big on the left
        RectTransform pk = Make("Page_Cards", win); Place(pk, bx, by, bw, bh);
        ui.journalPages[5] = pk.gameObject;
        RawImage big = Make("BigCard", pk).gameObject.AddComponent<RawImage>(); big.raycastTarget = false; Place(big.rectTransform, 20f, 0f, 414f, 580f); ui.jCardBig = big;
        ui.jCardName = Txt(pk, "CardName", "", 26, Bone, TextAnchor.UpperCenter); Place(ui.jCardName.rectTransform, 0f, 590f, 454f, 36f);
        ui.jCardSlots = new RawImage[JokerCards.Count]; ui.jCardButtons = new Button[JokerCards.Count];
        const float kw = 134f, kh = 187.6f, gx = 22f, gy = 16f; float kx = bw - 5f * kw - 4f * gx - 24f;
        for (int i = 0; i < JokerCards.Count; i++)
        {
            RawImage k = Make("Card_" + (i + 1), pk).gameObject.AddComponent<RawImage>(); Place(k.rectTransform, kx + (i % 5) * (kw + gx), (i / 5) * (kh + gy), kw, kh);
            Button b = k.gameObject.AddComponent<Button>(); b.targetGraphic = k; ColorBlock cb = b.colors; cb.normalColor = new Color(0.80f, 0.78f, 0.76f); cb.highlightedColor = Color.white; cb.selectedColor = Color.white; cb.pressedColor = new Color(0.7f, 0.65f, 0.6f); cb.disabledColor = new Color(0.30f, 0.28f, 0.27f, 0.55f); cb.fadeDuration = 0.12f; b.colors = cb;
            ui.jCardSlots[i] = k; ui.jCardButtons[i] = b;
        }
        ui.jCardHint = Txt(pk, "CardHint", "", 20, Dim, TextAnchor.UpperCenter); Place(ui.jCardHint.rectTransform, kx, 3f * (kh + gy) + 4f, 5f * kw + 4f * gx, 30f);

        Text close = Txt(win, "CloseHint", "TAB  close", 19, Dim);
        Place(close.rectTransform, W - 240f, H - 68f, 200f, 34f); close.alignment = TextAnchor.MiddleRight;
        ui.journalBack = BackButton(win, W, H);
    }

    private static void BuildListAndDetail(RectTransform page, float bw, float bh, string what, out RectTransform content, out GameObject template,
                                           out Text empty, out Text heading, out Text body, out Text foot)
    {
        Scroll(page, "List", 0f, 50f, 440f, bh - 50f, out content, 0, default, 6f);
        Button b = Btn(content, "EntryTemplate", "Entry", 24, out _, true);
        b.gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;
        b.gameObject.SetActive(false);
        template = b.gameObject;
        empty = Txt(page, "Empty", what == "Items" ? "You have not picked anything up yet." : "You have not read any notes yet. Look for papers on desks, walls and bodies.", 19, Dim);
        Place(empty.rectTransform, 0f, 50f, 440f, 80f);

        Image detail = Img(page, "Detail", Gray);
        Place(detail.rectTransform, 470f, 50f, bw - 470f, bh - 50f);
        heading = Txt(detail.transform, "Heading", "", 30, Bone, TextAnchor.UpperLeft, FontStyle.Bold);
        Place(heading.rectTransform, 24f, 20f, bw - 470f - 48f, 44f);
        body = Txt(detail.transform, "Text", "", 24, Bone);
        Place(body.rectTransform, 24f, 76f, bw - 470f - 48f, bh - 50f - 150f);
        foot = Txt(detail.transform, "Footer", "", 19, Dim);
        Place(foot.rectTransform, 24f, bh - 50f - 60f, bw - 470f - 48f, 40f);
    }

    private static GameObject StatRow(Transform parent, string name, float labelW, float h)
    {
        Image row = Img(parent, name, Gray);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = h;
        TLCRefs r = row.gameObject.AddComponent<TLCRefs>();
        Text l = Txt(row.transform, "Label", "", 24, Bone, TextAnchor.MiddleLeft);
        l.rectTransform.anchorMin = new Vector2(0f, 0f); l.rectTransform.anchorMax = new Vector2(0f, 1f); l.rectTransform.pivot = new Vector2(0f, 0.5f);
        l.rectTransform.sizeDelta = new Vector2(labelW, 0f); l.rectTransform.anchoredPosition = new Vector2(20f, 0f);
        Text v = Txt(row.transform, "Value", "", 24, Bone, TextAnchor.MiddleLeft, FontStyle.Bold);
        Stretch(v.rectTransform); v.rectTransform.offsetMin = new Vector2(labelW + 20f, 0f); v.rectTransform.offsetMax = new Vector2(-20f, 0f);
        r.texts = new[] { l, v }; r.images = new[] { row };
        row.gameObject.SetActive(false);
        return row.gameObject;
    }

    // ------------------------------------------------------------------ confirm
    private static void BuildConfirm(TLCCanvas ui, Transform panels)
    {
        RectTransform p = Panel(panels, "ConfirmPanel");
        ui.confirmPanel = p.gameObject;
        const float W = 700f, H = 300f;
        RectTransform win = Window(p, W, H);
        ui.confirmQuestion = Txt(win, "Question", "", 42, Bone, TextAnchor.MiddleCenter);
        Place(ui.confirmQuestion.rectTransform, 0f, 34f, W, 60f);
        ui.confirmInfo = Txt(win, "Info", "", 24, Dim, TextAnchor.MiddleCenter);
        Place(ui.confirmInfo.rectTransform, 40f, 100f, W - 80f, 60f);
        ui.confirmYes = WindowButton(win, "YesButton", "YES", 80f, H - 100f, 240f, 60f, 32);
        ui.confirmNo = WindowButton(win, "NoButton", "NO", W - 320f, H - 100f, 240f, 60f, 32);
    }

    // ------------------------------------------------------------------ ending summary
    private static void BuildSummary(TLCCanvas ui, Transform t)
    {
        Image bg = Img(t, "EndingSummary", new Color(0f, 0f, 0f, 0.97f), true);
        Stretch(bg.rectTransform);
        ui.summaryPanel = bg.gameObject;
        RectTransform c = Make("Content", bg.transform);
        Center(c, 0f, 0f, 1300f, 1080f);
        ui.sumTitle = Txt(c, "Title", "", 104, Bone, TextAnchor.MiddleCenter); Place(ui.sumTitle.rectTransform, 0f, 40f, 1300f, 120f);
        Image sl = Img(c, "Line", Rust); Place(sl.rectTransform, 500f, 168f, 300f, 2f);
        ui.sumTagline = Txt(c, "Tagline", "", 30, Blood, TextAnchor.MiddleCenter); Place(ui.sumTagline.rectTransform, 0f, 178f, 1300f, 44f);
        ui.sumDesc = Txt(c, "Description", "", 25, Bone, TextAnchor.UpperCenter); Place(ui.sumDesc.rectTransform, 30f, 230f, 1240f, 104f);
        ui.sumReason = Txt(c, "Reason", "", 20, Dim, TextAnchor.MiddleCenter); Place(ui.sumReason.rectTransform, 60f, 336f, 1180f, 34f);
        RectTransform rows = Make("Statistics", c);
        Place(rows, 270f, 386f, 760f, 480f);
        VerticalLayoutGroup v = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 2f; v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        ui.sumRows = rows;
        ui.sumRowTemplate = StatRow(rows, "RowTemplate", 340f, 37f);
        ui.sumNewAch = Txt(c, "NewAchievements", "", 21, Gold, TextAnchor.UpperCenter); Place(ui.sumNewAch.rectTransform, 150f, 832f, 1000f, 84f);
        ui.sumContinue = Btn(bg.transform, "ContinueButton", "CONTINUE", 32, out _);
        RectTransform br = (RectTransform)ui.sumContinue.transform;
        br.anchorMin = br.anchorMax = new Vector2(0.5f, 0f); br.pivot = new Vector2(0.5f, 0f); br.sizeDelta = new Vector2(340f, 62f); br.anchoredPosition = new Vector2(0f, 38f);
    }

    // ------------------------------------------------------------------ keypad
    private static void BuildKeypad(TLCCanvas ui, Transform t)
    {
        RectTransform root = Panel(t, "Keypad");
        ui.keypadPanel = root.gameObject;
        Image dim = Img(root, "Dim", new Color(0f, 0f, 0f, 0.55f), true);
        Stretch(dim.rectTransform);
        // a real machine: a worn steel plate, a small orange display, rubber keys
        const float W = 432f, H = 720f;
        Image panel = Img(root, "Panel", Color.white, true);
        panel.sprite = Pic("Pad_Plate");
        Center(panel.rectTransform, 0f, 0f, W, H);
        RectTransform pr = panel.rectTransform;
        Image disp = Img(pr, "Display", Color.white);
        disp.sprite = Pic("Pad_Glass");
        Place(disp.rectTransform, 46f, 62f, 340f, 92f);
        ui.keypadDisplay = Txt(disp.transform, "Text", "_ _ _ _", 46, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        Stretch(ui.keypadDisplay.rectTransform);
        string[] labels = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "ENT" };
        ui.keypadButtons = new Button[labels.Length];
        const float bw = 104f, bh = 96f, gap = 14f, left = 46f, top = 184f;
        for (int i = 0; i < labels.Length; i++)
        {
            int row = i / 3, col = i % 3;
            bool special = labels[i] == "C" || labels[i] == "ENT";
            Button b = Btn(pr, "Key_" + labels[i], labels[i], special ? 25 : 40, out Text face);
            face.color = labels[i] == "C" ? new Color(0.72f, 0.16f, 0.1f) : labels[i] == "ENT" ? new Color(0.42f, 0.62f, 0.36f) : new Color(0.78f, 0.75f, 0.69f);
            Place((RectTransform)b.transform, left + col * (bw + gap), top + row * (bh + gap), bw, bh);
            Plate(b, 1f);
            ColorBlock cb = b.colors;
            cb.normalColor = cb.selectedColor = new Color(0.8f, 0.8f, 0.8f, 1f); cb.highlightedColor = Color.white; cb.pressedColor = new Color(0.42f, 0.4f, 0.38f, 1f);
            b.colors = cb;
            ((Image)b.targetGraphic).sprite = Pic("Pad_Key");
            ui.keypadButtons[i] = b;
        }
        ui.keypadExit = Btn(pr, "ExitButton", "STEP BACK", 21, out _);
        Plate(ui.keypadExit, 0.02f);
        Place((RectTransform)ui.keypadExit.transform, 116f, 640f, 200f, 44f);
    }

    // ------------------------------------------------------------------ death message
    private static void BuildDeath(TLCCanvas ui, Transform t)
    {
        RectTransform root = Panel(t, "DeathMessage");
        ui.deathGroup = root.gameObject.AddComponent<CanvasGroup>();
        ui.deathGroup.blocksRaycasts = false;
        ui.deathTitle = Txt(root, "Title", "", 110, new Color(0.78f, 0.08f, 0.06f), TextAnchor.MiddleCenter, FontStyle.Normal, true);
        Center(ui.deathTitle.rectTransform, 0f, 65f, 1700f, 110f);
        ui.deathLine = Txt(root, "Line", "", 30, new Color(0.88f, 0.84f, 0.76f), TextAnchor.MiddleCenter, FontStyle.Italic, true);
        Center(ui.deathLine.rectTransform, 0f, -25f, 1700f, 50f);
        ui.deathLives = Txt(root, "Lives", "", 22, new Color(0.72f, 0.06f, 0.05f), TextAnchor.MiddleCenter, FontStyle.Bold, true);
        Center(ui.deathLives.rectTransform, 0f, -87f, 1700f, 34f);
    }

    // ------------------------------------------------------------------ cinematic overlay
    private static void BuildCinematic(TLCCanvas ui, Transform t)
    {
        RectTransform root = Panel(t, "CinematicOverlay");
        ui.cinematic = root.gameObject;
        RawImage blood = Make("Blood", root).gameObject.AddComponent<RawImage>();
        Stretch(blood.rectTransform); blood.raycastTarget = false; blood.color = new Color(1f, 1f, 1f, 0f);
        ui.cineBlood = blood;
        ui.cineRed = Img(root, "RedFlash", new Color(0.55f, 0f, 0f, 0f)); Stretch(ui.cineRed.rectTransform);

        RawImage lt = Make("EyelidTop", root).gameObject.AddComponent<RawImage>();
        lt.raycastTarget = false;
        lt.rectTransform.anchorMin = new Vector2(0f, 1f); lt.rectTransform.anchorMax = new Vector2(1f, 1f); lt.rectTransform.pivot = new Vector2(0.5f, 1f);
        lt.rectTransform.sizeDelta = new Vector2(0f, 0f); lt.rectTransform.anchoredPosition = Vector2.zero;
        ui.lidTop = lt;
        RawImage lb = Make("EyelidBottom", root).gameObject.AddComponent<RawImage>();
        lb.raycastTarget = false; lb.uvRect = new Rect(0f, 1f, 1f, -1f);
        lb.rectTransform.anchorMin = new Vector2(0f, 0f); lb.rectTransform.anchorMax = new Vector2(1f, 0f); lb.rectTransform.pivot = new Vector2(0.5f, 0f);
        lb.rectTransform.sizeDelta = new Vector2(0f, 0f); lb.rectTransform.anchoredPosition = Vector2.zero;
        ui.lidBottom = lb;

        ui.cineBlack = Img(root, "Black", Color.black); Stretch(ui.cineBlack.rectTransform);

        Image top = Img(root, "LetterboxTop", Color.black);
        top.rectTransform.anchorMin = new Vector2(0f, 0.89f); top.rectTransform.anchorMax = Vector2.one; top.rectTransform.offsetMin = top.rectTransform.offsetMax = Vector2.zero;
        Image bottom = Img(root, "LetterboxBottom", Color.black);
        bottom.rectTransform.anchorMin = Vector2.zero; bottom.rectTransform.anchorMax = new Vector2(1f, 0.11f); bottom.rectTransform.offsetMin = bottom.rectTransform.offsetMax = Vector2.zero;

        ui.cineSubtitle = Txt(root, "Subtitle", "", 33, Bone, TextAnchor.MiddleCenter, FontStyle.Normal, true);
        RectTransform st = ui.cineSubtitle.rectTransform;
        st.anchorMin = new Vector2(0.08f, 0f); st.anchorMax = new Vector2(0.92f, 0.11f); st.pivot = new Vector2(0.5f, 0.5f);      // in the black bar: readable over every picture
        st.offsetMin = new Vector2(0f, 6f); st.offsetMax = new Vector2(0f, -2f);
        ui.cineTitle = Txt(root, "Title", "", 120, Bone, TextAnchor.MiddleCenter, FontStyle.Normal, true);
        Center(ui.cineTitle.rectTransform, 0f, 70f, 1600f, 130f);
        ui.cineTitleLine = Txt(root, "TitleLine", "", 28, new Color(0.85f, 0.8f, 0.72f), TextAnchor.MiddleCenter, FontStyle.Normal, true);
        Center(ui.cineTitleLine.rectTransform, 0f, -60f, 1300f, 60f);
    }
}
