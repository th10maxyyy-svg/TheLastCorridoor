#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The interface of the main menu as normal UI objects ("Menu UI" canvas): the title with the open door, PRESS ANY KEY, the list
/// (RESUME / START GAME / LOAD GAME / ACHIEVEMENTS / OPTIONS / QUIT), one line about the chosen entry and the question before a new game.
/// Called by The Last Corridor > Setup Main Menu > 2; alone: > 3 Rebuild only the interface.
/// </summary>
public static class MainMenuSetup
{
    private const string Art = "Assets/Art/Menu/";
    private static Font font;

    [MenuItem("The Last Corridor/Setup Main Menu/3 Rebuild only the interface")]
    private static void Manual()
    {
        MenuShow show = Object.FindAnyObjectByType<MenuShow>(FindObjectsInactive.Include);
        if (show == null) { Debug.LogWarning("Open the scene 'main menue' first (and run step 2 once)."); return; }
        Scene s = SceneManager.GetActiveScene();
        Debug.Log(Build(s, show));
        EditorSceneManager.MarkSceneDirty(s); EditorSceneManager.SaveScene(s);
    }

    private static Sprite Pic(string file)
    {
        string path = Art + file + ".png";
        TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
        if (t != null && (t.textureType != TextureImporterType.Sprite || t.mipmapEnabled != (file.StartsWith("Title"))))
        {
            t.textureType = TextureImporterType.Sprite; t.spriteImportMode = SpriteImportMode.Single; t.alphaIsTransparency = true;
            t.mipmapEnabled = file.StartsWith("Title");           // (the title is drawn at half size)
            t.textureCompression = TextureImporterCompression.CompressedHQ; t.filterMode = FilterMode.Trilinear; t.wrapMode = TextureWrapMode.Clamp;
            t.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject g = new GameObject(name, typeof(RectTransform)); g.layer = 5;
        RectTransform r = (RectTransform)g.transform;
        r.SetParent(parent, false); r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size;
        return r;
    }

    private static RectTransform Full(Transform parent, string name)
    {
        RectTransform r = Box(parent, name, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        return r;
    }

    private static Image Img(RectTransform r, Sprite s, Color c, bool ray = false)
    {
        Image i = r.gameObject.AddComponent<Image>(); i.sprite = s; i.color = c; i.raycastTarget = ray;
        return i;
    }

    private static Text Txt(RectTransform r, string s, int size, Color c, TextAnchor a)
    {
        Text t = r.gameObject.AddComponent<Text>(); t.font = font; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        Shadow sh = r.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.75f); sh.effectDistance = new Vector2(1.5f, -2f);
        return t;
    }

    private static CanvasGroup Group(RectTransform r) => r.gameObject.AddComponent<CanvasGroup>();

    private static Button TextButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, int fontSize, out Text text)
    {
        RectTransform r = Box(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Image hit = Img(r, null, new Color(0f, 0f, 0f, 0.35f), true);
        Button b = r.gameObject.AddComponent<Button>(); b.targetGraphic = hit;
        ColorBlock c = b.colors; c.normalColor = Color.white; c.highlightedColor = new Color(2.2f, 0.5f, 0.4f, 2.4f); c.pressedColor = c.highlightedColor; c.selectedColor = Color.white; c.fadeDuration = 0.12f; b.colors = c;
        text = Txt(Full(r, "Label"), label, fontSize, new Color(0.93f, 0.9f, 0.85f), TextAnchor.MiddleCenter);
        return b;
    }

    public static string Build(Scene scene, MenuShow show)
    {
        MainMenuManager m = Object.FindAnyObjectByType<MainMenuManager>(FindObjectsInactive.Include);
        if (m == null) return "no MainMenuManager";
        font = Resources.Load<Font>("Intro/Oswald");
        foreach (GameObject g in scene.GetRootGameObjects()) if (g.name == "Menu UI") Object.DestroyImmediate(g);
        GameObject cg = new GameObject("Menu UI", typeof(RectTransform)); cg.layer = 5;
        Canvas canvas = cg.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 5;
        CanvasScaler cs = cg.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 1f;
        cg.AddComponent<GraphicRaycaster>();
        Transform root = cg.transform;
        Color bone = new Color(0.86f, 0.82f, 0.75f);

        // ------ title
        RectTransform title = Full(root, "Title"); show.title = Group(title);
        RectTransform shade = Box(title, "Shade", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1250f, 0f)); shade.anchorMin = Vector2.zero; shade.anchorMax = new Vector2(0f, 1f); shade.sizeDelta = new Vector2(1250f, 0f);
        Img(shade, Pic("Menu_Shade"), new Color(1f, 1f, 1f, 0.92f));
        Vector2 size = new Vector2(730f, 253f), at = new Vector2(70f, -62f), tl = new Vector2(0f, 1f);
        show.titleGlow = Img(Box(title, "Glow", tl, tl, at, size), Pic("Title_Glow"), Color.white);
        Img(Box(title, "Letters", tl, tl, at, size), Pic("Title_Letters"), Color.white);
        show.titleDoor = Img(Box(title, "Door", tl, tl, at, size), Pic("Title_Door"), Color.white);

        // ------ press any key
        RectTransform press = Full(root, "Press Any Key"); show.pressKey = Group(press);
        Txt(Box(press, "Text", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(118f, 120f), new Vector2(700f, 44f)), "PRESS  ANY  KEY", 30, bone, TextAnchor.LowerLeft).gameObject.AddComponent<MenuBreath>();

        // ------ the list
        RectTransform menu = Full(root, "Menu"); show.menu = Group(menu);
        (string id, string label, string about, UnityAction act)[] list =
        {
            ("resume", "RESUME", "There is no saved game yet.", m.ResumeGame),
            ("start", "START GAME", "A new night in the asylum.", m.StartGame),
            ("load_game", "LOAD GAME", "Go back to one of your saved nights.", m.OpenLoadGame),
            ("achievements", "ACHIEVEMENTS", "", m.OpenAchievements),
            ("options", "OPTIONS", "Picture, sound and controls.", m.OpenOptions),
            ("credits", "CREDITS", "The people who woke him up.", m.OpenCredits),
            ("quit", "QUIT", "He does not like it when somebody leaves.", m.QuitGame),
        };
        const float line = 64f, bottom = 168f;
        RectTransform bar = Box(menu, "MenuBar", Vector2.zero, Vector2.zero, new Vector2(118f, bottom), new Vector2(560f, line * list.Length));
        MenuBarController ctrl = bar.gameObject.AddComponent<MenuBarController>(); ctrl.fadeGroup = show.menu; ctrl.items.Clear();
        for (int i = 0; i < list.Length; i++)
        {
            RectTransform r = Box(bar, list[i].id, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -line * i), new Vector2(520f, line));
            Image hit = Img(r, null, new Color(0f, 0f, 0f, 0f), true);
            Button b = r.gameObject.AddComponent<Button>(); b.targetGraphic = hit; b.transition = Selectable.Transition.None;
            Navigation nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            UnityEventTools.AddPersistentListener(b.onClick, list[i].act);
            Image stroke = Img(Box(r, "Stroke", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-6f, 0f), new Vector2(520f, 60f)), Pic("Menu_Stroke"), new Color(0.62f, 0.07f, 0.03f, 0f));
            stroke.type = Image.Type.Filled; stroke.fillMethod = Image.FillMethod.Horizontal; stroke.fillAmount = 0f;
            Image mark = Img(Box(r, "Mark", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-12f, 0f), new Vector2(4f, 46f)), null, new Color(0.86f, 0.13f, 0.06f, 1f));
            Text label = Txt(Box(r, "Label", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(500f, line)), list[i].label, 40, bone, TextAnchor.MiddleLeft);
            MenuBarItem item = r.gameObject.AddComponent<MenuBarItem>();
            item.label = label; item.stroke = stroke; item.mark = mark; item.about = list[i].about; item.showsLastSave = list[i].id == "resume"; item.showsAchievements = list[i].id == "achievements";
            ctrl.items.Add(item);
            if (list[i].id == "resume") m.resumeButton = b;
        }
        ctrl.hint = Txt(Box(menu, "Hint", Vector2.zero, Vector2.zero, new Vector2(122f, 106f), new Vector2(900f, 34f)), "", 22, new Color(0.78f, 0.73f, 0.66f, 0f), TextAnchor.LowerLeft);
        Color dim = new Color(0.62f, 0.58f, 0.53f, 0.55f);
        Txt(Box(menu, "Keys", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-64f, 46f), new Vector2(700f, 26f)), "W  S   select        ENTER   confirm", 18, dim, TextAnchor.LowerRight);
        Txt(Box(menu, "Studio", Vector2.zero, Vector2.zero, new Vector2(122f, 46f), new Vector2(700f, 26f)), "HOLLOWVEIN STUDIOS", 18, dim, TextAnchor.LowerLeft);

        // ------ the question
        RectTransform ask = Full(root, "New Game Question");
        Img(ask, null, new Color(0f, 0f, 0f, 0.82f), true);
        RectTransform win = Box(ask, "Window", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 330f));
        Img(Box(win, "Line top", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 2f)), null, new Color(0.62f, 0.10f, 0.05f, 0.9f));
        Img(Box(win, "Line bottom", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 2f)), null, new Color(0.62f, 0.10f, 0.05f, 0.9f));
        Txt(Box(win, "Head", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(780f, 60f)), "BEGIN A NEW NIGHT?", 44, new Color(0.95f, 0.92f, 0.87f), TextAnchor.MiddleCenter);
        Txt(Box(win, "Text", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(780f, 60f)), "Your last checkpoint will be lost. Saved slots stay.", 24, new Color(0.76f, 0.71f, 0.65f), TextAnchor.MiddleCenter);
        Button yes = TextButton(win, "Yes", "BEGIN", new Vector2(-150f, -92f), new Vector2(240f, 62f), 28, out _), no = TextButton(win, "No", "BACK", new Vector2(150f, -92f), new Vector2(240f, 62f), 28, out _);
        UnityEventTools.AddPersistentListener(yes.onClick, m.ConfirmNewGame); UnityEventTools.AddPersistentListener(no.onClick, m.CancelNewGame);
        ask.gameObject.SetActive(false);
        ctrl.question = ask.gameObject; m.newGameQuestion = ask.gameObject;
        m.mainMenuScreen = menu.gameObject; m.settingsScreen = null;

        // ------ curtain over everything
        RectTransform cur = Full(root, "Curtain");
        show.curtain = Img(cur, null, Color.black);
        show.curtain.enabled = false;
        EditorUtility.SetDirty(m); EditorUtility.SetDirty(show);
        return "interface ready, font=" + (font != null) + " pictures=" + (Pic("Title_Letters") != null);
    }
}
#endif
