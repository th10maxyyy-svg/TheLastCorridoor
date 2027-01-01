using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// A NOTE IN THE HAND. Reading a note lifts the sheet itself into the picture: the guard's log book, the patient's pencil, the Director's typewriter,
/// the cook's greasy scrap (Resources/Notes, "room_object"). The world does not stop meanwhile. E puts the sheet away; so does walking off,
/// a blow, the clown. The plain text stays in the journal (TAB).
/// </summary>
public class NoteView : MonoBehaviour
{
    private static NoteView me;
    public static bool Open => me != null && (me.open || me.up > 0f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook() { me = null; SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
    private static void Loaded(Scene s, LoadSceneMode m) { me = null; }

    public static string PictureOf(ReadableNote n) => "Notes/" + (n.transform.parent != null ? n.transform.parent.name + "_" : "") + n.name;

    /// <summary>Shows the sheet of this note. False: there is no picture of it (then the words are shown as a line of text).</summary>
    public static bool Show(ReadableNote note, PlayerStats reader)
    {
        if (note == null || reader == null) return false;
        Texture2D page = Resources.Load<Texture2D>(PictureOf(note));
        if (page == null) return false;
        if (me == null) { me = new GameObject("Note in the hand").AddComponent<NoteView>(); me.Build(); }
        me.Begin(page, note.transform.position, reader);
        return true;
    }

    public static void PutAway() { if (me != null) me.open = false; }

    private Canvas canvas; private CanvasGroup all; private RawImage page, shadow, shade; private Text hint; private AudioSource paper;
    private PlayerStats stats; private PlayerController pc; private EnemyAI him;
    private bool open; private float up, health, since, moveX, moveY, lightNow = 1f; private Vector3 from; private Vector2 size;

    private void Build()
    {
        canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 39;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 1f;
        all = gameObject.AddComponent<CanvasGroup>(); all.blocksRaycasts = false; all.interactable = false;
        shade = Raw("Shade"); shade.color = new Color(0f, 0f, 0f, 0.5f); TLCUIFactory.Stretch(shade.rectTransform);
        shadow = Raw("Shadow"); shadow.texture = Soft(); shadow.color = new Color(0f, 0f, 0f, 0.8f);
        page = Raw("Page");
        hint = TLCUIFactory.Txt(transform, "Hint", "<color=#ffffff>E</color>   put it away        <color=#ffffff>TAB</color>   journal", 20, TLCUIFactory.Dim, TextAnchor.MiddleCenter, FontStyle.Normal, true);
        Pad.Label(hint);
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0.5f, 0f); hint.rectTransform.pivot = new Vector2(0.5f, 0f);
        hint.rectTransform.sizeDelta = new Vector2(700f, 30f); hint.rectTransform.anchoredPosition = new Vector2(0f, 34f);
        paper = gameObject.AddComponent<AudioSource>(); paper.playOnAwake = false; paper.spatialBlend = 0f; paper.priority = 10;
        him = FindAnyObjectByType<EnemyAI>(FindObjectsInactive.Include);
    }

    private RawImage Raw(string n)
    {
        GameObject g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(transform, false);
        RawImage r = g.AddComponent<RawImage>(); r.raycastTarget = false; return r;
    }

    private void Begin(Texture2D picture, Vector3 place, PlayerStats reader)
    {
        stats = reader; pc = reader.GetComponent<PlayerController>(); from = reader.transform.position; health = reader.GetHealth();
        page.texture = picture;
        float fit = Mathf.Min(1.04f, 900f / picture.height);
        size = new Vector2(picture.width, picture.height) * fit;
        page.rectTransform.sizeDelta = size; shadow.rectTransform.sizeDelta = size + new Vector2(90f, 90f);
        gameObject.SetActive(true);
        open = true; up = 0f; since = 0f; moveX = moveY = 0f;
        Rustle(0.7f, 0.82f);
        Place();
    }

    private void Rustle(float volume, float pitch)
    {
        AudioClip c = Resources.Load<AudioClip>("Cards/Card_Turn");
        if (c == null) return;
        paper.pitch = pitch * Random.Range(0.95f, 1.05f); paper.PlayOneShot(c, volume);
    }

    void Update()
    {
        bool still = Time.timeScale <= 0f;
        canvas.enabled = !still && !PlayerFeel.IsBlackout;
        if (still) return;
        since += Time.deltaTime;
        if (open)
        {
            bool gone = pc == null || pc.isDead || pc.isCinematicPlaying || pc.IsWakingUp || pc.isHidden || Vector3.Distance(from, pc.transform.position) > 1.7f || stats.GetHealth() < health - 0.5f
                        || him != null && him.isActiveAndEnabled && him.State == EnemyAI.AIState.Chase;
            if (gone || since > 0.25f && Pad.Down(KeyCode.E)) { open = false; Rustle(0.5f, 1f); }
        }
        up = Mathf.MoveTowards(up, open ? 1f : 0f, Time.deltaTime * (open ? 2.1f : 3.4f));
        // a sheet in the hand comes a little late when he turns his head
        moveX = Mathf.Lerp(moveX, Mathf.Clamp(Pad.Axis("Mouse X") * -26f, -70f, 70f), 1f - Mathf.Exp(-7f * Time.deltaTime));
        moveY = Mathf.Lerp(moveY, Mathf.Clamp(Pad.Axis("Mouse Y") * -22f, -50f, 50f), 1f - Mathf.Exp(-7f * Time.deltaTime));
        Place();
        if (!open && up <= 0f) { page.texture = null; gameObject.SetActive(false); }
    }

    private void Place()
    {
        float k = open ? 1f - Mathf.Pow(1f - up, 3f) : up * up;
        Vector2 rest = new Vector2(Mathf.Sin(Time.time * 0.63f) * 5f + moveX, 22f + Mathf.Sin(Time.time * 1.05f) * 6f + moveY);
        Vector2 at = Vector2.Lerp(new Vector2(150f, -560f - size.y * 0.5f), rest, k);
        Quaternion turn = Quaternion.Euler(0f, 0f, Mathf.Lerp(-17f, -1.1f + Mathf.Sin(Time.time * 0.8f) * 0.7f + moveX * 0.03f, k));
        page.rectTransform.anchoredPosition = at; page.rectTransform.localRotation = turn;
        shadow.rectTransform.anchoredPosition = at + new Vector2(14f, -20f); shadow.rectTransform.localRotation = turn;
        // the light of this place falls on it
        float want = HorrorLights.Dark ? 0.6f : 0.9f;
        lightNow = Mathf.Lerp(lightNow, want, 1f - Mathf.Exp(-5f * Time.deltaTime));
        float l = lightNow * (0.975f + 0.05f * Mathf.PerlinNoise(Time.time * 3f, 7f));
        page.color = new Color(l, l * 0.985f, l * 0.95f, 1f);
        shade.color = new Color(0f, 0f, 0f, 0.55f * k);
        shadow.color = new Color(0f, 0f, 0f, 0.8f * k);
        Color h = TLCUIFactory.Dim; h.a *= Mathf.Clamp01(since - 0.8f) * k; hint.color = h;
    }

    private static Texture2D soft;
    private static Texture2D Soft()
    {
        if (soft != null) return soft;
        soft = new Texture2D(48, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < 64; y++) for (int x = 0; x < 48; x++) { float a = Mathf.Min(Mathf.Min(x, 47 - x) / 8f, Mathf.Min(y, 63 - y) / 8f); soft.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, a))); }
        soft.Apply(); return soft;
    }

    void OnDestroy() { if (me == this) me = null; }
}
