using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Writes Resources/Warm/TLC_Shaders: every shader variant the editor has drawn since it was started (play through the game first). See ShaderWarm.</summary>
public static class ShaderWarmSetup
{
    private const string Path = "Assets/Resources/Warm/TLC_Shaders.shadervariants";

    [MenuItem("Tools/Last Corridor/Graphics: write down the shaders in use")]
    public static void Menu() { Debug.Log(Write()); }

    public static string Write()
    {
        MethodInfo save = typeof(ShaderUtil).GetMethod("SaveCurrentShaderVariantCollection", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (save == null) return "this Unity has no SaveCurrentShaderVariantCollection";
        const string raw = "Assets/Resources/Warm/_raw.shadervariants";
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Warm")) AssetDatabase.CreateFolder("Assets/Resources", "Warm");
        save.Invoke(null, new object[] { raw });
        AssetDatabase.ImportAsset(raw);
        ShaderVariantCollection all = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(raw);
        ShaderVariantCollection old = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(Path);
        ShaderVariantCollection mine = new ShaderVariantCollection();
        int left = 0;
        Dictionary<string, int> names = new Dictionary<string, int>();
        foreach (ShaderVariantCollection c in new[] { old, all })        // what an earlier run has seen stays in the list
        {
            if (c == null) continue;
            SerializedProperty shaders = new SerializedObject(c).FindProperty("m_Shaders");
            for (int i = 0; i < shaders.arraySize; i++)
            {
                SerializedProperty e = shaders.GetArrayElementAtIndex(i);
                Shader s = e.FindPropertyRelative("first").objectReferenceValue as Shader;
                if (!OfTheGame(s)) { left++; continue; }
                SerializedProperty v = e.FindPropertyRelative("second.variants");
                for (int k = 0; k < v.arraySize; k++)
                {
                    string words = v.GetArrayElementAtIndex(k).FindPropertyRelative("keywords").stringValue;
                    PassType pass = (PassType)v.GetArrayElementAtIndex(k).FindPropertyRelative("passType").intValue;
                    if (words.Contains("DEBUG_DISPLAY") || words.Contains("EDITOR_VISUALIZATION") || pass == PassType.Meta) continue;
                    try
                    {
                        ShaderVariantCollection.ShaderVariant one = new ShaderVariantCollection.ShaderVariant(s, pass, words.Length == 0 ? new string[0] : words.Split(' '));
                        if (mine.Add(one)) names[s.name] = names.TryGetValue(s.name, out int n) ? n + 1 : 1;
                    }
                    catch (System.ArgumentException) { }          // a variant that no longer exists
                }
            }
        }
        if (old != null) { EditorUtility.CopySerialized(mine, old); old.name = "TLC_Shaders"; EditorUtility.SetDirty(old); }
        else AssetDatabase.CreateAsset(mine, Path);
        AssetDatabase.DeleteAsset(raw);
        AssetDatabase.SaveAssets();
        List<string> l = new List<string>();
        foreach (KeyValuePair<string, int> n in names) l.Add(n.Key + " " + n.Value);
        return mine.shaderCount + " shaders, " + mine.variantCount + " variants (" + left + " shaders of the editor left out): " + string.Join(", ", l);
    }

    private static bool OfTheGame(Shader s)
    {
        if (s == null) return false;
        string p = AssetDatabase.GetAssetPath(s), n = s.name;
        if (p.Contains("/Editor/") || n.StartsWith("Hidden/Internal-GUI") || n.StartsWith("Hidden/UIElements") || n.StartsWith("Hidden/UIR") || n.StartsWith("Hidden/Handles") || n.StartsWith("Hidden/Editor") ||
            n.StartsWith("Hidden/Preview") || n.StartsWith("Hidden/Scene") || n.StartsWith("Hidden/GraphView") || n.StartsWith("Hidden/UI/") || n.StartsWith("Hidden/UIToolkit") || n.Contains("Gizmo") || n.Contains("Debug")) return false;
        if (p.StartsWith("Assets/")) return true;
        if (p.StartsWith("Packages/com.unity.render-pipelines")) return true;
        return p.StartsWith("Resources/unity_builtin_extra") && (n.StartsWith("UI/") || n.StartsWith("Sprites/") || n.StartsWith("Skybox/") || n.StartsWith("Legacy Shaders/Particles"));
    }
}
