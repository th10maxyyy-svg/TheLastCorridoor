#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the stage of THE END in the level: a wheel bed, the open drawer of the morgue (tray and door that can move) and the
/// neon lamps, all copies of what stands there, switched off until the film starts. The film finds them on the
/// "ConsumedEndingCinematic" object. Menu: The Last Corridor / Build Ending Stage
/// </summary>
public static class EndingCinematicSetup
{
    private const string Lamp = "Assets/Materials/Ending Neon.mat", Leather = "Assets/Materials/Ending Strap.mat";

    [MenuItem("The Last Corridor/Build Ending Stage")]
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "stop Play mode first";
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "neww") return "open the game level (neww) first";
        ConsumedEndingCinematic c = Object.FindAnyObjectByType<ConsumedEndingCinematic>(FindObjectsInactive.Include);
        if (c == null) c = new GameObject("ConsumedEndingCinematic").AddComponent<ConsumedEndingCinematic>();
        for (int i = c.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(c.transform.GetChild(i).gameObject);

        Renderer tray = Near("MorgueBox_Bed4", new Vector3(27.55f, -3f, 17.2f)), door = Near("MorgueBox_Door3", new Vector3(28.01f, -2.7f, 16.28f)), bed = Near("MorgueWheelBed", new Vector3(27.2f, -3.8f, 14.1f));
        if (tray == null || door == null || bed == null) return "the drawer or the wheel bed was not found";

        Transform stage = new GameObject("Ending Stage").transform;
        stage.SetParent(c.transform, false);
        stage.position = Vector3.zero; stage.rotation = Quaternion.identity;
        c.stage = stage.gameObject;
        c.wheelBed = Copy(bed.transform, stage, "Wheel Bed", null);
        c.tray = Copy(tray.transform, stage, "Drawer Tray", null);
        c.tray.position = new Vector3(27.55f, tray.transform.position.y, 17.67f);
        c.door = Copy(door.transform, stage, "Drawer Door", null);
        c.door.rotation = Quaternion.identity;

        Material neon = Asset(Lamp, Near("NeonLamp (69)", new Vector3(28f, -0.2f, 14.1f))?.sharedMaterial);
        neon.EnableKeyword("_EMISSION"); neon.SetColor("_EmissionColor", new Color(0.86f, 0.95f, 1f) * 2.4f);
        neon.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(neon);
        Renderer a = Near("NeonLamp (66)", new Vector3(22.8f, -0.3f, 2.2f)), b = Near("NeonLamp (65)", new Vector3(22.8f, -0.3f, 8.8f)), m1 = Near("NeonLamp (68)", new Vector3(28f, -0.2f, 10.8f)), m2 = Near("NeonLamp (69)", new Vector3(28f, -0.2f, 14.1f));
        List<Transform> hall = new List<Transform>();
        foreach (float z in new[] { -1.09f, 2.21f, 5.51f, 8.81f, 12.11f })
        {
            Transform l = Copy(a.transform, stage, "Hall Lamp", neon);
            l.position = new Vector3(a.transform.position.x + 0.25f, a.transform.position.y, z);
            hall.Add(l);
        }
        c.hallLamps = hall.ToArray();
        c.morgueLamps = new[] { Copy(m1.transform, stage, "Morgue Lamp 1", neon), Copy(m2.transform, stage, "Morgue Lamp 2", neon) };

        Material strap = Asset(Leather, new Material(Shader.Find("Universal Render Pipeline/Lit")));
        strap.SetColor("_BaseColor", new Color(0.115f, 0.062f, 0.035f)); strap.SetFloat("_Smoothness", 0.42f); strap.SetFloat("_Metallic", 0f); strap.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(strap);
        c.strapMaterial = strap;

        List<Renderer> hide = new List<Renderer> { tray, bed, a, b, m1, m2 };
        hide.AddRange(door.GetComponentsInChildren<Renderer>(true));
        // the posts with the floating sparks stand in the way of the camera (only in this film)
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t.name == "gimbo 2" && Vector3.Distance(t.position, tray.transform.position) < 9f) hide.AddRange(t.GetComponentsInChildren<Renderer>(true));
        c.hide = hide.Where(x => x != null).Distinct().ToArray();
        c.endTitle = "THE END";
        stage.gameObject.SetActive(false);
        EditorUtility.SetDirty(c);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        return "stage ready: " + stage.childCount + " parts";
    }

    private static Renderer Near(string name, Vector3 at)
    {
        return Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include).Where(r => r.name == name && !r.transform.root.name.StartsWith("ConsumedEnding")).OrderBy(r => Vector3.Distance(r.transform.position, at)).FirstOrDefault(r => Vector3.Distance(r.transform.position, at) < 1.5f);
    }

    /// <summary>Only the picture of it: meshes and materials, nothing static, no colliders, no scripts.</summary>
    private static Transform Copy(Transform from, Transform parent, string name, Material material)
    {
        GameObject g = Object.Instantiate(from.gameObject, parent);
        g.name = name;
        g.transform.SetPositionAndRotation(from.position, from.rotation);
        g.transform.localScale = from.lossyScale;
        foreach (Component x in g.GetComponentsInChildren<Component>(true).Reverse())
            if (!(x is Transform) && !(x is MeshFilter) && !(x is MeshRenderer)) Object.DestroyImmediate(x);
        foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) { GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); t.gameObject.layer = 0; }
        foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.enabled = true;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            if (material != null) r.sharedMaterials = r.sharedMaterials.Select(x => material).ToArray();
        }
        g.SetActive(true);
        return g.transform;
    }

    private static Material Asset(string path, Material from)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        m = new Material(from);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
#endif
