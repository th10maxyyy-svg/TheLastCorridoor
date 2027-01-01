using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// What lies about in the corridor of the main menu: his playing cards round the chair, the trail of somebody who was dragged to him, a guest
/// who has waited too long. Own root object "His Game (menu)" in the scene "main menue"; may be run again.
/// </summary>
public static class MenuDressing
{
    [MenuItem("Tools/Last Corridor/Dress the main menu")]
    public static string Run()
    {
        if (Application.isPlaying) return "stop Play first";
        Scene before = SceneManager.GetActiveScene(), s = EditorSceneManager.OpenScene("Assets/Scenes/main menue.unity", OpenSceneMode.Additive); SceneManager.SetActiveScene(s);
        foreach (GameObject g in s.GetRootGameObjects()) if (g.name == "His Game (menu)") Object.DestroyImmediate(g);
        GameObject root = new GameObject("His Game (menu)"); System.Random r = new System.Random(21); Mesh flat = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Gore/Flat.asset"); float F(float a, float b) => a + (b - a) * (float)r.NextDouble();
        MenuShow show = Object.FindAnyObjectByType<MenuShow>(FindObjectsInactive.Include); if (show != null && show.chair != null) foreach (Transform t in show.chair.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);       // he throws it over
        // cards: x to the back of the corridor, z to the left. Most lie between him and the camera
        int[] which = { 1, 15, 12, 0, 9, 3, 0, 14, 13, 6, 0, 11, 2, 0, 7, 15, 0 };
        float[] where = { -19.32f, 12.62f, -19.45f, 11.42f, -19.08f, 12.95f, -19.72f, 12.18f, -19.95f, 11.66f, -19.60f, 11.12f, -18.85f, 11.15f, -18.45f, 13.02f, -20.12f, 12.52f, -20.32f, 11.95f, -20.02f, 13.12f, -19.52f, 12.88f, -19.86f, 12.86f, -20.55f, 12.30f, -20.25f, 11.30f, -18.95f, 13.35f, -20.75f, 12.95f };
        for (int i = 0; i < which.Length; i++)
        {
            Vector3 p = new Vector3(where[i * 2], 0.013f + i * 0.0006f, where[i * 2 + 1]);
            GameObject g = new GameObject("Card " + (which[i] == 0 ? "back" : which[i].ToString())); g.transform.SetParent(root.transform); g.transform.SetPositionAndRotation(p, Quaternion.Euler(F(-1.5f, 1.5f), 90f + F(-170f, 170f), F(-2f, 2f))); g.transform.localScale = new Vector3(0.10f, 1f, 0.14f);
            g.AddComponent<MeshFilter>().sharedMesh = flat; MeshRenderer m = g.AddComponent<MeshRenderer>(); m.sharedMaterial = Card(which[i]); m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // the trail out of the dark to his feet
        Put(root, "Blood_Smear", new Vector3(-15.9f, 0.010f, 12.35f), -86f, 0.9f, 2.6f); Put(root, "Blood_Smear", new Vector3(-13.4f, 0.011f, 12.15f), -95f, 0.8f, 2.6f); Put(root, "Blood_Pool_Old", new Vector3(-18.15f, 0.012f, 12.45f), 30f, 1.0f, 1.0f); Put(root, "Blood_Drops", new Vector3(-19.7f, 0.012f, 12.75f), 80f, 0.9f, 0.9f);
        Mesh sk = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Gore/Skeleton_Slump_Floor.asset"); Material bone = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/Gore/TLC_Bone_Old.mat"); string log = sk == null ? "no skeleton! " : "skeleton " + sk.bounds + " ";
        if (sk != null) { GameObject g = new GameObject("A guest who waited"); g.transform.SetParent(root.transform); g.transform.SetPositionAndRotation(new Vector3(-16.4f, 0f, 14.42f), Quaternion.Euler(0f, 180f, 0f)); g.AddComponent<MeshFilter>().sharedMesh = sk; g.AddComponent<MeshRenderer>().sharedMaterial = bone; }
        EditorSceneManager.MarkSceneDirty(s); EditorSceneManager.SaveScene(s); SceneManager.SetActiveScene(before); EditorSceneManager.CloseScene(s, true); AssetDatabase.SaveAssets(); return log + "done";
    }
    static void Put(GameObject root, string n, Vector3 at, float yaw, float sx, float sz) { GameObject p = Resources.Load<GameObject>("Gore/" + n); if (p == null) return; GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(p, root.transform); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); g.transform.localScale = new Vector3(sx, 1f, sz); }
    static Material Card(int n)
    {
        string path = "Assets/Models/Gore/TLC_Card_" + n.ToString("00") + ".mat"; Material m = AssetDatabase.LoadAssetAtPath<Material>(path); Material from = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cards/Card_World.mat");
        if (m == null) { m = new Material(from); AssetDatabase.CreateAsset(m, path); } m.CopyPropertiesFromMaterial(from); m.SetTexture("_BaseMap", JokerCards.Picture(n - 1)); EditorUtility.SetDirty(m); return m;
    }
}
