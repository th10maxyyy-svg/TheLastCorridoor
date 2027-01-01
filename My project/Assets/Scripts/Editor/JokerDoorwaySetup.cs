#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Finds every room door whose two sides are not joined on the NavMesh and puts a JokerDoorway (NavMeshLink) there.
/// Can be run again at any time. Menu: The Last Corridor > Setup Joker Doorways
/// </summary>
public static class JokerDoorwaySetup
{
    private const string Root = "Joker Doorways";

    [MenuItem("The Last Corridor/Setup Joker Doorways")]
    public static string Run()
    {
        if (Application.isPlaying) return "playing";
        GameObject old = GameObject.Find(Root);
        if (old != null) Object.DestroyImmediate(old);
        GameObject root = new GameObject(Root);
        string log = "";
        List<Vector3> done = new List<Vector3>();
        DoorController[] all = Object.FindObjectsByType<DoorController>(FindObjectsInactive.Include)
            .Where(d => !string.IsNullOrEmpty(d.RoomName) && !d.name.Contains("Window") && !d.name.StartsWith("MainDoor")).OrderBy(d => d.name).ToArray();
        foreach (DoorController d in all)
        {
            Collider col = d.GetComponentInChildren<Collider>();
            if (col == null) continue;
            Bounds b = col.bounds;
            if (done.Any(p => Vector3.Distance(p, b.center) < 1.4f)) continue;                       // the other leaf of the same doorway
            DoorController[] leaves = all.Where(o => { Collider c = o.GetComponentInChildren<Collider>(); return c != null && Vector3.Distance(c.bounds.center, b.center) < 1.4f; }).ToArray();
            Vector3 mid = Vector3.zero; foreach (DoorController l in leaves) mid += l.GetComponentInChildren<Collider>().bounds.center; mid /= leaves.Length;
            done.Add(b.center);
            Vector3 dir = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
            if (!Side(mid, dir, out Vector3 a) || !Side(mid, -dir, out Vector3 c2)) { log += "\n  no floor on both sides: " + d.RoomName + " " + mid.ToString("0.0"); continue; }
            NavMeshPath path = new NavMeshPath();
            if (NavMesh.CalculatePath(a, c2, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete && Length(path) < Vector3.Distance(a, c2) + 1.2f) continue;
            GameObject g = new GameObject("Doorway - " + d.RoomName);
            g.transform.SetParent(root.transform, false);
            g.transform.position = mid + Vector3.up * (a.y - mid.y);
            NavMeshLink link = g.AddComponent<NavMeshLink>();
            link.startPoint = g.transform.InverseTransformPoint(a);
            link.endPoint = g.transform.InverseTransformPoint(c2);
            link.width = 0.4f; link.bidirectional = true; link.autoUpdate = false; link.area = 0;
            JokerDoorway w = g.AddComponent<JokerDoorway>();
            w.doors = leaves;
            w.basementGate = d.RoomName == "Basement Hall";
            log += "\n  " + d.RoomName + " " + mid.ToString("0.0") + " length " + Vector3.Distance(a, c2).ToString("0.0");
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        return "doorways: " + root.transform.childCount + log;
    }

    private static bool Side(Vector3 mid, Vector3 dir, out Vector3 at)
    {
        foreach (float slack in new[] { 0.12f, 0.5f })
        for (float d = 0.6f; d < 2f; d += 0.15f)
        {
            Vector3 p = mid + dir * d - Vector3.up * 0.95f;
            if (NavMesh.SamplePosition(p, out NavMeshHit h, 0.5f, NavMesh.AllAreas) && Mathf.Abs(h.position.y - p.y) < 0.45f &&
                Vector3.Dot(h.position - mid, dir) > 0.35f && Vector3.ProjectOnPlane(h.position - p, Vector3.up).magnitude < slack) { at = h.position; return true; }
        }
        at = mid;
        return false;
    }

    private static float Length(NavMeshPath p) { float l = 0f; for (int i = 1; i < p.corners.Length; i++) l += Vector3.Distance(p.corners[i - 1], p.corners[i]); return l; }
}
#endif
