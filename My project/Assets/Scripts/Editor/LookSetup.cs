#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// The picture of the level: film colours (Assets/Settings/TLC_Horror_Look.asset on the "Global Volume"), a trace of cold light
/// in the shadows, and lamps with the colour of what they really are: tired greenish neon tubes, orange wall candles,
/// yellow glass globes. Before, all 97 lamps were the same white. Can be run again at any time.
/// Menu: Tools > The Last Corridor > Look > ...
/// </summary>
public static class LookSetup
{
    public const string Profile = "Assets/Settings/TLC_Horror_Look.asset";

    [MenuItem("Tools/The Last Corridor/Look/Set Up Picture And Lamp Colours")]
    public static string Run()
    {
        if (Application.isPlaying) return "playing";
        Volume v = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include).FirstOrDefault(x => x.isGlobal && x.name == "Global Volume");
        if (v == null) { v = new GameObject("Global Volume").AddComponent<Volume>(); v.isGlobal = true; }
        v.sharedProfile = Film();
        v.weight = 1f; v.priority = 0f;
        EditorUtility.SetDirty(v);

        RenderSettings.ambientMode = AmbientMode.Flat;
        int neon = 0, candle = 0, globe = 0;
        if (SceneManager.GetActiveScene().name == "neww")
        {
            RenderSettings.ambientLight = new Color(0.011f, 0.013f, 0.019f);
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (l.type != LightType.Point || !l.name.StartsWith("Point light")) continue;
                string lamp = Fixture(l);
                Color c; float reach;
                // the small differences between two lamps of the same kind stay the same every time
                float r = Mathf.Abs(Mathf.Sin(l.transform.position.x * 12.9f + l.transform.position.z * 78.2f));
                if (lamp == "neon") { c = Color.Lerp(new Color(0.74f, 0.93f, 0.86f), new Color(0.86f, 0.95f, 0.84f), r); reach = 6.6f; neon++; }
                else if (lamp == "candle") { c = Color.Lerp(new Color(1f, 0.60f, 0.27f), new Color(1f, 0.69f, 0.38f), r); reach = 5.2f; candle++; }
                else { c = Color.Lerp(new Color(1f, 0.79f, 0.53f), new Color(1f, 0.87f, 0.66f), r); reach = 6.8f; globe++; }
                l.color = c;
                l.useColorTemperature = false;
                if (l.range > 3f) l.range = Mathf.Max(l.range, reach);     // never shorter than it was
                EditorUtility.SetDirty(l);
            }
        }
        // white painted furniture is old: yellowed and dirty, not printer paper
        foreach (string n in new[] { "ChairWhite", "TableWhiteKitchen", "TableKitchen", "CupboardLight", "Plate", "Mug" })
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Abandoned_Asylum/Materials/" + n + ".mat");
            if (m == null) continue;
            m.SetColor("_BaseColor", new Color(0.66f, 0.63f, 0.55f));
            EditorUtility.SetDirty(m);
        }
        // the dining room's guests wore the drum's texture on their faces; and the medicine bottles were pure red / yellow / blue
        const string R = "Assets/_Recovery/";
        Colour(R + "face.002.mat", new Color(0.50f, 0.405f, 0.345f), 0.36f, true);
        Colour(R + "body2.002.mat", new Color(0.50f, 0.405f, 0.345f), 0.34f, true);
        Colour(R + "arm.002.mat", new Color(0.48f, 0.385f, 0.33f), 0.34f, true);
        Colour(R + "leg.002.mat", new Color(0.48f, 0.385f, 0.33f), 0.3f, true);
        Colour(R + "eye.002.mat", new Color(0.55f, 0.52f, 0.47f), 0.85f, true);
        Colour(R + "Mat1.mat", new Color(0.50f, 0.07f, 0.05f), 0.6f, false);
        Colour(R + "Materials/yellow mat.mat", new Color(0.72f, 0.36f, 0.05f), 0.65f, false);
        Colour(R + "Materials/bluee mat.mat", new Color(0.06f, 0.13f, 0.38f), 0.6f, false);
        Colour(R + "Materials/green mat.mat", new Color(0.08f, 0.28f, 0.12f), 0.6f, false);

        // the torch: a hot centre that fades out softly instead of a disc with a sharp edge, and it reaches further
        PlayerController pc = Object.FindAnyObjectByType<PlayerController>();
        Light torch = pc != null ? pc.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.type == LightType.Spot && l.name == "Spot Light") : null;
        if (torch != null)
        {
            torch.spotAngle = 74f; torch.innerSpotAngle = 9f; torch.intensity = 5.2f; torch.range = 15f; torch.color = new Color(1f, 0.955f, 0.87f);
            EditorUtility.SetDirty(torch);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        return "look ok: neon=" + neon + " candle=" + candle + " globe=" + globe;
    }

    /// <summary>What this light hangs in: its parents, else the nearest lamp model.</summary>
    private static string Fixture(Light l)
    {
        for (Transform t = l.transform.parent; t != null; t = t.parent)
        {
            if (t.name.StartsWith("NeonLamp") || t.name.StartsWith("SurgeryLamp")) return "neon";
            if (t.name.StartsWith("LampWall")) return "candle";
        }
        string best = "globe"; float near = 1.6f;
        foreach (MeshRenderer m in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            string kind = m.name.StartsWith("NeonLamp") ? "neon" : m.name.StartsWith("LampWall") ? "candle" : m.name.StartsWith("SingleLight") || m.name.StartsWith("Suspension") ? "globe" : null;
            if (kind == null) continue;
            float d = Vector3.Distance(m.bounds.center, l.transform.position);
            if (d < near) { near = d; best = kind; }
        }
        return best;
    }

    private static void Colour(string path, Color c, float smooth, bool dropMaps)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { Debug.LogWarning("LookSetup: no material " + path); return; }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
        if (dropMaps)
        {
            foreach (string t in new[] { "_BaseMap", "_MetallicGlossMap", "_OcclusionMap" }) m.SetTexture(t, null);
            m.DisableKeyword("_METALLICSPECGLOSSMAP"); m.DisableKeyword("_OCCLUSIONMAP");
        }
        EditorUtility.SetDirty(m);
    }

    private static VolumeProfile Film()
    {
        VolumeProfile p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Profile);
        if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, Profile); }
        T Get<T>() where T : VolumeComponent
        {
            if (p.TryGet(out T c)) return c;
            c = p.Add<T>(false);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }
        Tonemapping tone = Get<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
        ColorAdjustments col = Get<ColorAdjustments>();
        col.postExposure.Override(0.7f); col.contrast.Override(14f); col.saturation.Override(-14f); col.colorFilter.Override(new Color(0.97f, 0.985f, 1f));
        ShadowsMidtonesHighlights smh = Get<ShadowsMidtonesHighlights>();
        smh.shadows.Override(new Vector4(0.86f, 0.98f, 1.08f, -0.01f));
        smh.midtones.Override(new Vector4(0.98f, 1f, 0.985f, -0.05f));
        smh.highlights.Override(new Vector4(1.04f, 1f, 0.93f, 0f));
        Bloom b = Get<Bloom>();
        b.threshold.Override(0.95f); b.intensity.Override(0.55f); b.scatter.Override(0.62f); b.tint.Override(new Color(1f, 0.95f, 0.88f)); b.highQualityFiltering.Override(false);
        Vignette vig = Get<Vignette>(); vig.intensity.Override(0.3f); vig.smoothness.Override(0.45f);
        FilmGrain g = Get<FilmGrain>(); g.type.Override(FilmGrainLookup.Medium2); g.intensity.Override(0.16f); g.response.Override(0.75f);
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        return p;
    }
}
#endif
