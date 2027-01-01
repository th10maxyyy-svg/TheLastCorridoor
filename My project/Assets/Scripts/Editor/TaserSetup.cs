using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the taser and its cartridges and puts them into the level (menu Tools / The Last Corridor / Taser / Set Up Taser):
///   Assets/Models/Taser   meshes + materials      Assets/Prefabs   Taser.prefab, TaserCartridge.prefab
///   the taser lies in Office A, one cartridge each in four other rooms (on real tables, next to the notes there)
/// Can be run again at any time: it rebuilds the models and keeps everything else.
/// Model axes: z = barrel, y = up, origin = trigger. Sizes in metres.
/// </summary>
public static class TaserSetup
{
    private const string Folder = "Assets/Models/Taser", Audio = "Assets/Audio/Taser/";

    // ------------------------------------------------------------------ mesh building
    private class Kit
    {
        public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<List<int>> tris = new List<List<int>>();
        private List<int> cur;
        public Kit Part() { cur = new List<int>(); tris.Add(cur); return this; }

        private void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            int n = v.Count; v.Add(a); v.Add(b); v.Add(c);
            Vector3 m = Vector3.Cross(b - a, c - a); m = new Vector3(Mathf.Abs(m.x), Mathf.Abs(m.y), Mathf.Abs(m.z));
            foreach (Vector3 p in new[] { a, b, c }) uv.Add((m.x >= m.y && m.x >= m.z ? new Vector2(p.z, p.y) : m.y >= m.z ? new Vector2(p.z, p.x) : new Vector2(p.x, p.y)) * 14f);
            cur.Add(n); cur.Add(n + 1); cur.Add(n + 2);
        }
        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>A side profile (z, y) pulled out to both sides, with rounded edges.</summary>
        public Kit Prism(Vector2[] p, float half, float bevel, float shiftX = 0f)
        {
            float area = 0f; for (int i = 0; i < p.Length; i++) { Vector2 a = p[i], b = p[(i + 1) % p.Length]; area += a.x * b.y - b.x * a.y; }
            if (area < 0f) System.Array.Reverse(p);          // always counter-clockwise
            const int steps = 3;
            Vector2[][] ring = new Vector2[steps + 1][]; float[] x = new float[steps + 1];
            for (int s = 0; s <= steps; s++)
            {
                float a = s / (float)steps * Mathf.PI * 0.5f;
                ring[s] = Inset(p, bevel * (1f - Mathf.Cos(a))); x[s] = half - bevel + bevel * Mathf.Sin(a);
            }
            int n = p.Length;
            Vector3 P(Vector2 q, float xx) => new Vector3(xx + shiftX, q.y, q.x);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Quad(P(ring[0][i], -x[0]), P(ring[0][i], x[0]), P(ring[0][j], x[0]), P(ring[0][j], -x[0]));
                for (int s = 0; s < steps; s++)
                {
                    Quad(P(ring[s][i], x[s]), P(ring[s + 1][i], x[s + 1]), P(ring[s + 1][j], x[s + 1]), P(ring[s][j], x[s]));
                    Quad(P(ring[s][j], -x[s]), P(ring[s + 1][j], -x[s + 1]), P(ring[s + 1][i], -x[s + 1]), P(ring[s][i], -x[s]));
                }
            }
            foreach (int[] t in Ears(ring[steps]))
            {
                Tri(P(ring[steps][t[0]], half), P(ring[steps][t[2]], half), P(ring[steps][t[1]], half));
                Tri(P(ring[steps][t[0]], -half), P(ring[steps][t[1]], -half), P(ring[steps][t[2]], -half));
            }
            return this;
        }
        public Kit Box(Vector3 c, Vector3 size, float bevel) => Prism(new[] { new Vector2(c.z - size.z / 2, c.y - size.y / 2), new Vector2(c.z + size.z / 2, c.y - size.y / 2), new Vector2(c.z + size.z / 2, c.y + size.y / 2), new Vector2(c.z - size.z / 2, c.y + size.y / 2) }, size.x / 2, bevel, c.x);
        public Kit Rod(Vector3 c, float r, float length)
        {
            const int n = 20;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n, b = (i + 1) * Mathf.PI * 2 / n;
                Vector3 A = new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * r, B = new Vector3(Mathf.Cos(b), Mathf.Sin(b)) * r, h = Vector3.forward * length / 2;
                Quad(c + A - h, c + B - h, c + B + h, c + A + h);
                Tri(c + h, c + A + h, c + B + h); Tri(c - h, c + B - h, c + A - h);
            }
            return this;
        }

        private static Vector2[] Inset(Vector2[] p, float d)
        {
            Vector2[] o = new Vector2[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                Vector2 a = p[(i + p.Length - 1) % p.Length], b = p[i], c = p[(i + 1) % p.Length];
                Vector2 e1 = (b - a).normalized, e2 = (c - b).normalized, n1 = new Vector2(-e1.y, e1.x), n2 = new Vector2(-e2.y, e2.x);
                Vector2 m = (n1 + n2).normalized; float k = Mathf.Max(0.45f, Vector2.Dot(m, n1));
                o[i] = b + m * (d / k);
            }
            return o;
        }
        private static List<int[]> Ears(Vector2[] p)
        {
            List<int[]> t = new List<int[]>(); List<int> idx = new List<int>(); for (int i = 0; i < p.Length; i++) idx.Add(i);
            float C(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            int guard = 500;
            while (idx.Count > 3 && guard-- > 0)
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    if (C(p[a], p[b], p[c]) <= 1e-12f) continue;
                    bool ok = true;
                    foreach (int q in idx) if (q != a && q != b && q != c && C(p[a], p[b], p[q]) >= 0f && C(p[b], p[c], p[q]) >= 0f && C(p[c], p[a], p[q]) >= 0f) { ok = false; break; }
                    if (!ok) continue;
                    t.Add(new[] { a, b, c }); idx.RemoveAt(i); break;
                }
            t.Add(new[] { idx[0], idx[1], idx[2] });
            return t;
        }

        public Mesh Save(string name, float smoothAngle = 40f)
        {
            Mesh m = new Mesh { name = name, subMeshCount = tris.Count };
            m.SetVertices(v); m.SetUVs(0, uv);
            for (int i = 0; i < tris.Count; i++) m.SetTriangles(tris[i], i);
            // normals: faces that meet at a small angle are shaded smoothly, sharp corners stay sharp
            Vector3[] face = new Vector3[v.Count / 3]; Dictionary<Vector3Int, List<int>> at = new Dictionary<Vector3Int, List<int>>();
            Vector3Int Key(Vector3 q) => Vector3Int.RoundToInt(q * 20000f);
            for (int i = 0; i < face.Length; i++)
            {
                face[i] = Vector3.Cross(v[i * 3 + 1] - v[i * 3], v[i * 3 + 2] - v[i * 3]);
                for (int k = 0; k < 3; k++) { Vector3Int q = Key(v[i * 3 + k]); if (!at.TryGetValue(q, out List<int> l)) at[q] = l = new List<int>(); l.Add(i); }
            }
            Vector3[] nor = new Vector3[v.Count];
            for (int i = 0; i < v.Count; i++) { Vector3 f = face[i / 3].normalized, s = Vector3.zero; foreach (int j in at[Key(v[i])]) if (Vector3.Angle(f, face[j]) < smoothAngle) s += face[j]; nor[i] = s.sqrMagnitude > 0f ? s.normalized : f; }
            m.SetNormals(nor); m.RecalculateTangents(); m.RecalculateBounds();
            string path = Folder + "/" + name + ".asset";
            Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) { EditorUtility.CopySerialized(m, old); EditorUtility.SetDirty(old); return old; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }

    private static Material Mat(string name, Color c, float smooth, float metal, bool grain, Color? glow = null)
    {
        string path = Folder + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        Texture2D n = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Taser_Grain_N.png");
        if (grain && n != null) { m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", 0.55f); m.EnableKeyword("_NORMALMAP"); m.SetTextureScale("_BaseMap", Vector2.one * 2.2f); }
        if (glow.HasValue) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; m.SetColor("_EmissionColor", glow.Value); }
        EditorUtility.SetDirty(m);
        return m;
    }

    private static GameObject Child(Transform parent, string name, Mesh mesh, params Material[] mats)
    {
        Transform old = parent.Find(name); if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject g = new GameObject(name); g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = ShadowCastingMode.Off;
        return g;
    }

    private static Vector2[] V(params float[] f) { Vector2[] p = new Vector2[f.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new Vector2(f[i * 2], f[i * 2 + 1]); return p; }

    [MenuItem("Tools/The Last Corridor/Taser/Set Up Taser")]
    public static void RunMenu() => Debug.Log(Run());

    public static string Run()
    {
        Directory.CreateDirectory(Folder); Directory.CreateDirectory("Assets/Prefabs");
        TextureImporter ti = AssetImporter.GetAtPath(Folder + "/Taser_Grain_N.png") as TextureImporter;
        if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.maxTextureSize = 256; ti.SaveAndReimport(); }

        Material black = Mat("Taser_Polymer", new Color(0.045f, 0.047f, 0.052f), 0.42f, 0f, true), yellow = Mat("Taser_Yellow", new Color(0.86f, 0.5f, 0.02f), 0.48f, 0f, true),
                 rubber = Mat("Taser_Rubber", new Color(0.018f, 0.018f, 0.02f), 0.2f, 0f, true), metal = Mat("Taser_Metal", new Color(0.62f, 0.62f, 0.64f), 0.7f, 1f, false),
                 glass = Mat("Taser_Lens", new Color(0.03f, 0.035f, 0.05f), 0.92f, 0.2f, false), grey = Mat("Taser_Cartridge", new Color(0.2f, 0.205f, 0.21f), 0.4f, 0f, true),
                 on = Mat("Taser_LampOn", new Color(0.1f, 0.5f, 0.15f), 0.6f, 0f, false, new Color(0.12f, 1.5f, 0.25f)), off = Mat("Taser_LampOff", new Color(0.09f, 0.02f, 0.02f), 0.6f, 0f, false, new Color(0.10f, 0.004f, 0.002f));

        // ---- the taser
        Mesh body = new Kit()
            .Part()                                                   // black body + grip
                .Prism(V(-0.052f, 0.004f, -0.044f, -0.012f, -0.062f, -0.088f, -0.057f, -0.096f, -0.021f, -0.098f, -0.016f, -0.092f, -0.004f, -0.02f, 0.002f, -0.013f, 0.052f, -0.013f, 0.058f, -0.008f, 0.058f, 0.031f, 0.052f, 0.036f, -0.04f, 0.036f, -0.056f, 0.022f), 0.0165f, 0.005f)
                .Prism(V(0.004f, -0.012f, 0.03f, -0.012f, 0.033f, -0.034f, 0.026f, -0.041f, -0.007f, -0.041f, -0.0085f, -0.036f, 0.022f, -0.036f, 0.0275f, -0.031f, 0.0255f, -0.016f, 0.004f, -0.016f), 0.0055f, 0.0015f)   // trigger guard
                .Box(new Vector3(0f, 0.039f, -0.034f), new Vector3(0.012f, 0.008f, 0.008f), 0.0015f)   // rear sight
                .Box(new Vector3(0f, 0.039f, 0.046f), new Vector3(0.004f, 0.008f, 0.007f), 0.001f)     // front sight
            .Part()                                                   // yellow side panels + trigger
                .Prism(V(-0.046f, 0.021f, -0.036f, 0.0305f, 0.049f, 0.0305f, 0.053f, 0.026f, 0.053f, 0.006f, 0.04f, 0.0005f, -0.018f, 0.0005f, -0.034f, 0.009f), 0.0182f, 0.0018f)
                .Prism(V(0.006f, -0.012f, 0.013f, -0.012f, 0.0105f, -0.021f, 0.014f, -0.031f, 0.0095f, -0.031f, 0.005f, -0.021f), 0.004f, 0.001f)
            .Part()                                                   // rubber grip panels, battery floor
                .Prism(V(-0.044f, -0.022f, -0.056f, -0.078f, -0.024f, -0.081f, -0.0125f, -0.022f), 0.0185f, 0.0025f)
                .Prism(V(-0.063f, -0.089f, -0.0585f, -0.099f, -0.019f, -0.101f, -0.015f, -0.093f), 0.0175f, 0.002f)
            .Part()                                                   // metal: contacts, screws, safety lever
                .Rod(new Vector3(0f, -0.004f, 0.0585f), 0.0036f, 0.004f)
                .Box(new Vector3(0.0185f, 0.006f, -0.03f), new Vector3(0.003f, 0.006f, 0.013f), 0.0008f)
                .Box(new Vector3(-0.0185f, 0.006f, -0.03f), new Vector3(0.003f, 0.006f, 0.013f), 0.0008f)
            .Part()                                                   // lamp + laser lens under the cartridge
                .Rod(new Vector3(0.0045f, -0.0065f, 0.0588f), 0.0028f, 0.004f).Rod(new Vector3(-0.0045f, -0.0065f, 0.0588f), 0.0028f, 0.004f)
            .Save("Taser_Body");
        Mesh cart = CartridgeMesh();
        Mesh lampMesh = new Kit().Part().Box(Vector3.zero, new Vector3(0.0036f, 0.0085f, 0.002f), 0.0004f).Save("Taser_Lamp");

        TaserGun gun = Object.FindAnyObjectByType<TaserGun>(FindObjectsInactive.Include);
        if (gun == null) return "no TaserGun in the open scene";
        GameObject root = gun.gameObject;
        if (PrefabUtility.IsPartOfPrefabInstance(root) && PrefabUtility.IsOutermostPrefabInstanceRoot(root)) PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Vector3 where = root.transform.position; Bounds before = WorldBounds(root);
        root.name = "Taser";
        for (int i = root.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
        foreach (Renderer r in root.GetComponents<Renderer>()) Object.DestroyImmediate(r);
        MeshFilter mf0 = root.GetComponent<MeshFilter>(); if (mf0 != null) Object.DestroyImmediate(mf0);
        ItemTip tip = root.GetComponent<ItemTip>(); if (tip != null) Object.DestroyImmediate(tip);
        Vector3 ps = root.transform.parent != null ? root.transform.parent.lossyScale : Vector3.one;
        const float size = 1.18f;                                      // a touch bigger than life: the hands of the player model are big
        root.transform.localScale = new Vector3(size / ps.x, size / ps.y, size / ps.z);

        Child(root.transform, "Body", body, black, yellow, rubber, metal, glass);
        GameObject c = Child(root.transform, "Cartridge", cart, grey, yellow, metal); c.transform.localPosition = new Vector3(0f, 0.0125f, 0.058f);
        Renderer[] lamps = new Renderer[5];
        for (int i = 0; i < 5; i++) { GameObject l = Child(root.transform, "Charge Lamp " + (i + 1), lampMesh, i == 0 ? on : off); l.transform.localPosition = new Vector3((i - 2) * 0.0055f, 0.0155f, -0.0525f); l.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f); lamps[i] = l.GetComponent<Renderer>(); }
        Transform muzzle = new GameObject("Muzzle").transform; muzzle.SetParent(root.transform, false); muzzle.localPosition = new Vector3(0f, 0.0125f, 0.088f);
        Material spark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/Joker/Taser_Spark.mat");
        LineRenderer[] arcs = new LineRenderer[2];
        for (int i = 0; i < 2; i++)
        {
            LineRenderer l = new GameObject("Arc " + (i + 1)).AddComponent<LineRenderer>(); l.transform.SetParent(root.transform, false);
            l.useWorldSpace = true; l.sharedMaterial = spark; l.shadowCastingMode = ShadowCastingMode.Off; l.receiveShadows = false; l.enabled = false;
            l.widthCurve = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.6f)); l.widthMultiplier = 0.0042f; l.numCornerVertices = 1;
            l.startColor = new Color(0.75f, 0.88f, 1f, 1f); l.endColor = new Color(0.35f, 0.6f, 1f, 1f); arcs[i] = l;
        }
        Light flash = new GameObject("Flash").AddComponent<Light>(); flash.transform.SetParent(muzzle, false); flash.transform.localPosition = new Vector3(0f, 0f, 0.12f);
        flash.type = LightType.Point; flash.color = new Color(0.45f, 0.68f, 1f); flash.range = 6f; flash.intensity = 2f; flash.shadows = LightShadows.None; flash.enabled = false;

        // lying on its side exactly where the old model lay
        root.transform.rotation = Quaternion.Euler(0f, 118f, 90f);
        root.transform.position = where; Bounds now = WorldBounds(root);
        root.transform.position += new Vector3(before.center.x - now.center.x, before.min.y - now.min.y + 0.002f, before.center.z - now.center.z);
        BoxCollider box = root.GetComponent<BoxCollider>(); if (box == null) box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, -0.03f, 0.012f); box.size = new Vector3(0.06f, 0.16f, 0.17f);

        SerializedObject so = new SerializedObject(gun);
        void Set(string n, Object o) { so.FindProperty(n).objectReferenceValue = o; }
        void SetAll(string n, Object[] o) { SerializedProperty a = so.FindProperty(n); a.arraySize = o.Length; for (int i = 0; i < o.Length; i++) a.GetArrayElementAtIndex(i).objectReferenceValue = o[i]; }
        SetAll("arcs", arcs); SetAll("chargeLamps", lamps); Set("flash", flash); Set("muzzle", muzzle); Set("cartridge", c.GetComponent<Renderer>()); Set("lampOn", on); Set("lampOff", off);
        AudioClip Clip(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + n + ".ogg");
        Set("zapSound", Clip("Taser_Zap")); Set("reloadSound", Clip("Taser_Reload")); Set("pickupSound", Clip("Taser_Reload"));
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/Taser.prefab");

        // ---- the cartridge prefab, four of them in the level
        GameObject cg = new GameObject("TaserCartridge");
        Child(cg.transform, "Model", cart, grey, yellow, metal).transform.localPosition = new Vector3(0f, 0.0165f, 0f);
        BoxCollider cb = cg.AddComponent<BoxCollider>(); cb.center = new Vector3(0f, 0.02f, 0f); cb.size = new Vector3(0.09f, 0.06f, 0.08f);
        cg.AddComponent<TaserCartridge>().pickupSound = Clip("Taser_Cartridge");
        cg.transform.localScale = Vector3.one * 1.35f;
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(cg, "Assets/Prefabs/TaserCartridge.prefab");
        Object.DestroyImmediate(cg);
        string log = "taser ok at " + root.transform.position.ToString("F2") + "\n" + PlaceCartridges(prefab);
        EditorSceneManager.MarkSceneDirty(root.scene);
        return log;
    }

    private static Mesh CartridgeMesh() => new Kit()
        .Part().Prism(V(0f, -0.0175f, 0.026f, -0.0175f, 0.0285f, -0.015f, 0.0285f, 0.0165f, 0.026f, 0.019f, 0f, 0.019f), 0.0182f, 0.0022f)
        .Part().Box(new Vector3(0f, 0.0095f, 0.0285f), new Vector3(0.028f, 0.0125f, 0.003f), 0.0008f).Box(new Vector3(0f, -0.0075f, 0.0285f), new Vector3(0.028f, 0.0125f, 0.003f), 0.0008f)
               .Box(new Vector3(0f, 0.0008f, 0.009f), new Vector3(0.0372f, 0.026f, 0.005f), 0.0006f)
        .Part().Box(new Vector3(0.0182f, 0.0008f, 0.0205f), new Vector3(0.002f, 0.016f, 0.0035f), 0.0004f).Box(new Vector3(-0.0182f, 0.0008f, 0.0205f), new Vector3(0.002f, 0.016f, 0.0035f), 0.0004f)
        .Save("Taser_CartridgeMesh");

    // ------------------------------------------------------------------ places: on the table where a note lies, a little beside it
    private static readonly string[] Beside =
    {
        "Asylum Variant/1stFloor/GuardRoom/clue", "Asylum Variant/1stFloor/VisitRoom/GateCodeNote_4",
        "Asylum Variant/2ndFloor/Office/GateCodeNote_6", "Asylum Variant/2ndFloor/ExamRoom/GateCodeNote_5"
    };

    private static string PlaceCartridges(GameObject prefab)
    {
        string log = "";
        for (int i = 0; i < Beside.Length; i++)
        {
            GameObject note = Find(Beside[i]);
            if (note == null) { log += "missing " + Beside[i] + "\n"; continue; }
            Transform room = note.transform.parent;
            string name = "TaserCartridge_" + room.name;
            Transform there = room.Find(name);
            if (there != null) { log += name + " stays at " + there.position.ToString("F2") + "\n"; continue; }
            Vector3 n = WorldBounds(note).center; bool done = false;
            for (float r = 0.22f; r < 0.75f && !done; r += 0.08f)
                for (int k = 0; k < 16 && !done; k++)
                {
                    Vector3 p = n + Quaternion.Euler(0f, k * 22.5f + i * 40f, 0f) * Vector3.forward * r;
                    // flat, same height as the note, nothing in the way, not at the very edge
                    bool flat = true; float y = 0f;
                    foreach (Vector3 o in new[] { Vector3.zero, Vector3.right * 0.05f, Vector3.left * 0.05f, Vector3.forward * 0.05f, Vector3.back * 0.05f })
                    {
                        if (!Physics.Raycast(p + o + Vector3.up * 0.35f, Vector3.down, out RaycastHit h, 0.6f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.point.y - n.y) > 0.045f || h.normal.y < 0.97f) { flat = false; break; }
                        if (o == Vector3.zero) y = h.point.y; else if (Mathf.Abs(h.point.y - y) > 0.006f) { flat = false; break; }
                    }
                    if (!flat || Physics.CheckBox(new Vector3(p.x, y + 0.045f, p.z), new Vector3(0.05f, 0.03f, 0.05f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                    GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, room);
                    g.name = name; g.transform.position = new Vector3(p.x, y, p.z); g.transform.rotation = Quaternion.Euler(0f, 30f + i * 70f, 0f);
                    Vector3 s = room.lossyScale; g.transform.localScale = new Vector3(1.35f / s.x, 1.35f / s.y, 1.35f / s.z);
                    log += name + " at " + g.transform.position.ToString("F2") + " (" + r.ToString("F2") + " m from the note)\n"; done = true;
                }
            if (!done) log += "NO PLACE near " + Beside[i] + " " + n.ToString("F2") + "\n";
        }
        return log;
    }

    private static GameObject Find(string path)
    {
        foreach (GameObject r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (!path.StartsWith(r.name + "/")) continue;
            Transform t = r.transform.Find(path.Substring(r.name.Length + 1)); if (t != null) return t.gameObject;
        }
        return null;
    }

    private static Bounds WorldBounds(GameObject g)
    {
        Bounds b = new Bounds(g.transform.position, Vector3.zero); bool any = false;
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true)) { if (r is LineRenderer) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
        return b;
    }
}
