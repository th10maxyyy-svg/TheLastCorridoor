using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// FASTER WINDOWS BUILDS: with four graphics levels Unity wants to make thousands of shader variants that the game can never ask for (hours of work).
/// Left out are only these:
///   1. soft shadows "Low / Medium / High" as a keyword - on Windows URP always uses the plain _SHADOWS_SOFT and reads the quality from each light
///   2. one shadow cascade (level Low) together with soft shadows or ambient occlusion - only when no level really has that mix (read from the assets)
///   3. the fade of small props without GPU instancing - no LOD group of this project fades, only the GPU Resident Drawer does
///   4. URP Lit without fog - every scene with Lit materials has fog and no script switches it off (the Intro only has the shaders of the logo)
///   5. URP Lit with a lightmap AND parallax, emission, detail or cut-out - only the walls of the main menu have lightmaps, with plain materials
/// (4 and 5: change this file when a scene without fog or with new baked light is added.)
/// Should a variant ever be missed, Unity takes the nearest one.
/// </summary>
public class BuildShaderStrip : IPreprocessShaders
{
    public int callbackOrder => 1000;      // after Unity's own stripping

    private static readonly ShaderKeyword Low = new ShaderKeyword("_SHADOWS_SOFT_LOW"), Medium = new ShaderKeyword("_SHADOWS_SOFT_MEDIUM"), High = new ShaderKeyword("_SHADOWS_SOFT_HIGH"),
        Soft = new ShaderKeyword("_SHADOWS_SOFT"), OneCascade = new ShaderKeyword("_MAIN_LIGHT_SHADOWS"), Occlusion = new ShaderKeyword("_SCREEN_SPACE_OCCLUSION"),
        Fade = new ShaderKeyword("LOD_FADE_CROSSFADE"), Dots = new ShaderKeyword("DOTS_INSTANCING_ON"), Fog = new ShaderKeyword("FOG_EXP2"), Lightmap = new ShaderKeyword("LIGHTMAP_ON");
    private static readonly string[] NotOnLightmapped = { "_PARALLAXMAP", "_EMISSION", "_DETAIL_MULX2", "_DETAIL_SCALED", "_ALPHATEST_ON" };

    private bool read, oneCascadeSoft, oneCascadeOcclusion;

    public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64) return;
        if (!read) ReadLevels();
        bool lit = shader.name == "Universal Render Pipeline/Lit" && snippet.passName == "ForwardLit";
        LocalKeyword[] special = lit ? NotOnLightmapped.Select(n => shader.keywordSpace.FindKeyword(n)).Where(k => k.isValid).ToArray() : null;
        int before = data.Count, kept = 0;
        for (int i = 0; i < before; i++) if (!Never(data[i].shaderKeywordSet) && !(lit && NeverLit(data[i].shaderKeywordSet, special))) data[kept++] = data[i];
        for (int i = before - 1; i >= kept; i--) data.RemoveAt(i);
        if (before - kept > 50)
            Debug.Log("[TLC strip] " + shader.name + " " + snippet.passName + " " + snippet.shaderType + ": " + before + " -> " + kept + " | " +
                string.Join(" ", data.SelectMany(d => d.shaderKeywordSet.GetShaderKeywords()).GroupBy(k => k.name).OrderByDescending(g => g.Count()).Select(g => g.Key + "=" + g.Count())));
    }

    private bool Never(ShaderKeywordSet k)
    {
        if (k.IsEnabled(Low) || k.IsEnabled(Medium) || k.IsEnabled(High)) return true;
        if (k.IsEnabled(OneCascade) && (!oneCascadeSoft && k.IsEnabled(Soft) || !oneCascadeOcclusion && k.IsEnabled(Occlusion))) return true;
        return k.IsEnabled(Fade) && !k.IsEnabled(Dots);
    }

    private static bool NeverLit(ShaderKeywordSet k, LocalKeyword[] special)
    {
        if (!k.IsEnabled(Fog)) return true;
        if (k.IsEnabled(Lightmap)) foreach (LocalKeyword s in special) if (k.GetShaderKeywords().Any(x => x.name == s.name)) return true;
        return false;
    }

    /// <summary>Which mixes do the quality levels of this build really have?</summary>
    private void ReadLevels()
    {
        read = true;
        List<RenderPipelineAsset> found = new List<RenderPipelineAsset>();
        QualitySettings.GetAllRenderPipelineAssetsForPlatform("Standalone", ref found);
        List<UniversalRenderPipelineAsset> all = found.OfType<UniversalRenderPipelineAsset>().ToList();
        if (all.Count == 0) { oneCascadeSoft = oneCascadeOcclusion = true; return; }       // not sure: keep everything
        foreach (UniversalRenderPipelineAsset a in all)
        {
            if (a.shadowCascadeCount != 1) continue;
            if (a.supportsSoftShadows) oneCascadeSoft = true;
            foreach (ScriptableRendererData d in a.rendererDataList)
                if (d != null && d.rendererFeatures.Any(f => f != null && f.isActive && f.GetType().Name == "ScreenSpaceAmbientOcclusion")) oneCascadeOcclusion = true;
        }
        Debug.Log("[TLC strip] levels: " + string.Join(", ", all.Select(a => a.name)) + " | one cascade with soft shadows: " + oneCascadeSoft + ", with occlusion: " + oneCascadeOcclusion);
    }
}
