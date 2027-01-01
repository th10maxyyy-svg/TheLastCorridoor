using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Makes the joker's old red and white ball (Resources/JokerBall.prefab, used by BigScares).</summary>
public static class JokerToysSetup
{
    private const string Folder = "Assets/Models/JokerToys";

    [MenuItem("The Last Corridor/Setup Joker Ball")]
    public static string Run()
    {
        Directory.CreateDirectory(Folder);
        string png = Folder + "/Ball.png";
        Texture2D t = new Texture2D(512, 256, TextureFormat.RGB24, false);
        Color red = new Color(0.50f, 0.035f, 0.03f), cream = new Color(0.72f, 0.66f, 0.53f), dirt = new Color(0.10f, 0.075f, 0.055f);
        for (int y = 0; y < 256; y++)
            for (int x = 0; x < 512; x++)
            {
                float u = x / 512f, v = y / 256f, seg = u * 6f, edge = Mathf.Abs(seg - Mathf.Round(seg));
                Color c = v < 0.09f || v > 0.91f ? red : ((int)seg % 2 == 0 ? red : cream);
                c = Color.Lerp(c, dirt, 0.55f * Mathf.Clamp01(1f - edge / 0.035f));                                     // seams
                float gr = Mathf.PerlinNoise(u * 9f + 3f, v * 7f) * 0.6f + Mathf.PerlinNoise(u * 31f, v * 23f + 5f) * 0.4f;
                c = Color.Lerp(c, dirt, Mathf.SmoothStep(0f, 0.75f, (gr - 0.42f) * 2.4f));                               // years on the floor
                if (Mathf.PerlinNoise(u * 70f + 9f, v * 40f) > 0.80f) c = Color.Lerp(c, dirt, 0.6f);
                t.SetPixel(x, y, c);
            }
        File.WriteAllBytes(png, t.EncodeToPNG()); Object.DestroyImmediate(t);
        AssetDatabase.Refresh(); AssetDatabase.ImportAsset(png);
        string mp = Folder + "/Ball.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, mp); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png)); m.SetFloat("_Smoothness", 0.42f); m.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(m);
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.name = "JokerBall"; g.transform.localScale = Vector3.one * 0.26f;
        Object.DestroyImmediate(g.GetComponent<Collider>());                                                            // it never blocks the way
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
        PrefabUtility.SaveAsPrefabAsset(g, "Assets/Resources/JokerBall.prefab");
        Object.DestroyImmediate(g);
        // the pacing of the scares in the level
        BigScares b = Object.FindAnyObjectByType<BigScares>(FindObjectsInactive.Include);
        if (b != null)
        {
            b.pause = 72f; EditorUtility.SetDirty(b);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(b.gameObject.scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(b.gameObject.scene);
        }
        AssetDatabase.SaveAssets();
        return "ball made, pause " + (b != null ? b.pause.ToString() : "-");
    }
}
