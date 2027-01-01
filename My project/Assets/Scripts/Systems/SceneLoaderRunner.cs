using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Runs the loading screen for SceneLoader (lives across scene loads while loading, then removes itself).
/// A corridor far away. Each time the lamp fails he stands a little closer (Resources/Loading/1, 2, 3).
/// </summary>
public class SceneLoaderRunner : MonoBehaviour
{
    public static bool Busy { get; private set; }
    private static SceneLoaderRunner current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Busy = false; current = null; }

    private CanvasGroup group;
    private Text title;
    private RectTransform fill;
    private RawImage picture;
    private readonly Texture[] steps = new Texture[3];
    private int shown = -1;
    private float progress, shownAt, darkUntil;

    public static void Begin(string sceneName, int index)
    {
        if (Busy) return;
        Busy = true;
        GameObject go = new GameObject("[Loading Screen]");
        DontDestroyOnLoad(go);
        current = go.AddComponent<SceneLoaderRunner>();
        current.Build();
        current.StartCoroutine(current.Run(sceneName, index));
    }

    private void Build()
    {
        Canvas c = gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 32000;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 1f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();

        Image bg = Make<Image>("Black", transform);
        bg.color = Color.black;
        Stretch(bg.rectTransform);

        for (int i = 0; i < steps.Length; i++) steps[i] = Resources.Load<Texture>("Loading/" + (i + 1));
        picture = Make<RawImage>("Corridor", transform);
        picture.color = Color.black;
        RectTransform pr = picture.rectTransform;                         // always fills the height, also on narrow screens
        pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0.5f, 0.5f);
        pr.sizeDelta = new Vector2(1920f, 1080f);

        Image shade = Make<Image>("Shade", transform);
        shade.sprite = Resources.Load<Sprite>("UI/Side_Shade");
        shade.color = new Color(0f, 0f, 0f, shade.sprite != null ? 0.92f : 0f);
        shade.rectTransform.anchorMin = shade.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        shade.rectTransform.sizeDelta = new Vector2(460f, 4000f);         // the side shade, turned to the bottom
        shade.rectTransform.anchoredPosition = new Vector2(0f, 230f);
        shade.rectTransform.localEulerAngles = new Vector3(0f, 0f, -90f);

        Font f = UIPolish.Heading;
        title = Make<Text>("Loading", transform);
        title.font = f; title.fontSize = 22; title.alignment = TextAnchor.LowerLeft; title.text = "LOADING";
        title.verticalOverflow = VerticalWrapMode.Overflow;
        Place(title.rectTransform, 92f, 132f, 600f, 34f);

        Text tip = Make<Text>("Tip", transform);
        tip.font = f; tip.fontSize = 32; tip.color = TLCUIFactory.Bone; tip.alignment = TextAnchor.LowerLeft;
        tip.text = SceneLoader.RandomTip();
        tip.horizontalOverflow = HorizontalWrapMode.Wrap; tip.verticalOverflow = VerticalWrapMode.Overflow;
        Place(tip.rectTransform, 90f, 82f, 1600f, 48f);

        Image line = Make<Image>("Line", transform);
        line.color = new Color(1f, 1f, 1f, 0.14f);
        Place(line.rectTransform, 92f, 66f, 900f, 2f);
        Image bar = Make<Image>("Progress", transform);
        bar.color = TLCUIFactory.Blood;
        fill = bar.rectTransform;
        Place(fill, 92f, 66f, 0f, 2f);
        shownAt = Time.unscaledTime;
        Animate();
    }

    private IEnumerator Run(string sceneName, int index)
    {
        // the old scene is frozen and silent behind the loading screen (nothing can happen to the player meanwhile)
        Time.timeScale = 0f;
        AudioListener.pause = true;
        yield return null;   // draw the loading screen before the heavy work starts

        AsyncOperation op = sceneName != null ? SceneManager.LoadSceneAsync(sceneName) : SceneManager.LoadSceneAsync(index);
        if (op == null)
        {
            Time.timeScale = 1f; AudioListener.pause = false;
            // scene missing from the build settings: fall back to the normal load so the game never gets stuck here
            if (sceneName != null) SceneManager.LoadScene(sceneName); else SceneManager.LoadScene(index);
        }
        else
        {
            op.allowSceneActivation = false;
            bool warm = false;
            while (op.progress < 0.9f || Time.unscaledTime - shownAt < 2.6f || !warm)
            {
                warm = ShaderWarm.Step();          // the graphics card gets to know everything it will have to draw
                progress = Mathf.Min(op.progress, (Time.unscaledTime - shownAt) / 2.6f, 0.4f + 0.6f * ShaderWarm.Done);
                Animate();
                yield return null;
            }
            Time.timeScale = 1f;
            AudioListener.pause = false;
            progress = 1f;
            op.allowSceneActivation = true;
            while (!op.isDone) { Animate(); yield return null; }
        }

        // let the new scene settle (restore the world, place the player) behind the black screen, then fade out
        for (int i = 0; i < 3; i++) yield return null;
        // his lamp goes out first: the picture must be gone before the new scene shows through (otherwise he is seen twice)
        Image night = Make<Image>("Night", transform);
        night.color = Color.clear;
        Stretch(night.rectTransform);
        for (float t = 0f; t < 0.34f; t += Mathf.Min(0.05f, Time.unscaledDeltaTime))
        {
            Animate();
            night.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, t / 0.28f));
            yield return null;
        }
        night.color = Color.black;
        foreach (Transform layer in transform) if (layer != night.transform) layer.gameObject.SetActive(false);   // (they would shine through while the whole group fades)
        for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / 0.6f;
            yield return null;
        }
        Busy = false;
        current = null;
        Destroy(gameObject);
    }

    private void Animate()
    {
        float now = Time.unscaledTime, age = now - shownAt;
        if (fill != null) fill.sizeDelta = new Vector2(Mathf.MoveTowards(fill.sizeDelta.x, 900f * Mathf.Clamp01(progress), Time.unscaledDeltaTime * 1400f), 2f);
        if (title != null) { Color c = TLCUIFactory.Dim; c.a = 0.55f + 0.45f * Mathf.PerlinNoise(now * 1.7f, 0.3f); title.color = c; }
        if (picture == null) return;
        // the lamp fails for a moment ... and he has come closer
        int want = age < 1.15f ? 0 : age < 2.1f ? 1 : 2;
        if (want != shown && steps[want] != null)
        {
            if (shown >= 0) darkUntil = now + 0.16f;
            shown = want; picture.texture = steps[want];
        }
        float light = now < darkUntil || shown < 0 ? 0f : Mathf.Clamp01(age * 1.6f) * (Mathf.PerlinNoise(now * 9f, 7f) < 0.24f ? 0.62f : 1f);
        picture.color = new Color(light, light, light, 1f);
    }

    private static T Make<T>(string name, Transform parent) where T : Component
    {
        GameObject g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        T c = g.AddComponent<T>();
        if (c is Graphic gr) gr.raycastTarget = false;
        return c;
    }

    private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

    private static void Place(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = Vector2.zero;
        r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h);
    }
}
