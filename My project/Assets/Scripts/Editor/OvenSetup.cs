using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the three iron ovens of the kitchen (KitchenA). They stand exactly where the three boxes stood: the boxes, dials, notes and the
/// puzzle stay what they are, only their look is new. May be run again at any time (menu Tools/Last Corridor/Build the ovens).
/// Own space of an oven: y up, z = out of the wall towards the player, the player's right hand is -x.
/// </summary>
public static class OvenSetup
{
    const string Dir = "Assets/Models/Ovens", Snd = "Assets/Resources/HorrorAudio/";
    const float W = 1.10f, D = 1.0f, H = 2.10f, X0 = -0.36f, X1 = 0.36f, Y0 = 0.86f, Y1 = 1.50f, F = 0.5f;      // the opening: X0...X1, Y0...Y1, front at F

    class Forge
    {
        public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<Color> c = new List<Color>(); public List<int> t = new List<int>();
        public System.Func<Vector3, Color> paint = p => Color.clear;
        void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 nn, float edge)
        {
            int s = v.Count; foreach (Vector3 p in new[] { a, b, d, e }) { v.Add(p); n.Add(nn); uv.Add(Vector2.zero); Color k = paint(p); k.b = Mathf.Max(k.b, edge); c.Add(k); }
            if (Vector3.Dot(Vector3.Cross(b - a, d - a), nn) >= 0f) t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 }); else t.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
        }
        /// <summary>A box with bevelled edges; long sides are cut into pieces so that heat and soot can be painted on it.</summary>
        public void Box(Vector3 m, Vector3 size, float b, Quaternion? turn = null, float wear = 0.8f)
        {
            Quaternion q = turn ?? Quaternion.identity; Vector3 h = size * 0.5f; b = Mathf.Min(b, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
            Vector3 P(float x, float y, float z) => m + q * new Vector3(x, y, z);
            for (int ax = 0; ax < 3; ax++) for (int s = -1; s <= 1; s += 2)
                {
                    int u = (ax + 1) % 3, w = (ax + 2) % 3; float hu = h[u] - b, hw = h[w] - b;
                    int nu = Mathf.Clamp(Mathf.CeilToInt(hu * 2f / 0.12f), 1, 14), nw = Mathf.Clamp(Mathf.CeilToInt(hw * 2f / 0.12f), 1, 14);
                    Vector3 nn = Vector3.zero; nn[ax] = s; Vector3 Q(float a, float e) { Vector3 r = Vector3.zero; r[ax] = s * h[ax]; r[u] = a; r[w] = e; return P(r.x, r.y, r.z); }
                    for (int i = 0; i < nu; i++) for (int j = 0; j < nw; j++)
                            Quad(Q(Mathf.Lerp(-hu, hu, i / (float)nu), Mathf.Lerp(-hw, hw, j / (float)nw)), Q(Mathf.Lerp(-hu, hu, (i + 1f) / nu), Mathf.Lerp(-hw, hw, j / (float)nw)),
                                 Q(Mathf.Lerp(-hu, hu, (i + 1f) / nu), Mathf.Lerp(-hw, hw, (j + 1f) / nw)), Q(Mathf.Lerp(-hu, hu, i / (float)nu), Mathf.Lerp(-hw, hw, (j + 1f) / nw)), q * nn, 0f);
                    // the bevel between this side and the next
                    for (int s2 = -1; s2 <= 1; s2 += 2)
                    {
                        Vector3 A(float e, bool first) { Vector3 r = Vector3.zero; r[ax] = s * (first ? h[ax] : h[ax] - b); r[u] = s2 * (first ? h[u] - b : h[u]); r[w] = e; return P(r.x, r.y, r.z); }
                        Vector3 n2 = Vector3.zero; n2[ax] = s; n2[u] = s2; n2.Normalize();
                        for (int j = 0; j < nw; j++) { float e0 = Mathf.Lerp(-hw, hw, j / (float)nw), e1 = Mathf.Lerp(-hw, hw, (j + 1f) / nw); Quad(A(e0, true), A(e0, false), A(e1, false), A(e1, true), q * n2, wear); }
                    }
                }
        }
        /// <summary>A turned piece: profile = (radius, height along the axis), round the axis 'up' at 'm'.</summary>
        public void Lathe(Vector3 m, Quaternion q, int k, float wear, params Vector2[] p)
        {
            for (int i = 0; i + 1 < p.Length; i++)
            {
                Vector2 d = (p[i + 1] - p[i]).normalized, o = new Vector2(d.y, -d.x);
                int s = v.Count;
                for (int j = 0; j <= k; j++)
                {
                    float a = j * Mathf.PI * 2f / k; Vector3 r = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    for (int e = 0; e < 2; e++) { Vector3 pt = m + q * (r * p[i + e].x + Vector3.up * p[i + e].y); v.Add(pt); n.Add(q * (r * o.x + Vector3.up * o.y)); uv.Add(Vector2.zero); Color col = paint(pt); col.b = Mathf.Max(col.b, Mathf.Abs(o.x) > 0.3f && Mathf.Abs(o.y) > 0.3f ? wear : 0f); c.Add(col); }
                }
                for (int j = 0; j < k; j++) { int a = s + j * 2; t.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); }
            }
        }
        public void Rivet(Vector3 m, Quaternion q, float r) => Lathe(m, q, 8, 0.9f, new Vector2(r, 0), new Vector2(r * 0.86f, r * 0.42f), new Vector2(r * 0.5f, r * 0.68f), new Vector2(0.0002f, r * 0.75f));
        /// <summary>A plate with a round hole.</summary>
        public void Porthole(Vector3 m, float w, float h, float z0, float z1, float r, int k)
        {
            Vector3 Rim(float a, float z) { float x = Mathf.Cos(a), y = Mathf.Sin(a), s = Mathf.Min(w * 0.5f / Mathf.Max(1e-4f, Mathf.Abs(x)), h * 0.5f / Mathf.Max(1e-4f, Mathf.Abs(y))); return m + new Vector3(x * s, y * s, z); }
            Vector3 Hole(float a, float z) => m + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            List<float> an = Enumerable.Range(0, k).Select(i => i * Mathf.PI * 2f / k).ToList(); foreach (int sx in new[] { -1, 1 }) foreach (int sy in new[] { -1, 1 }) an.Add(Mathf.Repeat(Mathf.Atan2(sy * h, sx * w), Mathf.PI * 2f)); an = an.Distinct().OrderBy(x => x).ToList(); an.Add(an[0] + Mathf.PI * 2f);
            for (int i = 0; i + 1 < an.Count; i++)
            {
                float a = an[i], b = an[i + 1]; if (b - a < 1e-5f) continue;
                const int rows = 4; for (int j = 0; j < rows; j++) { float e = j / (float)rows, g = (j + 1f) / rows; for (int s = 0; s < 2; s++) { float z = s == 0 ? z1 : z0; Quad(Vector3.Lerp(Hole(a, z), Rim(a, z), e), Vector3.Lerp(Hole(b, z), Rim(b, z), e), Vector3.Lerp(Hole(b, z), Rim(b, z), g), Vector3.Lerp(Hole(a, z), Rim(a, z), g), Vector3.forward * (s == 0 ? 1 : -1), 0f); } }
                float mid = (a + b) * 0.5f; Vector3 inn = -new Vector3(Mathf.Cos(mid), Mathf.Sin(mid), 0);
                Quad(Hole(a, z0), Hole(b, z0), Hole(b, z1), Hole(a, z1), inn, 0.5f);
                Vector3 e0 = Rim(a, 0) - m, e1 = Rim(b, 0) - m; Vector3 outw = Mathf.Abs(Mathf.Abs(e0.x) - w * 0.5f) < 1e-3f && Mathf.Abs(Mathf.Abs(e1.x) - w * 0.5f) < 1e-3f ? new Vector3(Mathf.Sign(e0.x), 0, 0) : new Vector3(0, Mathf.Sign(e0.y), 0);
                Quad(Rim(a, z0), Rim(b, z0), Rim(b, z1), Rim(a, z1), outw, 0.8f);
            }
        }
        /// <summary>A flat picture (uv 0...1).</summary>
        public void Card(Vector3 m, Vector3 right, Vector3 up)
        {
            int s = v.Count; Vector3 nn = Vector3.Cross(up, right).normalized; Vector3[] p = { m - right - up, m + right - up, m + right + up, m - right + up }; Vector2[] u = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            for (int i = 0; i < 4; i++) { v.Add(p[i]); n.Add(nn); uv.Add(u[i]); c.Add(Color.clear); }
            t.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
        }
        /// <summary>A wall one sees from inside.</summary>
        public void Wall(Vector3 a, Vector3 u, Vector3 w, int nu, int nw)
        {
            Vector3 nn = Vector3.Cross(u, w).normalized;
            for (int i = 0; i < nu; i++) for (int j = 0; j < nw; j++) Quad(a + u * (i / (float)nu) + w * (j / (float)nw), a + u * ((i + 1f) / nu) + w * (j / (float)nw), a + u * ((i + 1f) / nu) + w * ((j + 1f) / nw), a + u * (i / (float)nu) + w * ((j + 1f) / nw), nn, 0f);
        }
        public Mesh Make(string name)
        {
            Mesh m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); m.Optimize();
            string p = Dir + "/" + name + ".asset"; Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (old == null) { AssetDatabase.CreateAsset(m, p); return m; }
            old.Clear(); EditorUtility.CopySerialized(m, old); EditorUtility.SetDirty(old); return old;
        }
    }

    static Material Mat(string name, string shader, System.Action<Material> set)
    {
        string p = Dir + "/" + name + ".mat"; Material m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); }
        m.shader = Shader.Find(shader); set(m); EditorUtility.SetDirty(m); return m;
    }
    static MeshRenderer Part(Transform parent, string name, Mesh m, Material mat, Vector3 at, bool shadow = true)
    {
        GameObject g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = at; g.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; return r;
    }
    static Material Picture(string name, string file, float smooth) => Mat(name, "Universal Render Pipeline/Lit", m =>
    {
        TextureImporter ti = AssetImporter.GetAtPath(Dir + "/" + file) as TextureImporter; if (ti != null && (ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize != 1024)) { ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 1024; ti.anisoLevel = 6; ti.SaveAndReimport(); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/" + file)); m.SetColor("_BaseColor", new Color(0.72f, 0.72f, 0.72f)); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
    });
    /// <summary>Turns the bone hand: the fingers point there, the palm faces that way, the finger tips are at 'tips' (own space of its parent).</summary>
    static void HandTo(Transform h, Vector3 fingers, Vector3 palm, Vector3 tips)
    {
        Vector3 d = new Vector3(0.34f, 0.22f, 0.20f).normalized, p = Vector3.ProjectOnPlane(Vector3.down, d).normalized;
        h.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(palm, fingers).normalized, fingers.normalized) * Quaternion.Inverse(Quaternion.LookRotation(p, d));
        h.localPosition = Vector3.zero; MeshFilter mf = h.GetComponentInChildren<MeshFilter>(); float best = -99f; Vector3 tip = Vector3.zero;
        foreach (Vector3 q in mf.sharedMesh.vertices) { Vector3 w = h.parent.InverseTransformPoint(mf.transform.TransformPoint(q)); float k = Vector3.Dot(w, fingers.normalized); if (k > best) { best = k; tip = w; } }
        h.localPosition = tips - tip;
    }
    static AudioClip S(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>(Snd + n);

    [MenuItem("Tools/Last Corridor/Build the ovens")]
    public static string Run()
    {
        OvenPuzzleManager boss = Object.FindAnyObjectByType<OvenPuzzleManager>(FindObjectsInactive.Include);
        if (boss == null) return "no OvenPuzzleManager in the open scene";
        System.IO.Directory.CreateDirectory(Dir);
        Color soot = new Color(0, 1, 0, 0);
        float Near(Vector3 p) { float dx = Mathf.Max(0, Mathf.Max(X0 - p.x, p.x - X1)), dy = Mathf.Max(0, Mathf.Max(Y0 - p.y, p.y - Y1)); return Mathf.Sqrt(dx * dx + dy * dy * (p.y > Y1 ? 0.35f : 1.6f)); }
        Quaternion fwd = Quaternion.FromToRotation(Vector3.up, Vector3.forward);

        // ---------------------------------------------------------------- the housing
        Forge b = new Forge { paint = p => new Color(p.z > 0.3f ? Mathf.Clamp01(1f - Near(p) / 0.17f) * 0.62f : 0f, Mathf.Clamp01(1f - Near(p) / 0.42f) * (p.z > 0.3f ? 0.95f : 0.2f), 0, 0) };
        float t = 0.10f;
        b.Box(new Vector3(0, 0.05f, 0.015f), new Vector3(W + 0.05f, 0.10f, D + 0.03f), 0.012f);                                              // plinth
        b.Box(new Vector3(0, (0.10f + Y0) / 2, 0), new Vector3(W, Y0 - 0.10f, D), 0.016f);                                                      // lower body (closed)
        b.Box(new Vector3(0, (Y1 + H) / 2, 0), new Vector3(W, H - Y1, D), 0.016f);                                                              // upper body
        b.Box(new Vector3((W / 2 + X1) / 2, (Y0 + Y1) / 2, 0), new Vector3(W / 2 - X1, Y1 - Y0 + 0.02f, D), 0.004f); b.Box(new Vector3(-(W / 2 + X1) / 2, (Y0 + Y1) / 2, 0), new Vector3(W / 2 - X1, Y1 - Y0 + 0.02f, D), 0.004f);
        b.Box(new Vector3(0, (Y0 + Y1) / 2, -D / 2 + t / 2), new Vector3(W, Y1 - Y0, t), 0.004f);
        b.Box(new Vector3(0, H + 0.025f, 0.01f), new Vector3(W + 0.07f, 0.05f, D + 0.05f), 0.014f);                                              // cornice
        b.Box(new Vector3(0, H - 0.03f, 0.008f), new Vector3(W + 0.03f, 0.03f, D + 0.02f), 0.008f);
        // straps with rivets
        foreach (float y in new[] { 0.60f, 1.575f }) { b.Box(new Vector3(0, y, F + 0.006f), new Vector3(W + 0.012f, 0.055f, 0.016f), 0.004f); for (int i = 0; i < 9; i++) b.Rivet(new Vector3(-0.48f + i * 0.12f, y, F + 0.013f), fwd, 0.013f); }
        foreach (int s in new[] { -1, 1 }) { b.Box(new Vector3(s * (W / 2 - 0.035f), 1.08f, F + 0.005f), new Vector3(0.055f, 1.94f, 0.014f), 0.004f); for (int i = 0; i < 13; i++) b.Rivet(new Vector3(s * (W / 2 - 0.035f), 0.2f + i * 0.145f, F + 0.012f), fwd, 0.011f); }
        // the raised frame of the opening
        float fr = 0.05f; Vector3 fc = new Vector3(0, (Y0 + Y1) / 2, F + 0.012f);
        b.Box(fc + Vector3.up * ((Y1 - Y0) / 2 + fr / 2), new Vector3(X1 - X0 + fr * 2, fr, 0.03f), 0.006f); b.Box(fc - Vector3.up * ((Y1 - Y0) / 2 + fr / 2), new Vector3(X1 - X0 + fr * 2, fr, 0.03f), 0.006f);
        foreach (int s in new[] { -1, 1 }) b.Box(fc + Vector3.right * s * ((X1 - X0) / 2 + fr / 2), new Vector3(fr, Y1 - Y0, 0.03f), 0.006f);
        b.Box(new Vector3(0, Y0 - 0.085f, F + 0.075f), new Vector3(0.80f, 0.022f, 0.15f), 0.006f);                                                  // the ledge one lays the tray on
        foreach (int s in new[] { -1, 1 }) b.Box(new Vector3(s * 0.31f, Y0 - 0.135f, F + 0.05f), new Vector3(0.022f, 0.09f, 0.09f), 0.005f, Quaternion.Euler(18, 0, 0));
        // ash drawer
        b.Box(new Vector3(0, 0.33f, F + 0.016f), new Vector3(0.66f, 0.30f, 0.034f), 0.010f); b.Box(new Vector3(0, 0.33f, F + 0.036f), new Vector3(0.54f, 0.18f, 0.014f), 0.006f);
        foreach (int s in new[] { -1, 1 }) b.Box(new Vector3(s * 0.085f, 0.345f, F + 0.066f), new Vector3(0.016f, 0.016f, 0.055f), 0.004f); b.Box(new Vector3(0, 0.345f, F + 0.092f), new Vector3(0.21f, 0.022f, 0.022f), 0.007f, null, 1f);
        // the hinges' seats and the latch
        foreach (float y in new[] { Y0 + 0.12f, Y1 - 0.12f }) { b.Box(new Vector3(X1 + 0.055f, y, F + 0.030f), new Vector3(0.05f, 0.085f, 0.05f), 0.006f); }
        b.Box(new Vector3(X0 - 0.062f, 1.18f, F + 0.036f), new Vector3(0.045f, 0.11f, 0.05f), 0.006f, null, 1f);
        // control panel, casing of the gauge, collar of the dial, chimney
        b.Lathe(new Vector3(0.19f, 1.835f, F), fwd, 40, 0.9f, new Vector2(0.195f, 0f), new Vector2(0.195f, 0.036f), new Vector2(0.186f, 0.046f), new Vector2(0.168f, 0.046f), new Vector2(0.163f, 0.022f), new Vector2(0.0005f, 0.022f));
        b.Lathe(new Vector3(-0.24f, 1.835f, F), fwd, 32, 0.9f, new Vector2(0.115f, 0f), new Vector2(0.115f, 0.010f), new Vector2(0.108f, 0.016f), new Vector2(0.0005f, 0.016f));
        for (int i = 0; i < 6; i++) { Quaternion q = Quaternion.Euler(0, 0, -i * 60f); b.Box(new Vector3(-0.24f, 1.835f, F + 0.017f) + q * Vector3.up * 0.093f, new Vector3(0.006f, 0.022f, 0.004f), 0.001f, q, 1f); }
        b.Lathe(new Vector3(0, H + 0.05f, -0.16f), Quaternion.identity, 28, 0.8f, new Vector2(0.19f, 0f), new Vector2(0.19f, 0.05f), new Vector2(0.14f, 0.09f), new Vector2(0.135f, 0.70f), new Vector2(0.158f, 0.71f), new Vector2(0.158f, 0.76f), new Vector2(0.135f, 0.77f), new Vector2(0.135f, 1.36f), new Vector2(0.20f, 1.38f), new Vector2(0.20f, 1.46f));
        Mesh body = b.Make("Oven_Body");

        // ---------------------------------------------------------------- inside
        Forge k0 = new Forge { paint = p => new Color(Mathf.Clamp01(0.45f + 0.7f * (0.5f - p.z) - Mathf.Abs(p.y - 1.05f) * 0.5f), Mathf.Clamp01((p.y - 1.15f) * 1.4f), 0, 0) };
        float zb = -D / 2 + t, dz = F - zb, w = X1 - X0, hh = Y1 - Y0;
        k0.Wall(new Vector3(X0, Y0, zb + 0.001f), new Vector3(w, 0, 0), new Vector3(0, hh, 0), 6, 6);              // back
        k0.Wall(new Vector3(X0 + 0.001f, Y0, F), new Vector3(0, 0, -dz), new Vector3(0, hh, 0), 6, 6); k0.Wall(new Vector3(X1 - 0.001f, Y0, zb), new Vector3(0, 0, dz), new Vector3(0, hh, 0), 6, 6);
        k0.Wall(new Vector3(X0, Y0 + 0.001f, F), new Vector3(w, 0, 0), new Vector3(0, 0, -dz), 6, 6); k0.Wall(new Vector3(X0, Y1 - 0.001f, zb), new Vector3(w, 0, 0), new Vector3(0, 0, dz), 6, 6);
        Mesh inside = k0.Make("Oven_Inside");
        Forge g0 = new Forge { paint = p => new Color(0.85f, 0.4f, 0, 0) };
        for (int i = 0; i < 9; i++) g0.Box(new Vector3(-0.30f + i * 0.075f, Y0 + 0.10f, 0.02f), new Vector3(0.020f, 0.026f, 0.80f), 0.005f);
        foreach (float z in new[] { 0.36f, -0.32f }) g0.Box(new Vector3(0, Y0 + 0.078f, z), new Vector3(0.70f, 0.022f, 0.022f), 0.004f);
        Mesh grate = g0.Make("Oven_Grate");
        Forge q0 = new Forge(); Random.InitState(11);
        const int cn = 26; Vector3 C(int i, int j) { float x = i / (float)cn, z = j / (float)cn; float hgt = 0.018f + 0.058f * Mathf.PerlinNoise(x * 9f + 3f, z * 11f) * Mathf.Min(1f, 6f * Mathf.Min(Mathf.Min(x, 1 - x), Mathf.Min(z, 1 - z))) + 0.018f * Mathf.PerlinNoise(x * 27f, z * 29f + 5f); return new Vector3(Mathf.Lerp(X0, X1, x), Y0 + hgt, Mathf.Lerp(zb, F - 0.04f, z)); }
        for (int j = 0; j <= cn; j++) for (int i = 0; i <= cn; i++) { q0.v.Add(C(i, j)); q0.n.Add(Vector3.Cross(C(i, Mathf.Min(cn, j + 1)) - C(i, Mathf.Max(0, j - 1)), C(Mathf.Min(cn, i + 1), j) - C(Mathf.Max(0, i - 1), j)).normalized); q0.uv.Add(Vector2.zero); q0.c.Add(new Color(1, 0, 0, 0)); }
        for (int j = 0; j < cn; j++) for (int i = 0; i < cn; i++) { int a = j * (cn + 1) + i; q0.t.AddRange(new[] { a, a + cn + 1, a + 1, a + 1, a + cn + 1, a + cn + 2 }); }
        Mesh coal = q0.Make("Oven_Coal");
        Forge f0 = new Forge(); f0.Card(new Vector3(0, hh / 2, 0), Vector3.right * w * 0.52f, Vector3.up * hh * 0.5f); Mesh card = f0.Make("Oven_Flame");

        // ---------------------------------------------------------------- the door (its own space: the hinge at x = 0, it hangs towards -x)
        float dw = X1 - X0 + 0.055f, dh = Y1 - Y0 + 0.055f; Vector3 dc = new Vector3(-dw / 2, 0, 0.022f);
        Forge d0 = new Forge { paint = p => { float r = Vector2.Distance(new Vector2(p.x, p.y), new Vector2(dc.x, 0.03f)); return new Color(Mathf.Clamp01(1.15f - r / 0.30f) * 0.85f, Mathf.Clamp01(1f - (r - 0.12f) / 0.22f) * 0.8f, 0, 0); } };
        Vector3 pc = dc + new Vector3(0, 0.03f, 0); const float R = 0.128f;
        d0.Porthole(new Vector3(dc.x, 0, dc.z), dw, dh, -0.022f, 0.022f, R, 36);
        for (int i = 0; i < d0.v.Count; i++) { Vector3 q = d0.v[i] - new Vector3(dc.x, 0, dc.z); float r = new Vector2(q.x, q.y).magnitude; d0.v[i] += Vector3.up * 0.03f * Mathf.Clamp01(1f - (r - R) / 0.12f); }     // the hole sits a little above the middle
        d0.Lathe(new Vector3(pc.x, pc.y, dc.z + 0.020f), fwd, 40, 1f, new Vector2(R + 0.045f, 0f), new Vector2(R + 0.045f, 0.014f), new Vector2(R + 0.036f, 0.024f), new Vector2(R + 0.006f, 0.024f), new Vector2(R - 0.004f, 0.012f), new Vector2(R - 0.004f, -0.03f));
        for (int i = 0; i < 10; i++) { float a = i * 36f * Mathf.Deg2Rad; d0.Rivet(new Vector3(pc.x + Mathf.Cos(a) * (R + 0.024f), pc.y + Mathf.Sin(a) * (R + 0.024f), dc.z + 0.043f), fwd, 0.0085f); }
        foreach (int s in new[] { -1, 1 }) d0.Box(new Vector3(dc.x, s * (dh / 2 - 0.028f), dc.z + 0.026f), new Vector3(dw - 0.01f, 0.034f, 0.012f), 0.004f);
        foreach (float y in new[] { 0.20f, -0.20f }) { d0.Box(new Vector3(dc.x + 0.12f, y, dc.z + 0.030f), new Vector3(dw - 0.26f, 0.048f, 0.016f), 0.005f); d0.Lathe(new Vector3(0.012f, y - 0.045f, 0.030f), Quaternion.identity, 14, 0.9f, new Vector2(0.0005f, 0f), new Vector2(0.019f, 0f), new Vector2(0.021f, 0.006f), new Vector2(0.021f, 0.084f), new Vector2(0.019f, 0.09f), new Vector2(0.0005f, 0.09f)); for (int i = 0; i < 4; i++) d0.Rivet(new Vector3(-0.09f - i * 0.10f, y, dc.z + 0.037f), fwd, 0.010f); }
        for (int s = -1; s <= 1; s++) d0.Box(new Vector3(pc.x + s * 0.062f, pc.y, dc.z - 0.030f), new Vector3(0.011f, Mathf.Sqrt(R * R - 0.062f * 0.062f * s * s) * 2f, 0.011f), 0.003f);     // bars behind the glass
        Mesh door = d0.Make("Oven_Door");
        Forge g1 = new Forge(); g1.Lathe(Vector3.zero, fwd, 32, 0f, new Vector2(R, 0f), new Vector2(0.0005f, 0.004f)); Mesh glass = g1.Make("Oven_Glass");
        Forge h0 = new Forge { paint = p => new Color(0, 0, 0.35f, 0) };
        h0.Lathe(Vector3.zero, fwd, 18, 1f, new Vector2(0.030f, -0.01f), new Vector2(0.030f, 0.030f), new Vector2(0.022f, 0.038f), new Vector2(0.0005f, 0.038f));
        h0.Box(new Vector3(-0.052f, 0, 0.022f), new Vector3(0.12f, 0.020f, 0.012f), 0.004f, null, 1f); h0.Lathe(new Vector3(0, 0, 0.030f), Quaternion.Euler(18, 0, 0), 14, 1f, new Vector2(0.012f, 0f), new Vector2(0.014f, 0.05f), new Vector2(0.020f, 0.16f), new Vector2(0.018f, 0.185f), new Vector2(0.0005f, 0.192f));
        Mesh handle = h0.Make("Oven_Handle");

        // ---------------------------------------------------------------- dial, needle, pictures
        Forge n0 = new Forge { paint = p => new Color(0, 0, 0.5f, 0) };
        n0.Lathe(Vector3.zero, fwd, 36, 1f, new Vector2(0.078f, 0f), new Vector2(0.080f, 0.012f), new Vector2(0.072f, 0.020f), new Vector2(0.040f, 0.026f), new Vector2(0.036f, 0.030f), new Vector2(0.0005f, 0.032f));
        n0.Box(new Vector3(0, 0, 0.044f), new Vector3(0.026f, 0.138f, 0.038f), 0.008f, null, 1f);
        for (int i = 0; i < 18; i++) { Quaternion q = Quaternion.Euler(0, 0, i * 20f); n0.Box(q * Vector3.up * 0.0785f + Vector3.forward * 0.008f, new Vector3(0.010f, 0.007f, 0.014f), 0.002f, q, 1f); }
        Mesh knob = n0.Make("Oven_Knob");
        Forge m0 = new Forge(); m0.Box(new Vector3(0, 0.066f, 0.065f), new Vector3(0.008f, 0.010f, 0.004f), 0.001f); m0.Box(new Vector3(0, 0.052f, 0.0635f), new Vector3(0.0065f, 0.030f, 0.0025f), 0.001f); Mesh mark = m0.Make("Oven_KnobMark");
        Forge e0f = new Forge(); e0f.Box(new Vector3(0, 0.052f, 0), new Vector3(0.0055f, 0.155f, 0.002f), 0.0008f); e0f.Box(new Vector3(0, 0.108f, 0), new Vector3(0.012f, 0.022f, 0.002f), 0.0008f, Quaternion.Euler(0, 0, 45)); e0f.Lathe(Vector3.zero, fwd, 18, 0f, new Vector2(0.015f, -0.002f), new Vector2(0.015f, 0.005f), new Vector2(0.0005f, 0.007f)); Mesh needle = e0f.Make("Oven_Needle");
        Forge p0 = new Forge(); { const int k = 40; int s = 0; p0.v.Add(Vector3.zero); p0.n.Add(Vector3.forward); p0.uv.Add(Vector2.one * 0.5f); p0.c.Add(Color.clear); for (int i = 0; i <= k; i++) { float a = i * Mathf.PI * 2f / k; p0.v.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.164f); p0.n.Add(Vector3.forward); p0.uv.Add(new Vector2(0.5f - 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a)) ); p0.c.Add(Color.clear); if (i < k) p0.t.AddRange(new[] { s, s + i + 1, s + i + 2 }); } }
        Mesh face = p0.Make("Oven_Face");
        Forge p1 = new Forge(); p1.Card(Vector3.zero, Vector3.left * 0.10f, Vector3.up * 0.05f); Mesh plate = p1.Make("Oven_Plate");
        Forge bz = new Forge { paint = p => new Color(0, 0, 0.6f, 0) }; bz.Lathe(Vector3.zero, fwd, 40, 1f, new Vector2(0.186f, 0f), new Vector2(0.184f, 0.008f), new Vector2(0.172f, 0.012f), new Vector2(0.160f, 0.004f), new Vector2(0.159f, -0.02f)); Mesh bezel = bz.Make("Oven_Bezel");

        // ---------------------------------------------------------------- materials
        Material iron = Mat("TLC_Oven_Iron", "TLC/Iron", m => { m.SetColor("_BaseColor", new Color(0.058f, 0.058f, 0.062f)); m.SetFloat("_Kind", 0); m.SetFloat("_Rust", 0.40f); m.SetFloat("_Smoothness", 0.46f); m.SetFloat("_Metallic", 0.6f); });
        Material doorM = Mat("TLC_Oven_Door", "TLC/Iron", m => { m.SetColor("_BaseColor", new Color(0.045f, 0.044f, 0.046f)); m.SetFloat("_Kind", 0); m.SetFloat("_Rust", 0.38f); m.SetFloat("_Smoothness", 0.5f); m.SetFloat("_Metallic", 0.65f); });
        Material brass = Mat("TLC_Oven_Brass", "TLC/Iron", m => { m.SetColor("_BaseColor", new Color(0.42f, 0.27f, 0.10f)); m.SetFloat("_Kind", 3); m.SetFloat("_Rust", 0.18f); m.SetFloat("_Smoothness", 0.58f); m.SetFloat("_Metallic", 0.9f); });
        Material brick = Mat("TLC_Oven_Brick", "TLC/Iron", m => { m.SetFloat("_Kind", 1); });
        Material coalM = Mat("TLC_Oven_Coal", "TLC/Iron", m => { m.SetFloat("_Kind", 2); });
        Material flame = Mat("TLC_Oven_Flame", "TLC/Fire", m => { });
        Material red = Mat("TLC_Oven_Red", "Universal Render Pipeline/Lit", m => { m.SetColor("_BaseColor", new Color(0.55f, 0.03f, 0.02f)); m.SetFloat("_Smoothness", 0.4f); });
        Material glassM = Mat("TLC_Oven_Glass", "Universal Render Pipeline/Lit", m =>
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3050; m.SetOverrideTag("RenderType", "Transparent");
            m.SetColor("_BaseColor", new Color(0.05f, 0.028f, 0.014f, 0.42f)); m.SetFloat("_Smoothness", 0.88f); m.SetFloat("_Metallic", 0f);
        });
        Material clear = Mat("TLC_Gauge_Glass", "Universal Render Pipeline/Lit", m =>
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3060; m.SetOverrideTag("RenderType", "Transparent");
            m.SetColor("_BaseColor", new Color(0.5f, 0.55f, 0.5f, 0.05f)); m.SetFloat("_Smoothness", 0.95f);
        });
        Material faceM = Picture("TLC_Oven_Face", "TLC_Oven_gauge.png", 0.25f);

        // ---------------------------------------------------------------- put together, three times
        OvenDial[] dials = { boss.oven1, boss.oven2, boss.oven3 }; int number = 0;
        foreach (OvenDial dial in dials)
        {
            number++;
            Transform box = dial.transform.parent;
            foreach (Transform old in box.Cast<Transform>().Where(x => x.name == "Iron Oven").ToArray()) Object.DestroyImmediate(old.gameObject);
            MeshRenderer br = box.GetComponent<MeshRenderer>(); if (br != null) br.enabled = false;
            Collider bc = box.GetComponent<Collider>(); if (bc != null) bc.enabled = false;
            foreach (Renderer r in dial.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

            Vector3 c = br.bounds.center; float front = c.x - 0.5f;
            GameObject o = new GameObject("Iron Oven"); o.transform.SetParent(box, true);
            o.transform.SetPositionAndRotation(new Vector3(front + F, 0.02f, 18.02f + (2 - number) * 1.17f), Quaternion.Euler(0, -90, 0));
            Vector3 ls = box.lossyScale; o.transform.localScale = new Vector3(1f / 1f, 1f, 1f); { Transform pr = o.transform.parent; o.transform.SetParent(null, true); o.transform.localScale = Vector3.one; o.transform.SetParent(pr, true); }
            Transform T = o.transform; IronOven v = o.AddComponent<IronOven>();
            v.iron = Part(T, "Housing", body, iron, Vector3.zero);
            v.bricks = Part(T, "Firebrick", inside, brick, Vector3.zero, false); Part(T, "Grate", grate, iron, Vector3.zero, false);
            v.coal = Part(T, "Coal", coal, coalM, Vector3.zero, false);
            List<Renderer> fl = new List<Renderer>(); float[] fz = { -0.30f, -0.12f, 0.08f, 0.26f }; for (int i = 0; i < 4; i++) { MeshRenderer f = Part(T, "Flame", card, flame, new Vector3((i % 2 - 0.5f) * 0.05f, Y0 + 0.03f, fz[i]), false); f.transform.localScale = new Vector3(1f, 0.92f - 0.10f * i, 1f); fl.Add(f); }
            v.flames = fl.ToArray();
            Transform hinge = new GameObject("Door").transform; hinge.SetParent(T, false); hinge.localPosition = new Vector3(X1 + 0.0275f, (Y0 + Y1) / 2, F + 0.030f); v.door = hinge;
            v.doorIron = Part(hinge, "Door Iron", door, doorM, Vector3.zero); v.glass = Part(hinge, "Glass", glass, glassM, new Vector3(pc.x, pc.y, dc.z - 0.004f), false);
            v.handle = Part(hinge, "Handle", handle, brass, new Vector3(-dw + 0.055f, -0.02f, dc.z + 0.022f)).transform;
            BoxCollider dcol = hinge.gameObject.AddComponent<BoxCollider>(); dcol.center = dc; dcol.size = new Vector3(dw, dh, 0.06f);
            // solid, but with a hole: what lies inside can be reached
            void Col(Vector3 m, Vector3 s) { BoxCollider x = o.AddComponent<BoxCollider>(); x.center = m; x.size = s; }
            Col(new Vector3(0, Y0 / 2, 0), new Vector3(W, Y0, D)); Col(new Vector3(0, (Y1 + H) / 2, 0), new Vector3(W, H - Y1, D)); Col(new Vector3((W / 2 + X1) / 2, 1.18f, 0), new Vector3(W / 2 - X1, 0.64f, D)); Col(new Vector3(-(W / 2 + X1) / 2, 1.18f, 0), new Vector3(W / 2 - X1, 0.64f, D)); Col(new Vector3(0, 1.18f, -D / 2 + t / 2), new Vector3(W, 0.64f, t));

            Vector3 gc = new Vector3(0.19f, 1.835f, F + 0.026f);
            Part(T, "Gauge Face", face, faceM, gc, false); v.needle = Part(T, "Gauge Needle", needle, red, gc + Vector3.forward * 0.008f, false).transform; Part(T, "Gauge Bezel", bezel, brass, gc + Vector3.forward * 0.020f, false);
            MeshRenderer gg = Part(T, "Gauge Glass", glass, clear, gc + Vector3.forward * 0.018f, false); gg.transform.localScale = new Vector3(0.16f / R, 0.16f / R, 1f);
            Transform kn = new GameObject("Dial Knob").transform; kn.SetParent(T, false); kn.localPosition = new Vector3(-0.24f, 1.835f, F + 0.016f); Part(kn, "Knob", knob, brass, Vector3.zero, false); Part(kn, "Mark", mark, red, Vector3.zero, false); v.knob = kn;
            Part(T, "Number Plate", plate, Picture("TLC_Oven_Plate" + number, "TLC_Oven_plate" + number + ".png", 0.5f), new Vector3(0, 0.71f, F + 0.012f), false);
            Light l = new GameObject("Fire Light").AddComponent<Light>(); l.transform.SetParent(T, false); l.transform.localPosition = new Vector3(0, 1.2f, F + 0.22f); l.type = LightType.Point; l.range = 3.4f; l.intensity = 0f; l.shadows = LightShadows.None; l.enabled = false; v.glow = l;
            v.roar = S("TLC_Furnace_Loop.ogg"); v.pound = S("TLC_Pound_Inside.ogg"); v.creak = S("TLC_Steel_Creak.ogg"); v.shut = S("TLC_Steel_Shut.ogg"); v.clank = S("TLC_Valve_Turn.ogg");
            // the burnt hand behind the glass
            GameObject hp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Gore/Bone_Hand.prefab");
            if (hp != null)
            {
                GameObject hd = new GameObject("Burnt Hand"); hd.transform.SetParent(T, false); hd.transform.localPosition = new Vector3(0.01f, 1.21f, F - 0.055f);
                GameObject bone = (GameObject)PrefabUtility.InstantiatePrefab(hp, hd.transform); HandTo(bone.transform, new Vector3(0.10f, 1f, 0.05f), Vector3.forward, new Vector3(0f, 0.105f, 0.012f));
                foreach (Renderer r in bone.GetComponentsInChildren<Renderer>()) r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/Gore/TLC_Bone_Burnt.mat");
                foreach (Collider x in bone.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(x);
                v.handOnGlass = hd;
            }
            // the dial of the puzzle sits where the knob is now
            dial.transform.position = T.TransformPoint(new Vector3(-0.24f, 1.835f, F + 0.02f)); dial.dialTransform = null; dial.oven = v; if (dial.clickSound == null) dial.clickSound = S("TLC_Valve_Turn.ogg");
            CapsuleCollider cc = dial.GetComponent<CapsuleCollider>(); if (cc != null) cc.radius = Mathf.Max(cc.radius, 0.5f);
            EditorUtility.SetDirty(dial);
        }
        // ---------------------------------------------------------------- what happens there
        OvenFinale fin = boss.GetComponent<OvenFinale>(); if (fin == null) fin = boss.gameObject.AddComponent<OvenFinale>();
        fin.ovens = dials.Select(x => x.oven).ToArray(); fin.key = boss.classroomKey != null ? boss.classroomKey.transform : null; fin.burst = boss.fireBurstParticle; fin.burstSound = boss.ovenBurstSound; boss.horror = fin;
        Transform mt = fin.ovens[1].transform; GameObject rest = new GameObject("Charred Rest"); rest.transform.SetParent(mt, false);
        Material burnt = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/Gore/TLC_Bone_Burnt.mat");
        void Bone(string name, float x, float y, float z, float rx, float ry, float rz, float s = 1f)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Gore/Bone_" + name + ".prefab"); if (p == null) return;
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(p, rest.transform); g.transform.localPosition = new Vector3(x, y, z); g.transform.localRotation = Quaternion.Euler(rx, ry, rz); g.transform.localScale = Vector3.one * s;
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = burnt; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            foreach (Collider q in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(q);
        }
        const float G = Y0 + 0.113f;
        Bone("Ribs", 0.05f, G, 0.02f, 0f, 74f, 0f, 0.94f); Bone("Pelvis", 0.12f, G, -0.27f, 0f, 90f, 0f, 0.9f); Bone("Skull", -0.17f, G - 0.012f, 0.33f, 6f, 14f, 13f);
        Bone("Femur", -0.22f, G, -0.02f, 0f, 82f, 0f); Bone("Femur", -0.06f, G + 0.05f, -0.30f, 4f, 12f, 8f); Bone("Tibia", 0.27f, G, 0.04f, 0f, 96f, 0f); Bone("Humerus", -0.24f, G + 0.01f, -0.24f, 0f, 40f, 0f, 0.9f); Bone("Hand", 0f, 0f, 0f, 0f, 0f, 0f);
        Transform hk = rest.transform.GetChild(rest.transform.childCount - 1); HandTo(hk, new Vector3(-0.10f, 0.10f, 1f), Vector3.up, new Vector3(0.12f, G + 0.075f, 0.53f));
        rest.SetActive(false); fin.bones = rest;
        EditorUtility.SetDirty(fin); EditorUtility.SetDirty(boss);
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(boss.gameObject.scene); EditorSceneManager.SaveScene(boss.gameObject.scene);
        return "ok body=" + body.vertexCount + " door=" + door.vertexCount;
    }
}
