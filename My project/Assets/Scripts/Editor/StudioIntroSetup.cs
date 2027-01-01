using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the studio intro (Systems/StudioIntro) into Assets/Scenes/Intro.unity: the letters are cut out of the outlines of the game's own
/// font (Models/Logo/Letters.txt), the vein starts exactly in the hole of the second O. The old flat intro stays in the scene, switched off.
/// </summary>
public static class StudioIntroSetup
{
    const string Dir = "Assets/Models/Logo/"; const float Cap = 3f, U = Cap / 810f, Deep = 0.62f, Bevel = 0.05f;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static Dictionary<char, List<List<Vector2>>> glyphs; static Dictionary<char, float> widths;

    [MenuItem("Tools/Last Corridor/Build the studio intro")]
    public static string Run()
    {
        if (Application.isPlaying) return "stop Play first";
        ReadLetters(); Tex(Dir + "TLC_Logo_Noise.png", TextureWrapMode.Repeat, false); Tex(Dir + "TLC_Logo_Veins.png", TextureWrapMode.Clamp, false);
        foreach (string e in new[] { "TLC_Logo_Eye.png", "TLC_Logo_EyeShut.png" }) if (File.Exists(Dir + e)) Tex(Dir + e, TextureWrapMode.Clamp, true);

        // ---- the word
        Shape s = new Shape(); const float gap = 92f, word = 250f; float w = 0f; string text = "HOLLOWVEIN"; for (int i = 0; i < 10; i++) w += widths[text[i]] + (i == 5 ? word : i < 9 ? gap : 0f);
        float x = -w * 0.5f; float mouth = 0f; List<Vector2> hole = null;
        for (int i = 0; i < 10; i++)
        {
            Letter(s, text[i], new Vector2(x * U, 0f), U, 0f, Deep, Bevel, new Color(i > 5 ? 1f : 0f, 0f, 1f));
            if (i == 4) { hole = new List<Vector2>(); foreach (Vector2 p in glyphs['O'][1]) hole.Add(p * U + new Vector2(x * U, 0f)); mouth = Mid(hole).x; }
            x += widths[text[i]] + (i == 5 ? word : gap);
        }
        Mesh word3D = Save(s, "HollowVein"); 
        Shape st = new Shape(); const float u2 = 0.50f / 810f, g2 = 760f; string t2 = "STUDIOS"; float w2 = 0f; foreach (char c in t2) w2 += widths[c] + g2; w2 -= g2; float x2 = -w2 * 0.5f;
        foreach (char c in t2) { Letter(st, c, new Vector2(x2 * u2, -2.55f), u2, 0f, 0.12f, 0.010f, new Color(0f, 0f, 0f)); x2 += widths[c] + g2; }
        Mesh small = Save(st, "Studios");
        for (int i = 0; i < hole.Count; i++) hole[i] -= new Vector2(mouth, 0f);

        // ---- materials
        Shader logo = Shader.Find("TLC/Studio Logo"), vein = Shader.Find("TLC/Vein"); Texture2D noise = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "TLC_Logo_Noise.png"), veins = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "TLC_Logo_Veins.png");
        Material mL = Mat("Letters", logo, 2000), mS = Mat("Studios", logo, 2000), mMist = Mat("Mist", logo, 2005), mCap = Mat("Mask", logo, 1950), mEye = Mat("Eye", logo, 2020), mW = Mat("Vein", vein, 2010), mC = Mat("Cells", vein, 2011);
        foreach (Material m in new[] { mL, mS, mMist, mCap, mEye }) { m.SetTexture("_Noise", noise); m.SetTexture("_Veins", veins); m.SetFloat("_Mouth", mouth); }
        mMist.SetFloat("_Kind", 1f); mMist.SetFloat("_Comp", 6f); mMist.SetFloat("_ZW", 0f);
        mCap.SetFloat("_Kind", 2f); mCap.SetFloat("_Op", 2f); mCap.SetFloat("_ZW", 0f); mCap.SetFloat("_Mask", 0f);
        mEye.SetFloat("_Kind", 3f); mEye.SetFloat("_Comp", 3f); mEye.SetFloat("_ZW", 0f); mEye.SetTexture("_Pic", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "TLC_Logo_Eye.png"));
        mW.SetTexture("_Noise", noise); mC.SetTexture("_Noise", noise); mC.SetFloat("_Cells", 1f);
        foreach (Material m in new[] { mL, mS, mMist, mCap, mEye, mW, mC }) EditorUtility.SetDirty(m);

        // ---- the scene
        string path = "Assets/Scenes/Intro.unity"; Scene before = SceneManager.GetActiveScene(); Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); SceneManager.SetActiveScene(scene);
        foreach (GameObject g in scene.GetRootGameObjects())
        {
            if (g.name == "Studio Intro") Object.DestroyImmediate(g);
            else if (g.name == "IntroCanvas") { g.SetActive(false); g.name = "IntroCanvas"; }
            else if (g.name == "Main Camera") g.SetActive(false);
        }
        GameObject root = new GameObject("Studio Intro"); StudioIntro si = root.AddComponent<StudioIntro>(); si.mouthX = mouth;
        GameObject cg = new GameObject("Intro Camera") { tag = "MainCamera" }; cg.transform.SetParent(root.transform); Camera cam = cg.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = 0.03f; cam.farClipPlane = 70f; cam.fieldOfView = 78f; cg.AddComponent<AudioListener>();
        UniversalAdditionalCameraData cd = cam.GetUniversalAdditionalCameraData(); cd.renderPostProcessing = true; cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; cd.renderShadows = false; cd.volumeLayerMask = 1; si.cam = cam;

        si.letters = Part(root, "HOLLOWVEIN", word3D, mL); si.studios = Part(root, "STUDIOS", small, mS);
        si.mist = Part(root, "Mist", Quad("Mist", 70f, 34f), mMist); si.mist.transform.localPosition = new Vector3(0f, 0f, 5f);
        si.eye = Part(root, "Somebody in the O", Quad("Eye", 1.15f, 2.3f), mEye); si.eye.transform.localPosition = new Vector3(mouth, 0f, 0.8f);
        GameObject tube = new GameObject("Vein"); tube.transform.SetParent(root.transform); tube.transform.localPosition = new Vector3(mouth, 0f, 0f);
        Part(tube, "Opening (mask)", Cap2(hole), mCap); si.wall = Part(tube, "Wall", Tube(hole), mW); si.cells = Part(tube, "Blood cells", Cells(), mC);
        Material red = AssetDatabase.LoadAssetAtPath<Material>(Dir + "TLC_Line.mat"); if (red == null) { red = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(red, Dir + "TLC_Line.mat"); } red.SetColor("_BaseColor", new Color(0.40f, 0.035f, 0.02f));
        si.lineLeft = LineOf(root, "Line left", -1f, w2 * u2 * 0.5f + 0.55f, red); si.lineRight = LineOf(root, "Line right", 1f, w2 * u2 * 0.5f + 0.55f, red);

        // picture finish
        VolumeProfile vp = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Dir + "TLC_Intro_Look.asset"); if (vp == null) { vp = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(vp, Dir + "TLC_Intro_Look.asset"); }
        for (int i = vp.components.Count - 1; i >= 0; i--) { Object.DestroyImmediate(vp.components[i], true); } vp.components.Clear();
        Bloom bl = Add<Bloom>(vp); bl.threshold.Override(0.75f); bl.intensity.Override(0.75f); bl.scatter.Override(0.66f); bl.tint.Override(new Color(1f, 0.86f, 0.80f));
        Vignette vg = Add<Vignette>(vp); vg.intensity.Override(0.34f); vg.smoothness.Override(0.55f); Tonemapping tm = Add<Tonemapping>(vp); tm.mode.Override(TonemappingMode.Neutral);
        ChromaticAberration ca = Add<ChromaticAberration>(vp); ca.intensity.Override(0.10f); FilmGrain fg = Add<FilmGrain>(vp); fg.type.Override(FilmGrainLookup.Thin1); fg.intensity.Override(0.18f); EditorUtility.SetDirty(vp);
        GameObject vo = new GameObject("Look"); vo.transform.SetParent(root.transform); Volume v = vo.AddComponent<Volume>(); v.isGlobal = true; v.priority = 50f; v.sharedProfile = vp;

        // sound
        AudioSource a = root.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 0f; a.priority = 0; a.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/Intro/TLC_Studio_Intro.ogg"); si.sound = a;
        si.eyeOpen = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "TLC_Logo_Eye.png"); si.eyeClosed = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "TLC_Logo_EyeShut.png");

        // canvas: fade and the card
        GameObject co = new GameObject("Card and fade"); co.transform.SetParent(root.transform); Canvas cv = co.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 10; CanvasScaler cs = co.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 1f;
        RectTransform k = Rect("Card", co.transform, Vector2.zero, new Vector2(1920f, 1080f)); Image kb = k.gameObject.AddComponent<Image>(); kb.color = Color.black; kb.raycastTarget = false; k.anchorMin = Vector2.zero; k.anchorMax = Vector2.one; k.sizeDelta = Vector2.zero; si.card = k.gameObject.AddComponent<CanvasGroup>();
        Label(k, "Head", "WARNING", 34, TLCUIFactory.Blood, 118f); Image ln = Rect("Line", k, new Vector2(0f, 82f), new Vector2(84f, 2f)).gameObject.AddComponent<Image>(); ln.color = TLCUIFactory.Blood; ln.raycastTarget = false;
        Label(k, "Text", "This game contains flashing lights, sudden loud sounds, blood and violence.\nIf you are sensitive to flashing lights, talk to a doctor before you play.", 27, TLCUIFactory.Bone, 14f);
        Label(k, "Phones", "Headphones on.  Lights off.", 27, TLCUIFactory.Dim, -94f);
        RectTransform fr = Rect("Fade", co.transform, Vector2.zero, Vector2.zero); fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; si.fade = fr.gameObject.AddComponent<Image>(); si.fade.color = Color.black; si.fade.raycastTarget = false;

        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); SceneManager.SetActiveScene(before); EditorSceneManager.CloseScene(scene, true);
        return "word " + word3D.vertexCount + " verts, " + (w * U).ToString("F1") + " m, O at " + mouth.ToString("F2");
    }

    // ------------------------------------------------------------------ small helpers
    static void Label(Transform p, string n, string text, int size, Color c, float y) { Text t = TLCUIFactory.Txt(p, n, text, size, c, TextAnchor.MiddleCenter); RectTransform r = t.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(1500f, 110f); r.anchoredPosition = new Vector2(0f, y); t.lineSpacing = 1.25f; }
    static RectTransform Rect(string n, Transform p, Vector2 at, Vector2 size) { GameObject g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(p, false); RectTransform r = (RectTransform)g.transform; r.sizeDelta = size; r.anchoredPosition = at; return r; }
    static T Add<T>(VolumeProfile p) where T : VolumeComponent { T c = p.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); return c; }
    static Material Mat(string n, Shader s, int queue) { string p = Dir + "TLC_Logo_" + n + ".mat"; Material m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, p); } m.shader = s; m.renderQueue = queue; return m; }
    static Renderer Part(GameObject parent, string n, Mesh m, Material mat) { GameObject g = new GameObject(n); g.transform.SetParent(parent.transform, false); g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return r; }
    static Transform LineOf(GameObject root, string n, float dir, float from, Material m) { GameObject g = new GameObject(n); g.transform.SetParent(root.transform, false); g.transform.localPosition = new Vector3(dir * from, -2.55f, 0f); Renderer r = Part(g, "Line", Quad("Line", 2.6f, 0.022f), m); r.transform.localPosition = new Vector3(dir * 1.3f, 0f, 0f); return g.transform; }
    static void Tex(string p, TextureWrapMode wrap, bool picture)
    {
        TextureImporter t = AssetImporter.GetAtPath(p) as TextureImporter; if (t == null) return; t.textureType = TextureImporterType.Default; t.sRGBTexture = picture; t.wrapMode = wrap; t.npotScale = TextureImporterNPOTScale.None; t.mipmapEnabled = true; t.maxTextureSize = 2048; t.anisoLevel = 4; t.alphaIsTransparency = false; t.textureCompression = picture ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed; t.SaveAndReimport();
    }

    // ------------------------------------------------------------------ meshes
    class Shape { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Color> c = new List<Color>(); public List<int> t = new List<int>(); }
    static Mesh Save(Shape s, string n) { Mesh m = Asset(n); m.indexFormat = IndexFormat.UInt32; m.SetVertices(s.v); m.SetNormals(s.n); m.SetColors(s.c); m.SetTriangles(s.t, 0); m.RecalculateBounds(); EditorUtility.SetDirty(m); return m; }
    static Mesh Asset(string n) { string p = Dir + "TLC_" + n + ".asset"; Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(p); if (m == null) { m = new Mesh { name = n }; AssetDatabase.CreateAsset(m, p); } m.Clear(); return m; }

    static void ReadLetters()
    {
        glyphs = new Dictionary<char, List<List<Vector2>>>(); widths = new Dictionary<char, float>(); char now = ' '; float left = 0f;
        foreach (string line in File.ReadAllLines(Dir + "Letters.txt"))
        {
            if (line.StartsWith("#")) { string[] q = line.Split(' '); now = q[1][0]; left = float.Parse(q[2], Inv); widths[now] = float.Parse(q[4], Inv); glyphs[now] = new List<List<Vector2>>(); continue; }
            if (line.Trim().Length == 0) continue; List<Vector2> c = new List<Vector2>();
            foreach (string p in line.Trim().Split(' ')) { string[] q = p.Split(','); Vector2 a = new Vector2(float.Parse(q[0], Inv) - left, 787.9f - float.Parse(q[1], Inv)); if (c.Count == 0 || (c[c.Count - 1] - a).magnitude > 1.5f) c.Add(a); }
            if ((c[0] - c[c.Count - 1]).magnitude < 1.5f) c.RemoveAt(c.Count - 1);
            float area = 0f; for (int i = 0; i < c.Count; i++) { Vector2 a = c[i], b = c[(i + 1) % c.Count]; area += a.x * b.y - b.x * a.y; }
            if (area > 0f != (glyphs[now].Count == 0)) c.Reverse();          // outline against the clock, hole with it: the letter is always on the left
            glyphs[now].Add(c);
        }
    }
    static Vector2 Mid(List<Vector2> c) { Vector2 a = c[0], b = c[0]; foreach (Vector2 p in c) { a = Vector2.Min(a, p); b = Vector2.Max(b, p); } return (a + b) * 0.5f; }

    static void Letter(Shape s, char ch, Vector2 at, float u, float z, float deep, float bevel, Color col)
    {
        List<List<Vector2>> inner = new List<List<Vector2>>();
        foreach (List<Vector2> raw in glyphs[ch])
        {
            int n = raw.Count; Vector2[] p = new Vector2[n], left = new Vector2[n]; for (int i = 0; i < n; i++) p[i] = raw[i] * u + at;
            for (int i = 0; i < n; i++) { Vector2 d = (p[(i + 1) % n] - p[i]).normalized; left[i] = new Vector2(-d.y, d.x); }
            List<Vector2> ins = new List<Vector2>(); for (int i = 0; i < n; i++) { Vector2 a = left[(i + n - 1) % n], b = left[i]; ins.Add(p[i] + (a + b) * (bevel / Mathf.Max(0.35f, 1f + Vector2.Dot(a, b)))); }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n; Vector2 pr = left[(i + n - 1) % n], me = left[i], nx = left[j]; Vector2 na = Vector2.Dot(pr, me) > 0.75f ? (pr + me).normalized : me, nb = Vector2.Dot(nx, me) > 0.75f ? (nx + me).normalized : me;
                Color edge = col; edge.g = 1f; Vector3 A = -(Vector3)na, B = -(Vector3)nb;
                Four(s, V3(ins[i], z), V3(ins[j], z), V3(p[j], z + bevel), V3(p[i], z + bevel), (A + Vector3.back).normalized, (B + Vector3.back).normalized, (B + Vector3.back).normalized, (A + Vector3.back).normalized, edge);
                Four(s, V3(p[i], z + bevel), V3(p[j], z + bevel), V3(p[j], z + deep), V3(p[i], z + deep), A, B, B, A, col);
            }
            inner.Add(ins);
        }
        // the face
        List<Vector2> poly = new List<Vector2>(inner[0]); if (inner.Count > 1) poly = Bridge(poly, inner[1]);
        int o = s.v.Count; foreach (Vector2 q in poly) { s.v.Add(V3(q, z)); s.n.Add(Vector3.back); s.c.Add(col); }
        List<int> tri = Ears(poly); for (int i = 0; i < tri.Count; i += 3) { s.t.Add(o + tri[i]); s.t.Add(o + tri[i + 2]); s.t.Add(o + tri[i + 1]); }
    }
    static Vector3 V3(Vector2 p, float z) => new Vector3(p.x, p.y, z);
    static void Four(Shape s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Color col)
    {
        int o = s.v.Count; s.v.Add(a); s.v.Add(b); s.v.Add(c); s.v.Add(d); s.n.Add(na); s.n.Add(nb); s.n.Add(nc); s.n.Add(nd); for (int i = 0; i < 4; i++) s.c.Add(col);
        bool ok = Vector3.Dot(Vector3.Cross(b - a, c - a), na + nc) > 0f; s.t.AddRange(ok ? new[] { o, o + 1, o + 2, o, o + 2, o + 3 } : new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
    }
    static List<Vector2> Bridge(List<Vector2> outer, List<Vector2> hole)
    {
        int bo = 0, bh = 0; float best = 1e9f; for (int i = 0; i < outer.Count; i++) for (int j = 0; j < hole.Count; j++) { float d = (outer[i] - hole[j]).sqrMagnitude; if (d < best) { best = d; bo = i; bh = j; } }
        List<Vector2> r = new List<Vector2>(); for (int i = 0; i <= bo; i++) r.Add(outer[i]); for (int j = 0; j <= hole.Count; j++) r.Add(hole[(bh + j) % hole.Count]); for (int i = bo; i < outer.Count; i++) r.Add(outer[i]); return r;
    }
    static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
    static List<int> Ears(List<Vector2> p)
    {
        List<int> id = new List<int>(), t = new List<int>(); for (int i = 0; i < p.Count; i++) id.Add(i); int guard = 0;
        while (id.Count > 3 && guard++ < 5000)
        {
            bool cut = false;
            for (int i = 0; i < id.Count; i++)
            {
                int a = id[(i + id.Count - 1) % id.Count], b = id[i], c = id[(i + 1) % id.Count]; if (Cross(p[a], p[b], p[c]) <= 1e-9f) continue; bool free = true;
                foreach (int k in id) { if (p[k] == p[a] || p[k] == p[b] || p[k] == p[c]) continue; if (Cross(p[a], p[b], p[k]) >= 0f && Cross(p[b], p[c], p[k]) >= 0f && Cross(p[c], p[a], p[k]) >= 0f) { free = false; break; } }
                if (!free) continue; t.Add(a); t.Add(b); t.Add(c); id.RemoveAt(i); cut = true; break;
            }
            if (!cut) { for (int i = 0; i < id.Count; i++) if (Mathf.Abs(Cross(p[id[(i + id.Count - 1) % id.Count]], p[id[i]], p[id[(i + 1) % id.Count]])) <= 1e-9f) { id.RemoveAt(i); cut = true; break; } if (!cut) break; }
        }
        if (id.Count == 3) t.AddRange(id); return t;
    }
    static Mesh Quad(string n, float w, float h) { Mesh m = Asset("Quad_" + n); w *= 0.5f; h *= 0.5f; m.vertices = new[] { new Vector3(-w, -h), new Vector3(w, -h), new Vector3(-w, h), new Vector3(w, h) }; m.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }; m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back }; m.triangles = new[] { 0, 2, 1, 1, 2, 3 }; m.RecalculateBounds(); EditorUtility.SetDirty(m); return m; }
    static Mesh Cap2(List<Vector2> hole)
    {
        Mesh m = Asset("Opening"); List<Vector3> v = new List<Vector3> { Vector3.zero }; foreach (Vector2 p in hole) v.Add(p); List<int> t = new List<int>(); int n = hole.Count;
        for (int i = 0; i < n; i++) { int a = i + 1, b = (i + 1) % n + 1; if (Vector3.Cross(v[a], v[b]).z < 0f) t.AddRange(new[] { 0, a, b }); else t.AddRange(new[] { 0, b, a }); }
        m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); EditorUtility.SetDirty(m); return m;
    }
    static Mesh Tube(List<Vector2> hole)
    {
        const int M = 64, R = 150; const float rad = 1.25f, length = 47f;
        // the opening, walked round from the right-hand middle against the clock with equal steps
        List<Vector2> c = new List<Vector2>(hole); float area = 0f; for (int i = 0; i < c.Count; i++) { Vector2 a = c[i], b = c[(i + 1) % c.Count]; area += a.x * b.y - b.x * a.y; } if (area < 0f) c.Reverse();
        int st = 0; float bestd = 1e9f; for (int i = 0; i < c.Count; i++) { Vector2 a = c[i], b = c[(i + 1) % c.Count]; if (a.x > 0f && a.y <= 0f && b.y > 0f && Mathf.Abs(a.y) + Mathf.Abs(b.y) < bestd + 99f) { st = i; bestd = 0f; } }
        Vector2 s0 = c[st], s1 = c[(st + 1) % c.Count]; Vector2 first = Vector2.Lerp(s0, s1, Mathf.InverseLerp(s0.y, s1.y, 0f)); List<Vector2> walk = new List<Vector2> { first }; for (int i = 1; i <= c.Count; i++) walk.Add(c[(st + i) % c.Count]); walk.Add(first);
        float total = 0f; for (int i = 1; i < walk.Count; i++) total += (walk[i] - walk[i - 1]).magnitude; Vector2[] slot = new Vector2[M + 1]; int seg = 1; float done = 0f;
        for (int k = 0; k <= M; k++) { float want = total * k / M; while (seg < walk.Count - 1 && done + (walk[seg] - walk[seg - 1]).magnitude < want) { done += (walk[seg] - walk[seg - 1]).magnitude; seg++; } float l = (walk[seg] - walk[seg - 1]).magnitude; slot[k] = Vector2.Lerp(walk[seg - 1], walk[seg], l < 1e-6f ? 0f : Mathf.Clamp01((want - done) / l)); }
        List<Vector3> v = new List<Vector3>(), nn = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>();
        for (int r = 0; r <= R; r++)
        {
            float q = r / (float)R, z = Bevel + (length - Bevel) * Mathf.Pow(q, 1.5f), k = Mathf.SmoothStep(0f, 1f, (z - Deep) / 5.5f);
            for (int i = 0; i <= M; i++) { float a = i * Mathf.PI * 2f / M; Vector2 round = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), d = (slot[(i + 1) % M] - slot[(i + M - 1) % M]).normalized, inw = new Vector2(-d.y, d.x); v.Add(V3(Vector2.Lerp(slot[i] * 0.995f, round * rad, k), z)); nn.Add(((Vector3)Vector2.Lerp(inw, -round, k)).normalized); uv.Add(new Vector2(i / (float)M, z)); }
        }
        for (int r = 0; r < R; r++) for (int i = 0; i < M; i++) { int a = r * (M + 1) + i, b = a + 1, e = a + M + 1, f = e + 1; bool ok = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[e] - v[a]), nn[a]) > 0f; t.AddRange(ok ? new[] { a, b, e, b, f, e } : new[] { a, e, b, b, e, f }); }
        Mesh m = Asset("Vein"); m.SetVertices(v); m.SetNormals(nn); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.bounds = new Bounds(new Vector3(0f, 0f, 24f), new Vector3(9f, 9f, 60f)); EditorUtility.SetDirty(m); return m;
    }
    /// <summary>All blood cells in one mesh: a red blood cell is a disc with a dent on both sides.</summary>
    static Mesh Cells()
    {
        const int count = 210, seg = 22; Vector2[] prof = { new Vector2(0f, 0.10f), new Vector2(0.35f, 0.13f), new Vector2(0.65f, 0.24f), new Vector2(0.88f, 0.22f), new Vector2(1f, 0f), new Vector2(0.88f, -0.22f), new Vector2(0.65f, -0.24f), new Vector2(0.35f, -0.13f), new Vector2(0f, -0.10f) };
        List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<Vector4> d = new List<Vector4>(); List<int> t = new List<int>(); System.Random rnd = new System.Random(5);
        for (int c = 0; c < count; c++)
        {
            Vector4 s = new Vector4((float)rnd.NextDouble(), (float)rnd.NextDouble(), 0.25f + 0.72f * Mathf.Sqrt((float)rnd.NextDouble()), (float)rnd.NextDouble() * 6.2832f); int o = v.Count;
            for (int p = 0; p < prof.Length; p++) for (int i = 0; i <= seg; i++)
                {
                    float a = i * Mathf.PI * 2f / seg; Vector2 e = prof[Mathf.Min(p + 1, prof.Length - 1)] - prof[Mathf.Max(p - 1, 0)]; Vector2 nr = p == 0 ? Vector2.up : p == prof.Length - 1 ? Vector2.down : new Vector2(-e.y, e.x).normalized;
                    v.Add(new Vector3(Mathf.Cos(a) * prof[p].x, prof[p].y, Mathf.Sin(a) * prof[p].x)); n.Add(new Vector3(Mathf.Cos(a) * nr.x, nr.y, Mathf.Sin(a) * nr.x)); d.Add(s);
                }
            for (int p = 0; p < prof.Length - 1; p++) for (int i = 0; i < seg; i++) { int a = o + p * (seg + 1) + i, b = a + 1, e = a + seg + 1, f = e + 1; bool ok = Vector3.Dot(Vector3.Cross(v[b] - v[a] + (v[f] - v[e]), v[e] - v[a]), n[a] + n[f]) > 0f; t.AddRange(ok ? new[] { a, b, e, b, f, e } : new[] { a, e, b, b, e, f }); }
        }
        Mesh m = Asset("Cells"); m.indexFormat = IndexFormat.UInt32; m.SetVertices(v); m.SetNormals(n); m.SetUVs(1, d); m.SetTriangles(t, 0); m.bounds = new Bounds(new Vector3(0f, 0f, 24f), new Vector3(9f, 9f, 60f)); EditorUtility.SetDirty(m); return m;
    }
}
