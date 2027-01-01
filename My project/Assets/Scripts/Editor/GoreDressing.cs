using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Puts the joker's "guests" into the asylum: the dead, bones, blood and candles (prefabs of GoreSetup, all without colliders, nothing blocks the way).
/// Everything hangs under one object "TLC Gore", building again replaces it. Nothing of the level itself is moved or changed.
/// </summary>
public static class GoreDressing
{
    private static Transform root, room;
    public static string Log = "";

    [MenuItem("Tools/Last Corridor/Dress the level with corpses and bones")]
    public static void Run()
    {
        if (Application.isPlaying) return;
        Log = "";
        GameObject old = GameObject.Find("TLC Gore"); if (old != null) Object.DestroyImmediate(old);
        root = new GameObject("TLC Gore").transform;
        Random.State keep = Random.state; Random.InitState(1966);

        Theatre(); Dining(); Kitchens(); Classroom(); Basement(); Toilets(); Offices(); HeadOffice(); Dormitory(); Halls();

        Random.state = keep;
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        EditorSceneManager.SaveScene(root.gameObject.scene);
        Debug.Log("GoreDressing: " + root.GetComponentsInChildren<LODGroup>().Length + " things. " + Log);
    }

    // ------------------------------------------------------------------ rooms
    /// <summary>The audience of the first film. It has been sitting here for a long time.</summary>
    static void Theatre()
    {
        Room("Theatre audience");
        Chair("Skeleton_Slump", 25.35f, 0f, -8.19f); Chair("Skeleton_Sit", 20.70f, 0f, -8.19f); Chair("Skeleton_Laugh", 26.76f, 0f, -10.91f);
        Chair("Skeleton_Slump", 19.28f, 0f, -9.46f); Chair("Skeleton_Sit", 17.09f, 0f, -10.91f);
        Floor("Bone_Hand", 25.0f, 0.5f, -7.4f, 40f); Floor("Bones_Old", 28.2f, 0.5f, -13.6f, 200f);
    }

    /// <summary>The joker gives a dinner. The user's guests have been sitting there already; now there is something to eat.</summary>
    static void Dining()
    {
        Room("Dining room - his dinner");
        const float top = 1.6f;
        GameObject dish = Floor("Corpse_Open", -21.75f, top, -6.05f, 90f);
        JokerDinner d = room.gameObject.AddComponent<JokerDinner>(); d.dish = dish != null ? dish.transform : null;
        foreach (KeyItem k in Object.FindObjectsByType<KeyItem>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (Vector3.Distance(k.transform.position, new Vector3(-21.78f, 0.9f, -9.27f)) < 0.6f) d.key = k;
        if (d.key == null) Log += "no key on the table! ";
        Floor("Blood_Pool", -21.6f, top, -6.05f, 20f, 0.95f); Floor("Blood_Drops", -22.6f, top, -7.4f, 70f, 0.8f); Floor("Blood_Drops", -20.9f, top, -4.9f, 200f, 0.8f); Floor("Blood_Smear", -21.7f, top, -4.6f, 3f, 0.75f);
        Floor("Candles", -20.15f, top, -7.3f, 0f); Floor("Candles", -23.5f, top, -6.5f, 130f); Floor("Candles", -21.3f, top, -8.25f, 240f);
        Floor("Bone_Hand", -21.6f, top, -4.2f, 30f, 0.9f);
        Floor("Bone_Skull", -22.85f, top, -8.15f, 60f); Floor("Bone_Femur", -20.6f, top, -7.6f, 25f); Floor("Bone_Hand", -20.35f, top, -6.45f, 100f); Floor("Bone_Ribs", -20.7f, top, -4.6f, 210f);
        Chair("Skeleton_Laugh", -25.27f, 0f, -6.52f); Chair("Skeleton_Sit", -22.21f, 0f, -12.87f); Chair("Skeleton_Slump", -17.11f, 0f, -2.83f);
        Chair("Skeleton_Sit", -26.50f, 0f, -1.75f); Chair("Skeleton_Slump", -16.38f, 0f, -7.11f); Chair("Skeleton_Laugh", -18.09f, 0f, -12.87f);
        DeadGuests();
        // he was brought in through the door
        Floor("Blood_Smear", -21.95f, 0.6f, 0.75f, 2f, 1.0f); Floor("Blood_Smear", -21.85f, 0.6f, -1.1f, -4f, 1.0f); Floor("Blood_Pool", -21.8f, 0.6f, -2.55f, 60f, 0.8f); Floor("Blood_Drops", -22.6f, 0.6f, -1.8f, 0f);
        Floor("Bones_Fresh", -19.75f, 0.6f, -3.3f, 80f); Floor("Bones_Old", -28.0f, 0.6f, -14.2f, 30f); Floor("Bones_Old", -15.9f, 0.6f, -14.4f, 140f);
    }

    static void Kitchens()
    {
        Room("Kitchens");
        Floor("Bones_Fresh", -21.1f, 1.4f, 17.3f, 85f, 0.8f); Floor("Blood_Pool", -21.1f, 1.4f, 17.3f, 40f, 0.55f); Floor("Bone_Skull", -20.45f, 1.4f, 17.45f, 200f);
        Seat("Corpse_Slumped", -26.5f, 0.6f, 21.0f, Vector3.forward); Floor("Blood_Smear", -26.4f, 0.6f, 19.3f, 8f, 0.9f);
        Floor("Bone_Femur", -24.4f, 0.6f, 17.6f, 40f); Floor("Bone_Ribs", -28.3f, 0.6f, 15.4f, 120f); Floor("Blood_Pool_Old", -27.6f, 0.6f, 16.3f, 0f);
        Floor("Bones_Old", -27.35f, 0.6f, 12.9f, 20f); Floor("Bone_Skull", -29.25f, 1.3f, 5.1f, 100f); Floor("Bone_Pelvis", -29.2f, 1.3f, 3.6f, 10f); Floor("Blood_Smear", -27.7f, 0.6f, 8.6f, 0f);
        Seat("Skeleton_Slump_Floor", -27.0f, 0.6f, 6.6f, Vector3.right);
        Floor("Blood_Drops", 13.6f, 4.4f, 5.4f, 30f); Floor("Bone_Hand", 12.4f, 5.2f, 5.5f, 200f);
    }

    static void Classroom()
    {
        Room("Class room - his pupils");
        Chair("Skeleton_Sit", 25.50f, 3.8f, 15.19f); Chair("Skeleton_Laugh", 27.36f, 3.8f, 16.93f); Chair("Skeleton_Slump", 23.95f, 3.8f, 17.02f); Chair("Skeleton_Sit", 27.52f, 3.8f, 19.28f);
        Floor("Bone_Skull", 29.25f, 5.0f, 19.5f, 90f); Floor("Bones_Old", 21.6f, 4.4f, 20.9f, 0f);
    }

    static void Basement()
    {
        Room("Basement");
        Seat("Corpse_Slumped", 18.6f, -3.3f, -4.0f, Vector3.back); Floor("Bones_Old", 22.6f, -3.3f, -4.3f, 70f); Floor("Bones_Fresh", 17.2f, -3.3f, 5.6f, 120f); Floor("Blood_Smear", 18.4f, -3.3f, -2.2f, 5f);
        Seat("Skeleton_Slump_Floor", 20.5f, -3.3f, 5.0f, Vector3.right);
        On("Skeleton_Lie", new Vector3(28.45f, -3.62f, 7.09f), Quaternion.Euler(0f, 90f, 0f), 0.86f);
        Floor("Blood_Pool_Old", 27.2f, -3.3f, 6.2f, 0f); Floor("Bone_Femur", 26.2f, -3.3f, 6.6f, 300f);
        Seat("Skeleton_Slump_Floor", 26.2f, -3.3f, 1.4f, Vector3.forward); Floor("Blood_Drops", 26.6f, -3.3f, 0.4f, 0f);
        Seat("Corpse_Slumped", 8.0f, -4.4f, 12.6f, Vector3.left); Floor("Bones_Old", 7.4f, -4.4f, 14.2f, 30f); Floor("Blood_Pool_Old", 9.3f, -4.4f, 16.6f, 90f);
        Floor("Blood_Smear", 26.0f, -3.3f, 12.6f, 60f); Floor("Bone_Hand", 25.4f, -3.3f, 14.9f, 20f);
    }

    static void Toilets()
    {
        Room("Toilets");
        // the first room of the game: the last stall is taken
        Seat("Corpse_Slumped", 28.1f, 4.4f, 5.25f, Vector3.back); Floor("Blood_Smear", 26.6f, 4.4f, 5.3f, 88f, 0.8f); Floor("Blood_Drops", 25.8f, 4.4f, 4.6f, 0f);
        Seat("Skeleton_Slump_Floor", 30.8f, 0.6f, 4.35f, Vector3.back); Floor("Blood_Pool_Old", 29.2f, 0.6f, 5.2f, 0f);
        Floor("Blood_Smear", 27.8f, 0.6f, 11.0f, 92f); Floor("Corpse_FaceDown", 30.9f, 0.6f, 10.9f, 90f, 0.98f); Floor("Blood_Pool", 30.2f, 0.6f, 10.9f, 0f);
    }

    static void Offices()
    {
        Room("Offices");
        Chair("Skeleton_Sit", -8.33f, 0f, 3.14f); Floor("Bones_Old", -15.2f, 0.6f, 2.8f, 90f);
        Floor("Bone_Skull", 9.35f, 5.0f, 8.55f, 200f);
    }

    /// <summary>The Director. He was dragged in, wrote on the wall what he knew, and died on his sofa (the watch: ClockSetup).</summary>
    static void HeadOffice()
    {
        Room("Head office - the Director");
        On("Skeleton_Slump", new Vector3(5.62f, 3.92f, 7.86f), Quaternion.LookRotation(new Vector3(0.90f, 0f, -0.43f)));
        Floor("Blood_Pool_Old", 6.35f, 4.1f, 7.35f, 30f, 0.8f);
        // from the door to the wall, from the wall to the sofa
        Floor("Blood_Smear", 5.35f, 4.1f, 5.9f, 158f, 1.15f); Floor("Blood_Smear", 6.25f, 4.1f, 4.35f, 142f, 1.1f); Floor("Blood_Drops", 6.1f, 4.1f, 5.6f, 40f, 0.9f); Floor("Blood_Drops", 7.2f, 4.1f, 7.6f, 110f, 0.9f);
        Floor("Blood_Pool", 7.35f, 4.1f, 3.05f, 200f, 0.6f);
        Wall("Blood_Writing", 6.75f, 5.62f, 7.5f, Vector3.forward, -2f, 1f);
        Wall("Blood_Hand_1", 7.86f, 5.42f, 7.5f, Vector3.forward, -14f, 1f); Wall("Blood_Hand_2", 5.62f, 5.35f, 7.5f, Vector3.forward, 16f, 1f);
        Wall("Blood_Hand_3", 4.95f, 5.15f, 3.2f, Vector3.left, 8f, 1f);
        Wall("Blood_Wall", 7.3f, 5.45f, 3.4f, Vector3.back, 0f, 1f); Wall("Blood_Hand_2", 7.95f, 5.0f, 3.4f, Vector3.back, 20f, 1f);
    }

    /// <summary>The user's five guests looked as if they had just come from the hairdresser: now they have been sitting here for a week (own materials, the originals stay as they are).</summary>
    static void DeadGuests()
    {
        Shader flesh = Shader.Find("TLC/Flesh"); System.Collections.Generic.Dictionary<Material, Material> dead = new System.Collections.Generic.Dictionary<Material, Material>();
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            if (!r.name.StartsWith("final g1.002")) continue;
            Material[] m = r.sharedMaterials;
            for (int i = 0; i < m.Length; i++)
            {
                if (m[i] == null || m[i].shader == flesh) continue;
                if (!dead.TryGetValue(m[i], out Material d))
                {
                    string n = m[i].name.ToLower(); bool skin = n.StartsWith("face") || n.StartsWith("body") || n.StartsWith("arm") || n.StartsWith("leg"), eye = n.StartsWith("eye.");
                    string p = "Assets/Models/Gore/Guest_" + m[i].name.Replace('/', '_') + ".mat"; d = AssetDatabase.LoadAssetAtPath<Material>(p);
                    if (d == null) { d = new Material(flesh); AssetDatabase.CreateAsset(d, p); }
                    d.shader = flesh; d.SetTexture("_BaseMap", m[i].GetTexture("_BaseMap")); Color c = m[i].GetColor("_BaseColor");
                    d.SetColor("_BaseColor", skin ? new Color(0.42f, 0.44f, 0.40f) : eye ? new Color(0.72f, 0.72f, 0.66f) : new Color(c.r * 0.55f, c.g * 0.5f, c.b * 0.45f));
                    d.SetFloat("_Pale", skin ? 0.9f : 0f); d.SetFloat("_Soak", skin ? 0.22f : eye ? 0f : 0.30f); d.SetFloat("_SoakScale", 420f); d.SetFloat("_Dirt", skin ? 0.35f : 0.3f); d.SetFloat("_Smoothness", eye ? 0.8f : skin ? 0.3f : 0.04f);
                    EditorUtility.SetDirty(d); dead[m[i]] = d;
                }
                m[i] = d;
            }
            r.sharedMaterials = m; EditorUtility.SetDirty(r);
        }
    }

    /// <summary>A stain on the wall that lies in this direction.</summary>
    static GameObject Wall(string name, float x, float y, float z, Vector3 wall, float roll, float size)
    {
        float best = 6f; Vector3 n = -wall, from = new Vector3(x, y, z);
        foreach (RaycastHit h in Physics.RaycastAll(from, wall, 6f, ~0, QueryTriggerInteraction.Ignore)) if (h.distance < best && Mathf.Abs(h.normal.y) < 0.1f) { best = h.distance; n = h.normal; }
        if (best >= 6f) { Log += "no wall for " + name + " " + x + "," + z + "! "; return null; }
        return On(name, from + wall * best + n * (0.005f + 0.001f * (room.childCount % 4)), Quaternion.AngleAxis(roll, n) * Quaternion.LookRotation(Vector3.up, n), size);
    }

    static void Dormitory()
    {
        Room("Dormitory");
        On("Skeleton_Lie", new Vector3(-25.55f, 4.33f, -12.21f), Quaternion.Euler(0f, 90f, 0f)); On("Skeleton_Lie", new Vector3(-15.62f, 4.33f, -6.63f), Quaternion.Euler(0f, -90f, 0f));
        Seat("Corpse_Slumped", -27.0f, 4.4f, -14.9f, Vector3.left); Floor("Bones_Old", -14.9f, 4.4f, -12.9f, 60f); Floor("Blood_Smear", -26.0f, 4.4f, -14.4f, 80f);
        Floor("Corpse_FaceDown", -20.6f, 4.4f, -14.6f, 100f); Floor("Blood_Pool", -20.7f, 4.4f, -14.6f, 0f);
    }

    static void Halls()
    {
        Room("Corridors");
        Seat("Corpse_Slumped", 14.6f, 0.6f, 11.6f, Vector3.back); Floor("Bones_Old", -21.0f, 0.6f, 11.2f, 100f); Floor("Blood_Smear", 3.4f, 0.6f, 13.0f, 82f); Floor("Blood_Drops", 5.6f, 0.6f, 13.4f, 0f);
        Floor("Blood_Pool_Old", -9.4f, 0.6f, 12.1f, 30f); Seat("Skeleton_Slump_Floor", -13.0f, 4.4f, 11.6f, Vector3.back); Floor("Bones_Fresh", 13.0f, 4.4f, 12.8f, 10f); Floor("Blood_Smear", 11.2f, 4.4f, 12.6f, 86f);
    }

    // ------------------------------------------------------------------ helpers
    static void Room(string name) { room = new GameObject(name).transform; room.SetParent(root, false); }

    static GameObject On(string name, Vector3 at, Quaternion q, float size = 1f)
    {
        GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Gore/" + name + ".prefab");
        if (p == null) { Log += "no " + name + "! "; return null; }
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(p, room);
        g.transform.SetPositionAndRotation(at, q); if (size != 1f) g.transform.localScale = p.transform.localScale * size;
        bool low = name.StartsWith("Blood");
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) if (low || name.StartsWith("Bone")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    static bool Down(Vector3 from, out Vector3 at)
    {
        at = from; float best = float.MaxValue;
        foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 2.4f, ~0, QueryTriggerInteraction.Ignore))
            if (h.normal.y > 0.7f && h.distance < best) { best = h.distance; at = h.point; }
        return best < float.MaxValue;
    }

    /// <summary>Lies on whatever is under this point (floor or table).</summary>
    static GameObject Floor(string name, float x, float fromY, float z, float yaw, float size = 1f)
    {
        if (!Down(new Vector3(x, fromY, z), out Vector3 at)) { Log += "no floor for " + name + " " + x + "," + z + "! "; return null; }
        return On(name, at + Vector3.up * (name.StartsWith("Blood") ? 0.006f + 0.001f * room.childCount % 0.004f : 0f), Quaternion.Euler(0f, yaw, 0f), size);
    }

    /// <summary>Sits with the back against the wall in this direction.</summary>
    static GameObject Seat(string name, float x, float y, float z, Vector3 wall)
    {
        Vector3 from = new Vector3(x, y, z); float best = 6f; Vector3 n = -wall;
        foreach (RaycastHit h in Physics.RaycastAll(from, wall, 6f, ~0, QueryTriggerInteraction.Ignore)) if (h.distance < best && Mathf.Abs(h.normal.y) < 0.3f) { best = h.distance; n = h.normal; }
        if (best >= 6f) { Log += "no wall for " + name + " " + x + "," + z + "! "; return null; }
        Vector3 p = from + wall * best + n * 0.24f;
        if (!Down(p, out Vector3 at)) { Log += "no floor at the wall for " + name + " " + x + "," + z + "! "; return null; }
        On("Blood_Pool", at + n * 0.25f + Vector3.up * 0.006f, Quaternion.Euler(0f, x * 77f, 0f), 0.7f);
        return On(name, at, Quaternion.LookRotation(n));
    }

    /// <summary>Sits on the chair that stands here (the chairs of this level look backwards: forward is their back).</summary>
    static GameObject Chair(string name, float x, float y, float z)
    {
        Renderer c = null; float best = 0.6f;
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.name.Contains("Chair") || Mathf.Abs(r.bounds.center.y - y - 0.5f) > 0.5f) continue;
            float d = Vector2.Distance(new Vector2(r.bounds.center.x, r.bounds.center.z), new Vector2(x, z));
            if (d < best) { best = d; c = r; }
        }
        if (c == null) { Log += "no chair for " + name + " " + x + "," + z + "! "; return null; }
        Vector3 f = c.transform.forward; f.y = 0f; f.Normalize();
        return On(name, new Vector3(c.bounds.center.x, c.bounds.min.y, c.bounds.center.z) + f * 0.02f, Quaternion.LookRotation(-f));
    }
}
