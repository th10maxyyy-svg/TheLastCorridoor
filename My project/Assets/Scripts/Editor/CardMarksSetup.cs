using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Paints the sign of the joker's card on every locked door (5 and a heart ... with a bloody finger), as a child of the door leaf so that it
/// swings with it. Also prepares the pictures of the cards. May be run again.
/// </summary>
public static class CardMarksSetup
{
    const string Marks = "Assets/Models/Gore/TLC_Blood_Marks.png";
    // the side the player comes from (a point in front of the door), in the order of JokerCards.Keys
    static readonly Vector3[] From =
    {
        new Vector3(4.65f, 1.2f, 11f), new Vector3(26f, -2.7f, 6.1f), new Vector3(22f, -2.7f, 11.4f), new Vector3(15f, -2.7f, 13f), new Vector3(-4.9f, 5f, 11f), new Vector3(-10.75f, 5f, 11f), new Vector3(-8.85f, 1.2f, 11f), new Vector3(-20.9f, 5f, 4f),
        new Vector3(-21.9f, 1.2f, 4f), new Vector3(-21.95f, 1.2f, 12.5f), new Vector3(22.38f, 5f, 12.5f), new Vector3(4.67f, 5f, 11f), new Vector3(22.49f, 1.2f, 12.5f), new Vector3(-4.81f, 1.2f, 11f), new Vector3(0f, 1.2f, 4.5f),
    };

    [MenuItem("Tools/Last Corridor/Paint the joker's cards on the doors")]
    public static string Run()
    {
        if (Application.isPlaying) return "stop Play first";
        string log = "";
        foreach (string f in Directory.GetFiles("Assets/Resources/Cards", "*.png")) Picture(f.Replace('\\', '/'), false);
        Picture(Marks, true);
        Material card = Load("Assets/Resources/Cards/Card_World.mat", Shader.Find("Universal Render Pipeline/Lit")); card.SetFloat("_AlphaClip", 1f); card.EnableKeyword("_ALPHATEST_ON"); card.SetFloat("_Cutoff", 0.5f); card.SetFloat("_Smoothness", 0.25f); card.SetFloat("_Cull", 0f); card.renderQueue = 2450; EditorUtility.SetDirty(card);

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) if (t != null && t.name == "Joker Card Mark") Object.DestroyImmediate(t.gameObject);
        Texture2D pic = AssetDatabase.LoadAssetAtPath<Texture2D>(Marks); Mesh flat = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Gore/Flat.asset"); Shader blood = Shader.Find("TLC/Blood"); int done = 0;
        for (int i = 0; i < JokerCards.Count; i++)
        {
            DoorController best = null; float near = 6f;
            foreach (DoorController d in Object.FindObjectsByType<DoorController>(FindObjectsInactive.Include))
            {
                SerializedObject so = new SerializedObject(d); string key = so.FindProperty("requiredKey").stringValue ?? "";
                if (i == 14 ? !key.StartsWith("MAIN GATE") : JokerCards.Of(key) != i) continue;
                Renderer r = d.GetComponent<Renderer>(); if (r == null) continue;
                float dist = Vector3.Distance(r.bounds.center, From[i]); if (dist < near) { near = dist; best = d; }
            }
            if (best == null) { log += "no door for " + JokerCards.Keys[i] + "! "; continue; }
            Bounds b = best.GetComponent<Renderer>().bounds; Vector3 n = b.size.x < b.size.z ? Vector3.right * Mathf.Sign(From[i].x - b.center.x) : Vector3.forward * Mathf.Sign(From[i].z - b.center.z);
            Vector3 at = new Vector3(b.center.x, b.min.y + 1.52f, b.center.z), hit = at + n * (Mathf.Abs(Vector3.Dot(b.extents, n)) + 0.004f); float far = 9f;
            // on the wood itself (the handle sticks out farther than the leaf)
            foreach (RaycastHit h in Physics.RaycastAll(at + n * 0.6f, -n, 0.8f, ~0, QueryTriggerInteraction.Ignore)) if (h.transform.IsChildOf(best.transform) && h.distance < far) { far = h.distance; hit = h.point + n * 0.006f; }
            Material m = Load("Assets/Models/Gore/TLC_Mark_" + (i + 1).ToString("00") + ".mat", blood);
            m.SetFloat("_Kind", 3f); m.SetTexture("_BaseMap", pic); m.SetTextureScale("_BaseMap", new Vector2(0.25f, 0.25f)); m.SetTextureOffset("_BaseMap", new Vector2((i % 4) * 0.25f, 0.75f - (i / 4) * 0.25f)); m.SetFloat("_Old", 0.3f); m.SetFloat("_Run", 0f); m.SetFloat("_Paint", 1f); m.SetFloat("_Seed", i * 1.7f + 1f); EditorUtility.SetDirty(m);
            GameObject g = new GameObject("Joker Card Mark"); g.AddComponent<MeshFilter>().sharedMesh = flat; MeshRenderer mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float s = i == 14 ? 0.72f : 0.60f;
            g.transform.SetPositionAndRotation(hit, Quaternion.AngleAxis(i % 2 == 0 ? -3f : 4f, n) * Quaternion.LookRotation(Vector3.up, n)); g.transform.localScale = new Vector3(s, 1f, s); g.transform.SetParent(best.transform, true); done++;
        }
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes();
        return done + " doors " + log;
    }

    static Material Load(string p, Shader s) { Material m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, p); } m.shader = s; return m; }
    static void Picture(string p, bool mark)
    {
        TextureImporter t = AssetImporter.GetAtPath(p) as TextureImporter; if (t == null) return;
        t.textureType = TextureImporterType.Default; t.npotScale = TextureImporterNPOTScale.None; t.alphaIsTransparency = true; t.wrapMode = TextureWrapMode.Clamp; t.maxTextureSize = 1024; t.mipmapEnabled = true; t.anisoLevel = 4; t.textureCompression = TextureImporterCompression.CompressedHQ; t.SaveAndReimport();
    }
}
