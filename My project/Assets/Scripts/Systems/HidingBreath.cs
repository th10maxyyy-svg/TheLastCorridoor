using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HOLDING THE BREATH: when the clown comes to look at the hiding spot the player is in, the player has to hold SPACE.
/// Breathing while he listens makes noise; when he has heard enough - or the air runs out - he pulls the player out.
/// One breath (8 s) is longer than one inspection (EnemyAI, about 6 s), so staying calm always works.
/// Created automatically in the game level by GameUI.
/// </summary>
public class HidingBreath : MonoBehaviour
{
    private const float BreathTime = 8f;     // seconds one breath lasts
    private const float HearTime = 1.5f;     // seconds of breathing he needs to find the player

    private PlayerController player;
    private EnemyAI enemy;
    private float air = 1f, heard, nextLook;
    private bool holding;
    private CanvasGroup group;
    /// <summary>He stands right at the hiding place and listens: now only the breath counts.</summary>
    public static bool Listening { get; private set; }

    private Text label;
    private Image airFill, noiseFill;

    void Update()
    {
        if (Time.unscaledTime >= nextLook)
        {
            nextLook = Time.unscaledTime + 1f;
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (enemy == null) enemy = FindAnyObjectByType<EnemyAI>();
        }
        if (player == null || Time.timeScale <= 0f) return;

        float dt = Time.deltaTime;
        bool danger = player.isHidden && !player.isDead && enemy != null && enemy.isActiveAndEnabled && enemy.InspectingHiding;
        bool want = danger && air > 0f && Pad.Held(KeyCode.Space);
        if (holding && !want) PlayerFeel.Sound(ProcAudio.Gasp, air <= 0f ? 0.9f : 0.35f);
        holding = want;

        air = holding ? Mathf.Max(0f, air - dt / BreathTime) : Mathf.Min(1f, air + dt / 5f);
        if (danger && !holding) heard += dt / HearTime;
        else heard = Mathf.Max(0f, heard - dt * 0.15f);
        if (danger && air <= 0f) heard = 1f;
        if (!player.isHidden) heard = 0f;

        if (danger && heard >= 1f)
        {
            heard = 0f;
            enemy.FoundHidingPlayer();
            danger = false;
        }
        Listening = danger;
        Show(danger, dt);
    }

    void OnDisable() { Listening = false; }

    private void Show(bool on, float dt)
    {
        if (group == null)
        {
            if (!on) return;
            Build();
        }
        group.alpha = Mathf.MoveTowards(group.alpha, on ? 1f : 0f, dt * 4f);
        if (group.alpha <= 0f) return;
        label.text = holding ? "DON'T MOVE" : Pad.Say("HOLD  [ SPACE ]  -  HOLD YOUR BREATH");
        label.color = holding ? TLCUIFactory.Bone : Color.Lerp(TLCUIFactory.Bone, TLCUIFactory.Blood, 0.5f + 0.5f * Mathf.Sin(Time.time * 9f));
        airFill.rectTransform.anchorMax = new Vector2(air, 1f);
        noiseFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(heard), 1f);
    }

    private void Build()
    {
        GameObject go = new GameObject("TLC_BreathUI");
        go.transform.SetParent(transform, false);
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 490;
        CanvasScaler cs = go.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 0.5f;
        group = go.AddComponent<CanvasGroup>();
        group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;

        label = TLCUIFactory.Txt(go.transform, "Label", "", 26, TLCUIFactory.Bone, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        Box(label.rectTransform, -205f, 900f, 40f);
        airFill = Bar(go.transform, "Air", -238f, 360f, 8f, TLCUIFactory.Bone);
        noiseFill = Bar(go.transform, "HeardByHim", -252f, 360f, 4f, new Color(0.75f, 0.1f, 0.06f));
    }

    private static Image Bar(Transform p, string name, float y, float w, float h, Color c)
    {
        Image back = TLCUIFactory.Img(p, name, new Color(0f, 0f, 0f, 0.6f));
        Box(back.rectTransform, y, w, h);
        Image fill = TLCUIFactory.Img(back.transform, "Fill", c);
        RectTransform r = fill.rectTransform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        return fill;
    }

    private static void Box(RectTransform r, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = new Vector2(0f, y);
    }
}
