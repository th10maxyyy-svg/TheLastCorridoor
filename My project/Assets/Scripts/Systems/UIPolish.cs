using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// UI POLISH - the finishing layer on top of the TLC_UI canvas (menus + HUD). Added at runtime by TLCCanvas, so the objects in
/// the Hierarchy / prefab stay exactly as they are:
///   - one typeface for headings, buttons and HUD
///   - panels fade and settle in; the game behind a menu goes out of focus
///   - menus can be used with the keyboard: W/S/A/D or arrows, ENTER to confirm, left/right moves a slider
///   - HUD: key-cap interaction prompt, round crosshair that reacts to usable things, notification with a soft backing,
///     the objective card lights up when it changes
///   - soft interface sounds (UISound)
/// </summary>
[DefaultExecutionOrder(500)]
public class UIPolish : MonoBehaviour
{
    private TLCCanvas ui;
    private static Font heading;
    private static Sprite dot;

    public static Font Heading
    {
        get
        {
            if (heading == null) heading = Resources.Load<Font>("Intro/Oswald");
            return heading != null ? heading : TLCUIFactory.UIFont;
        }
    }

    public void Setup(TLCCanvas canvas)
    {
        ui = canvas;
        foreach (Text t in GetComponentsInChildren<Text>(true)) Typeface(t);

        AddFade(ui.pausePanel); AddFade(ui.slotsPanel); AddFade(ui.settingsPanel); AddFade(ui.achievementsPanel);
        AddFade(ui.journalPanel); AddFade(ui.confirmPanel); AddFade(ui.controlsPanel); AddFade(ui.summaryPanel); AddFade(ui.keypadPanel);

        SetupPrompt();
        SetupNotification();
        if (ui.crosshair != null) ui.crosshair.sprite = Dot;
        if (ui.topRight != null) corner = ui.topRight.gameObject.AddComponent<CanvasGroup>();

        if (ui.controlsPanel != null)
            foreach (Text t in ui.controlsPanel.GetComponentsInChildren<Text>(true))
            {
                if (t.name == "Key") Pad.Label(t, false, true);
                if (t.name == "Tip") t.text = "Hide when you hear him. If he comes to listen, hold SPACE to hold your breath. If he saw you hide, run.";
                if (t.name == "Tip") Pad.Label(t);
            }
        foreach (Text t in GetComponentsInChildren<Text>(true)) if (t.name == "KeyHints" || t.name == "CloseHint") Pad.Label(t, true);
        Pad.Label(ui.objKeys);
    }

    /// <summary>Headings, buttons and labels get the condensed heading font; longer reading text keeps the plain one.</summary>
    private static void Typeface(Text t)
    {
        if (t.font != null && t.font != TLCUIFactory.UIFont) return;
        t.font = Heading;
        if (t.fontStyle == FontStyle.Bold) t.fontStyle = FontStyle.Normal;
        else if (t.fontStyle == FontStyle.BoldAndItalic) t.fontStyle = FontStyle.Italic;
    }

    private static void AddFade(GameObject panel)
    {
        if (panel == null || panel.GetComponent<UIPanelFade>() != null) return;
        Transform window = panel.transform.Find("Window");
        UIPanelFade f = panel.AddComponent<UIPanelFade>();
        f.window = window as RectTransform;
    }

    // ------------------------------------------------------------------ textures
    private static Sprite Dot
    {
        get
        {
            if (dot != null) return dot;
            const int S = 32;
            Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S, S) * 0.5f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(S * 0.5f - d)));
                }
            t.Apply();
            dot = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f));
            dot.hideFlags = HideFlags.HideAndDontSave;
            return dot;
        }
    }

    // ------------------------------------------------------------------ prompt: [ E ]  Open Door
    private RectTransform chip;
    private CanvasGroup chipGroup;
    private Text chipKey;
    private Image chipFace;
    private static string promptKey = "";
    private float promptIn, pressed;

    /// <summary>"Press E to Open Door" becomes the key "E" (drawn as a key cap) and the text "Open Door".</summary>
    public static string SplitPrompt(string prompt)
    {
        promptKey = "";
        if (string.IsNullOrEmpty(prompt) || !prompt.StartsWith("Press E")) return prompt;
        string rest = prompt.Substring(7).TrimStart();
        if (rest.StartsWith("to ")) rest = rest.Substring(3);
        if (rest.Length == 0) rest = "Use";
        promptKey = Pad.UseKey;
        return Pad.Say(char.ToUpper(rest[0]) + rest.Substring(1));
    }

    private void SetupPrompt()
    {
        if (ui.prompt == null) return;
        chip = TLCUIFactory.Make("PromptKey", ui.prompt.transform.parent);
        TLCUIFactory.Center(chip, 0f, 0f, 36f, 36f);
        chipGroup = chip.gameObject.AddComponent<CanvasGroup>();
        chipGroup.blocksRaycasts = false; chipGroup.alpha = 0f;
        Image rim = chip.gameObject.AddComponent<Image>();
        rim.color = new Color(0.88f, 0.84f, 0.78f, 0.9f); rim.raycastTarget = false;
        chipFace = TLCUIFactory.Img(chip, "Face", new Color(0.05f, 0.04f, 0.04f, 0.95f));
        TLCUIFactory.Stretch(chipFace.rectTransform);
        chipFace.rectTransform.offsetMin = new Vector2(2f, 4f); chipFace.rectTransform.offsetMax = new Vector2(-2f, -2f);
        chipKey = TLCUIFactory.Txt(chipFace.transform, "Key", "E", 22, TLCUIFactory.Bone, TextAnchor.MiddleCenter);
        chipKey.font = Heading;
        TLCUIFactory.Stretch(chipKey.rectTransform);
    }

    private void UpdatePrompt(float dt)
    {
        if (ui.prompt == null || chip == null) return;
        bool on = ui.prompt.gameObject.activeInHierarchy;
        promptIn = on ? Mathf.MoveTowards(promptIn, 1f, dt * 7f) : 0f;
        Color c = ui.prompt.color; c.a = promptIn; ui.prompt.color = c;

        bool key = on && promptKey.Length > 0;
        chipGroup.alpha = key ? promptIn : 0f;
        RectTransform pr = ui.prompt.rectTransform;
        Vector2 pos = pr.anchoredPosition;
        pos.x = key ? 24f : 0f;                                           // key cap + text are centred together
        pr.anchoredPosition = pos;
        if (key)
        {
            float w = Mathf.Min(ui.prompt.preferredWidth, pr.rect.width);
            chip.anchoredPosition = new Vector2(pos.x - w * 0.5f - 30f, pos.y);
            if (Pad.Down(KeyCode.E)) pressed = 1f;
            if (chipKey.text != promptKey) chipKey.text = promptKey;
            float wide = promptKey.Length > 1 ? 22f + promptKey.Length * 12f : 36f;             // (SQUARE)
            chip.sizeDelta = new Vector2(wide, 36f);
            chip.anchoredPosition -= new Vector2((wide - 36f) * 0.5f, 0f);
            pressed = Mathf.MoveTowards(pressed, 0f, dt * 6f);
            chip.localScale = Vector3.one * (1f - 0.14f * pressed);
            chipFace.color = Color.Lerp(new Color(0.05f, 0.04f, 0.04f, 0.95f), new Color(0.55f, 0.16f, 0.08f, 1f), pressed);
        }
        if (ui.crosshair != null)
        {
            RectTransform cr = ui.crosshair.rectTransform;
            cr.sizeDelta = Vector2.Lerp(cr.sizeDelta, Vector2.one * (on ? 11f : 5f), 1f - Mathf.Exp(-14f * dt));
            ui.crosshair.color = Color.Lerp(ui.crosshair.color, on ? new Color(1f, 0.95f, 0.88f, 0.95f) : new Color(1f, 1f, 1f, 0.55f), 1f - Mathf.Exp(-14f * dt));
        }
    }

    // ------------------------------------------------------------------ notification
    private Image noteBack;
    private string noteText = "";
    private float noteIn;

    private void SetupNotification()
    {
        if (ui.notification == null) return;
        ui.notification.color = TLCUIFactory.Bone;
        noteBack = TLCUIFactory.Img(ui.notification.transform.parent, "NotificationBack", new Color(0f, 0f, 0f, 0f));
        noteBack.sprite = Resources.Load<Sprite>("UI/Soft_Shade");
        ui.notification.rectTransform.anchoredPosition = new Vector2(0f, 165f);      // clear of the room name
        TLCUIFactory.Center(noteBack.rectTransform, 0f, 165f, 100f, 46f);
        noteBack.rectTransform.SetSiblingIndex(ui.notification.transform.GetSiblingIndex());
        Image line = TLCUIFactory.Img(noteBack.transform, "Line", TLCUIFactory.Blood);
        RectTransform l = line.rectTransform;
        l.anchorMin = new Vector2(0f, 0f); l.anchorMax = new Vector2(1f, 0f); l.pivot = new Vector2(0.5f, 0f); l.sizeDelta = new Vector2(0f, 2f); l.anchoredPosition = Vector2.zero;
    }

    private void UpdateNotification(float dt)
    {
        if (ui.notification == null || noteBack == null) return;
        bool on = ui.notification.gameObject.activeInHierarchy;
        if (noteBack.gameObject.activeSelf != on) noteBack.gameObject.SetActive(on);
        if (!on) { noteText = ""; noteIn = 0f; return; }
        if (noteText != ui.notification.text)
        {
            noteText = ui.notification.text; noteIn = 0f;
            float w = Mathf.Min(ui.notification.preferredWidth, 800f);
            noteBack.rectTransform.sizeDelta = new Vector2(w + 120f, Mathf.Max(46f, ui.notification.preferredHeight + 18f));
        }
        noteIn = Mathf.MoveTowards(noteIn, 1f, dt * 5f);
        Color c = ui.notification.color; c.a = noteIn; ui.notification.color = c;
        noteBack.color = new Color(0.02f, 0.015f, 0.015f, 0.85f * noteIn);
        noteBack.rectTransform.localScale = new Vector3(Mathf.Lerp(0.85f, 1f, 1f - (1f - noteIn) * (1f - noteIn)), 1f, 1f);
    }

    // ------------------------------------------------------------------ objective card
    private CanvasGroup corner;      // objective + pop-ups: out of the way while a menu is open
    private string lastObjective;
    private float objectiveGlow, objectiveShown = 14f;
    private CanvasGroup card;

    private void UpdateObjective(float dt)
    {
        if (corner != null) corner.alpha = Mathf.MoveTowards(corner.alpha, MenuRoot != null ? 0f : 1f, dt * 8f);
        if (ui.objBody == null || ui.objectivePanel == null || !ui.objectivePanel.activeInHierarchy) return;
        if (ObjectiveTracker.FalseText != null) { ui.objBody.color = TLCUIFactory.Blood; return; }      // (not the objective: BigScares)
        if (lastObjective != ui.objBody.text)
        {
            if (lastObjective != null) { objectiveGlow = 1f; if (card != null) card.alpha = 0f; }   // every new text fades in
            lastObjective = ui.objBody.text;
        }
        objectiveGlow = Mathf.MoveTowards(objectiveGlow, 0f, dt * 0.45f);
        ui.objBody.color = ObjectiveTracker.JustDone != null ? new Color(0.62f, 0.58f, 0.53f) : Color.Lerp(TLCUIFactory.Bone, Color.white, objectiveGlow);
        // it tells him what to do and steps back again; the keys are only explained at the beginning
        objectiveShown = objectiveGlow > 0f ? 9f : Mathf.Max(0f, objectiveShown - dt);
        if (card == null) { card = ui.objectivePanel.GetComponent<CanvasGroup>(); if (card == null) card = ui.objectivePanel.AddComponent<CanvasGroup>(); }
        card.alpha = Mathf.MoveTowards(card.alpha, objectiveShown > 0f ? 1f : 0.42f, dt * (objectiveGlow > 0f ? 2.6f : 0.8f));
        if (ui.objKeys != null)
        {
            bool keys = Time.timeSinceLevelLoad < 90f;
            if (ui.objKeys.gameObject.activeSelf != keys) ui.objKeys.gameObject.SetActive(keys);
        }
    }

    // ------------------------------------------------------------------ keyboard in the menus
    private Selectable focus;
    private GameObject opened;
    private Vector3 lastMouse;
    private readonly List<Selectable> found = new List<Selectable>();

    /// <summary>A question of the main menu (two buttons).</summary>
    public static GameObject Question;

    private GameObject MenuRoot
    {
        get
        {
            if (ui.summaryPanel != null && ui.summaryPanel.activeInHierarchy) return ui.summaryPanel;
            if (Question != null && Question.activeInHierarchy) return Question;
            if (Pad.Active && ui.keypadPanel != null && ui.keypadPanel.activeInHierarchy) return ui.keypadPanel;      // (on the keyboard the digits are typed)
            return ui.panels != null && ui.panels.activeInHierarchy ? ui.panels : null;
        }
    }

    private void UpdateKeyboard()
    {
        GameObject root = MenuRoot;
        if (focus != null && (root == null || !focus.isActiveAndEnabled || !focus.interactable || !focus.transform.IsChildOf(root.transform))) SetFocus(null);
        if ((Input.mousePosition - lastMouse).sqrMagnitude > 9f) SetFocus(null);     // the mouse takes over
        lastMouse = Input.mousePosition;
        if (root == null) { opened = null; return; }
        // a menu that was just opened already has its first entry chosen
        GameObject now = root;
        if (ui.panels == root) foreach (Transform t in root.transform) if (t.gameObject.activeSelf && t.GetComponent<UIPanelFade>() != null) { now = t.gameObject; break; }
        if (now != opened)
        {
            opened = now;
            Selectable first = now == ui.confirmPanel ? ui.confirmNo : null;
            if (now == ui.journalPanel) foreach (Button tab in ui.journalTabs) { TLCButtonFX look = tab.GetComponent<TLCButtonFX>(); if (look != null && look.chosen) first = tab; }
            SetFocus(null);
            if (now == Question) foreach (Button q in now.GetComponentsInChildren<Button>()) Dress(q);
            if (now == Question) foreach (Button q in now.GetComponentsInChildren<Button>()) for (int i = 0; i < q.onClick.GetPersistentEventCount(); i++) if (q.onClick.GetPersistentMethodName(i) == "CancelNewGame") first = q;
            if (first != null) SetFocus(first); else Move(now, Vector2.zero);
            return;          // the ENTER that opened this window must not press a button in it at once (START GAME answered its own question with YES)
        }

        Vector2 dir = Vector2.zero;
        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) dir = Vector2.up;
        else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) dir = Vector2.down;
        else if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) dir = Vector2.left;
        else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) dir = Vector2.right;
        else dir = Pad.Dir;

        if (dir.x != 0f && focus is Slider s) { s.value += dir.x * (s.maxValue - s.minValue) * 0.05f; UISound.Hover(); return; }
        if (dir.x != 0f && focus is Button arrow && ui.graphicsRows != null)            // OPTIONS: left and right change the value at once
            foreach (TLCCanvas.OptionRow row in ui.graphicsRows)
                if (row != null && (row.prev == arrow || row.next == arrow))
                {
                    Button to = dir.x < 0f ? row.prev : row.next;
                    SetFocus(to);
                    to.onClick.Invoke(); UISound.Click();
                    return;
                }
        if (dir != Vector2.zero)
        {
            Move(root, dir);
            if (dir.x != 0f && ui.journalTabs != null && focus is Button tb && System.Array.IndexOf(ui.journalTabs, tb) >= 0) tb.onClick.Invoke();        // the pages of the journal turn at once
            return;
        }
        if (focus is Button b && (Pad.Down(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            ExecuteEvents.Execute(b.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
    }

    private static Vector2 Middle(Selectable s)
    {
        RectTransform r = (RectTransform)s.transform;
        return r.TransformPoint(r.rect.center);
    }

    private void Move(GameObject root, Vector2 dir)
    {
        root.GetComponentsInChildren(false, found);
        Selectable best = null; float bestScore = float.MaxValue;
        foreach (Selectable s in found)
        {
            if (s == focus || !s.interactable || s is Scrollbar) continue;
            Vector2 p = Middle(s);
            float score;
            if (focus == null) score = -p.y * 2f + p.x;                                  // nothing chosen yet: the top one
            else
            {
                Vector2 d = p - Middle(focus);
                float along = Vector2.Dot(d, dir), side = Mathf.Abs(dir.x != 0f ? d.y : d.x);
                if (along < 4f) continue;
                score = along + side * 2f;
            }
            if (score < bestScore) { bestScore = score; best = s; }
        }
        if (best != null) SetFocus(best);
    }

    /// <summary>A plain button gets the red stroke all other buttons have when they are chosen.</summary>
    private void Dress(Button b)
    {
        TLCButtonFX model = ui.confirmNo != null ? ui.confirmNo.GetComponent<TLCButtonFX>() : null;
        if (model == null || model.stroke == null || b.GetComponent<TLCButtonFX>() != null) return;
        Image stroke = Instantiate(model.stroke, b.transform, false);
        stroke.transform.SetAsFirstSibling(); stroke.raycastTarget = false;
        b.transition = Selectable.Transition.None;
        bool was = b.gameObject.activeSelf;
        b.gameObject.SetActive(false);                                     // (its first frame needs the parts below)
        TLCButtonFX fx = b.gameObject.AddComponent<TLCButtonFX>();
        fx.stroke = stroke; fx.label = b.GetComponentInChildren<Text>(true);
        b.gameObject.SetActive(was);
    }

    // the chosen line of the OPTIONS
    private void LightRow(Selectable s, bool on)
    {
        if (s == null || ui.settingsPanel == null || !s.transform.IsChildOf(ui.settingsPanel.transform)) return;
        TLCCard card = s.GetComponentInParent<TLCCard>();
        if (card != null) card.Set(on);
    }

    // the keys of a keypad are all dark: with a controller the chosen one gets a red edge
    private RectTransform frame;
    private void Frame(Selectable s)
    {
        bool on = s != null && ui.keypadPanel != null && s.transform.IsChildOf(ui.keypadPanel.transform);
        if (frame == null)
        {
            if (!on) return;
            frame = TLCUIFactory.Make("PadFrame", s.transform);
            for (int i = 0; i < 4; i++)
            {
                Image line = TLCUIFactory.Img(frame, "Edge", new Color(0.90f, 0.15f, 0.10f));
                RectTransform r = line.rectTransform;
                bool across = i < 2; float end = i % 2;
                r.anchorMin = across ? new Vector2(0f, end) : new Vector2(end, 0f);
                r.anchorMax = across ? new Vector2(1f, end) : new Vector2(end, 1f);
                r.sizeDelta = across ? new Vector2(3f, 3f) : new Vector2(3f, 3f);
                r.anchoredPosition = Vector2.zero;
            }
        }
        frame.gameObject.SetActive(on);
        if (!on) return;
        frame.SetParent(s.transform, false);
        frame.anchorMin = Vector2.zero; frame.anchorMax = Vector2.one; frame.offsetMin = frame.offsetMax = Vector2.zero;
    }

    private void SetFocus(Selectable s)
    {
        if (s == focus) return;
        PointerEventData e = new PointerEventData(EventSystem.current);
        if (focus != null) ExecuteEvents.Execute(focus.gameObject, e, ExecuteEvents.pointerExitHandler);
        LightRow(focus, false);
        focus = s;
        Frame(s);
        LightRow(s, true);
        if (s == null) return;
        ExecuteEvents.Execute(s.gameObject, e, ExecuteEvents.pointerEnterHandler);
        if (s is Slider) UISound.Hover();

        // keep it visible inside a scrolling list
        ScrollRect sr = s.GetComponentInParent<ScrollRect>();
        if (sr == null || sr.content == null || sr.viewport == null) return;
        float hidden = sr.content.rect.height - sr.viewport.rect.height;
        if (hidden <= 1f) return;
        Vector3 local = sr.viewport.InverseTransformPoint(Middle(s));
        Rect v = sr.viewport.rect;
        float over = local.y > v.yMax - 40f ? local.y - (v.yMax - 40f) : local.y < v.yMin + 40f ? local.y - (v.yMin + 40f) : 0f;
        if (over != 0f) sr.verticalNormalizedPosition = Mathf.Clamp01(sr.verticalNormalizedPosition + over / hidden);
    }

    // ------------------------------------------------------------------ the game goes out of focus behind a menu
    private Volume blur;
    private VolumeProfile blurProfile;

    private void UpdateBlur(float dt)
    {
        bool want = MenuRoot != null && PlayerFeel.Instance != null;     // only in the game level
        if (blur == null)
        {
            if (!want) return;
            blurProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            DepthOfField d = blurProfile.Add<DepthOfField>(false);
            d.mode.Override(DepthOfFieldMode.Gaussian);
            d.gaussianStart.Override(0f); d.gaussianEnd.Override(0.5f); d.gaussianMaxRadius.Override(1.5f); d.highQualitySampling.Override(true);
            GameObject g = new GameObject("TLC_MenuBlur");
            blur = g.AddComponent<Volume>();
            blur.isGlobal = true; blur.priority = 3000f; blur.sharedProfile = blurProfile;
        }
        if (blur.gameObject.activeSelf != want) blur.gameObject.SetActive(want);
    }

    void OnDestroy()
    {
        if (blur != null) Destroy(blur.gameObject);
        if (blurProfile != null) Destroy(blurProfile);
    }

    void LateUpdate()
    {
        if (ui == null) return;
        float dt = Time.unscaledDeltaTime;
        UpdatePrompt(dt);
        UpdateNotification(dt);
        UpdateObjective(dt);
        UpdateKeyboard();
        UpdateBlur(dt);
    }
}
