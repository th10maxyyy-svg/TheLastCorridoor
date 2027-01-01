using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the things only the ending at the main gate needs (GateStage): the door cut into two leaves with their hinges, the white
/// morning outside, sun, dusty rays, smoke and embers. Menu: The Last Corridor / Setup Gate Scene
/// </summary>
public static class GateSceneSetup
{
    private const string Folder = "Assets/Models/GateScene";

    [MenuItem("The Last Corridor/Setup Gate Scene")]
    public static string Run()
    {
        EscapeCinematicManager esc = Object.FindAnyObjectByType<EscapeCinematicManager>(FindObjectsInactive.Include);
        DoorController door = null;
        foreach (DoorController d in Object.FindObjectsByType<DoorController>(FindObjectsInactive.Include)) if (d.name == "MainDoor") door = d;
        if (esc == null || door == null) return "no gate";
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();

        Transform old = null;
        foreach (GateStage g in Object.FindObjectsByType<GateStage>(FindObjectsInactive.Include)) old = g.transform;
        if (old != null) Object.DestroyImmediate(old.gameObject);

        Bounds b = door.GetComponent<MeshRenderer>().bounds;
        GameObject root = new GameObject("Gate Scene");
        root.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);          // on the threshold, blue arrow into the hall
        GateStage s = root.AddComponent<GateStage>();
        s.normalDoor = door.gameObject;

        // ---- the two leaves
        Mesh src = door.GetComponent<MeshFilter>().sharedMesh;
        Material[] mats = door.GetComponent<MeshRenderer>().sharedMaterials;
        float half = b.extents.x;
        s.leafLeft = Leaf(root.transform, "Leaf Left", src, door.transform, mats, -half, false);
        s.leafRight = Leaf(root.transform, "Leaf Right", src, door.transform, mats, half, true);

        // ---- the morning: a white wall of light a few metres outside
        Material white = Asset(Folder + "/Morning.mat", () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
        white.SetColor("_BaseColor", new Color(2.6f, 2.35f, 1.95f));
        s.daylight = Quad(root.transform, "Morning", new Vector3(0f, 2f, -2.6f), new Vector2(11f, 7.5f), white);

        // ---- light in the dusty air: slices that widen into the hall
        Material air = Asset(Folder + "/Gate Rays.mat", () => new Material(Shader.Find("TLC/Light Beam")));
        air.SetColor("_Color", new Color(1f, 0.9f, 0.72f)); air.SetFloat("_Strength", 0.12f);
        const int n = 18;
        Vector3[] v = new Vector3[n * 4]; Vector3[] uv = new Vector3[n * 4]; int[] tri = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            float k = (i + 0.4f) / n, w = Mathf.Lerp(1.0f, 1.75f, k), top = Mathf.Lerp(2.5f, 2.2f, k), low = Mathf.Lerp(0f, -0.4f, k);
            for (int q = 0; q < 4; q++)
            {
                float x = q == 1 || q == 2 ? 1f : 0f, y = q >= 2 ? 1f : 0f;
                v[i * 4 + q] = new Vector3((x * 2f - 1f) * w, Mathf.Lerp(low, top, y), k * 5.2f);
                uv[i * 4 + q] = new Vector3(x, y, k * 0.9f);
            }
            int c = i * 4, o = i * 6;
            tri[o] = c; tri[o + 1] = c + 1; tri[o + 2] = c + 2; tri[o + 3] = c; tri[o + 4] = c + 2; tri[o + 5] = c + 3;
        }
        Mesh beam = Asset(Folder + "/Gate Rays.asset", () => new Mesh());
        beam.Clear(); beam.name = "Gate Rays"; beam.vertices = v; beam.SetUVs(0, uv); beam.triangles = tri; beam.RecalculateBounds();
        s.rays = Piece(root.transform, "Rays", Vector3.zero, beam, air);

        // ---- sun and the light that fills the entrance
        s.sun = Lamp(root.transform, "Sun", LightType.Spot, new Vector3(0f, 2.9f, -2.2f), new Color(1f, 0.93f, 0.78f), 19f);
        s.sun.spotAngle = 74f; s.sun.innerSpotAngle = 40f; s.sun.shadows = LightShadows.Soft;
        s.sun.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -0.30f, 1f));
        s.fill = Lamp(root.transform, "Sky", LightType.Point, new Vector3(0f, 1.7f, 0.5f), new Color(1f, 0.95f, 0.86f), 8f);

        // ---- smoke and embers
        Texture2D puff = Puff();
        s.smoke = Particles(root.transform, "Smoke", puff, new Color(0.62f, 0.60f, 0.57f, 0.16f), false);
        s.embers = Particles(root.transform, "Embers", puff, new Color(1f, 0.45f, 0.12f, 1f), true);

        s.Use(false);
        SerializedObject so = new SerializedObject(esc);
        so.FindProperty("stage").objectReferenceValue = s;
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(root.scene);
        return "gate at " + root.transform.position + " half width " + half;
    }

    /// <summary>One half of the door (all triangles on that side of the middle), moved so that its hinge is the origin.</summary>
    private static Transform Leaf(Transform root, string name, Mesh src, Transform from, Material[] mats, float hinge, bool right)
    {
        Vector3[] p = src.vertices, nor = src.normals; Vector4[] tan = src.tangents; Vector2[] uv = src.uv;
        Matrix4x4 m = Matrix4x4.TRS(new Vector3(hinge, 0f, 0f), Quaternion.identity, Vector3.one).inverse * root.worldToLocalMatrix * from.localToWorldMatrix;
        List<Vector3> P = new List<Vector3>(), N = new List<Vector3>(); List<Vector4> T = new List<Vector4>(); List<Vector2> U = new List<Vector2>();
        Dictionary<int, int> map = new Dictionary<int, int>();
        Mesh mesh = Asset(Folder + "/" + name + ".asset", () => new Mesh());
        List<List<int>> sub = new List<List<int>>();
        for (int k = 0; k < src.subMeshCount; k++)
        {
            List<int> tri = new List<int>(); int[] t = src.GetTriangles(k);
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 mid = m.MultiplyPoint3x4((p[t[i]] + p[t[i + 1]] + p[t[i + 2]]) / 3f);
                if (mid.x + hinge > 0f != right) continue;
                for (int c = 0; c < 3; c++)
                {
                    if (!map.TryGetValue(t[i + c], out int id))
                    {
                        id = P.Count; map[t[i + c]] = id;
                        P.Add(m.MultiplyPoint3x4(p[t[i + c]])); N.Add(m.MultiplyVector(nor[t[i + c]]).normalized); U.Add(uv.Length > 0 ? uv[t[i + c]] : Vector2.zero);
                        if (tan.Length > 0) { Vector3 q = m.MultiplyVector(tan[t[i + c]]).normalized; T.Add(new Vector4(q.x, q.y, q.z, tan[t[i + c]].w)); }
                    }
                    tri.Add(id);
                }
            }
            sub.Add(tri);
        }
        mesh.Clear(); mesh.name = name; mesh.SetVertices(P); mesh.SetNormals(N); mesh.SetUVs(0, U); if (T.Count > 0) mesh.SetTangents(T);
        mesh.subMeshCount = sub.Count;
        for (int k = 0; k < sub.Count; k++) mesh.SetTriangles(sub[k], k);
        mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh);
        Renderer r = Piece(root, name, new Vector3(hinge, 0f, 0f), mesh, mats[0]);
        r.sharedMaterials = mats; r.shadowCastingMode = ShadowCastingMode.TwoSided; r.receiveShadows = true;
        return r.transform;
    }

    private static Renderer Quad(Transform root, string name, Vector3 at, Vector2 size, Material mat)
    {
        Mesh m = Asset(Folder + "/" + name + ".asset", () => new Mesh());
        m.Clear(); m.name = name; float x = size.x * 0.5f, y = size.y * 0.5f;
        m.vertices = new[] { new Vector3(x, -y, 0), new Vector3(x, y, 0), new Vector3(-x, y, 0), new Vector3(-x, -y, 0) };
        m.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }; m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.RecalculateNormals(); m.RecalculateBounds();
        return Piece(root, name, at, m, mat);
    }

    private static Renderer Piece(Transform root, string name, Vector3 at, Mesh mesh, Material mat)
    {
        GameObject g = new GameObject(name); g.transform.SetParent(root, false); g.transform.localPosition = at;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        return r;
    }

    private static Light Lamp(Transform root, string name, LightType type, Vector3 at, Color c, float range)
    {
        GameObject g = new GameObject(name); g.transform.SetParent(root, false); g.transform.localPosition = at;
        Light l = g.AddComponent<Light>(); l.type = type; l.color = c; l.range = range; l.intensity = 0f; l.shadows = LightShadows.None;
        return l;
    }

    private static Texture2D Puff()
    {
        string path = Folder + "/Puff.png";
        if (!File.Exists(path))
        {
            Texture2D t = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float r = new Vector2(x - 63.5f, y - 63.5f).magnitude / 63.5f;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 1.6f) * (0.55f + 0.75f * Mathf.PerlinNoise(x * 0.05f, y * 0.05f));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
                }
            File.WriteAllBytes(path, t.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            TextureImporter im = (TextureImporter)AssetImporter.GetAtPath(path); im.alphaIsTransparency = true; im.maxTextureSize = 128; im.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static ParticleSystem Particles(Transform root, string name, Texture2D tex, Color c, bool ember)
    {
        GameObject g = new GameObject(name); g.transform.SetParent(root, false);
        ParticleSystem p = g.AddComponent<ParticleSystem>();
        p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = p.main;
        main.playOnAwake = false; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = ember ? 90 : 60;
        main.startLifetime = ember ? new ParticleSystem.MinMaxCurve(0.4f, 1.1f) : new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
        main.startSpeed = ember ? new ParticleSystem.MinMaxCurve(0.4f, 1.6f) : new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
        main.startSize = ember ? new ParticleSystem.MinMaxCurve(0.008f, 0.022f) : new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = c; main.gravityModifier = ember ? -0.10f : -0.06f;
        var em = p.emission; em.rateOverTime = ember ? 46f : 20f;
        var sh = p.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.28f;
        var size = p.sizeOverLifetime; size.enabled = !ember; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.8f));
        var col = p.colorOverLifetime; col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(ember ? new Color(1f, 0.35f, 0.2f) : Color.white, 1f) }, new[] { new GradientAlphaKey(ember ? 1f : 0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        var noise = p.noise; noise.enabled = true; noise.strength = ember ? 0.7f : 0.25f; noise.frequency = 0.8f;
        Material m = Asset(Folder + "/" + name + ".mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
        m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", ember ? new Color(3f, 2.2f, 1.6f, 1f) : Color.white);
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", ember ? 2f : 0f); m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", ember ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        EditorUtility.SetDirty(m);
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
        return p;
    }

    private static T Asset<T>(string path, System.Func<T> make) where T : Object
    {
        T a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null) { a = make(); AssetDatabase.CreateAsset(a, path); }
        EditorUtility.SetDirty(a);
        return a;
    }
}
