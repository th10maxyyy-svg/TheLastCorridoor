using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The clown model has no jaw bone and no face shapes: his mouth is modelled wide open and could never move.
/// This tool copies his mesh and adds two shapes to it, then puts the copy on him in the open scene:
///   JawClosed - the lower jaw swings up until the teeth meet (a closed grin)
///   JawWide   - the lower jaw drops further (screams)
/// and, on top of any position of the jaw, the muscles that make words readable:
///   LipsClosed (m b p)   LipsRound (oo w)   LipsWide (ee, a grin)   LipIn (f v)   LipsUp (s, a snarl)   Tongue (l th n)
///   BrowsDown  BrowsUp  LidL  LidR  EyesWide
/// JokerFace.cs plays them: which one and when comes from Resources/JokerWords.txt (every sound of every line).
/// Menu: Tools / The Last Corridor / Joker / Build Face Shapes
/// </summary>
public static class JokerFaceBuilder
{
    public const string SourceModel = "Assets/clown/Whiteclown N Hallin@Male Standing Pose.fbx";
    public const string FaceMesh = "Assets/Models/Joker/WhiteClown_Face.asset";

    // all in the space of the head bone (metres): x = side, y = up, z = forward
    private static readonly Vector3 Hinge = new Vector3(0f, -0.004f, 0.020f);   // jaw joint, just in front of the ear
    private const float ClosedAngle = 10.5f, WideAngle = 11f;
    private const float MouthCornerX = 0.036f;

    [MenuItem("Tools/The Last Corridor/Joker/Build Face Shapes")]
    public static void Build()
    {
        Mesh mesh = BuildMesh();
        int used = 0;
        foreach (EnemyAI e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include))
        {
            foreach (SkinnedMeshRenderer r in e.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name != "WhiteClown") continue;
                Undo.RecordObject(r, "Joker face");
                r.sharedMesh = mesh;
                EditorUtility.SetDirty(r);
                EditorSceneManager.MarkSceneDirty(r.gameObject.scene);
                used++;
            }
        }
        Debug.Log("[TLC] Joker face shapes built (" + FaceMesh + "), used by " + used + " clown(s) in this scene.");
    }

    public static Mesh BuildMesh()
    {
        SkinnedMeshRenderer src = AssetDatabase.LoadAssetAtPath<GameObject>(SourceModel).GetComponentInChildren<SkinnedMeshRenderer>();
        Mesh source = src.sharedMesh;
        int head = System.Array.FindIndex(src.bones, b => b.name.EndsWith(":Head"));
        int neck = System.Array.FindIndex(src.bones, b => b.name.EndsWith(":Neck"));
        Matrix4x4 toHead = source.bindposes[head], toMesh = toHead.inverse;

        Vector3[] v = source.vertices, n = source.normals;
        BoneWeight[] bw = source.boneWeights;
        float[] jaw = JawWeights(source, toHead, bw, head, neck);

        Mesh m = Object.Instantiate(source);
        m.name = "WhiteClown_Face";
        m.ClearBlendShapes();
        AddShape(m, "JawClosed", v, n, jaw, toHead, toMesh, -ClosedAngle);
        AddShape(m, "JawWide", v, n, jaw, toHead, toMesh, WideAngle);
        AddMuscles(m, v, n, jaw, bw, head, toHead, toMesh);

        Directory.CreateDirectory(Path.GetDirectoryName(FaceMesh));
        Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(FaceMesh);
        if (old != null)
        {
            EditorUtility.CopySerialized(m, old);   // keeps the scene reference
            Object.DestroyImmediate(m);
            m = old;
            // the graphics card keeps the old shapes until the asset is loaded anew
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Resources.UnloadAsset(m);
            AssetDatabase.ImportAsset(FaceMesh, ImportAssetOptions.ForceUpdate);
            m = AssetDatabase.LoadAssetAtPath<Mesh>(FaceMesh);
        }
        else AssetDatabase.CreateAsset(m, FaceMesh);
        AssetDatabase.SaveAssets();
        return m;
    }

    /// <summary>How much every vertex belongs to the lower jaw (0 = skull, 1 = jaw).</summary>
    private static float[] JawWeights(Mesh mesh, Matrix4x4 toHead, BoneWeight[] bw, int head, int neck)
    {
        Vector3[] v = mesh.vertices;
        float[] w = new float[v.Length];
        int[] part = Parts(mesh);
        // the loose parts inside the mouth: lower teeth and tongue go with the jaw, the upper teeth stay
        Dictionary<int, Bounds> size = new Dictionary<int, Bounds>();
        Dictionary<int, int> count = new Dictionary<int, int>();
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 p = toHead.MultiplyPoint3x4(v[i]);
            if (!size.TryGetValue(part[i], out Bounds b)) { b = new Bounds(p, Vector3.zero); count[part[i]] = 0; }
            b.Encapsulate(p);
            size[part[i]] = b;
            count[part[i]]++;
        }

        for (int i = 0; i < v.Length; i++)
        {
            float onHead = WeightOf(bw[i], head), onNeck = WeightOf(bw[i], neck);
            if (onHead + onNeck < 0.2f) continue;
            Vector3 p = toHead.MultiplyPoint3x4(v[i]);
            Bounds b = size[part[i]];
            if (count[part[i]] < 150 && b.size.magnitude < 0.12f && b.center.y < 0f)
            {
                w[i] = b.center.y < -0.056f ? 1f : 0f;
                continue;
            }

            // angle of the vertex around the jaw joint; the mouth slit lies at about -26 degrees
            float a = Mathf.Atan2(p.y - Hinge.y, p.z - Hinge.z) * Mathf.Rad2Deg;
            float beside = Mathf.InverseLerp(MouthCornerX * 0.75f, MouthCornerX * 2f, Mathf.Abs(p.x));   // 0 at the lips, 1 on the cheeks
            float from = Mathf.Lerp(-25f, -12f, beside), to = Mathf.Lerp(-28.5f, -52f, beside);
            float byAngle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, a));
            float front = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.012f, 0.062f, p.z));               // the throat stays with the neck
            w[i] = byAngle * front * Mathf.Clamp01(onHead);
        }
        return w;
    }

    private static void AddShape(Mesh m, string name, Vector3[] v, Vector3[] n, float[] jaw, Matrix4x4 toHead, Matrix4x4 toMesh, float degrees)
    {
        Vector3[] dv = new Vector3[v.Length], dn = new Vector3[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            if (jaw[i] <= 0.0001f) continue;
            Quaternion q = Quaternion.AngleAxis(degrees * jaw[i], Vector3.right);
            Vector3 p = toHead.MultiplyPoint3x4(v[i]);
            Vector3 moved = Hinge + q * (p - Hinge);
            dv[i] = toMesh.MultiplyPoint3x4(moved) - v[i];
            dn[i] = toMesh.MultiplyVector(q * toHead.MultiplyVector(n[i])).normalized - n[i];
        }
        m.AddBlendShapeFrame(name, 100f, dv, dn, null);
    }

    // ------------------------------------------------------------------------------------------------ muscles of the face
    // the edge of the lower lip, the mouth is modelled open (x from the middle, y)
    private static readonly Vector2[] LowerLip = { new Vector2(0f, -0.093f), new Vector2(0.0097f, -0.092f), new Vector2(0.0205f, -0.088f), new Vector2(0.0265f, -0.080f), new Vector2(0.033f, -0.067f), new Vector2(0.036f, -0.057f) };
    private static readonly Vector3 Eye = new Vector3(0.0375f, 0.021f, 0.104f);

    private static float Fade(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));

    private static float ToLine(Vector2[] line, Vector2 p)
    {
        float best = 9f;
        for (int i = 0; i < line.Length - 1; i++)
        {
            Vector2 a = line[i], d = line[i + 1] - a;
            best = Mathf.Min(best, (p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)).magnitude);
        }
        return best;
    }

    private static void AddMuscles(Mesh m, Vector3[] v, Vector3[] n, float[] jaw, BoneWeight[] bw, int head, Matrix4x4 toHead, Matrix4x4 toMesh)
    {
        int[] part = Parts(m);
        Dictionary<int, int> count = new Dictionary<int, int>();
        foreach (int k in part) { count.TryGetValue(k, out int c); count[k] = c + 1; }
        Vector3[] p = new Vector3[v.Length];
        float[] low = new float[v.Length], up = new float[v.Length], corner = new float[v.Length], tongue = new float[v.Length], skin = new float[v.Length], teeth = new float[v.Length], root = new float[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            p[i] = toHead.MultiplyPoint3x4(v[i]);
            Vector3 q = p[i]; float x = Mathf.Abs(q.x);
            if (WeightOf(bw[i], head) < 0.3f || q.z < 0.03f || q.y < -0.16f) continue;
            if (count[part[i]] < 400)
            {
                // the tongue lies between the teeth
                if (count[part[i]] == 84 && x < 0.04f && q.y < -0.03f && q.y > -0.095f && q.z > 0.1f)
                {
                    teeth[i] = 1f;
                    if (jaw[i] < 0.5f) root[i] = Fade(-0.046f, -0.036f, q.y);      // where the upper teeth grow out: must stay under the lip
                }
                if (count[part[i]] < 75 && x < 0.02f && q.y < -0.05f && q.y > -0.085f && q.z > 0.09f) tongue[i] = Fade(0.10f, 0.13f, q.z);
                continue;
            }
            skin[i] = 1f;
            float depth = Fade(0.095f, 0.122f, q.z);
            if (jaw[i] > 0.02f) low[i] = (1f - Fade(0.006f, 0.030f, ToLine(LowerLip, new Vector2(x, q.y)))) * depth * Fade(0f, 0.35f, jaw[i]);
            if (q.y > -0.056f && q.y < -0.012f) up[i] = (1f - Fade(-0.030f, -0.015f, q.y)) * depth * (1f - Fade(0.055f, 0.075f, x)) * (1f - Fade(0.02f, 0.5f, jaw[i]));
            corner[i] = 1f - Fade(0.004f, 0.034f, new Vector2(x - 0.038f, (q.y + 0.055f) * 0.8f).magnitude);
        }

        Shape(m, "LipsClosed", v, n, p, toMesh, i => new Vector3(-p[i].x * 0.03f * low[i], 0.0195f * low[i] * (1f - 0.5f * Fade(0.016f, 0.036f, Mathf.Abs(p[i].x))) - 0.0075f * up[i], 0.004f * low[i]));
        Shape(m, "LipsRound", v, n, p, toMesh, i =>
        {
            if (teeth[i] > 0f) return new Vector3(-p[i].x * 0.24f, 0f, -0.002f);          // (the cheeks come in: the back teeth must not look through)
            float w = Mathf.Max(low[i], up[i] * 0.55f, corner[i] * 0.85f);
            return new Vector3(-p[i].x * 0.40f * w, 0.006f * low[i] - 0.001f * up[i], 0.013f * Mathf.Max(low[i], up[i] * 0.6f) + 0.010f * corner[i]);
        });
        Shape(m, "LipsWide", v, n, p, toMesh, i =>
        {
            if (root[i] > 0f) return new Vector3(0f, 0.006f, -0.003f) * root[i];
            float s = Mathf.Sign(p[i].x), side = Fade(0.004f, 0.03f, Mathf.Abs(p[i].x));
            return new Vector3(s * side * (0.0085f * corner[i] + 0.005f * low[i] + 0.003f * up[i]), 0.0055f * corner[i] + 0.001f * up[i] - 0.002f * low[i] * (1f - side), -0.004f * corner[i] - 0.002f * low[i]);
        });
        Shape(m, "LipIn", v, n, p, toMesh, i => new Vector3(-p[i].x * 0.05f * low[i], 0.0115f * low[i] * (1f - 0.5f * Fade(0.016f, 0.036f, Mathf.Abs(p[i].x))) + 0.002f * up[i], -0.0075f * low[i]));
        Shape(m, "LipsUp", v, n, p, toMesh, i => new Vector3(0f, 0.0055f * up[i] + 0.002f * corner[i], 0.001f * up[i]) + new Vector3(0f, -0.004f, 0f) * low[i] + new Vector3(0f, 0.0065f, -0.003f) * root[i]);
        Shape(m, "Tongue", v, n, p, toMesh, i => new Vector3(0f, 0.012f, 0.012f) * tongue[i]);

        // the painted brows, the skin above the eyes, the lids
        float Brow(int i) => skin[i] * Fade(0.0275f, 0.036f, p[i].y) * (1f - Fade(0.052f, 0.085f, p[i].y)) * (1f - Fade(0.058f, 0.078f, Mathf.Abs(p[i].x))) * Fade(0.09f, 0.108f, p[i].z);
        float Middle(int i) => 1f - Fade(0.008f, 0.050f, Mathf.Abs(p[i].x));
        Shape(m, "BrowsDown", v, n, p, toMesh, i => new Vector3(-Mathf.Sign(p[i].x) * 0.0025f * Fade(0.004f, 0.012f, Mathf.Abs(p[i].x)), -0.0085f * (0.35f + 0.65f * Middle(i)), 0.002f) * Brow(i));
        Shape(m, "BrowsUp", v, n, p, toMesh, i => new Vector3(0f, 0.0085f * (0.6f + 0.4f * Middle(i)), 0f) * Brow(i));
        float Lid(int i)
        {
            float x = Mathf.Abs(p[i].x) - Eye.x, y = p[i].y;                      // 1 on the edge of the upper lid, 0 at the fold above
            return skin[i] * (1f - Fade(0.0065f, 0.0125f, Mathf.Abs(x))) * Fade(0.0192f, 0.0206f, y) * (1f - Fade(0.0245f, 0.0315f, y)) * Fade(0.100f, 0.106f, p[i].z);
        }
        foreach (string lid in new[] { "LidL", "LidR" }) Shape(m, lid, v, n, p, toMesh, i =>
        {
            float w = Lid(i); if (w <= 0f || p[i].x > 0f != (lid == "LidR")) return Vector3.zero;
            float s = Mathf.Sign(p[i].x);
            Vector3 c = new Vector3(Eye.x * s, Eye.y, Eye.z), t = new Vector3(p[i].x, Mathf.Lerp(p[i].y, 0.0178f, w), p[i].z);
            float flat = new Vector2(t.x - c.x, t.y - c.y).magnitude;
            t.z = Mathf.Max(t.z, c.z + Mathf.Sqrt(Mathf.Max(0f, 0.0196f * 0.0196f - flat * flat)));      // over the eyeball, not through it
            return (t - p[i]) * w;
        });
        Shape(m, "EyesWide", v, n, p, toMesh, i => new Vector3(0f, 0.0035f, -0.001f) * Lid(i));
    }

    /// <summary>A shape from a push per vertex; the shading follows the new surface.</summary>
    private static void Shape(Mesh m, string name, Vector3[] v, Vector3[] n, Vector3[] p, Matrix4x4 toMesh, System.Func<int, Vector3> push)
    {
        Vector3[] dv = new Vector3[v.Length], dn = new Vector3[v.Length], q = new Vector3[v.Length];
        bool[] moved = new bool[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 d = push(i);
            q[i] = p[i] + d; moved[i] = d.sqrMagnitude > 1e-10f;
            if (moved[i]) dv[i] = toMesh.MultiplyVector(d);
        }
        // the change of the smooth normal (points at the same place share it) is added to the normal of the model
        Dictionary<Vector3, Vector3> a = new Dictionary<Vector3, Vector3>(), b = new Dictionary<Vector3, Vector3>();
        int[] t = m.triangles;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 f0 = Vector3.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]), f1 = Vector3.Cross(q[t[i + 1]] - q[t[i]], q[t[i + 2]] - q[t[i]]);
            for (int k = 0; k < 3; k++)
            {
                Vector3 key = v[t[i + k]];
                a.TryGetValue(key, out Vector3 s0); a[key] = s0 + f0;
                b.TryGetValue(key, out Vector3 s1); b[key] = s1 + f1;
            }
        }
        for (int i = 0; i < v.Length; i++)
        {
            if (!a.TryGetValue(v[i], out Vector3 s0) || !b.TryGetValue(v[i], out Vector3 s1) || (s0.normalized - s1.normalized).sqrMagnitude < 1e-6f) continue;
            Quaternion turn = Quaternion.FromToRotation(toMesh.MultiplyVector(s0), toMesh.MultiplyVector(s1));
            dn[i] = Quaternion.Slerp(Quaternion.identity, turn, 0.8f) * n[i] - n[i];
        }
        m.AddBlendShapeFrame(name, 100f, dv, dn, null);
    }

    private static float WeightOf(BoneWeight b, int bone)
    {
        float w = 0f;
        if (b.boneIndex0 == bone) w += b.weight0;
        if (b.boneIndex1 == bone) w += b.weight1;
        if (b.boneIndex2 == bone) w += b.weight2;
        if (b.boneIndex3 == bone) w += b.weight3;
        return w;
    }

    /// <summary>Number of the connected part each vertex belongs to (vertices at the same place count as connected).</summary>
    private static int[] Parts(Mesh mesh)
    {
        Vector3[] v = mesh.vertices;
        int[] parent = new int[v.Length];
        Dictionary<Vector3, int> at = new Dictionary<Vector3, int>();
        for (int i = 0; i < v.Length; i++)
        {
            parent[i] = i;
            if (at.TryGetValue(v[i], out int j)) parent[i] = j; else at[v[i]] = i;
        }
        int Root(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        int[] t = mesh.triangles;
        for (int i = 0; i < t.Length; i += 3)
        {
            parent[Root(t[i + 1])] = Root(t[i]);
            parent[Root(t[i + 2])] = Root(t[i]);
        }
        int[] r = new int[v.Length];
        for (int i = 0; i < r.Length; i++) r[i] = Root(i);
        return r;
    }
}
