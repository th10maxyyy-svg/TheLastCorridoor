using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// HIS GAME. The keys do not lie about by chance: the joker has hidden them and tied a playing card to every one of them. On the card stands
/// a rhyme about the next room, he whispers it into the player's ear, and the same sign (5 of hearts ...) is painted on the door the key opens
/// (Editor/CardMarksSetup). Thirteen hearts and two jokers = the fifteen locked doors of the asylum. TAB / HIS CARDS shows the hand again.
/// Nothing of the way through the game is changed by this.
/// Files: Resources/Cards/Card_01..15, Card_Back, Say_01..15, Card_Turn.
/// </summary>
public class JokerCards : MonoBehaviour
{
    public const int Count = 15;
    /// <summary>Which key belongs to which card (names as in KeyItem / DoorController.requiredKey).</summary>
    public static readonly string[] Keys = { "guard key", "rusty key", "Morgue Key", "blue key", "surgery key", "Exam Room Key", "office key", "visit room key", "dining room key", "kitchen key", "class room key", "head office key", "stock room key", "gatehouse key", "Main Gate Key" };
    public static readonly string[] Names = { "Ace of Hearts", "Two of Hearts", "Three of Hearts", "Four of Hearts", "Five of Hearts", "Six of Hearts", "Seven of Hearts", "Eight of Hearts", "Nine of Hearts", "Ten of Hearts", "Jack of Hearts", "Queen of Hearts", "King of Hearts", "The Black Joker", "The Red Joker" };

    public static int Of(string key)
    {
        if (string.IsNullOrEmpty(key)) return -1;
        for (int i = 0; i < Count; i++) if (string.Equals(Keys[i], key.Trim(), System.StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }
    private static string Flag(int i) => "JokerCard_" + (i + 1).ToString("00");
    public static bool Has(int i) => SaveManager.instance != null && SaveManager.instance.HasFlag(Flag(i));
    public static int Found() { int n = 0; for (int i = 0; i < Count; i++) if (Has(i)) n++; return n; }
    public static Texture2D Picture(int i) => Resources.Load<Texture2D>("Cards/" + (i < 0 ? "Card_Back" : "Card_" + (i + 1).ToString("00")));
    public static AudioClip Rhyme(int i) => Resources.Load<AudioClip>("Cards/Say_" + (i + 1).ToString("00"));

    // ------------------------------------------------------------------ it comes by itself into the asylum
    private static JokerCards me;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook() { me = null; SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
    private static void Loaded(Scene s, LoadSceneMode m) { if (me == null && FindAnyObjectByType<KeyItem>(FindObjectsInactive.Include) != null) me = new GameObject("Joker Cards").AddComponent<JokerCards>(); }

    /// <summary>The player took this key (KeyItem calls it).</summary>
    public static void Taken(string key)
    {
        int i = Of(key);
        if (i < 0 || me == null || SaveManager.instance == null || Has(i)) return;
        SaveManager.instance.SetFlag(Flag(i));
        GameProgress.CheckAchievements();
        me.waiting.Enqueue(i);
    }

    private readonly Queue<int> waiting = new Queue<int>();
    private EnemyAI him;
    private Coroutine showing;

    void Start()
    {
        him = FindAnyObjectByType<EnemyAI>(FindObjectsInactive.Include);
        SaveManager sm = SaveManager.instance;
        foreach (KeyItem k in FindObjectsByType<KeyItem>(FindObjectsInactive.Include)) { int i = Of(k.GetKeyName()); if (i >= 0 && sm != null && !Has(i) && sm.HasFlag("KeyEvent_" + sm.GetItemId(k.gameObject))) sm.SetFlag(Flag(i));   // a game saved before there were cards
            if (i >= 0 && !Has(i)) k.gameObject.AddComponent<CardUnderKey>().which = i; }
    }

    void Update()
    {
        if (canvas != null) canvas.enabled = Time.timeScale > 0f && !PlayerFeel.IsBlackout;
        if (showing != null || waiting.Count == 0 || Time.timeScale <= 0f) return;
        // not while he hunts, not while something else is going on: then the player has no time to read
        if (him != null && him.isActiveAndEnabled && (him.State == EnemyAI.AIState.Chase || him.State == EnemyAI.AIState.Torment)) return;
        showing = StartCoroutine(Show(waiting.Dequeue()));
    }

    // ------------------------------------------------------------------ the card on the screen
    private Canvas canvas; private CanvasGroup all, shadeGroup; private RectTransform card, shadow; private RawImage face; private Text count, hint;
    private AudioSource voice, music, paper;

    private void Build()
    {
        if (canvas != null) return;
        GameObject g = new GameObject("Card on the screen"); g.transform.SetParent(transform, false);
        canvas = g.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
        CanvasScaler cs = g.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 1f;
        all = g.AddComponent<CanvasGroup>(); all.blocksRaycasts = false; all.interactable = false;

        RawImage shade = Raw("Shade", g.transform, Side()); shade.color = new Color(0f, 0f, 0f, 0.72f); RectTransform sr = shade.rectTransform; sr.anchorMin = new Vector2(1f, 0f); sr.anchorMax = Vector2.one; sr.pivot = new Vector2(1f, 0.5f); sr.sizeDelta = new Vector2(980f, 0f); sr.anchoredPosition = Vector2.zero;
        shadeGroup = shade.gameObject.AddComponent<CanvasGroup>();
        RawImage sh = Raw("Shadow", g.transform, Soft()); sh.color = new Color(0f, 0f, 0f, 0.75f); shadow = sh.rectTransform; Anchor(shadow, new Vector2(500f, 660f));
        face = Raw("Card", g.transform, null); card = face.rectTransform; Anchor(card, new Vector2(430f, 602f));
        count = TLCUIFactory.Txt(g.transform, "Count", "", 25, TLCUIFactory.Bone, TextAnchor.MiddleCenter, FontStyle.Normal, true); Anchor(count.rectTransform, new Vector2(520f, 34f)); count.rectTransform.anchoredPosition = new Vector2(-330f, -352f);
        hint = TLCUIFactory.Txt(g.transform, "Hint", "Look for the same sign on a door", 20, TLCUIFactory.Dim, TextAnchor.MiddleCenter, FontStyle.Normal, true); Anchor(hint.rectTransform, new Vector2(520f, 30f)); hint.rectTransform.anchoredPosition = new Vector2(-330f, -384f);
        voice = Sound(1f); music = Sound(0f); paper = Sound(0.55f);
        AudioReverbFilter rf = voice.gameObject.AddComponent<AudioReverbFilter>(); rf.reverbPreset = AudioReverbPreset.Livingroom;
    }

    private static void Anchor(RectTransform r, Vector2 size) { r.anchorMin = r.anchorMax = new Vector2(1f, 0.5f); r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = size; }
    private static RawImage Raw(string n, Transform p, Texture t) { GameObject g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(p, false); RawImage r = g.AddComponent<RawImage>(); r.texture = t; r.raycastTarget = false; return r; }
    private AudioSource Sound(float v) { GameObject g = new GameObject("Sound"); g.transform.SetParent(transform, false); AudioSource s = g.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0f; s.volume = v; s.priority = 8; return s; }

    private static Texture2D side, soft;
    private static Texture2D Side()
    {
        if (side != null) return side;
        side = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        for (int x = 0; x < 64; x++) side.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, x / 63f))); side.Apply(); return side;
    }
    private static Texture2D Soft()
    {
        if (soft != null) return soft;
        soft = new Texture2D(48, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < 64; y++) for (int x = 0; x < 48; x++) { float a = Mathf.Min(Mathf.Min(x, 47 - x) / 8f, Mathf.Min(y, 63 - y) / 8f); soft.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, a))); }
        soft.Apply(); return soft;
    }

    private void Put(Vector2 at, float turn, float flip, float size)
    {
        card.anchoredPosition = at; card.localRotation = Quaternion.Euler(0f, 0f, turn); card.localScale = new Vector3(Mathf.Max(0.02f, Mathf.Abs(flip)) * size, size, 1f);
        shadow.anchoredPosition = at + new Vector2(10f, -16f); shadow.localRotation = card.localRotation; shadow.localScale = card.localScale;
    }

    private IEnumerator Show(int i)
    {
        yield return new WaitForSeconds(0.55f);                    // first the key goes into the hand
        Build();
        Texture2D front = Picture(i), back = Picture(-1); AudioClip say = Rhyme(i);
        if (front == null) { showing = null; yield break; }
        canvas.gameObject.SetActive(true); all.alpha = 1f; shadeGroup.alpha = 0f; face.texture = back; count.color = hint.color = Color.clear;
        count.text = Names[i].ToUpperInvariant() + "     " + Found() + " / " + Count;
        paper.PlayOneShot(Resources.Load<AudioClip>("Cards/Card_Turn"));
        AudioClip box = Resources.Load<AudioClip>("HorrorAudio/TLC_Menu_MusicBox_01"); if (box != null) { music.clip = box; music.time = (i * 1.3f) % 8f; music.Play(); }

        Vector2 from = new Vector2(120f, -760f), rest = new Vector2(-330f, 0f);
        for (float t = 0f; t < 0.85f; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / 0.85f, 3f), f = Mathf.Clamp01((t - 0.36f) / 0.42f), turn = Mathf.Cos(Mathf.SmoothStep(0f, 1f, f) * Mathf.PI);
            if (f > 0.5f && face.texture != front) face.texture = front;
            Put(Vector2.Lerp(from, rest, k) + Vector2.up * 60f * Mathf.Sin(k * Mathf.PI), Mathf.Lerp(-38f, -2.5f, k), turn, Mathf.Lerp(0.8f, 1f, k));
            shadeGroup.alpha = k; yield return null;
        }
        face.texture = front;
        if (say != null) { voice.clip = say; voice.Play(); }
        float stay = Mathf.Max(4.5f, (say != null ? say.length : 0f) + 1.2f);
        for (float t = 0f; t < stay; t += Time.deltaTime)
        {
            float a = Mathf.Clamp01(t * 1.5f); count.color = Fade(TLCUIFactory.Bone, a); hint.color = Fade(TLCUIFactory.Dim, Mathf.Clamp01(t - 1f));
            music.volume = Mathf.MoveTowards(music.volume, 0.16f, Time.deltaTime * 0.12f);
            Put(rest + new Vector2(Mathf.Sin(t * 0.7f) * 4f, Mathf.Sin(t * 1.1f) * 6f), -2.5f + Mathf.Sin(t * 0.8f) * 1.1f, 1f, 1f);
            if (t > 1.5f && him != null && him.isActiveAndEnabled && him.State == EnemyAI.AIState.Chase) break;            // no time for poems
            yield return null;
        }
        // away, up to the journal
        paper.PlayOneShot(Resources.Load<AudioClip>("Cards/Card_Turn"), 0.6f);
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            float k = t / 0.5f, e = k * k; Put(Vector2.Lerp(rest, new Vector2(-160f, 470f), e), Mathf.Lerp(-2.5f, 24f, e), 1f, Mathf.Lerp(1f, 0.16f, e));
            all.alpha = 1f - Mathf.Clamp01((k - 0.6f) / 0.4f); music.volume = Mathf.MoveTowards(music.volume, 0f, Time.deltaTime * 0.3f); yield return null;
        }
        canvas.gameObject.SetActive(false);
        while (music.volume > 0.001f || voice.isPlaying && voice.volume > 0.01f && him != null && him.State == EnemyAI.AIState.Chase) { music.volume = Mathf.MoveTowards(music.volume, 0f, Time.deltaTime * 0.3f); yield return null; }
        music.Stop(); music.clip = null; showing = null;
    }
    private static Color Fade(Color c, float a) { c.a *= a; return c; }

    /// <summary>The journal reads a card out again (also while the game is paused).</summary>
    public static void ReadAgain(int i)
    {
        if (me == null) return;
        me.Build(); if (me.showing == null) me.canvas.gameObject.SetActive(false);
        me.voice.ignoreListenerPause = true; me.voice.Stop(); me.voice.clip = Rhyme(i); me.voice.Play();
    }
    public static void Quiet() { if (me != null && me.voice != null && me.showing == null) me.voice.Stop(); }

    /// <summary>The real card, lying under the key (only where the key lies on something).</summary>
    private class CardUnderKey : MonoBehaviour
    {
        public int which;
        private GameObject paper; private Vector3 at; private static Mesh sheet; private float next;
        void OnEnable() { next = Time.time + 0.4f; }
        void OnDisable() { if (paper != null) paper.SetActive(false); }
        void OnDestroy() { if (paper != null) Destroy(paper); }
        void Update()
        {
            if (Time.time < next) return; next = Time.time + 0.25f;
            if (Has(which)) { Destroy(this); return; }
            if (paper != null && paper.activeSelf && (transform.position - at).sqrMagnitude < 0.0025f) return;
            Place();
        }
        private void Place()
        {
            at = transform.position; Bounds b = new Bounds(at, Vector3.zero); bool any = false;
            foreach (Renderer r in GetComponentsInChildren<Renderer>()) if (!(r is ParticleSystemRenderer)) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            Vector3 from = b.center + Vector3.up * 0.12f; float best = 1f; Vector3 p = Vector3.zero, n = Vector3.up;
            foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore))
                if (h.distance < best && h.normal.y > 0.8f && !h.transform.IsChildOf(transform) && h.collider.GetComponentInParent<EnemyAI>() == null && h.collider.GetComponentInParent<PlayerController>() == null) { best = h.distance; p = h.point; n = h.normal; }
            if (best >= 0.6f || b.min.y - p.y > 0.09f) { if (paper != null) paper.SetActive(false); return; }                                      // it hangs or is in somebody's hand
            if (paper == null)
            {
                if (sheet == null)
                {
                    const float w = 0.0375f, l = 0.0525f; sheet = new Mesh { name = "Card", hideFlags = HideFlags.HideAndDontSave };
                    sheet.vertices = new[] { new Vector3(-w, 0.004f, -l), new Vector3(w, 0f, -l), new Vector3(-w, 0f, l), new Vector3(w, 0.006f, l) }; sheet.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
                    sheet.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }; sheet.triangles = new[] { 0, 2, 1, 1, 2, 3 }; sheet.RecalculateBounds();
                }
                paper = new GameObject("Playing card"); paper.AddComponent<MeshFilter>().sharedMesh = sheet; MeshRenderer r = paper.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Material m = Resources.Load<Material>("Cards/Card_World"); if (m != null) { r.sharedMaterial = m; MaterialPropertyBlock mb = new MaterialPropertyBlock(); mb.SetTexture("_BaseMap", Picture(which)); r.SetPropertyBlock(mb); }
            }
            Vector3 side = new Vector3(Mathf.Sin(which * 2.4f), 0f, Mathf.Cos(which * 2.4f)) * 0.018f;
            paper.transform.SetPositionAndRotation(p + side + n * 0.0015f, Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, which * 47f, 0f)); paper.SetActive(true);
        }
    }
}
