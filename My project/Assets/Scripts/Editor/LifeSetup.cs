using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Prepares the scene for AsylumLife / AsylumProps. Menu: Tools / Last Corridor / Life: prepare the things that move
///   - lamps, wheelchairs and curtains are taken out of static batching (otherwise they cannot move)
///   - the curtains get the cloth material (same textures, TLC/Cloth)
///   - cans on the floor become loose, some more are laid along the corridors
///   - three tubes in the corridors have come off at one end and swing (HangingLamp)
///   - up to three chairs of every room may stand differently when he comes back; loose sheets of paper get their material
/// Can be started again at any time: it changes only what is not done yet.
/// </summary>
public static class LifeSetup
{
    private const string Folder = "Assets/Resources/Life/";

    [MenuItem("Tools/Last Corridor/Life: prepare the things that move")]
    public static void Run() { Debug.Log(Prepare()); }

    public static string Prepare()
    {
        GameObject house = GameObject.Find("Asylum Variant");
        if (house == null) return "Asylum Variant not found";
        Material curtain = Curtain(house, "TLC_Curtain", 0.016f, 0.12f), calm = Curtain(house, "TLC_Curtain_Calm", 0.006f, 0.022f);
        int tightOnes = 0;
        Physics.SyncTransforms();
        int free = 0, cloth = 0, loose = 0;
        GameObject canModel = null;
        foreach (MeshFilter f in house.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.sharedMesh == null) continue;
            string n = f.sharedMesh.name;
            bool isCurtain = n == "Suspension", can = n.StartsWith("CanOld");
            if (!(isCurtain || can || n == "Chandelier" || n == "SurgeryLamp" || n == "WheelChair")) continue;
            if (can && n == "CanOld" && canModel == null) canModel = f.gameObject;
            if (can && !OnFloor(f.GetComponent<Renderer>())) continue;
            StaticEditorFlags s = GameObjectUtility.GetStaticEditorFlags(f.gameObject);
            if ((s & StaticEditorFlags.BatchingStatic) != 0) { GameObjectUtility.SetStaticEditorFlags(f.gameObject, s & ~StaticEditorFlags.BatchingStatic); free++; }
            if (isCurtain && curtain != null)
            {
                // a bench or a bed in front of it: there the wind may only play with the hem
                Renderer r = f.GetComponent<Renderer>();
                Bounds b = r.bounds;
                Vector3 into = -f.transform.forward;
                bool tight = Physics.CheckBox(new Vector3(b.center.x, b.min.y + 0.35f, b.center.z) + into * 0.22f, new Vector3(0.20f, 0.30f, 0.16f), f.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                Material m = tight ? calm : curtain;
                if (r.sharedMaterial != m) { r.sharedMaterial = m; cloth++; }
                if (tight) tightOnes++;
            }
            if (can && f.GetComponent<KickProp>() == null) { Loose(f.gameObject); loose++; }
        }
        int laid = Lay(house.transform, canModel);
        int chairs = Chairs(house);
        int hanging = Hang(house);
        Paper();
        EditorSceneManager.MarkSceneDirty(house.scene);
        return "chairs " + chairs + ", hanging lamps " + hanging + ", free " + free + ", cloth " + cloth + " (" + tightOnes + " with furniture before them)" + ", loose cans " + loose + ", laid " + laid;
    }

    private static int Hang(GameObject house)
    {
        int n = 0;
        foreach (string path in new[] { "1stFloor/HallDownstair/NeonLamp (22)", "1stFloor/HallDownstair/NeonLamp (39)", "2ndFloor/HallUpstair/NeonLamp (29)" })
        {
            Transform t = house.transform.Find(path);
            MeshFilter f = t != null ? t.GetComponent<MeshFilter>() : null;
            if (f == null || f.sharedMesh == null) continue;
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, GameObjectUtility.GetStaticEditorFlags(t.gameObject) & ~(StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic));
            HangingLamp h = t.GetComponent<HangingLamp>();
            if (h == null) h = Undo.AddComponent<HangingLamp>(t.gameObject);
            Bounds b = f.sharedMesh.bounds;
            // the long side of the tube, and the side that points up, in its own space
            Vector3 up = t.InverseTransformDirection(Vector3.up);
            int across = 0; for (int i = 1; i < 3; i++) if (b.size[i] > b.size[across]) across = i;
            Vector3 along = Vector3.zero; along[across] = 1f;
            h.pin = b.center + along * (b.extents[across] * 0.86f) + Vector3.Scale(new Vector3(Mathf.Round(up.x), Mathf.Round(up.y), Mathf.Round(up.z)), b.extents);
            // turning about this axis lets the other end go down
            h.axis = Vector3.Cross(along, up).normalized;
            Vector3 loose = Quaternion.AngleAxis(30f, h.axis) * -along;
            if (Vector3.Dot(loose, up) > 0f) h.axis = -h.axis;
            EditorUtility.SetDirty(h);
            n++;
        }
        return n;
    }

    private static void Paper()
    {
        const string file = Folder + "TLC_Paper.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(file) != null) return;
        Material old = AssetDatabase.LoadAssetAtPath<Material>("Assets/Abandoned_Asylum/Materials/Paper.mat");
        if (old == null) return;
        Material m = new Material(old) { name = "TLC_Paper", doubleSidedGI = true };

        m.SetColor("_BaseColor", new Color(1f, 0.95f, 0.84f));
        AssetDatabase.CreateAsset(m, file);
    }

    private static int Chairs(GameObject house)
    {
        int n = 0;
        Dictionary<Transform, List<Vector3>> taken = new Dictionary<Transform, List<Vector3>>();
        foreach (MeshFilter f in house.GetComponentsInChildren<MeshFilter>())
        {
            if (f.sharedMesh == null || !f.name.StartsWith("Chair")) continue;
            Renderer r = f.GetComponent<Renderer>();
            if (r == null || !OnFloor(r) || Vector3.Angle(f.transform.up, Vector3.up) > 5f && Vector3.Angle(f.transform.forward, Vector3.up) > 5f) continue;     // (one that lies on its side stays)
            Transform room = f.transform.parent != null ? f.transform.parent : house.transform;
            if (!taken.TryGetValue(room, out List<Vector3> l)) taken[room] = l = new List<Vector3>();
            bool near = l.Count >= 3;
            foreach (Vector3 p in l) near |= (p - r.bounds.center).sqrMagnitude < 4f;
            TurnedChair c = f.GetComponent<TurnedChair>();
            if (c == null && near) continue;
            l.Add(r.bounds.center);
            // the back of a chair is its highest part: one sits down from the other side
            Bounds w = r.bounds; Vector3 sum = Vector3.zero; int k = 0;
            foreach (Vector3 v in f.sharedMesh.vertices) { Vector3 q = f.transform.TransformPoint(v); if (q.y > w.min.y + w.size.y * 0.85f) { sum += q; k++; } }
            Vector3 back = k > 0 ? sum / k - w.center : Vector3.zero; back.y = 0f;
            if (back.magnitude < 0.05f) continue;
            if (c == null) c = Undo.AddComponent<TurnedChair>(f.gameObject);
            c.front = f.transform.InverseTransformDirection(-back.normalized);
            c.box = f.sharedMesh.bounds;
            GameObjectUtility.SetStaticEditorFlags(f.gameObject, GameObjectUtility.GetStaticEditorFlags(f.gameObject) & ~(StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic));
            EditorUtility.SetDirty(f.gameObject);
            n++;
        }
        return n;
    }

    private static bool OnFloor(Renderer r)
    {
        float y = r.bounds.min.y;
        return Mathf.Abs(y + 3.84f) < 0.06f || Mathf.Abs(y - 0.02f) < 0.06f || Mathf.Abs(y - 3.82f) < 0.06f;
    }

    private static Material Curtain(GameObject house, string file, float idle, float gust)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(Folder + file + ".mat");
        Shader s = Shader.Find("TLC/Cloth");
        if (s == null) return null;
        Material old = AssetDatabase.LoadAssetAtPath<Material>("Assets/Abandoned_Asylum/Materials/Suspension.mat");
        if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, Folder + file + ".mat"); }
        m.shader = s;
        if (old != null) { m.SetTexture("_BaseMap", old.GetTexture("_BaseMap")); m.SetTexture("_BumpMap", old.GetTexture("_BumpMap")); m.SetColor("_BaseColor", old.GetColor("_BaseColor")); }
        m.SetFloat("_Top", 2.70f); m.SetFloat("_Length", 1.62f); m.SetFloat("_Idle", idle); m.SetFloat("_Gust", gust);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void Loose(GameObject g)
    {
        foreach (Collider c in g.GetComponents<Collider>()) Object.DestroyImmediate(c);
        MeshCollider m = g.AddComponent<MeshCollider>();
        m.sharedMesh = g.GetComponent<MeshFilter>().sharedMesh; m.convex = true;
        Rigidbody b = g.AddComponent<Rigidbody>();
        b.mass = 0.12f; b.linearDamping = 0.08f; b.angularDamping = 0.10f; b.interpolation = RigidbodyInterpolation.Interpolate; b.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        GameObjectUtility.SetStaticEditorFlags(g, 0);
        g.AddComponent<KickProp>();
    }

    /// <summary>Some more cans near the walls of the corridors - away from doors, traps and everything the player uses.</summary>
    private static int Lay(Transform house, GameObject model)
    {
        if (model == null) return 0;
        GameObject before = GameObject.Find("TLC Loose Cans");
        if (before != null) Object.DestroyImmediate(before);
        List<Vector3> keep = new List<Vector3>();
        foreach (MonoBehaviour b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include)) if (b is IInteractable || b is DoorController || b.GetType().Name.Contains("Trap") || b.GetType().Name.Contains("Puzzle")) keep.Add(b.transform.position);
        GameObject root = new GameObject("TLC Loose Cans");
        int made = 0;
        System.Random rng = new System.Random(11);
        foreach (string hall in new[] { "1stFloor/HallDownstair", "2ndFloor/HallUpstair", "Basement/HallUnderground" })
        {
            Transform h = house.Find(hall);
            if (h == null) continue;
            Bounds box = new Bounds(); bool any = false;
            foreach (Renderer r in h.GetComponentsInChildren<Renderer>()) { if (!any) { box = r.bounds; any = true; } else box.Encapsulate(r.bounds); }
            float floor = hall.StartsWith("1") ? 0.02f : hall.StartsWith("2") ? 3.82f : -3.84f;
            int want = 5;
            for (int i = 0; i < 1500 && want > 0; i++)
            {
                Vector3 p = new Vector3(Mathf.Lerp(box.min.x, box.max.x, (float)rng.NextDouble()), floor + 0.2f, Mathf.Lerp(box.min.z, box.max.z, (float)rng.NextDouble()));
                if (!NavMesh.SamplePosition(p, out NavMeshHit n, 0.5f, NavMesh.AllAreas) || !NavMesh.FindClosestEdge(n.position, out NavMeshHit e, NavMesh.AllAreas) || e.distance < 0.12f || e.distance > 0.55f) continue;
                bool near = false;
                foreach (Vector3 k in keep) if ((k - n.position).sqrMagnitude < 4.4f) { near = true; break; }
                foreach (Transform c in root.transform) if ((c.position - n.position).sqrMagnitude < 30f) { near = true; break; }
                if (near || !Physics.Raycast(n.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit g, 1f, ~0, QueryTriggerInteraction.Ignore) || g.normal.y < 0.98f || Mathf.Abs(g.point.y - floor) > 0.05f) continue;
                GameObject o = new GameObject("Can");
                o.transform.SetParent(root.transform, false);
                o.AddComponent<MeshFilter>().sharedMesh = model.GetComponent<MeshFilter>().sharedMesh;
                o.AddComponent<MeshRenderer>().sharedMaterial = model.GetComponent<Renderer>().sharedMaterial;
                o.transform.localScale = model.transform.lossyScale;
                bool lying = rng.Next(3) > 0;
                o.transform.rotation = Quaternion.Euler(lying ? 90f : 0f, rng.Next(360), 0f);
                o.transform.position = g.point + Vector3.up * (lying ? 0.068f : 0.004f);
                Loose(o);
                made++; want--;
            }
        }
        return made;
    }
}
