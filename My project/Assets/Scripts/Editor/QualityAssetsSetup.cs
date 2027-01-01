using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Unity leaves every shader out of a build that the render settings IN THE PROJECT do not need. Low, Medium and High are made by GraphicsQuality
/// while the game runs, so a build would have missed their shaders (no ambient occlusion + torch shadow, for example): wrong light on weak PCs.
/// This writes the same settings as real files and lists them as quality levels. The game still starts with "PC" and chooses by itself.
/// </summary>
public static class QualityAssetsSetup
{
    private const string Folder = "Assets/Settings/Levels";

    [MenuItem("Tools/Last Corridor/Graphics: tell the build about the quality levels")]
    public static void Menu() { Debug.Log(Write()); }

    public static string Write()
    {
        UniversalRenderPipelineAsset pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        if (pc == null) return "PC_RPAsset not found";
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Settings", "Levels");
        FieldInfo listField = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.Instance | BindingFlags.NonPublic);

        Dictionary<string, RenderPipelineAsset> made = new Dictionary<string, RenderPipelineAsset>();
        foreach (GraphicsQuality.Level level in new[] { GraphicsQuality.Level.Low, GraphicsQuality.Level.Medium, GraphicsQuality.Level.High, GraphicsQuality.Level.Ultra })
        {
            UniversalRenderPipelineAsset a = GraphicsQuality.Make(pc, level, 1f);
            string path = Folder + "/TLC_" + level + "_RPAsset.asset";
            ScriptableRendererData[] list = (ScriptableRendererData[])listField.GetValue(a);
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == null || AssetDatabase.Contains(list[i])) continue;      // the project's own renderer
                string rp = Folder + "/TLC_" + level + "_Renderer" + (i == 0 ? "" : "_" + i) + ".asset";
                ScriptableRendererData d = list[i];
                List<ScriptableRendererFeature> features = new List<ScriptableRendererFeature>(d.rendererFeatures);
                AssetDatabase.DeleteAsset(rp);
                AssetDatabase.CreateAsset(d, rp);
                foreach (ScriptableRendererFeature f in features)
                    if (f != null && !AssetDatabase.Contains(f)) { f.hideFlags = HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(f, d); }
                EditorUtility.SetDirty(d);
                AssetDatabase.SaveAssets();
                MethodInfo check = typeof(ScriptableRendererData).GetMethod("ValidateRendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic);
                if (check != null) check.Invoke(d, null);
                EditorUtility.SetDirty(d);
            }
            UniversalRenderPipelineAsset old = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (old != null) { string n = old.name; EditorUtility.CopySerialized(a, old); old.name = n; EditorUtility.SetDirty(old); a = old; }
            else AssetDatabase.CreateAsset(a, path);
            made["TLC " + level] = a;
        }
        AssetDatabase.SaveAssets();

        // the list of quality levels: new ones at the end, copies of "PC", so that the numbers of the old ones stay
        SerializedObject q = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
        SerializedProperty levels = q.FindProperty("m_QualitySettings");
        int pcAt = -1;
        for (int i = 0; i < levels.arraySize; i++) if (levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == "PC") pcAt = i;
        if (pcAt < 0) return "quality level PC not found";
        foreach (KeyValuePair<string, RenderPipelineAsset> m in made)
        {
            int at = -1;
            for (int i = 0; i < levels.arraySize; i++) if (levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == m.Key) at = i;
            if (at < 0)
            {
                levels.InsertArrayElementAtIndex(pcAt);                     // copies PC ...
                at = levels.arraySize - 1;
                levels.MoveArrayElement(pcAt + 1, at);                      // ... and the copy goes to the end
            }
            SerializedProperty e = levels.GetArrayElementAtIndex(at);
            e.FindPropertyRelative("name").stringValue = m.Key;
            e.FindPropertyRelative("customRenderPipeline").objectReferenceValue = m.Value;
        }
        q.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        return "quality levels: " + string.Join(", ", QualitySettings.names) + " | now " + QualitySettings.names[QualitySettings.GetQualityLevel()];
    }
}
