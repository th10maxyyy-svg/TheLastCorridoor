using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// GRAPHICS QUALITY - makes the game run smoothly on weak AND strong PCs.
///   Quality  : Auto / Low / Medium / High / Ultra
///              Auto looks at the PC once (graphics card, its memory, RAM, CPU cores) and picks a level,
///              then keeps watching the FPS: if the game stays slow it drops one level by itself (and remembers it).
///   FPS Limit: 30 / 60 / 120 / Unlimited  (a limit keeps the frame time steady = no stutter, and the GPU cooler)
///   VSync    : Off / On
///   Display  : Fullscreen / Borderless / Windowed
///   Resolution: Native or any resolution the screen supports
/// Each level changes: render scale, shadow distance / resolution / cascades / soft shadows, extra-light shadows,
/// how many lamps may cast shadows (LightShadowBudget), HDR, texture quality and LOD distance.
/// Ultra = the project's own render settings with the finest edges.
/// Works by cloning the project's URP asset at runtime, so nothing in the project is ever modified.
/// Applied automatically at startup; the options are in SETTINGS > GRAPHICS. Saved in PlayerPrefs.
/// </summary>
public static class GraphicsQuality
{
    public enum Level { Auto = 0, Low = 1, Medium = 2, High = 3, Ultra = 4 }
    public enum Display { Fullscreen = 0, Borderless = 1, Windowed = 2 }

    private const string KeyLevel = "TLC_GfxLevel", KeyAutoTier = "TLC_GfxAutoTier", KeyFps = "TLC_GfxFps",
                         KeyVsync = "TLC_GfxVsync", KeyDisplay = "TLC_GfxDisplay", KeyRes = "TLC_GfxRes";

    public static readonly int[] FpsOptions = { 30, 60, 120, -1 };       // -1 = unlimited

    public static Level Chosen { get; private set; } = Level.Auto;
    /// <summary>The level actually in use (Auto resolved).</summary>
    public static Level Active { get; private set; } = Level.High;
    public static Level AutoTier { get; private set; } = Level.High;
    public static int FpsIndex { get; private set; } = 1;
    public static bool VSync { get; private set; } = false;
    public static Display DisplayMode { get; private set; } = Display.Fullscreen;
    public static int ResolutionIndex { get; private set; } = 0;           // 0 = native, else index+1 into Resolutions()

    /// <summary>How many lamps may cast shadows at once / up to what distance (read by LightShadowBudget).</summary>
    public static int MaxShadowedLights { get; private set; } = 4;
    public static float ShadowLightDistance { get; private set; } = 25f;
    /// <summary>Shadow of the player's torch (one shadow map - the cheapest and most important shadow in the game).</summary>
    public static LightShadows TorchShadow { get; private set; } = LightShadows.Soft;

    private static bool loaded;
    private static UniversalRenderPipelineAsset original;   // the project's asset - never modified
    private static float lowExtraScale = 1f;                 // Auto: last resort, lowers the render scale a bit more

    // ------------------------------------------------------------------ startup
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        loaded = false; original = null; lowExtraScale = 1f; loweredThisRun = false;
        pipelineCache.Clear(); resolutionCache = null; pendingLevelAt = pendingScreenAt = pendingSaveAt = -1f;
        Load();
        Apply(true);
        GameObject go = new GameObject("[GraphicsQuality]");
        Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        go.AddComponent<AdaptiveQualityWatcher>();
        Application.quitting += RestoreOriginal;
    }

    public static void Load()
    {
        Chosen = (Level)Mathf.Clamp(PlayerPrefs.GetInt(KeyLevel, 0), 0, 4);
        int auto = PlayerPrefs.GetInt(KeyAutoTier, 0);
        AutoTier = auto >= 1 && auto <= 4 ? (Level)auto : DetectTier();
        FpsIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyFps, 1), 0, FpsOptions.Length - 1);
        VSync = PlayerPrefs.GetInt(KeyVsync, 0) == 1;
        DisplayMode = (Display)Mathf.Clamp(PlayerPrefs.GetInt(KeyDisplay, 0), 0, 2);
        ResolutionIndex = Mathf.Max(0, PlayerPrefs.GetInt(KeyRes, 0));
        loaded = true;
    }

    public static void Save()
    {
        PlayerPrefs.SetInt(KeyLevel, (int)Chosen);
        PlayerPrefs.SetInt(KeyAutoTier, (int)AutoTier);
        PlayerPrefs.SetInt(KeyFps, FpsIndex);
        PlayerPrefs.SetInt(KeyVsync, VSync ? 1 : 0);
        PlayerPrefs.SetInt(KeyDisplay, (int)DisplayMode);
        PlayerPrefs.SetInt(KeyRes, ResolutionIndex);
        PlayerPrefs.Save();
    }

    /// <summary>Looks at the hardware once and picks a sensible level.</summary>
    public static Level DetectTier()
    {
        int vram = SystemInfo.graphicsMemorySize;       // MB
        int ram = SystemInfo.systemMemorySize;          // MB
        int cores = SystemInfo.processorCount;
        string gpu = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();
        bool integrated = gpu.Contains("intel") || gpu.Contains("uhd") || gpu.Contains("iris") || gpu.Contains("vega")
                          || (gpu.Contains("radeon") && gpu.Contains("graphics") && !gpu.Contains("rx"))
                          || gpu.Contains("microsoft basic");

        if (integrated || vram < 2000 || ram < 6000 || cores < 4) return Level.Low;
        if (vram < 4000 || ram < 12000 || cores < 6) return Level.Medium;
        if (vram < 8000) return Level.High;
        return Level.Ultra;
    }

    // ------------------------------------------------------------------ changing options (used by the Settings menu)
    public const int RowQuality = 0, RowFps = 1, RowVsync = 2, RowDisplay = 3, RowResolution = 4;
    public static readonly string[] RowNames = { "Graphics Quality", "FPS Limit", "VSync", "Display Mode", "Resolution" };

    public static void Cycle(int row, int dir)
    {
        if (!loaded) Load();
        switch (row)
        {
            case RowQuality: Chosen = (Level)Wrap((int)Chosen + dir, 5); break;
            case RowFps: FpsIndex = Wrap(FpsIndex + dir, FpsOptions.Length); break;
            case RowVsync: VSync = !VSync; break;
            case RowDisplay: DisplayMode = (Display)Wrap((int)DisplayMode + dir, 3); break;
            case RowResolution: ResolutionIndex = Wrap(ResolutionIndex + dir, Resolutions().Count + 1); break;
        }
        if (row == RowQuality && Chosen == Level.Auto) lowExtraScale = 1f;

        // LAG FIX: changing the render pipeline / textures / screen is expensive (a hitch every click).
        // Cheap options apply at once; the heavy ones only once the player STOPS clicking (so cycling
        // Low > Medium > High rebuilds the renderer once, not three times).
        if (row == RowQuality) { Active = Chosen == Level.Auto ? AutoTier : Chosen; pendingLevelAt = Time.unscaledTime + 0.5f; }
        else if (row == RowFps || row == RowVsync) ApplyFramePacing();
        else pendingScreenAt = Time.unscaledTime + 0.7f;
        pendingSaveAt = Time.unscaledTime + 1f;
    }

    private static float pendingLevelAt = -1f, pendingScreenAt = -1f, pendingSaveAt = -1f;

    /// <summary>Called every frame by AdaptiveQualityWatcher: applies the delayed heavy changes.</summary>
    public static void Tick()
    {
        float now = Time.unscaledTime;
        if (pendingLevelAt > 0f && now >= pendingLevelAt) { pendingLevelAt = -1f; ApplyLevel(); }
        if (pendingScreenAt > 0f && now >= pendingScreenAt) { pendingScreenAt = -1f; ApplyScreen(); }
        if (pendingSaveAt > 0f && now >= pendingSaveAt) { pendingSaveAt = -1f; Save(); }
    }

    public static string ValueText(int row)
    {
        if (!loaded) Load();
        switch (row)
        {
            case RowQuality: return Chosen == Level.Auto ? "AUTO (" + Active.ToString().ToUpper() + ")" : Chosen.ToString().ToUpper();
            case RowFps: return FpsOptions[FpsIndex] < 0 ? "UNLIMITED" : FpsOptions[FpsIndex] + " FPS";
            case RowVsync: return VSync ? "ON" : "OFF";
            case RowDisplay: return DisplayMode == Display.Borderless ? "BORDERLESS" : DisplayMode.ToString().ToUpper();
            case RowResolution:
                if (ResolutionIndex == 0) return "NATIVE";
                List<Vector2Int> r = Resolutions();
                int i = Mathf.Clamp(ResolutionIndex - 1, 0, Mathf.Max(0, r.Count - 1));
                return r.Count == 0 ? "NATIVE" : r[i].x + " x " + r[i].y;
        }
        return "";
    }

    private static string infoCache = "";
    public static string InfoText() { return infoCache; }
    private static void UpdateInfo()
    {
        infoCache = "Detected: " + SystemInfo.graphicsDeviceName + "  (" + SystemInfo.graphicsMemorySize + " MB)   -   running: " + Active.ToString().ToUpper();
    }

    public static void ResetToDefaults()
    {
        Chosen = Level.Auto;
        AutoTier = DetectTier();
        FpsIndex = 1; VSync = false; DisplayMode = Display.Fullscreen; ResolutionIndex = 0;
        lowExtraScale = 1f;
        Apply(true);
        Save();
    }

    private static int Wrap(int v, int n) { return ((v % n) + n) % n; }

    private static List<Vector2Int> resolutionCache;
    public static List<Vector2Int> Resolutions()
    {
        if (resolutionCache != null) return resolutionCache;
        List<Vector2Int> list = new List<Vector2Int>();
        foreach (Resolution r in Screen.resolutions)
        {
            Vector2Int v = new Vector2Int(r.width, r.height);
            if (v.y >= 600 && !list.Contains(v)) list.Add(v);
        }
        list.Sort((a, b) => (b.x * b.y).CompareTo(a.x * a.y));      // biggest first
        resolutionCache = list;
        return list;
    }

    // ------------------------------------------------------------------ Auto: drop a level when the game stays slow
    /// <summary>Called by the watcher when the FPS has been too low for a while. Returns false when nothing is left to lower.</summary>
    public static bool StepDownAuto()
    {
        if (Chosen != Level.Auto) return false;
        // first a little less sharp (hardly to be seen), only then a whole level
        if (lowExtraScale > 0.9f) lowExtraScale = 0.86f;
        else if (AutoTier > Level.Low) { AutoTier = AutoTier - 1; lowExtraScale = 1f; }
        else if (lowExtraScale > 0.75f) lowExtraScale = 0.72f;
        else return false;
        loweredThisRun = true;
        ApplyLevel(false);       // the textures follow with the next loading screen
        Save();
        Debug.Log("[TLC] Graphics: the game was running slowly - quality lowered to " + Active + (lowExtraScale < 1f ? " (render scale " + lowExtraScale.ToString("0.00") + ")" : ""));
        return true;
    }

    private static bool loweredThisRun;

    /// <summary>
    /// Called while a level is loading: the card had a lot of time to spare for minutes, so an earlier "too slow" (another program was busy,
    /// the laptop ran on its battery) is taken back by one step. Never above what the PC was made for, never twice up and down in one run.
    /// </summary>
    public static bool StepUpAuto()
    {
        if (Chosen != Level.Auto || loweredThisRun || (AutoTier >= DetectTier() && lowExtraScale >= 1f)) return false;
        if (lowExtraScale < 1f) lowExtraScale = 1f;
        else AutoTier = AutoTier + 1;
        ApplyLevel();
        Save();
        Debug.Log("[TLC] Graphics: plenty of time to spare - quality raised to " + Active);
        return true;
    }

    // ------------------------------------------------------------------ smooth edges
    private static Camera[] cams = new Camera[8];
    private static AntialiasingMode edges = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

    /// <summary>
    /// Every edge in the level was a staircase: the camera had no anti-aliasing at all. MEASURED on a Quadro M520: SMAA costs less than 1 ms, FXAA nothing one can measure.
    /// Only cameras with post-processing (not the small pictures of televisions and mirrors).
    /// </summary>
    public static void SmoothEdges()
    {
        if (cams.Length < Camera.allCamerasCount) cams = new Camera[Camera.allCamerasCount + 4];
        int n = Camera.GetAllCameras(cams);
        for (int i = 0; i < n; i++)
        {
            Camera c = cams[i];
            if (c.targetTexture != null || !c.TryGetComponent(out UniversalAdditionalCameraData d) || !d.renderPostProcessing) continue;
            if (d.antialiasing != edges) d.antialiasing = edges;
            if (d.antialiasingQuality != AntialiasingQuality.High) d.antialiasingQuality = AntialiasingQuality.High;
        }
    }

    public static int TargetFps => VSync ? Mathf.Max(30, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value)) : FpsOptions[FpsIndex];

    // ------------------------------------------------------------------ applying
    public static void Apply(bool screenToo)
    {
        if (!loaded) Load();
        ApplyFramePacing();
        ApplyLevel();
        if (screenToo) ApplyScreen();
    }

    private static void ApplyFramePacing()
    {
        int vs = VSync ? 1 : 0, fps = VSync ? -1 : FpsOptions[FpsIndex];
        if (QualitySettings.vSyncCount != vs) QualitySettings.vSyncCount = vs;
        if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
    }

    /// <summary>Half-size textures on Low. Every texture is loaded again (half a second): not in the middle of the game.</summary>
    public static void ApplyTextures()
    {
        int mip = Active == Level.Low ? 1 : 0;
        if (QualitySettings.globalTextureMipmapLimit != mip) QualitySettings.globalTextureMipmapLimit = mip;
    }

    private static void ApplyLevel(bool texturesToo = true)
    {
        Active = Chosen == Level.Auto ? AutoTier : Chosen;
        UpdateInfo();

        // general quality (only touched when it really changes: a new texture limit reloads every texture)
        if (texturesToo) ApplyTextures();
        QualitySettings.lodBias = Active == Level.Low ? 0.7f : Active == Level.Medium ? 1f : Active == Level.High ? 1.5f : 2f;
        AnisotropicFiltering af = Active >= Level.High ? AnisotropicFiltering.Enable : AnisotropicFiltering.Disable;
        if (QualitySettings.anisotropicFiltering != af) QualitySettings.anisotropicFiltering = af;

        // lamps that may cast shadows (each point-light shadow = 6 shadow maps!)
        // MEASURED on a Quadro M520: 3 point lights with shadows (18 maps) cost 17-32 ms per frame, everything else together 10-15 ms.
        // So only strong cards get them; the torch keeps its own single shadow map on every level.
        MaxShadowedLights = Active <= Level.Medium ? 0 : Active == Level.High ? 1 : 3;
        ShadowLightDistance = Active <= Level.Medium ? 0f : Active == Level.High ? 14f : 25f;
        TorchShadow = Active == Level.Low ? LightShadows.Hard : LightShadows.Soft;
        edges = Active == Level.Low ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        SmoothEdges();

        ApplyPipeline();
    }

    private static void ApplyPipeline()
    {
        if (original == null)
        {
            original = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (original == null) original = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        }
        if (original == null) return;

        // each level's renderer settings are made ONCE and reused (no new asset - and no hitch - on every change)
        string key = Active + "_" + lowExtraScale.ToString("0.00");
        if (pipelineCache.TryGetValue(key, out UniversalRenderPipelineAsset cached) && cached != null)
        {
            if (QualitySettings.renderPipeline != cached) QualitySettings.renderPipeline = cached;
            return;
        }

        UniversalRenderPipelineAsset a = Make(original, Active, lowExtraScale);
        pipelineCache[key] = a;
        QualitySettings.renderPipeline = a;
    }

    /// <summary>
    /// The project's render settings changed for one level. Also used by "Tools/Last Corridor/Graphics: tell the build about the quality levels":
    /// a build only contains the shaders of render settings it knows, and it cannot know copies that are made while the game runs.
    /// After a change in here run that menu once.
    /// </summary>
    public static UniversalRenderPipelineAsset Make(UniversalRenderPipelineAsset source, Level level, float lowExtraScale)
    {
        UniversalRenderPipelineAsset a = Object.Instantiate(source);
        a.name = source.name + " (" + level + ")";
        switch (level)
        {
            case Level.Low:
                a.renderScale = 0.75f * lowExtraScale;
                a.shadowDistance = 12f;
                a.shadowCascadeCount = 1;
                a.supportsHDR = false;
                a.msaaSampleCount = 1;
                SetField(a, "m_MainLightShadowmapResolution", 512);
                SetField(a, "m_AdditionalLightShadowsSupported", true);       // only the torch uses it on Low
                SetField(a, "m_AdditionalLightsShadowmapResolution", 512);
                SetField(a, "m_AdditionalLightsShadowResolutionTierHigh", 512);       // the torch fills the whole shadow map, it cannot ask for more
                SetField(a, "m_SoftShadowsSupported", false);
                SetField(a, "m_AdditionalLightsPerObjectLimit", 2);
                SetField(a, "m_UpscalingFilter", 1);      // linear upscale (cheap and smooth)
                break;
            case Level.Medium:
                a.renderScale = 0.87f * lowExtraScale;
                a.shadowDistance = 18f;
                a.shadowCascadeCount = 2;
                a.msaaSampleCount = 1;
                SetField(a, "m_MainLightShadowmapResolution", 1024);
                SetField(a, "m_AdditionalLightsShadowmapResolution", 1024);
                SetField(a, "m_SoftShadowsSupported", true);          // only the torch casts shadows here: a soft edge costs next to nothing
                SetField(a, "m_SoftShadowQuality", 1);               // the cheap kind
                SetField(a, "m_AdditionalLightsPerObjectLimit", 4);
                break;
            case Level.High:
                a.renderScale = 1f * lowExtraScale;
                a.msaaSampleCount = 2;
                a.shadowDistance = 25f;
                a.shadowCascadeCount = 2;
                SetField(a, "m_MainLightShadowmapResolution", 2048);
                SetField(a, "m_AdditionalLightsShadowmapResolution", 2048);
                break;
            default:   // Ultra: the project's own settings, and the edges smoothed by the card as well
                a.renderScale = lowExtraScale;
                a.msaaSampleCount = 4;
                break;
        }

        // MEASURED on an Intel HD 620: the ambient occlusion (with its own pass over the whole level) costs 5 ms, the copies of the picture and of the depth 1 ms; no material of the game reads them
        SetField(a, "m_RequireDepthTexture", false);
        SetField(a, "m_RequireOpaqueTexture", false);
        if (level == Level.Low || level == Level.Medium) CheapRenderer(a, level == Level.Low);
        a.smallMeshScreenPercentage = level == Level.Low ? 1.1f : level == Level.Medium ? 0.6f : 0.25f;   // props that would be a few pixels big are not drawn
        return a;
    }

    /// <summary>Gives this pipeline its own copy of the renderer: no ambient occlusion (Low) or a cheap one without the extra pass over all models (Medium).</summary>
    private static void CheapRenderer(UniversalRenderPipelineAsset a, bool none)
    {
        FieldInfo f = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.Instance | BindingFlags.NonPublic);
        if (f == null || !(f.GetValue(a) is ScriptableRendererData[] list)) return;
        ScriptableRendererData[] copy = new ScriptableRendererData[list.Length];
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] == null) continue;
            ScriptableRendererData d = Object.Instantiate(list[i]);
            d.name = list[i].name;
            for (int k = 0; k < d.rendererFeatures.Count; k++)
            {
                ScriptableRendererFeature feature = d.rendererFeatures[k];
                if (feature == null) continue;
                feature = Object.Instantiate(feature); feature.name = d.rendererFeatures[k].name;
                d.rendererFeatures[k] = feature;
                if (feature.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                if (none) feature.SetActive(false);
                else
                {
                    object s = feature.GetType().GetField("m_Settings", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(feature);
                    if (s != null)
                    {
                        SetSetting(s, "AfterOpaque", 1); SetSetting(s, "Source", 0); SetSetting(s, "Downsample", 1);
                        SetSetting(s, "Samples", 2); SetSetting(s, "BlurQuality", 1);      // 4 samples and the simple blur: a third of the cost, the dark corners stay
                    }
                }
            }
            copy[i] = d;
        }
        f.SetValue(a, copy);
    }

    private static void SetSetting(object s, string field, int value)
    {
        FieldInfo f = s.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (f == null) return;
        f.SetValue(s, f.FieldType.IsEnum ? System.Enum.ToObject(f.FieldType, value) : System.Convert.ChangeType(value, f.FieldType));
    }

    private static readonly Dictionary<string, UniversalRenderPipelineAsset> pipelineCache = new Dictionary<string, UniversalRenderPipelineAsset>();

    private static void SetField(object o, string field, object value)
    {
        FieldInfo f = typeof(UniversalRenderPipelineAsset).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (f == null) return;
        try
        {
            if (f.FieldType.IsEnum) f.SetValue(o, System.Enum.ToObject(f.FieldType, value));
            else f.SetValue(o, System.Convert.ChangeType(value, f.FieldType));
        }
        catch { /* a field that does not exist in this URP version: just skip it */ }
    }

    private static void ApplyScreen()
    {
        if (Application.isEditor) return;    // the editor Game view decides its own size
        FullScreenMode mode = DisplayMode == Display.Fullscreen ? FullScreenMode.ExclusiveFullScreen
                            : DisplayMode == Display.Borderless ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        int w, h;
        List<Vector2Int> r = Resolutions();
        if (ResolutionIndex > 0 && ResolutionIndex - 1 < r.Count) { w = r[ResolutionIndex - 1].x; h = r[ResolutionIndex - 1].y; }
        else { w = Screen.currentResolution.width; h = Screen.currentResolution.height; }
        if (mode == FullScreenMode.Windowed && ResolutionIndex == 0) { w = Mathf.RoundToInt(w * 0.8f); h = Mathf.RoundToInt(h * 0.8f); }
        Screen.SetResolution(w, h, mode);
    }

    /// <summary>Editor: give the project its own render asset back when Play mode stops (the runtime clone must never stay in the settings).</summary>
    private static void RestoreOriginal()
    {
        if (original != null && QualitySettings.renderPipeline != original) QualitySettings.renderPipeline = original;
    }
}
