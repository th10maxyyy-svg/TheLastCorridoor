using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Bodies, skeletons, the bed he wakes up beside, the men on the drums: they could be walked through (no collider).
/// Gives each of them a simple shape where the thing is thick (the torso of a sitting body, not its legs: one steps over legs)
/// and keeps the clown out of it too. Can be run again at any time.
/// </summary>
public static class SolidThingsSetup
{
    private const string Child = "Solid";

    [MenuItem("Tools/Last Corridor/Make bodies and the bed solid")]
    public static void Menu() { Debug.Log(Run()); }

    public static string Run()
    {
        List<string> done = new List<string>();
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t == null) continue;          // one of the shapes just removed
            if (t.GetComponentInParent<PlayerController>() != null || t.GetComponentInParent<EnemyAI>() != null) continue;
            bool sitting = t.name.StartsWith("Corpse_Slumped") || t.name.StartsWith("Skeleton_Slump_Floor");
            bool whole = t.name == "HorrorBed" || t.name.StartsWith("man on drum");
            if (!sitting && !whole) continue;
            foreach (Transform old in t.GetComponentsInChildren<Transform>(true).Where(x => x != t && x.name == Child).ToArray()) Object.DestroyImmediate(old.gameObject);
            if (t.GetComponentsInChildren<Collider>().Any(c => c.enabled && !c.isTrigger)) continue;      // has its own

            if (whole && t.name.StartsWith("man on drum"))
            {
                // one shape for every drum / man: they stand apart from each other
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) if (r.enabled && r.bounds.size.y > 0.1f && r.name != "defaultMaterial.001") Box(r.transform, t, r.bounds, 0.8f, done);
                continue;
            }
            List<Vector3> points = Points(t);
            if (points.Count == 0) continue;
            float floor = points.Min(p => p.y);
            if (sitting) points = points.Where(p => p.y > floor + 0.36f).ToList();        // without the legs on the floor
            if (points.Count == 0) continue;
            if (t.name == "HorrorBed") { Bed(t, done); continue; }
            Vector3 lo = new Vector3(Part(points, 0, 0.08f), floor, Part(points, 2, 0.08f)), hi = new Vector3(Part(points, 0, 0.92f), points.Max(p => p.y), Part(points, 2, 0.92f));
            Bounds b = new Bounds(); b.SetMinMax(lo, hi);
            Box(t, t, b, 1f, done);
        }
        if (done.Count > 0) { EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene()); EditorSceneManager.SaveOpenScenes(); }
        return done.Count + " made solid: " + string.Join(" | ", done);
    }

    private static float Part(List<Vector3> p, int axis, float part)
    {
        List<float> v = p.Select(x => x[axis]).OrderBy(x => x).ToList();
        return v[Mathf.Clamp(Mathf.RoundToInt(part * (v.Count - 1)), 0, v.Count - 1)];
    }

    private static List<Vector3> Points(Transform t)
    {
        List<Vector3> all = new List<Vector3>();
        foreach (SkinnedMeshRenderer s in t.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (s.sharedMesh == null || !s.enabled) continue;
            Mesh m = new Mesh(); s.BakeMesh(m, true);
            Vector3[] v = m.vertices;
            for (int i = 0; i < v.Length; i += 7) all.Add(s.transform.TransformPoint(v[i]));
            Object.DestroyImmediate(m);
        }
        foreach (MeshFilter f in t.GetComponentsInChildren<MeshFilter>())
        {
            if (f.sharedMesh == null) continue;
            Vector3[] v = f.sharedMesh.vertices;
            for (int i = 0; i < v.Length; i += 7) all.Add(f.transform.TransformPoint(v[i]));
        }
        return all;
    }

    private static void Bed(Transform bed, List<string> done)
    {
        MeshFilter frame = bed.GetComponentsInChildren<MeshFilter>().First(f => f.name.StartsWith("Frame"));
        GameObject g = new GameObject(Child); g.transform.SetParent(bed, false);
        g.transform.SetPositionAndRotation(frame.transform.position, frame.transform.rotation);
        Bounds l = frame.sharedMesh.bounds;
        Shape(g, l.center, l.size, done, bed.name);
    }

    private static void Box(Transform place, Transform parent, Bounds b, float part, List<string> done)
    {
        GameObject g = new GameObject(Child); g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(b.center, Quaternion.identity);
        Vector3 s = parent.lossyScale;
        g.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(s.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(s.y)), 1f / Mathf.Max(0.0001f, Mathf.Abs(s.z)));
        g.transform.rotation = Quaternion.identity;
        Shape(g, Vector3.zero, new Vector3(Mathf.Max(0.3f, b.size.x * part), b.size.y, Mathf.Max(0.3f, b.size.z * part)), done, place.name);
    }

    private static void Shape(GameObject g, Vector3 center, Vector3 size, List<string> done, string who)
    {
        BoxCollider c = g.AddComponent<BoxCollider>(); c.center = center; c.size = size;
        NavMeshObstacle o = g.AddComponent<NavMeshObstacle>(); o.shape = NavMeshObstacleShape.Box; o.center = center; o.size = size; o.carving = true; o.carveOnlyStationary = true;
        done.Add(who + " " + (g.transform.TransformPoint(center)).ToString("F1") + " " + size.ToString("F2"));
    }
}
