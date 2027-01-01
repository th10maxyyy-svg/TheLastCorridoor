using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The clown's fingers were four sided sticks - seen right in front of the eyes (hands over the eyes, strangling, the kills) that looks cheap.
/// This rounds the hands (every triangle of them into sixteen, bent along the normals = PN triangles) and, one step, the head, and writes the result into the
/// mesh asset itself, so that every copy of him (phantoms, menu, endings) gets it. Skin weights, the talking mouth (blend shapes) and the texture stay.
/// </summary>
public static class JokerHandsSetup
{
    private const string MeshPath = "Assets/Models/Joker/WhiteClown_Face.asset";

    [MenuItem("Tools/Last Corridor/Joker: round the hands")]
    public static void Menu() { Debug.Log(Run()); }

    private struct Edge { public int a, b; public Edge(int x, int y) { a = Mathf.Min(x, y); b = Mathf.Max(x, y); } }

    private class Data
    {
        public List<Vector3> p = new List<Vector3>(), n = new List<Vector3>();
        public List<Vector4> t = new List<Vector4>();
        public List<Vector2> uv = new List<Vector2>();
        public List<BoneWeight> w = new List<BoneWeight>();
        public List<Vector3>[] sp, sn;             // blend shapes: moved points, moved normals
        public List<int> tri = new List<int>();
        public List<Vector3> soft = new List<Vector3>();   // normals without seams, only for bending
    }

    public static string Run()
    {
        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (m == null) return "no " + MeshPath;
        if (m.vertexCount > 9000) return "already done (" + m.vertexCount + " points)";
        GameObject prefab = AssetDatabase.FindAssets("Joker t:Prefab").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GameObject>)
            .FirstOrDefault(g => g != null && g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.sharedMesh == m));
        if (prefab == null) return "no prefab uses the mesh";
        Transform[] bones = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.sharedMesh == m).bones;
        bool[] hand = bones.Select(b => b != null && b.name.Contains("Hand")).ToArray();
        bool[] head = bones.Select(b => b != null && (b.name.EndsWith("Head") || b.name.Contains("Jaw") || b.name.EndsWith("Neck"))).ToArray();

        Data d = new Data { p = m.vertices.ToList(), n = m.normals.ToList(), t = m.tangents.ToList(), uv = m.uv.ToList(), w = m.boneWeights.ToList(), tri = m.triangles.ToList() };
        int shapes = m.blendShapeCount;
        d.sp = new List<Vector3>[shapes]; d.sn = new List<Vector3>[shapes];
        for (int s = 0; s < shapes; s++)
        {
            Vector3[] dp = new Vector3[m.vertexCount], dn = new Vector3[m.vertexCount], dt = new Vector3[m.vertexCount];
            m.GetBlendShapeFrameVertices(s, m.GetBlendShapeFrameCount(s) - 1, dp, dn, dt);
            d.sp[s] = dp.ToList(); d.sn[s] = dn.ToList();
        }
        Soften(d);
        int before = d.tri.Count / 3;
        Refine(d, v => Part(d.w[v], hand) > 0.5f || Part(d.w[v], head) > 0.5f);
        Refine(d, v => Part(d.w[v], hand) > 0.5f);

        Mesh r2 = new Mesh { name = m.name, indexFormat = d.p.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        r2.SetVertices(d.p); r2.SetNormals(d.n); r2.SetTangents(d.t); r2.SetUVs(0, d.uv); r2.boneWeights = d.w.ToArray(); r2.bindposes = m.bindposes; r2.SetTriangles(d.tri, 0);
        for (int s = 0; s < shapes; s++) r2.AddBlendShapeFrame(m.GetBlendShapeName(s), m.GetBlendShapeFrameWeight(s, m.GetBlendShapeFrameCount(s) - 1), d.sp[s].ToArray(), d.sn[s].ToArray(), null);
        r2.bounds = m.bounds;
        string answer = before + " -> " + d.tri.Count / 3 + " triangles, " + m.vertexCount + " -> " + d.p.Count + " points, " + shapes + " mouth shapes kept";
        // written as a file over the old one (same .meta = same id): copying into the loaded mesh leaves its old buffers on the graphics card
        const string temp = "Assets/Models/Joker/_hands.asset";
        AssetDatabase.CreateAsset(r2, temp);
        SerializedObject so = new SerializedObject(r2);
        SerializedProperty readable = so.FindProperty("m_IsReadable"); if (readable != null) { readable.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
        AssetDatabase.SaveAssets();
        System.IO.File.WriteAllText(MeshPath, System.IO.File.ReadAllText(temp).Replace("m_Name: _hands", "m_Name: WhiteClown_Face"));
        AssetDatabase.DeleteAsset(temp);
        AssetDatabase.ImportAsset(MeshPath, ImportAssetOptions.ForceUpdate);
        return answer;
    }

    private static float Part(BoneWeight w, bool[] set)
    {
        float s = 0f;
        if (set[w.boneIndex0]) s += w.weight0;
        if (set[w.boneIndex1]) s += w.weight1;
        if (set[w.boneIndex2]) s += w.weight2;
        if (set[w.boneIndex3]) s += w.weight3;
        return s;
    }

    private static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 20000f);

    private static void Soften(Data d)
    {
        Dictionary<Vector3Int, Vector3> sum = new Dictionary<Vector3Int, Vector3>();
        for (int i = 0; i < d.p.Count; i++) { Vector3Int k = Key(d.p[i]); sum.TryGetValue(k, out Vector3 v); sum[k] = v + d.n[i]; }
        d.soft = d.p.Select((p, i) => { Vector3 v = sum[Key(p)]; return v.sqrMagnitude > 1e-6f ? v.normalized : d.n[i]; }).ToList();
    }

    private static void Refine(Data d, System.Func<int, bool> wanted)
    {
        HashSet<(Vector3Int, Vector3Int)> split = new HashSet<(Vector3Int, Vector3Int)>();       // by place, so that both sides of a seam are split
        (Vector3Int, Vector3Int) Place(int a, int b) { Vector3Int x = Key(d.p[a]), y = Key(d.p[b]); return (x.x, x.y, x.z).CompareTo((y.x, y.y, y.z)) < 0 ? (x, y) : (y, x); }
        for (int i = 0; i < d.tri.Count; i += 3)
        {
            int a = d.tri[i], b = d.tri[i + 1], c = d.tri[i + 2];
            if (!wanted(a) || !wanted(b) || !wanted(c)) continue;
            split.Add(Place(a, b)); split.Add(Place(b, c)); split.Add(Place(c, a));
        }
        Dictionary<Edge, int> mids = new Dictionary<Edge, int>();
        int Mid(int a, int b)
        {
            Edge e = new Edge(a, b);
            if (mids.TryGetValue(e, out int v)) return v;
            Vector3 p0 = d.p[a], p1 = d.p[b], n0 = d.soft[a], n1 = d.soft[b];
            Vector3 b1 = (2f * p0 + p1 - Vector3.Dot(p1 - p0, n0) * n0) / 3f, b2 = (2f * p1 + p0 - Vector3.Dot(p0 - p1, n1) * n1) / 3f;
            Vector3 straight = (p0 + p1) * 0.5f, bent = (p0 + 3f * b1 + 3f * b2 + p1) / 8f;
            // where two sides meet sharply (finger nail, lips) do not blow it up
            float turn = Vector3.Dot(n0, n1);
            Vector3 p = Vector3.Lerp(straight, bent, Mathf.InverseLerp(-0.5f, 0.1f, turn));
            d.p.Add(p); d.n.Add((d.n[a] + d.n[b]).sqrMagnitude > 1e-6f ? (d.n[a] + d.n[b]).normalized : d.n[a]);
            d.soft.Add((n0 + n1).sqrMagnitude > 1e-6f ? (n0 + n1).normalized : n0);
            Vector4 t = (d.t[a] + d.t[b]) * 0.5f; Vector3 t3 = new Vector3(t.x, t.y, t.z); t3 = t3.sqrMagnitude > 1e-6f ? t3.normalized : (Vector3)d.t[a];
            d.t.Add(new Vector4(t3.x, t3.y, t3.z, d.t[a].w));
            d.uv.Add((d.uv[a] + d.uv[b]) * 0.5f);
            d.w.Add(Mix(d.w[a], d.w[b]));
            for (int s = 0; s < d.sp.Length; s++) { d.sp[s].Add((d.sp[s][a] + d.sp[s][b]) * 0.5f); d.sn[s].Add((d.sn[s][a] + d.sn[s][b]) * 0.5f); }
            return mids[e] = d.p.Count - 1;
        }
        List<int> o = new List<int>();
        void T(int a, int b, int c) { o.Add(a); o.Add(b); o.Add(c); }
        for (int i = 0; i < d.tri.Count; i += 3)
        {
            int a = d.tri[i], b = d.tri[i + 1], c = d.tri[i + 2];
            bool ab = split.Contains(Place(a, b)), bc = split.Contains(Place(b, c)), ca = split.Contains(Place(c, a));
            int n = (ab ? 1 : 0) + (bc ? 1 : 0) + (ca ? 1 : 0);
            if (n == 0) { T(a, b, c); continue; }
            // turn the triangle so that the cases below are enough
            if (n == 1) { while (!ab) { (a, b, c) = (b, c, a); (ab, bc, ca) = (bc, ca, ab); } int m = Mid(a, b); T(a, m, c); T(m, b, c); continue; }
            if (n == 2) { while (ca) { (a, b, c) = (b, c, a); (ab, bc, ca) = (bc, ca, ab); } int m1 = Mid(a, b), m2 = Mid(b, c); T(m1, b, m2); T(a, m1, m2); T(a, m2, c); continue; }
            int x = Mid(a, b), y = Mid(b, c), z = Mid(c, a);
            T(a, x, z); T(x, b, y); T(z, y, c); T(x, y, z);
        }
        d.tri = o;
    }

    private static BoneWeight Mix(BoneWeight a, BoneWeight b)
    {
        Dictionary<int, float> w = new Dictionary<int, float>();
        void Add(int i, float v) { if (v > 0f) { w.TryGetValue(i, out float o); w[i] = o + v * 0.5f; } }
        Add(a.boneIndex0, a.weight0); Add(a.boneIndex1, a.weight1); Add(a.boneIndex2, a.weight2); Add(a.boneIndex3, a.weight3);
        Add(b.boneIndex0, b.weight0); Add(b.boneIndex1, b.weight1); Add(b.boneIndex2, b.weight2); Add(b.boneIndex3, b.weight3);
        KeyValuePair<int, float>[] t = w.OrderByDescending(x => x.Value).Take(4).ToArray();
        float sum = t.Sum(x => x.Value);
        BoneWeight r = new BoneWeight();
        if (t.Length > 0) { r.boneIndex0 = t[0].Key; r.weight0 = t[0].Value / sum; }
        if (t.Length > 1) { r.boneIndex1 = t[1].Key; r.weight1 = t[1].Value / sum; }
        if (t.Length > 2) { r.boneIndex2 = t[2].Key; r.weight2 = t[2].Value / sum; }
        if (t.Length > 3) { r.boneIndex3 = t[3].Key; r.weight3 = t[3].Value / sum; }
        return r;
    }
}
