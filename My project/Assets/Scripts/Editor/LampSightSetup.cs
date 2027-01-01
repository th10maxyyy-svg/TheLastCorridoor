using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Writes the map for LampSight: from which square metre of the asylum can the light of which lamp be seen. Run it again after walls or lamps were moved.</summary>
public static class LampSightSetup
{
    private const float Step = 1f, Eye = 1.7f, Far = 47f;
    private const int Rays = 90;
    private const float Dark = 0.006f;          // less light than this cannot be seen

    [MenuItem("Tools/Last Corridor/Lamps: what can be seen from where")]
    public static void Menu() { Debug.Log(Run()); }

    public static string Run()
    {
        if (Application.isPlaying) return "Stop Play first.";
        Physics.SyncTransforms();
        // ---- lamps that stay where they are
        List<Light> lamps = new List<Light>();
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include).OrderBy(x => x.transform.position.x).ThenBy(x => x.transform.position.z))
        {
            if (l.type != LightType.Point && l.type != LightType.Spot) continue;
            if (l.GetComponentInParent<PlayerController>(true) || l.GetComponentInParent<EnemyAI>(true) || l.GetComponentInParent<Camera>(true) || l.GetComponentInParent<Animator>(true)
                || l.GetComponentInParent<Rigidbody>(true) || l.GetComponentInParent<HeadlampController>(true)) continue;
            lamps.Add(l);
        }
        // ---- walls and floors
        HashSet<Collider> walls = new HashSet<Collider>();
        Dictionary<string, int> names = new Dictionary<string, int>();
        foreach (Collider c in Object.FindObjectsByType<Collider>())
        {
            if (!IsWall(c)) continue;
            walls.Add(c);
            string nm = System.Text.RegularExpressions.Regex.Replace(c.name, @"[\s\(\)\d_]+$", "");
            names.TryGetValue(nm, out int k); names[nm] = k + 1;
        }
        // ---- places
        NavMeshTriangulation t = NavMesh.CalculateTriangulation();
        if (t.vertices.Length == 0) return "No NavMesh in the open scene.";
        List<Vector3> places = new List<Vector3>();
        HashSet<Vector3Int> done = new HashSet<Vector3Int>();
        for (int i = 0; i + 2 < t.indices.Length; i += 3)
        {
            Vector3 a = t.vertices[t.indices[i]], b = t.vertices[t.indices[i + 1]], c = t.vertices[t.indices[i + 2]];
            int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max((a - b).magnitude, (b - c).magnitude, (c - a).magnitude) / 0.5f));
            for (int u = 0; u <= n; u++)
                for (int v = 0; v <= n - u; v++)
                {
                    Vector3 p = a + (b - a) * (u / (float)n) + (c - a) * (v / (float)n);
                    Vector3Int key = new Vector3Int(Mathf.RoundToInt(p.x / Step), Mathf.RoundToInt(p.y / 1.5f), Mathf.RoundToInt(p.z / Step));
                    if (done.Add(key)) places.Add(p + Vector3.up * Eye);
                }
        }
        // ---- points in the light of each lamp
        // the light goes through walls (the lamps have no shadows): follow each ray through everything and keep every surface that gets light
        System.Random rnd = new System.Random(5);
        Vector4[][] lit = new Vector4[lamps.Count][];        // w = how bright
        for (int i = 0; i < lamps.Count; i++)
        {
            List<Vector4> pts = new List<Vector4>();
            Vector3 o = lamps[i].transform.position; float r = lamps[i].range, power = Mathf.Max(1f, lamps[i].intensity * lamps[i].color.linear.maxColorComponent);
            for (int k = 0; k < Rays; k++)
            {
                Vector3 d;
                do d = new Vector3((float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f);
                while (d.sqrMagnitude > 1f || d.sqrMagnitude < 0.01f || lamps[i].type == LightType.Spot && Vector3.Angle(d, lamps[i].transform.forward) > lamps[i].spotAngle * 0.5f + 3f);
                d.Normalize();
                float at = 0f;
                for (int h = 0; h < 14 && at < r; h++)
                {
                    if (!Physics.Raycast(o + d * at, d, out RaycastHit hit, r - at, ~0, QueryTriggerInteraction.Ignore)) break;
                    at += hit.distance;
                    float w = 1f - Mathf.Pow(at / r, 4f), light = power * w * w / Mathf.Max(0.01f, at * at) * Mathf.Clamp01(Vector3.Dot(hit.normal, -d));
                    if (light > Dark) { Vector3 q = hit.point - d * 0.04f; pts.Add(new Vector4(q.x, q.y, q.z, light)); }
                    at += 0.05f;
                }
            }
            lit[i] = pts.OrderByDescending(x => x.w).ToArray();
        }
        // ---- look
        int row = (lamps.Count + 7) / 8; byte[] seen = new byte[row * places.Count]; long total = 0;
        try
        {
            for (int p = 0; p < places.Count; p++)
            {
                if (p % 40 == 0) EditorUtility.DisplayProgressBar("Lamps", "What can be seen from where", p / (float)places.Count);
                for (int i = 0; i < lamps.Count; i++)
                {
                    float far = Far + lamps[i].range;
                    if ((lamps[i].transform.position - places[p]).sqrMagnitude > far * far) continue;
                    bool yes = (lamps[i].transform.position - places[p]).sqrMagnitude < 9f;
                    for (int q = 0; q < lit[i].Length && !yes; q++)
                    {
                        float fog = (places[p] - (Vector3)lit[i][q]).magnitude * 0.05f;
                        if (lit[i][q].w * Mathf.Exp(-fog * fog) > Dark) yes = Free(places[p], lit[i][q], walls);
                    }
                    if (!yes) continue;
                    seen[p * row + (i >> 3)] |= (byte)(1 << (i & 7)); total++;
                }
            }
        }
        finally { EditorUtility.ClearProgressBar(); }

        GameObject go = GameObject.Find("Lamp Sight") ?? new GameObject("Lamp Sight");
        LampSight s = go.GetComponent<LampSight>(); if (s == null) s = go.AddComponent<LampSight>();
        s.lamps = lamps.ToArray(); s.places = places.ToArray(); s.seen = seen; s.enabled = true; s.reach = 1.7f;
        EditorUtility.SetDirty(s); EditorSceneManager.MarkSceneDirty(go.scene); EditorSceneManager.SaveScene(go.scene);
        return "lamps " + lamps.Count + ", places " + places.Count + ", lamps seen from a place on average " + (total / (float)places.Count).ToString("F1")
            + ", walls " + walls.Count + ": " + string.Join(", ", names.OrderByDescending(k => k.Value).Select(k => k.Key + " " + k.Value));
    }

    private static bool Free(Vector3 from, Vector3 to, HashSet<Collider> walls)
    {
        for (int i = 0; i < 12; i++)
        {
            Vector3 d = to - from; float l = d.magnitude;
            if (l < 0.02f) return true;
            if (!Physics.Raycast(from, d / l, out RaycastHit h, l, ~0, QueryTriggerInteraction.Ignore)) return true;
            if (walls.Contains(h.collider)) return false;
            from = h.point + d / l * 0.03f;
        }
        return true;        // too much furniture: say "seen", that is never wrong
    }

    /// <summary>Only things that can never move and that nobody can look through.</summary>
    private static bool IsWall(Collider c)
    {
        if (!c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy || c is CharacterController || c.attachedRigidbody != null) return false;
        Vector3 s = c.bounds.size; float a = Mathf.Max(s.x, s.y, s.z), m = Mathf.Min(s.x, s.y, s.z), b = s.x + s.y + s.z - a - m;
        if (a < 1.9f || b < 1.9f) return false;
        for (Transform t = c.transform; t != null; t = t.parent)
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("door") && !n.Contains("wall") || n.Contains("gate") || n.Contains("fence") || n.Contains("bars") || n.Contains("window") || n.Contains("glass") || n.Contains("curtain") || n.Contains("grid") || n.Contains("cage")) return false;
        }
        string own = c.name.ToLowerInvariant();
        foreach (string f in new[] { "table", "cupboard", "angel", "statue", "sofa", "body", "tank", "shelf", "chandelier", "kettle", "board", "wheel", "cloth", "carpet", "box" }) if (own.Contains(f)) return false;
        if (c.GetComponentInParent<Animator>() != null) return false;
        Renderer r = c.GetComponent<Renderer>();
        if (r == null || !r.enabled) return false;          // an invisible collider hides nothing
        foreach (Material mt in r.sharedMaterials) if (mt == null || mt.renderQueue >= 2450) return false;
        return true;
    }
}
