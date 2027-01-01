#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The joker's skin and clothes. His model came with a normal map (wrinkles, folds, buttons) and a specular map that were never
/// used - he looked like plastic. This tool paints a used, dirty, blood-stained version of his texture (the original file stays
/// untouched), works out how shiny every part is (cloth dull, grease paint waxy, eyes / teeth / blood wet) and puts everything
/// on his material. Can be run again at any time.
/// Menu: The Last Corridor > Setup Joker Skin
/// </summary>
public static class JokerSkinSetup
{
    private const string Dir = "Assets/clown/";
    private const string Paint = Dir + "TLC_Joker_Diffuse.png", Shine = Dir + "TLC_Joker_Smoothness.png";

    [MenuItem("The Last Corridor/Setup Joker Skin")]
    public static string Run()
    {
        if (Application.isPlaying) return "playing";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(Dir + "WhiteClown_material.mat");
        if (m == null) return "no material";
        Texture2D d = Read(Dir + "whiteclown_diffuse.png"), s = Read(Dir + "whiteclown_specular.png");
        int n = d.width;
        Color32[] c = d.GetPixels32(), sp = s.GetPixels32();
        Color32[] shine = new Color32[c.Length];
        float k = 1024f / n;
        System.Threading.Tasks.Parallel.For(0, n, row =>
        {
            for (int px = 0; px < n; px++)
            {
                int i = row * n + px;
                float x = px * k, y = (n - 1 - row) * k;      // 0..1024 from the top left corner, like in an image viewer
                Vector3 col = new Vector3(c[i].r, c[i].g, c[i].b) / 255f;
                float lum = col.x * 0.3f + col.y * 0.59f + col.z * 0.11f, spec = sp[i].g / 255f;
                float big = Fbm(x * 0.013f, y * 0.013f, 5), mid = Fbm(x * 0.05f + 40f, y * 0.05f, 4), fine = Fbm(x * 0.22f, y * 0.22f + 9f, 3);

                bool face = x < 312f && y < 255f, teeth = In(x, y, 455, 90, 602, 216), eye = Dist(x, y, 328, 47) < 41f;
                bool hands = In(x, y, 356, 210, 846, 558) && lum > 0.12f && !(x > 515f && y > 540f);
                bool shirt = In(x, y, 606, 550, 712, 716) && lum > 0.3f, collar = In(x, y, 112, 532, 302, 614) && lum > 0.3f;
                bool cuffs = (In(x, y, 515, 532, 608, 684) || In(x, y, 727, 562, 847, 702)) && lum > 0.35f;
                bool neck = In(x, y, 4, 258, 404, 540) && lum > 0.16f, legs = x > 805f && y > 634f;
                bool linen = shirt || collar || cuffs;
                bool skin = (face || hands || neck || legs || In(x, y, 368, 0, 462, 232)) && lum > 0.1f;

                float gloss;
                if (eye) gloss = 0.93f;
                else if (teeth) { gloss = 0.78f; col = Mul(col, 0.88f, 0.76f, 0.56f) * (0.75f + 0.35f * mid); }
                else if (skin)
                {
                    // grease paint: thick, waxy, broken into fine cracks; dirt sits in it
                    gloss = 0.30f + 0.16f * mid;
                    float crack = Ridge(x * 0.16f, y * 0.16f) * Smooth(0.42f, 0.62f, big);
                    float dirt = Smooth(0.44f, 0.78f, big) * 0.42f + Smooth(0.55f, 0.8f, mid) * 0.22f;
                    if (hands) dirt += 0.18f;
                    col = Vector3.Lerp(col, Mul(col, 0.50f, 0.43f, 0.36f), Mathf.Clamp01(dirt));
                    col = Vector3.Lerp(col, col * 0.52f, crack * (face ? 0.65f : 0.35f));
                    col *= face ? 0.86f : 0.8f;
                    gloss -= crack * 0.15f;
                }
                else if (linen)
                {
                    gloss = 0.16f;
                    float dirt = 0.35f + Smooth(0.38f, 0.7f, big) * 0.5f + Smooth(0.5f, 0.75f, mid) * 0.25f;
                    col = Vector3.Lerp(col, Mul(col, 0.47f, 0.39f, 0.27f), Mathf.Clamp01(dirt));
                }
                else
                {
                    // old wool: dull, dusty, faded at the high places
                    gloss = 0.13f + spec * 0.5f;
                    float dust = Smooth(0.48f, 0.8f, big) * 0.055f + Smooth(0.55f, 0.85f, fine) * 0.018f;
                    col += new Vector3(1f, 0.9f, 0.74f) * dust;
                }

                // --- blood ---
                float b = 0f;
                if (face)
                {
                    float r = Mathf.Sqrt(Sq((x - 157f) / 44f) + Sq((y - 183f) / 37f));      // 1 = the edge of the mouth
                    b = Mathf.Max(b, (1f - Smooth(0.98f, 1.12f + 0.55f * mid, r)) * Smooth(0.75f, 0.95f, r) * Smooth(0.30f, 0.44f, fine + big * 0.25f));
                    // it ran down the chin
                    for (int q = 0; q < 7; q++)
                    {
                        float cx = 124f + q * 11f + 5f * Mathf.Sin(q * 7.3f), end = 222f + 28f * Mathf.Abs(Mathf.Sin(q * 3.1f + 0.7f)), w = 1.5f + 1.5f * Mathf.Abs(Mathf.Sin(q * 5.7f));
                        if (y > 196f && y < end) b = Mathf.Max(b, 1f - Smooth(w * 0.6f, w, Mathf.Abs(x - cx - 1.4f * Mathf.Sin(y * 0.13f + q))));
                    }
                    b = Mathf.Max(b, Smooth(0.775f, 0.81f, Fbm(x * 0.12f + 77f, y * 0.12f, 3)) * 0.75f);   // splashes
                }
                float run = Fbm(x * 0.085f + 11f, y * 0.018f, 4);                       // blood runs down
                if (shirt) b = Mathf.Max(b, Smooth(0.52f, 0.68f, run * 0.65f + mid * 0.35f + 0.24f * (1f - (y - 560f) / 110f)) * 0.95f);
                if (collar) b = Mathf.Max(b, Smooth(0.54f, 0.70f, mid * 0.6f + big * 0.4f + 0.08f));
                if (cuffs) b = Mathf.Max(b, Smooth(0.50f, 0.68f, big * 0.5f + mid * 0.5f));
                if (neck) b = Mathf.Max(b, Smooth(0.60f, 0.74f, run * 0.7f + fine * 0.3f) * 0.75f);
                if (hands)
                {
                    float tip = x < 585f && y > 335f ? Smooth(410f, 520f, y) : x > 520f && y < 435f ? Smooth(320f, 420f, y) : 0.4f;   // his fingers
                    b = Mathf.Max(b, Smooth(0.60f, 0.80f, mid * 0.45f + fine * 0.2f + big * 0.35f + tip * 0.24f) * (0.6f + 0.55f * fine));
                }
                if (teeth) b = Mathf.Max(b, Smooth(0.60f, 0.70f, mid) * 0.7f);
                if (b > 0f)
                {
                    b = Mathf.Clamp01(b * 0.94f);
                    // fresh in the middle of a stain, brown and dry at its edge
                    Vector3 wet = Vector3.Lerp(new Vector3(0.135f, 0.040f, 0.022f), new Vector3(0.165f, 0.008f, 0.007f), Smooth(0.35f, 0.9f, b)) * (0.6f + 0.75f * fine);
                    col = Vector3.Lerp(col, wet, b);
                    gloss = Mathf.Lerp(gloss, 0.66f, b);
                }
                c[i] = new Color(col.x, col.y, col.z, 1f);
                bool metal = spec > 0.5f && !eye && !face && !teeth;                   // buttons, the watch chain
                shine[i] = new Color(metal ? 0.7f : 0f, 0f, 0f, Mathf.Clamp01(metal ? 0.72f : gloss));
            }
        });
        Write(Paint, n, c); Write(Shine, n, shine);
        AssetDatabase.Refresh();
        Import(Paint, false, true); Import(Shine, false, false); Import(Dir + "whiteclown_normal.png", true, false);

        Texture2D paint = AssetDatabase.LoadAssetAtPath<Texture2D>(Paint);
        m.SetTexture("_BaseMap", paint); m.SetTexture("_MainTex", paint);
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "whiteclown_normal.png"));
        m.SetFloat("_BumpScale", 1.25f);
        m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Shine));
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        m.SetFloat("_WorkflowMode", 1f); m.SetFloat("_Smoothness", 1f); m.SetFloat("_GlossMapScale", 1f); m.SetFloat("_SmoothnessTextureChannel", 0f);
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        Object.DestroyImmediate(d); Object.DestroyImmediate(s);
        return "skin ok " + n;
    }

    // ---------------------------------------------------------------- helpers
    private static Texture2D Read(string path) { Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(File.ReadAllBytes(path)); return t; }

    private static void Write(string path, int n, Color32[] c)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.SetPixels32(c);
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }

    private static void Import(string path, bool normal, bool colour)
    {
        TextureImporter i = AssetImporter.GetAtPath(path) as TextureImporter;
        if (i == null) return;
        i.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        i.sRGBTexture = colour;
        i.maxTextureSize = 2048; i.anisoLevel = 4; i.mipmapEnabled = true; i.streamingMipmaps = true;
        i.textureCompression = normal || colour ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
        i.SaveAndReimport();
    }

    private static bool In(float x, float y, float x0, float y0, float x1, float y1) => x >= x0 && x <= x1 && y >= y0 && y <= y1;
    private static float Dist(float x, float y, float a, float b) => Mathf.Sqrt(Sq(x - a) + Sq(y - b));
    private static float Sq(float v) => v * v;
    private static Vector3 Mul(Vector3 v, float r, float g, float b) => new Vector3(v.x * r, v.y * g, v.z * b);
    private static float Smooth(float a, float b, float v) { v = Mathf.Clamp01((v - a) / (b - a)); return v * v * (3f - 2f * v); }

    private static float Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffffff) / 16777215f; } }

    private static float Noise(float x, float y)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float u = x - xi, v = y - yi; u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
        return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi), Hash(xi + 1, yi), u), Mathf.Lerp(Hash(xi, yi + 1), Hash(xi + 1, yi + 1), u), v);
    }

    private static float Fbm(float x, float y, int oct)
    {
        float s = 0f, a = 0.5f, t = 0f;
        for (int i = 0; i < oct; i++) { s += a * Noise(x, y); t += a; a *= 0.5f; x = x * 2.03f + 17.1f; y = y * 2.01f + 5.7f; }
        return s / t;
    }

    /// <summary>Thin lines, like cracks in dry paint.</summary>
    private static float Ridge(float x, float y)
    {
        float r = 1f - Mathf.Abs(Fbm(x, y, 3) * 2f - 1f) * 7f;
        return Mathf.Clamp01(r);
    }
}
#endif
