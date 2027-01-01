using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Tools / Last Corridor / Furniture doors: every locker, cupboard, fridge and medicine shelf opens OUTWARD (many swung through their own
///   back wall), and a leaf that the scene shows half open is known as open.
/// Tools / Last Corridor / Hiding places: lays out the lockers, beds and tables one can hide in. Can be started again at any time.
/// </summary>
public static class HidingPlacesSetup
{
    private const float Pivot = 0.98f;      // the player's transform over the floor

    private static readonly string[] Kinds = { "Case_Door", "Cupboard_Door", "Fridge_Door", "MedRackDoor", "MirrorShelf_Door" };
    private static readonly string[] Bodies = { "Case_Main", "Cupboard", "Fridge_Case", "MedRack", "MirrorShelf" };

    [MenuItem("Tools/Last Corridor/Furniture doors")]
    public static void DoorsMenu() { Debug.Log(Doors()); }

    public static string Doors()
    {
        int turned = 0, half = 0, broken = 0, ok = 0; string odd = "";
        foreach (DoorController d in Object.FindObjectsByType<DoorController>(FindObjectsInactive.Include))
        {
            MeshFilter mf = d.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            int k = System.Array.FindIndex(Kinds, x => mf.sharedMesh.name.StartsWith(x));
            if (k < 0) continue;
            Transform body = Body(d.transform, Bodies[k]);
            if (body == null) { odd += " " + d.transform.parent.name + "/" + d.name; continue; }
            Quaternion rel = Quaternion.Inverse(body.rotation) * d.transform.rotation;
            // shut = upright, as the frame stands (some leaves are built upside down)
            Quaternion up = Vector3.Dot(rel * Vector3.up, Vector3.up) > 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 180f);
            if (Vector3.Angle(rel * Vector3.up, up * Vector3.up) > 6f)
            {   // it hangs on one hinge or lies on the floor: nobody opens that
                Object.DestroyImmediate(d); broken++; continue;
            }
            float stands = Signed(Quaternion.Inverse(up) * rel);
            // which way is out? the front of all these bodies is -z
            Vector3 c = mf.sharedMesh.bounds.center, at = body.InverseTransformPoint(d.transform.position);
            float zPlus = (at + up * (Quaternion.AngleAxis(45f, Vector3.up) * c)).z, zMinus = (at + up * (Quaternion.AngleAxis(-45f, Vector3.up) * c)).z;
            float sign = zPlus < zMinus ? 1f : -1f;
            SerializedObject so = new SerializedObject(d);
            SerializedProperty angle = so.FindProperty("openAngle"), open = so.FindProperty("standsOpen");
            float want = sign * (k == 0 ? 104f : 96f);
            if (Mathf.Abs(angle.floatValue - want) > 0.5f) { angle.floatValue = want; turned++; } else ok++;
            float s = Mathf.Abs(stands) > 2.5f ? stands : 0f;
            if (Mathf.Abs(open.floatValue - s) > 0.5f) { open.floatValue = s; if (s != 0f) half++; }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        return "doors: turned " + turned + ", half open " + half + ", broken ones left alone " + broken + ", were right " + ok + (odd == "" ? "" : ", without body:" + odd);
    }

    private static float Signed(Quaternion q) { float a = q.eulerAngles.y; return a > 180f ? a - 360f : a; }

    private static Transform Body(Transform leaf, string prefix)
    {
        Transform best = null; float d = 1.6f;
        Vector3 c = leaf.GetComponent<Renderer>().bounds.center;
        foreach (MeshFilter f in (leaf.parent != null && leaf.parent.parent != null ? leaf.parent.parent : leaf.parent).GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.sharedMesh == null || f.GetComponent<DoorController>() != null || !f.name.StartsWith(prefix) || f.name.Contains("Door")) continue;
            float e = Vector3.Distance(f.GetComponent<Renderer>().bounds.center, c);
            if (e < d) { d = e; best = f.transform; }
        }
        return best;
    }

    // ------------------------------------------------------------------------------------------ hiding places
    [MenuItem("Tools/Last Corridor/Hiding places")]
    public static void PlacesMenu() { Debug.Log(Places()); }

    public static string Places()
    {
        GameObject old = GameObject.Find("TLC Hiding Places");
        if (old != null) Object.DestroyImmediate(old);
        GameObject root = new GameObject("TLC Hiding Places");
        Physics.SyncTransforms();
        string log = "";
        log += Locker(root, "Locker Stock A", new Vector3(21.14f, 1.1f, 16.56f), new Vector3(21.14f, 1.1f, 17.10f));
        log += Locker(root, "Locker Stock B", new Vector3(21.14f, 1.1f, 15.95f), new Vector3(21.14f, 1.1f, 15.41f));
        log += Locker(root, "Locker Classroom A", new Vector3(21.16f, 4.9f, 20.13f), new Vector3(21.16f, 4.9f, 20.67f));
        log += Locker(root, "Locker Classroom B", new Vector3(21.16f, 4.9f, 19.00f), new Vector3(21.16f, 4.9f, 19.54f));
        log += Locker(root, "Locker Upper Hall A", new Vector3(22.03f, 4.9f, 2.57f), new Vector3(22.29f, 4.9f, 2.81f));
        log += Locker(root, "Locker Upper Hall B", new Vector3(20.34f, 4.9f, 2.57f), new Vector3(19.75f, 4.9f, 2.73f));
        log += Locker(root, "Locker Machine Room A", new Vector3(12.64f, -3.8f, 18.49f), new Vector3(12.49f, -3.8f, 17.90f));
        log += Locker(root, "Locker Machine Room B", new Vector3(12.64f, -3.8f, 15.72f), new Vector3(12.64f, -3.8f, 16.26f));
        foreach (string bed in new[] { "Bed (1)", "Bed", "Bed (8)", "Bed (5)" }) log += Low(root, "2ndFloor/Bedroom/" + bed, "under the bed", 0.20f);
        log += Low(root, "1stFloor/OfficeA/TableOffice (4)", "under the table", 0.42f);
        log += Low(root, "2ndFloor/ExamRoom/TableOffice", "under the table", 0.42f);
        log += Low(root, "2ndFloor/Classroom/TableOffice (2)", "under the table", 0.42f);
        log += Low(root, "Basement/HallUnderground/TableOffice", "under the table", 0.42f);
        EditorSceneManager.MarkSceneDirty(root.scene);
        return log;
    }

    private static DoorController LeafAt(Vector3 at)
    {
        DoorController best = null; float d = 0.35f;
        foreach (DoorController c in Object.FindObjectsByType<DoorController>())
        {
            if (!c.name.StartsWith("Case_Door")) continue;
            float e = Vector3.Distance(c.GetComponent<Renderer>().bounds.center, at);
            if (e < d) { d = e; best = c; }
        }
        return best;
    }

    private static string Locker(GameObject root, string name, Vector3 at, Vector3 next)
    {
        DoorController door = LeafAt(at), other = LeafAt(next);
        if (door == null) return "\n" + name + ": NO DOOR";
        Transform body = Body(door.transform, "Case_Main");
        Bounds b = door.GetComponent<Renderer>().bounds;
        Vector3 outward = -body.forward, c = b.center;
        float floor = body.position.y;
        Vector3 side = Vector3.Project(c - body.position, body.right);
        Vector3 line = new Vector3(body.position.x, 0f, body.position.z) + new Vector3(side.x, 0f, side.z);
        Vector3 front = line + outward * 1.02f; front.y = floor;
        if (!NavMesh.SamplePosition(front, out NavMeshHit n, 0.6f, NavMesh.AllAreas)) return "\n" + name + ": nobody can stand in front of it";
        Vector3 exit = new Vector3(front.x, Ground(front, floor) + Pivot, front.z);
        HidingSpot s = Make(root, name, line + outward * 0.045f + Vector3.up * (floor + Pivot), exit, "in the locker", HidingSpot.Kind.Locker, 1.53f);
        s.lookYaw = 38f; s.lookUp = 16f; s.lookDown = 30f;
        s.door = door; s.neighbour = other;
        if (name.Contains("Machine")) s.strength = 7f;
        BoxCollider box = s.GetComponent<BoxCollider>();
        s.transform.SetPositionAndRotation(line + outward * 0.32f + Vector3.up * (floor + 1.1f), Quaternion.LookRotation(outward));
        box.size = new Vector3(0.50f, 1.95f, 0.16f);
        Fix(s, line + outward * 0.045f + Vector3.up * (floor + Pivot), exit);
        return "\n" + name + ": " + s.transform.position + " nav " + Vector3.Distance(n.position, new Vector3(front.x, n.position.y, front.z)).ToString("F2") + (other == null ? " no neighbour" : "") + Things(s.transform.position);
    }

    private static string Low(GameObject root, string path, string place, float eye)
    {
        Transform t = GameObject.Find("Asylum Variant").transform.Find(path);
        if (t == null) return "\n" + path + ": NOT FOUND";
        Bounds b = t.GetComponent<Renderer>().bounds;
        // the long side with the free floor in front of it
        Bounds lb = t.GetComponent<MeshFilter>().sharedMesh.bounds;
        Vector3 size = Vector3.Scale(lb.size, t.lossyScale);
        bool longX = Mathf.Abs(size.x) > Mathf.Abs(size.z);
        Vector3 across = longX ? t.forward : t.right; float half = Mathf.Abs(longX ? size.z : size.x) * 0.5f;
        across.y = 0f; across.Normalize();
        float floor = Ground(b.center, b.min.y);
        Vector3 outward = Vector3.zero; float best = 0f;
        foreach (float sign in new[] { 1f, -1f })
        {
            Vector3 p = b.center + across * sign * (half + 0.45f); p.y = floor + 0.1f;
            if (!NavMesh.SamplePosition(p, out NavMeshHit n, 0.35f, NavMesh.AllAreas)) continue;
            Vector3 eyeAt = new Vector3(b.center.x, floor + 0.3f, b.center.z) + across * sign * (half + 0.05f);
            float free = Physics.Raycast(eyeAt, across * sign, out RaycastHit h, 9f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 9f;
            if (free > best) { best = free; outward = across * sign; }
        }
        if (best < 1.2f) return "\n" + path + ": no free side (" + best.ToString("F1") + ")";
        Vector3 c = new Vector3(b.center.x, 0f, b.center.z);
        Vector3 hide = c + outward * (half - (eye < 0.3f ? 0.44f : 0.32f)) + Vector3.up * (floor + Pivot), exit = c + outward * (half + 0.50f) + Vector3.up * (floor + Pivot);
        bool roof = Physics.Raycast(new Vector3(hide.x, floor + 0.04f, hide.z), Vector3.up, out RaycastHit up, 2f, ~0, QueryTriggerInteraction.Ignore);
        HidingSpot s = Make(root, place + " " + t.parent.name + " " + t.name, hide, exit, place, HidingSpot.Kind.Low, eye);
        s.lookYaw = 72f; s.lookUp = 14f; s.lookDown = 8f;
        s.transform.SetPositionAndRotation(new Vector3(b.center.x, floor + (b.max.y - floor) * 0.5f, b.center.z), Quaternion.LookRotation(outward));
        BoxCollider box = s.GetComponent<BoxCollider>();
        float height = eye < 0.3f ? Mathf.Min(b.max.y - floor, 0.62f) : (b.max.y - floor) - 0.03f;
        box.center = new Vector3(0f, height * 0.5f - (b.max.y - floor) * 0.5f, 0f);
        box.size = new Vector3(Mathf.Abs(longX ? size.x : size.z) - 0.04f, height, half * 2f + 0.03f);
        Fix(s, hide, exit);
        return "\n" + path + ": free " + best.ToString("F1") + " roof " + (roof ? (up.distance + 0.04f).ToString("F2") : "none") + " at " + s.transform.position + Things(s.transform.position);
    }

    private static float Ground(Vector3 at, float guess)
    {
        return Physics.Raycast(new Vector3(at.x, guess + 0.12f, at.z), Vector3.down, out RaycastHit h, 0.6f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : guess;
    }

    /// <summary>What else can be used close by (it must not be covered).</summary>
    private static string Things(Vector3 at)
    {
        string s = "";
        foreach (MonoBehaviour m in Object.FindObjectsByType<MonoBehaviour>())
            if (m is IInteractable && !(m is DoorController) && !(m is HidingSpot) && Vector3.Distance(m.transform.position, at) < 1.5f) s += " [" + m.name + ":" + m.GetType().Name + " " + Vector3.Distance(m.transform.position, at).ToString("F1") + "]";
        return s;
    }

    private static HidingSpot Make(GameObject root, string name, Vector3 hide, Vector3 exit, string place, HidingSpot.Kind kind, float eye)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(root.transform, false);
        BoxCollider b = g.AddComponent<BoxCollider>();
        b.isTrigger = true;
        HidingSpot s = g.AddComponent<HidingSpot>();
        s.kind = kind; s.place = place; s.eyeHeight = eye;
        Transform h = new GameObject("Hide").transform, e = new GameObject("Exit").transform;
        h.SetParent(g.transform, false); e.SetParent(g.transform, false);
        SerializedObject so = new SerializedObject(s);
        so.FindProperty("hidePosition").objectReferenceValue = h;
        so.FindProperty("exitPosition").objectReferenceValue = e;
        so.ApplyModifiedPropertiesWithoutUndo();
        return s;
    }

    private static void Fix(HidingSpot s, Vector3 hide, Vector3 exit) { s.HidePoint.position = hide; s.ExitPoint.position = exit; }
}
