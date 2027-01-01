using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The head office: gives the room its real walls, floor and ceiling back (the blood is laid on top by GoreDressing.HeadOffice, in the right size)
/// and builds the works of the grandfather clock: enamel dial, steel hands that turn, brass bezel, glass, pendulum. May be run again.
/// </summary>
public static class ClockSetup
{
    const string Dir = "Assets/Models/Clock";
    public static string Log = "";

    [MenuItem("Tools/Last Corridor/Build the clock and the head office")]
    public static string Run()
    {
        if (Application.isPlaying) return "stop Play first";
        Log = ""; Directory.CreateDirectory(Dir);
        GrandfatherClockPuzzle puzzle = Object.FindAnyObjectByType<GrandfatherClockPuzzle>(FindObjectsInactive.Include);
        if (puzzle == null) return "no clock";
        foreach (string n in new[] { "Face", "Hour", "Minute" }) Picture(n);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        Material face = Mat("TLC_Clock_Face", lit, m => { m.SetTexture("_BaseMap", Tex("Face")); m.SetFloat("_Smoothness", 0.35f); });
        Material Hand(string n) => Mat("TLC_Clock_" + n, lit, m => { m.SetTexture("_BaseMap", Tex(n)); m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cutoff", 0.42f); m.renderQueue = 2450; m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.3f); });
        Material brass = Mat("TLC_Clock_Brass", lit, m => { m.SetColor("_BaseColor", new Color(0.55f, 0.38f, 0.15f)); m.SetFloat("_Metallic", 0.9f); m.SetFloat("_Smoothness", 0.58f); });
        Material glass = Mat("TLC_Clock_Glass", lit, m => { See(m); m.SetColor("_BaseColor", new Color(0.7f, 0.8f, 0.85f, 0.03f)); m.SetFloat("_Smoothness", 0.9f); m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); });
        Material shard = Mat("TLC_Clock_Shards", lit, m => { See(m); m.SetColor("_BaseColor", new Color(0.62f, 0.74f, 0.76f, 0.34f)); m.SetFloat("_Smoothness", 0.97f); m.SetFloat("_Cull", 0f); });
        Material wood = Mat("TLC_Fan_Wood", lit, m => { m.SetColor("_BaseColor", new Color(0.10f, 0.065f, 0.045f)); m.SetFloat("_Smoothness", 0.42f); m.SetFloat("_Metallic", 0.15f); });

        // ------------------------------------------------ the room
        Transform office = GameObject.Find("Office_floor")?.transform.parent;
        if (office != null)
        {
            Surface(office.gameObject, "Wall_3"); Surface(office.Find("Office_floor")?.gameObject, "WoodFloor"); Surface(office.Find("Office_roof")?.gameObject, "Wall_2");
            foreach (MeshRenderer r in office.GetComponentsInChildren<MeshRenderer>(true)) if (r.transform.parent.name == "Conion_Ceiling_Fan") { r.sharedMaterials = Enumerable.Repeat(wood, r.sharedMaterials.Length).ToArray(); EditorUtility.SetDirty(r); }
        }
        else Log += "no office! ";

        // ------------------------------------------------ the works
        Transform clock = puzzle.transform;
        Transform old = clock.Find("Clock Work"); if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject root = new GameObject("Clock Work"); root.transform.SetParent(clock, false);
        root.transform.SetPositionAndRotation(clock.position, clock.rotation); Vector3 ls = clock.lossyScale; root.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
        Renderer oldDial = clock.Find("ziffernblatt")?.GetComponent<Renderer>();
        Vector3 c = root.transform.InverseTransformPoint(oldDial.bounds.center); oldDial.enabled = false; c.x = 0f;
        const float R = 0.158f;
        Transform dial = new GameObject("Dial").transform; dial.SetParent(root.transform, false); dial.localPosition = new Vector3(c.x, c.y, c.z + 0.009f);
        Part(dial, "Face", Disc(R), face, 0f);
        Part(dial, "Bezel", Ring(R, 0.011f), brass, 0.004f);
        Transform h = Part(dial, "Hour hand", Blade("Hour", 0.150f), Hand("Hour"), 0.005f).transform, mi = Part(dial, "Minute hand", Blade("Minute", 0.176f), Hand("Minute"), 0.009f).transform;
        Part(dial, "Cap", Disc(0.0055f, "Cap"), brass, 0.0115f);
        Part(dial, "Glass", Disc(R - 0.004f, "Glass"), glass, 0.016f).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // blood that runs out from under the dial (the quarter past three)
        Material run = Mat("TLC_Blood_Clock", Shader.Find("TLC/Blood"), m => { m.SetFloat("_Kind", 6f); m.SetFloat("_Run", 0f); m.SetFloat("_Seed", 5f); });
        MeshRenderer bleed = Part(root.transform, "Bleeding", Square(), run, 0f); bleed.transform.localPosition = new Vector3(0f, c.y - 0.145f, c.z + 0.029f); bleed.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward); bleed.transform.localScale = new Vector3(0.20f, 1f, 0.29f); bleed.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // broken glass
        MeshRenderer sh = Part(root.transform, "Broken glass", Shards(), shard, 0f); sh.transform.localPosition = new Vector3(0f, 0.004f, 0.50f); sh.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ClockWork w = root.AddComponent<ClockWork>(); w.hour = h; w.minute = mi;
        w.tick = Sound("TLC_Clock_Tick"); w.tock = Sound("TLC_Clock_Tock"); w.ratchet = Sound("TLC_Valve_Turn");
        if (puzzle.pendulumVisual != null)
        {
            Transform p = puzzle.pendulumVisual.transform; Renderer pr = p.GetComponent<Renderer>(); pr.sharedMaterial = brass; pr.enabled = true;
            // the bob has to swing inside the case: a little narrower, exactly in the middle
            Vector3 q = p.localScale; if (Mathf.Abs(q.x - q.y) < 0.01f || Mathf.Abs(q.z - q.y) < 0.01f) p.localScale = q * 0.80f;
            Vector3 b = root.transform.InverseTransformPoint(Center(p)); p.position += root.transform.TransformVector(new Vector3(-b.x, 1.02f - b.y, 0.055f - b.z));
            w.pendulum = p; w.hook = new Vector3(0f, 1.50f, 0.055f); EditorUtility.SetDirty(p);
        }
        else Log += "no pendulum! ";

        ClockFinale f = root.AddComponent<ClockFinale>(); f.work = w; f.lamps = puzzle.roomLights; f.bleeding = bleed; f.shards = sh.gameObject; f.chime = puzzle.chimeSound; f.whispers = puzzle.backwardsCreepySound;
        puzzle.work = w; puzzle.finale = f; EditorUtility.SetDirty(puzzle);

        // ------------------------------------------------ the pocket watch of the director (the clue)
        Watch(face, brass, glass);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(puzzle.gameObject.scene); EditorSceneManager.SaveScene(puzzle.gameObject.scene);
        return "ok dial at " + c.ToString("F3") + " " + Log;
    }

    static void Watch(Material face, Material brass, Material glass)
    {
        Transform room = GameObject.Find("SafeCodeNote")?.transform.parent; if (room == null) { Log += "no place for the watch! "; return; }
        Transform old = room.Find("Pocket Watch"); if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject g = new GameObject("Pocket Watch"); g.transform.SetParent(room, false);
        Vector3 from = new Vector3(5.40f, 5.4f, 7.34f); float y = 4.33f;
        foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance)) { y = h.point.y; break; }
        g.transform.position = new Vector3(from.x, y + 0.006f, from.z); g.transform.rotation = Quaternion.Euler(0f, 115f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
        Vector3 s = room.lossyScale; g.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        const float r = 0.034f;
        Part(g.transform, "Back", Disc(r, "Watch Back"), brass, -0.004f); Part(g.transform, "Face", Disc(r, "Watch Face"), face, 0.004f); Part(g.transform, "Case", Ring(r, 0.0052f, "Watch Case"), brass, 0.002f);
        Part(g.transform, "Glass", Disc(r - 0.001f, "Watch Glass"), glass, 0.007f).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Transform a = Part(g.transform, "Hour hand", Blade("Hour", 0.034f, "Watch"), AssetDatabase.LoadAssetAtPath<Material>(Dir + "/TLC_Clock_Hour.mat"), 0.0050f).transform, b = Part(g.transform, "Minute hand", Blade("Minute", 0.038f, "Watch"), AssetDatabase.LoadAssetAtPath<Material>(Dir + "/TLC_Clock_Minute.mat"), 0.0056f).transform;
        a.localRotation = Quaternion.Euler(0f, 0f, 97.5f); b.localRotation = Quaternion.Euler(0f, 0f, 90f);
        MeshRenderer crown = Part(g.transform, "Crown", Ring(0.006f, 0.0018f, "Watch Crown"), brass, 0.001f); crown.transform.localPosition = new Vector3(0f, r + 0.012f, 0.001f);
        MeshRenderer chain = Part(g.transform, "Chain", Chain(), brass, 0f); chain.transform.localPosition = new Vector3(0f, r + 0.017f, 0.001f);
        BoxCollider box = g.AddComponent<BoxCollider>(); box.size = new Vector3(0.14f, 0.16f, 0.05f); box.center = new Vector3(0f, 0.02f, 0.01f); box.isTrigger = false;
        ReadableNote n = g.AddComponent<ReadableNote>(); n.prompt = "Press E to look at the watch";
        n.noteText = "The Director's pocket watch. The glass is cracked, the hands stand still: a quarter past three.\n\nEngraved in the lid: \"For Karlheinz. When the big clock strikes, I will come for you too. - J.\"";
    }

    // ------------------------------------------------------------------ helpers
    static Vector3 Center(Transform t) { Mesh m = t.GetComponent<MeshFilter>().sharedMesh; return t.TransformPoint(m.bounds.center); }
    static AudioClip Sound(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/HorrorAudio/" + n + ".wav") ?? Resources.Load<AudioClip>("HorrorAudio/" + n);
    static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/TLC_Clock_" + n + ".png");

    static void Picture(string n)
    {
        TextureImporter t = AssetImporter.GetAtPath(Dir + "/TLC_Clock_" + n + ".png") as TextureImporter; if (t == null) { Log += "no picture " + n + "! "; return; }
        t.maxTextureSize = 1024; t.anisoLevel = 6; t.wrapMode = TextureWrapMode.Clamp; t.alphaIsTransparency = n != "Face"; t.mipMapsPreserveCoverage = n != "Face"; t.alphaTestReferenceValue = 0.42f; t.SaveAndReimport();
    }

    static void See(Material m)
    {
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_SrcBlend", 1f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_BlendModePreserveSpecular", 1f);
        m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); m.renderQueue = 3000;
    }

    static void Surface(GameObject g, string material)
    {
        MeshRenderer r = g != null ? g.GetComponent<MeshRenderer>() : null; if (r == null) { Log += "no surface for " + material + "! "; return; }
        string p = AssetDatabase.FindAssets(material + " t:Material", new[] { "Assets/Abandoned_Asylum" }).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(x => Path.GetFileNameWithoutExtension(x) == material);
        Material m = p != null ? AssetDatabase.LoadAssetAtPath<Material>(p) : null; if (m == null) { Log += "no " + material + "! "; return; }
        r.sharedMaterials = Enumerable.Repeat(m, r.sharedMaterials.Length).ToArray(); EditorUtility.SetDirty(r);
    }

    static Material Mat(string name, Shader s, System.Action<Material> set)
    {
        string p = Dir + "/" + name + ".mat"; Material m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, p); }
        m.shader = s; set(m); EditorUtility.SetDirty(m); return m;
    }

    static MeshRenderer Part(Transform parent, string name, Mesh m, Material mat, float z)
    {
        GameObject g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = new Vector3(0f, 0f, z);
        g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; return r;
    }

    static Mesh Save(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
    {
        string p = Dir + "/" + name + ".asset"; Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(p); bool fresh = m == null; if (fresh) m = new Mesh(); else m.Clear();
        m.name = name; m.SetVertices(v); if (n != null) m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); if (n == null) m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        if (fresh) AssetDatabase.CreateAsset(m, p); else EditorUtility.SetDirty(m); return m;
    }

    /// <summary>A round plate, front = +z; the player's right is our -x.</summary>
    static Mesh Disc(float r, string name = "Face")
    {
        const int k = 48; List<Vector3> v = new List<Vector3> { Vector3.zero }, n = new List<Vector3> { Vector3.forward }; List<Vector2> uv = new List<Vector2> { new Vector2(0.5f, 0.5f) }; List<int> t = new List<int>();
        for (int i = 0; i <= k; i++) { float a = i * Mathf.PI * 2f / k; Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); v.Add(new Vector3(-d.x, d.y, 0f) * r); n.Add(Vector3.forward); uv.Add(new Vector2(0.5f, 0.5f) + d * 0.492f); if (i < k) t.AddRange(new[] { 0, i + 2, i + 1 }); }
        return Save("Clock " + name, v, n, uv, t);
    }

    static Mesh Ring(float r, float thick, string name = "Bezel")
    {
        const int k = 48, m = 10; List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>();
        for (int i = 0; i <= k; i++) for (int j = 0; j <= m; j++)
            {
                float a = i * Mathf.PI * 2f / k, b = j * Mathf.PI * 2f / m; Vector3 o = new Vector3(-Mathf.Cos(a), Mathf.Sin(a), 0f), d = o * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                v.Add(o * r + d * thick); n.Add(d); uv.Add(new Vector2(i / (float)k * 12f, j / (float)m));
                if (i < k && j < m) { int x = i * (m + 1) + j; t.AddRange(new[] { x, x + 1, x + m + 1, x + 1, x + m + 2, x + m + 1 }); }
            }
        if (Vector3.Dot(Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]), n[t[0]]) < 0f) for (int i = 0; i < t.Count; i += 3) { int x = t[i]; t[i] = t[i + 1]; t[i + 1] = x; }
        return Save("Clock " + name, v, n, uv, t);
    }

    /// <summary>A hand; its axis is 0.16 of the picture above the lower edge.</summary>
    static Mesh Blade(string kind, float length, string set = "Clock")
    {
        float w = length * 0.25f * 0.5f, lo = -0.16f * length, hi = 0.84f * length;
        return Save(set + " " + kind + " hand", new List<Vector3> { new Vector3(w, lo, 0), new Vector3(-w, lo, 0), new Vector3(w, hi, 0), new Vector3(-w, hi, 0) }, Enumerable.Repeat(Vector3.forward, 4).ToList(),
            new List<Vector2> { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, new List<int> { 0, 2, 1, 1, 2, 3 });
    }

    static Mesh Square() => Save("Clock Square", new List<Vector3> { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) }, Enumerable.Repeat(Vector3.up, 4).ToList(),
        new List<Vector2> { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, new List<int> { 0, 2, 1, 1, 2, 3 });

    static Mesh Shards()
    {
        Random.State keep = Random.state; Random.InitState(315); List<Vector3> v = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>();
        for (int i = 0; i < 46; i++)
        {
            float a = Random.value * Mathf.PI * 2f, r = 0.05f + 0.42f * Mathf.Pow(Random.value, 0.8f), s = Mathf.Lerp(0.055f, 0.012f, Mathf.Pow(Random.value, 0.6f)); Vector3 c = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r * 0.75f);
            Quaternion q = Quaternion.Euler(Random.Range(-9f, 9f), Random.value * 360f, Random.Range(-9f, 9f)); int b = v.Count, k = Random.Range(3, 5);
            for (int j = 0; j < k; j++) { float d = (j + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / k; Vector3 p = c + q * new Vector3(Mathf.Cos(d) * s * Random.Range(0.5f, 1.4f), 0f, Mathf.Sin(d) * s); p.y = Mathf.Max(0f, p.y + 0.002f); v.Add(p); uv.Add(Vector2.zero); }
            for (int j = 2; j < k; j++) t.AddRange(new[] { b, b + j, b + j - 1 });
        }
        Random.state = keep; return Save("Clock Shards", v, null, uv, t);
    }

    static Mesh Chain()
    {
        List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>(); Vector3 p = Vector3.zero;
        for (int i = 0; i < 26; i++)
        {
            float a = Mathf.Sin(i * 0.42f) * 1.1f; Vector3 dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f), c = p + dir * 0.0035f; p += dir * 0.0062f; Vector3 flat = i % 2 == 0 ? Vector3.forward : Vector3.Cross(dir, Vector3.forward), side = Vector3.Cross(flat, dir);
            int b = v.Count; const int k = 8, m = 4;
            for (int x = 0; x <= k; x++) for (int y = 0; y <= m; y++) { float u = x * Mathf.PI * 2f / k, w = y * Mathf.PI * 2f / m; Vector3 o = dir * Mathf.Cos(u) * 1.35f + side * Mathf.Sin(u) * 0.8f, d = o.normalized * Mathf.Cos(w) + flat * Mathf.Sin(w); v.Add(c + o * 0.0032f + d * 0.0009f); n.Add(d); uv.Add(Vector2.zero); }
            for (int x = 0; x < k; x++) for (int y = 0; y < m; y++) { int z = b + x * (m + 1) + y; int[] q = { z, z + 1, z + m + 1, z + 1, z + m + 2, z + m + 1 }; if (Vector3.Dot(Vector3.Cross(v[q[1]] - v[q[0]], v[q[2]] - v[q[0]]), n[q[0]]) < 0f) { q[0] = z + 1; q[1] = z; q[3] = z + m + 2; q[4] = z + 1; } t.AddRange(q); }
        }
        return Save("Watch Chain", v, n, uv, t);
    }
}
