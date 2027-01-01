using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes the dead: bones and skeletons (from _Recovery/male.fbx, posed and made much lighter), corpses (from the PlayerDouble, posed,
/// with a wound, ribs and guts), blood. Result: meshes in Models/Gore, prefabs in Resources/Gore. May be run again at any time.
/// </summary>
public static class GoreSetup
{
    const string Models = "Assets/Models/Gore", Res = "Assets/Resources/Gore";
    static Material bone, boneOld, boneBurnt, guts, pool, poolOld, smear, drops, wax, flame;

    [MenuItem("Tools/Last Corridor/Build corpses and bones")]
    public static string Run()
    {
        Directory.CreateDirectory(Models); Directory.CreateDirectory(Res); AssetDatabase.Refresh();
        Shader flesh = Shader.Find("TLC/Flesh"), blood = Shader.Find("TLC/Blood");
        if (flesh == null || blood == null) return "shaders are missing";
        bone = Mat("TLC_Bone", flesh, m => { m.SetColor("_BaseColor", new Color(0.62f, 0.55f, 0.42f)); m.SetFloat("_Dirt", 0.8f); m.SetFloat("_Soak", 0.26f); m.SetFloat("_SoakScale", 9f); m.SetFloat("_Smoothness", 0.32f); });
        boneOld = Mat("TLC_Bone_Old", flesh, m => { m.SetColor("_BaseColor", new Color(0.50f, 0.43f, 0.31f)); m.SetFloat("_Dirt", 1f); m.SetFloat("_Soak", 0.02f); m.SetFloat("_Smoothness", 0.2f); });
        boneBurnt = Mat("TLC_Bone_Burnt", flesh, m => { m.SetColor("_BaseColor", new Color(0.3f, 0.26f, 0.2f)); m.SetFloat("_Dirt", 1f); m.SetFloat("_Char", 0.9f); });
        guts = Mat("TLC_Guts", flesh, m => { m.SetFloat("_Vein", 1f); m.SetFloat("_SoakScale", 9f); });
        pool = Mat("TLC_Blood_Pool", blood, m => { m.SetFloat("_Kind", 0f); });
        poolOld = Mat("TLC_Blood_Pool_Old", blood, m => { m.SetFloat("_Kind", 0f); m.SetFloat("_Old", 0.85f); m.SetFloat("_Seed", 3f); });
        smear = Mat("TLC_Blood_Smear", blood, m => { m.SetFloat("_Kind", 1f); m.SetFloat("_Old", 0.3f); });
        drops = Mat("TLC_Blood_Drops", blood, m => { m.SetFloat("_Kind", 2f); m.SetFloat("_Old", 0.3f); });
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        wax = Mat("TLC_Wax", lit, m => { m.SetColor("_BaseColor", new Color(0.72f, 0.64f, 0.48f)); m.SetFloat("_Smoothness", 0.45f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.10f, 0.05f, 0.015f)); });
        flame = Mat("TLC_Candle_Flame", Shader.Find("Universal Render Pipeline/Unlit"), m => m.SetColor("_BaseColor", new Color(5.5f, 2.6f, 0.75f)));

        Bones();
        Corpses(flesh);
        Candles();
        Flat("Blood_Pool", pool, 1.7f, 1.4f); Flat("Blood_Pool_Old", poolOld, 1.6f, 1.6f); Flat("Blood_Smear", smear, 0.6f, 2.2f); Flat("Blood_Drops", drops, 1.6f, 1.6f);
        OnWalls(blood);
        Material trail = AssetDatabase.LoadAssetAtPath<Material>(Res + "/TLC_Blood_Trail.mat");
        if (trail == null) { trail = new Material(blood); AssetDatabase.CreateAsset(trail, Res + "/TLC_Blood_Trail.mat"); }
        trail.SetFloat("_Kind", 4f); trail.SetFloat("_Old", 0.1f); EditorUtility.SetDirty(trail);
        Heart();
        AssetDatabase.SaveAssets();
        return "ok";
    }

    // ------------------------------------------------------------------ helpers
    static Material Mat(string name, Shader s, System.Action<Material> set)
    {
        string p = Models + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, p); }
        m.shader = s; set(m); EditorUtility.SetDirty(m);
        return m;
    }

    static Mesh Save(Mesh m, string name)
    {
        string p = Models + "/" + name + ".asset";
        m.name = name; m.RecalculateBounds();
        if (m.vertexCount > 1500) MeshLodUtility.GenerateMeshLods(m, 6);     // simpler versions of itself for the distance
        Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(p);
        if (old == null) { AssetDatabase.CreateAsset(m, p); return m; }
        old.Clear(); EditorUtility.CopySerialized(m, old); EditorUtility.SetDirty(old);
        return old;
    }

    static GameObject Part(Transform parent, string name, Mesh m, params Material[] mats)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = m;
        g.AddComponent<MeshRenderer>().sharedMaterials = mats;
        return g;
    }

    static void Prefab(GameObject g, string name)
    {
        // far away nobody sees him: not drawn
        LODGroup l = g.AddComponent<LODGroup>();
        l.SetLODs(new[] { new LOD(0.025f, g.GetComponentsInChildren<Renderer>()) }); l.RecalculateBounds();
        g.name = name;
        PrefabUtility.SaveAsPrefabAsset(g, Res + "/" + name + ".prefab");
        Object.DestroyImmediate(g);
    }

    /// <summary>All points inside one small cube become one point.</summary>
    static Mesh Lighter(Vector3[] v, Vector2[] uv, List<int> tri, float cell)
    {
        Dictionary<Vector3Int, int> map = new Dictionary<Vector3Int, int>();
        List<Vector3> sum = new List<Vector3>(); List<int> cnt = new List<int>(); List<Vector2> tex = new List<Vector2>();
        int At(int i)
        {
            Vector3 p = v[i];
            Vector3Int k = new Vector3Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell));
            if (!map.TryGetValue(k, out int n)) { n = sum.Count; map[k] = n; sum.Add(Vector3.zero); cnt.Add(0); tex.Add(uv != null && uv.Length > i ? uv[i] : Vector2.zero); }
            sum[n] += p; cnt[n]++;
            return n;
        }
        List<int> t = new List<int>(); HashSet<(int, int, int)> had = new HashSet<(int, int, int)>();
        for (int i = 0; i < tri.Count; i += 3)
        {
            int a = At(tri[i]), b = At(tri[i + 1]), c = At(tri[i + 2]);
            if (a == b || b == c || a == c) continue;
            int lo = Mathf.Min(a, Mathf.Min(b, c)), hi = Mathf.Max(a, Mathf.Max(b, c));
            if (!had.Add((lo, a + b + c - lo - hi, hi))) continue;
            t.Add(a); t.Add(b); t.Add(c);
        }
        Mesh m = new Mesh { indexFormat = sum.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        m.SetVertices(sum.Select((p, i) => p / cnt[i]).ToList()); m.SetUVs(0, tex); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // ------------------------------------------------------------------ the skeleton
    class Skel
    {
        public GameObject g; public SkinnedMeshRenderer r; public Dictionary<string, Transform> b = new Dictionary<string, Transform>();
        int[] main; int[] tri;
        public Skel()
        {
            g = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Recovery/male.fbx"), Vector3.zero, Quaternion.identity);
            r = g.GetComponentInChildren<SkinnedMeshRenderer>();
            foreach (Transform t in g.GetComponentsInChildren<Transform>()) b[t.name] = t;
            main = r.sharedMesh.boneWeights.Select(w => w.boneIndex0).ToArray(); tri = r.sharedMesh.triangles;
        }
        public void Turn(string bone, float x, float y, float z) { b[bone].rotation = Quaternion.Euler(x, y, z) * b[bone].rotation; }
        /// <summary>Metres; only the bones for which 'keep' says yes.</summary>
        public Mesh Bake(System.Func<string, bool> keep, float cell)
        {
            Mesh m = new Mesh(); r.BakeMesh(m, true);                                   // (true = the points still need the scale of the object)
            float k = 1.78f / 18.66f;
            Vector3[] v = m.vertices; Matrix4x4 to = r.transform.localToWorldMatrix;
            for (int i = 0; i < v.Length; i++) v[i] = to.MultiplyPoint3x4(v[i]) * k;
            List<int> t = new List<int>();
            string[] n = r.bones.Select(q => q != null ? q.name : "").ToArray();
            for (int i = 0; i < tri.Length; i += 3) if (keep == null || keep(n[main[tri[i]]])) { t.Add(tri[i]); t.Add(tri[i + 1]); t.Add(tri[i + 2]); }
            return Lighter(v, null, t, cell);
        }
        public Vector3 P(string bone) => b[bone].position * (1.78f / 18.66f);
        public void End() => Object.DestroyImmediate(g);
    }

    static bool IsSkull(string n) => n == "head" || n == "lowerJaw";
    static bool IsRibs(string n) => n == "chest" || n.StartsWith("t1") || n.EndsWith("Scapula") || n.EndsWith("Clavicle") || n.EndsWith("Collar");
    static bool IsSpine(string n) => n.Length == 2 && (n[0] == 'l' || n[0] == 'c') && char.IsDigit(n[1]) || n == "abdomen" || n == "neck";
    static bool IsHip(string n) => n == "hip";
    static bool IsLeg(string n) => n.EndsWith("Thigh") || n.EndsWith("Femur") || n.EndsWith("Shin") || n.EndsWith("Patella") || n.EndsWith("Tibia") || n.EndsWith("Fibula") || n.EndsWith("Foot") || n.EndsWith("Toe") || n.Contains("MT");

    static void Bones()
    {
        // at the table
        Skel s = new Skel(); Sit(s); Arms(s, 28f, 82f, 14f); s.Turn("abdomen", 8, 0, 0); s.Turn("neck", 4, 12, 0); s.Turn("head", 6, 18, 9); s.Turn("lowerJaw", 16, 0, 0);
        One(s, "Skeleton_Sit", bone, null, 0.0085f, true);
        s = new Skel(); Sit(s); Arms(s, 6f, 14f, 2f); s.Turn("abdomen", 14, 0, 4); s.Turn("chest", 10, 0, 3); s.Turn("neck", 26, 0, 0); s.Turn("head", 24, 6, -10); s.Turn("lowerJaw", 10, 0, 0);
        One(s, "Skeleton_Slump", boneOld, null, 0.0085f, true);
        // on the floor, against a wall: one leg stretched out, one knee up
        s = new Skel(); s.Turn("lThigh", -86, 0, 0); s.Turn("lThigh", 0, -16, 0); s.Turn("lShin", 5, 0, 0); s.Turn("lFoot", 0, -20, 0);
        s.Turn("rThigh", -124, 0, 0); s.Turn("rThigh", 0, 12, 0); s.Turn("rShin", 96, 0, 0); s.Turn("rFoot", 26, 0, 0);
        Arms(s, 2f, 10f, 2f); s.Turn("rShldr", -48, 0, 0); s.Turn("abdomen", -8, 0, -5); s.Turn("chest", 12, 0, -4); s.Turn("neck", 24, 0, 0); s.Turn("head", 22, 8, 14); s.Turn("lowerJaw", 14, 0, 0);
        One(s, "Skeleton_Slump_Floor", boneOld, null, 0.0085f, true);
        // he laughs, his arm on the back of the chair
        s = new Skel(); Sit(s); Arms(s, 20f, 70f, 10f); s.Turn("abdomen", -10, 0, 0); s.Turn("neck", -14, 0, 0); s.Turn("head", -22, -8, 12); s.Turn("lowerJaw", 30, 0, 0); s.Turn("rShldr", -35, 0, 20);
        One(s, "Skeleton_Laugh", bone, null, 0.0085f, true);
        // on his back
        s = new Skel(); s.b["hip"].root.rotation = Quaternion.Euler(-90, 0, 0); s.Turn("head", 0, 0, 34); s.Turn("lowerJaw", -20, 0, 0); s.Turn("lShldr", 0, 55, 0); s.Turn("rShldr", 0, 25, 0); s.Turn("rThigh", 0, -14, 0); s.Turn("lThigh", 0, 12, 0); s.Turn("lForeArm", 0, -60, 0);
        One(s, "Skeleton_Lie", boneOld, null, 0.0085f, false);
        // the partner for his waltz: no legs
        s = new Skel(); Arms(s, 0, 0, 0); s.Turn("rShldr", 0, 0, 84); s.Turn("rForeArm", -40, 0, 6); s.Turn("lShldr", -62, 0, -18); s.Turn("lForeArm", -30, 0, 0); s.Turn("neck", -8, 0, 8); s.Turn("head", -10, 0, 14); s.Turn("lowerJaw", 20, 0, 0);
        One(s, "Skeleton_Partner", bone, n => !IsLeg(n), 0.008f, false);

        // single bones and a heap of them
        s = new Skel();
        Mesh skull = Centre(s.Bake(IsSkull, 0.0065f)), ribs = Centre(s.Bake(n => IsRibs(n) || n.StartsWith("l") && IsSpine(n), 0.008f)), hip = Centre(s.Bake(n => IsHip(n) || n.StartsWith("l") && IsSpine(n), 0.009f)),
             thigh = Centre(s.Bake(n => n == "rThigh" || n == "rFemur", 0.009f)), shin = Centre(s.Bake(n => n == "rShin" || n == "rTibia" || n == "rFibula", 0.009f)),
             arm = Centre(s.Bake(n => n == "rShldr" || n == "rHumerus", 0.009f)), hand = Centre(s.Bake(n => n[0] == 'r' && (n.Contains("Hand") || n.Contains("Thumb") || n.Contains("Pinky") || n.Contains("Ring") || n.Contains("Mid") || n.Contains("Index") || n.Contains("ForeArm") || n.Contains("Ulna") || n.Contains("Radius")) && !n.Contains("Toe"), 0.006f));
        s.End();
        Mesh[] all = { skull, ribs, hip, thigh, shin, arm, hand }; string[] names = { "Skull", "Ribs", "Pelvis", "Femur", "Tibia", "Humerus", "Hand" };
        for (int i = 0; i < all.Length; i++) { all[i] = Save(all[i], "Bone_" + names[i]); GameObject g = new GameObject(); Lay(Part(g.transform, "Bone", all[i], bone).transform, i == 0 ? Quaternion.identity : Quaternion.Euler(0, 0, 90)); Prefab(g, "Bone_" + names[i]); }
        for (int k = 0; k < 2; k++)
        {
            Random.InitState(40 + k);
            GameObject g = new GameObject(); Material m = k == 0 ? bone : boneOld;
            int[] what = k == 0 ? new[] { 1, 0, 3, 3, 4, 5, 6, 2, 4, 6 } : new[] { 0, 0, 3, 4, 1, 5, 3, 0, 6, 5, 4 };
            for (int i = 0; i < what.Length; i++)
            {
                Transform t = Part(g.transform, names[what[i]], all[what[i]], m).transform;
                bool longBone = what[i] >= 3;
                Lay(t, longBone ? Quaternion.Euler(Random.Range(-9f, 9f), Random.Range(0f, 360f), 90f + Random.Range(-9f, 9f)) : what[i] == 1 ? Quaternion.Euler(-80f + Random.Range(-14f, 14f), Random.Range(0f, 360f), 0f) : Quaternion.Euler(Random.Range(-40f, 25f), Random.Range(0f, 360f), Random.Range(-35f, 35f)));
                Vector2 c = Random.insideUnitCircle * (i < 3 ? 0.22f : 0.52f);
                t.localPosition += new Vector3(c.x, i < 4 ? 0f : Random.Range(0f, 0.05f), c.y);
            }
            Prefab(g, k == 0 ? "Bones_Fresh" : "Bones_Old");
        }
    }

    static void Sit(Skel s)
    {
        foreach (string a in new[] { "l", "r" }) { float o = a == "r" ? 1f : -1f; s.Turn(a + "Thigh", -88, 0, 0); s.Turn(a + "Thigh", 0, 7f * o, 0); s.Turn(a + "Shin", 84, 0, 0); s.Turn(a + "Foot", 4, 0, 0); }
    }

    /// <summary>Upper arms: degrees forward; lower arms: degrees forward; hands to the middle.</summary>
    static void Arms(Skel s, float up, float low, float inwards)
    {
        foreach (string a in new[] { "l", "r" })
        {
            float o = a == "r" ? 1f : -1f;
            s.Turn(a + "Shldr", 0, 0, -29f * o); s.Turn(a + "Shldr", -up, 0, 0);
            s.Turn(a + "ForeArm", up - low, 0, 0); s.Turn(a + "ForeArm", 0, -inwards * o, 0);
        }
    }

    static void One(Skel s, string name, Material m, System.Func<string, bool> keep, float cell, bool seat)
    {
        Mesh k = s.Bake(keep, cell); Vector3 hip = s.P("hip"); s.End();
        Vector3[] v = k.vertices; Vector3 off = seat ? new Vector3(hip.x, k.bounds.min.y, hip.z) : new Vector3(k.bounds.center.x, k.bounds.min.y, k.bounds.center.z);
        for (int i = 0; i < v.Length; i++) v[i] -= off;
        k.vertices = v; k = Save(k, name);
        GameObject g = new GameObject(); Part(g.transform, "Bones", k, m); Prefab(g, name);
    }

    static Mesh Centre(Mesh m) { Vector3 c = m.bounds.center; m.vertices = m.vertices.Select(p => p - c).ToArray(); m.RecalculateBounds(); return m; }

    /// <summary>Turned like this and lying on the floor.</summary>
    static void Lay(Transform t, Quaternion q)
    {
        t.localRotation = q;
        float low = t.GetComponent<MeshFilter>().sharedMesh.vertices.Min(p => (q * p).y);
        t.localPosition = Vector3.up * -low;
    }

    // ------------------------------------------------------------------ corpses
    static void Corpses(Shader flesh)
    {
        Corpse(flesh, "Corpse_Open", "Victim On Back", 0.97f, true, new Color(0.60f, 0.62f, 0.58f), 0.42f, false);
        Corpse(flesh, "Corpse_FaceDown", "Victim Face Down", 0.97f, false, new Color(0.44f, 0.47f, 0.50f), 0.50f, true);
        Corpse(flesh, "Corpse_Haul", "Victim On Back", 0.97f, true, new Color(0.50f, 0.50f, 0.47f), 0.46f, true);
        Corpse(flesh, "Corpse_Slumped", "Victim Slumped", 0.97f, true, new Color(0.55f, 0.52f, 0.45f), 0.46f, false);
    }

    static void Corpse(Shader flesh, string name, string pose, float at, bool open, Color cloth, float soak, bool hair)
    {
        GameObject d = Object.Instantiate(Resources.Load<GameObject>("PlayerDouble"), Vector3.zero, Quaternion.identity);
        Animator an = d.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        an.Rebind(); an.Play(pose, 0, at); an.Update(0.001f); an.Update(0f);
        Vector3 B(HumanBodyBones b) => an.GetBoneTransform(b).position;
        // dead men lie heavy: hands and feet on the floor
        float ground = 99f;
        foreach (SkinnedMeshRenderer r in d.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (r.name == "Bottoms" || r.name == "Tops") { Mesh b = new Mesh(); r.BakeMesh(b, true); ground = Mathf.Min(ground, b.vertices.Min(p => r.transform.TransformPoint(p).y)); }
        void Drop(HumanBodyBones a, HumanBodyBones e, float h)
        {
            Transform t = an.GetBoneTransform(a), end = an.GetBoneTransform(e); Vector3 v = end.position - t.position; float len = v.magnitude, y = Mathf.Clamp(ground + h - t.position.y, -len * 0.98f, len * 0.98f);
            Vector3 flat = Vector3.ProjectOnPlane(v, Vector3.up).normalized; Quaternion keep = end.rotation;
            t.rotation = Quaternion.FromToRotation(v, flat * Mathf.Sqrt(len * len - y * y) + Vector3.up * y) * t.rotation; end.rotation = Quaternion.Slerp(end.rotation, keep, 0.4f);
        }
        bool down = pose == "Victim Face Down";
        Drop(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftFoot, down ? 0.10f : 0.075f); Drop(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightFoot, down ? 0.10f : 0.075f);
        Drop(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand, 0.035f); Drop(HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand, 0.035f);
        if (name == "Corpse_Haul")
        {
            // somebody pulls him by the feet: legs straight and lifted, arms left behind
            for (int i = 0; i < 2; i++)
            {
                float o = i == 0 ? -1f : 1f;
                Transform u = an.GetBoneTransform(i == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg), k = an.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg), f = an.GetBoneTransform(i == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                float len = (k.position - u.position).magnitude + (f.position - k.position).magnitude;
                Vector3 want = new Vector3(o * 0.09f, ground + 0.36f, 0f), hipAt = u.position; Vector3 dir = new Vector3(want.x - hipAt.x, want.y - hipAt.y, 0f); dir.z = Mathf.Sqrt(Mathf.Max(0.01f, len * len - dir.sqrMagnitude));
                u.rotation = Quaternion.FromToRotation(k.position - u.position, dir) * u.rotation; k.rotation = Quaternion.FromToRotation(f.position - k.position, dir) * k.rotation;
                Transform a1 = an.GetBoneTransform(i == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm), a2 = an.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm), a3 = an.GetBoneTransform(i == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                // (one arm after the other, over the side: never through the head)
                Vector3 s1 = new Vector3(o * 0.75f, -0.10f, -0.65f).normalized, s2 = new Vector3(o * (i == 0 ? 0.15f : 0.45f), -0.06f, -1f).normalized;
                a1.rotation = Quaternion.FromToRotation(a2.position - a1.position, s1) * a1.rotation; a2.rotation = Quaternion.FromToRotation(a3.position - a2.position, s2) * a2.rotation;
            }
        }
        if (pose == "Victim Slumped") { Drop(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand, 0.17f); Drop(HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand, 0.17f); }
        if (pose == "Victim Slumped") foreach (HumanBodyBones b in new[] { HumanBodyBones.Neck, HumanBodyBones.Head }) { Transform t = an.GetBoneTransform(b); t.rotation = Quaternion.AngleAxis(27f, d.transform.right) * Quaternion.AngleAxis(7f, d.transform.forward) * t.rotation; }
        Vector3 hips = B(HumanBodyBones.Hips), neck = B(HumanBodyBones.Neck), sl = B(HumanBodyBones.LeftUpperArm), sr = B(HumanBodyBones.RightUpperArm), belly = B(HumanBodyBones.Spine), chest = B(HumanBodyBones.Chest);
        Vector3 up = (neck - hips).normalized, right = Vector3.ProjectOnPlane(sr - sl, up).normalized, front = Vector3.Cross(right, up).normalized;      // left-handed: right x up = forward
        GameObject g = new GameObject();

        // turn everything so that his spine is the z axis: then the wound is an egg along it
        float low = 99f;
        List<(string, Mesh, Material)> parts = new List<(string, Mesh, Material)>();
        Vector3 mid = Vector3.Lerp(belly, chest, 0.62f) + front * 0.105f;
        foreach (SkinnedMeshRenderer r in d.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (r.name == "Eyelashes" || (r.name == "Hair" && !hair)) continue;
            Mesh b = new Mesh(); r.BakeMesh(b, true);
            Matrix4x4 to = r.transform.localToWorldMatrix;
            Vector3[] v = b.vertices.Select(p => to.MultiplyPoint3x4(p)).ToArray();
            Mesh m;
            if (r.name == "Shoes" || r.name == "Eyes" || r.name == "Body") m = Lighter(v, b.uv, b.triangles.ToList(), r.name == "Body" ? 0.0062f : r.name == "Shoes" ? 0.013f : 0.005f);
            else { m = new Mesh(); m.vertices = v; m.uv = b.uv; m.triangles = b.triangles; m.RecalculateNormals(); m.RecalculateBounds(); }
            if (r.name == "Body" || r.name == "Tops") Smooth(m);
            if (r.name == "Bottoms" || r.name == "Tops") low = Mathf.Min(low, m.bounds.min.y);
            Material src = r.sharedMaterial;
            Material mat = Mat("TLC_" + name + "_" + r.name, flesh, k =>
            {
                k.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
                bool skin = r.name == "Body";
                k.SetColor("_BaseColor", skin ? new Color(0.60f, 0.63f, 0.60f) : r.name == "Tops" ? cloth : r.name == "Bottoms" ? cloth * 0.8f : r.name == "Eyes" ? new Color(0.75f, 0.75f, 0.7f) : new Color(0.35f, 0.33f, 0.3f));
                k.SetFloat("_Pale", skin ? 0.72f : r.name == "Tops" || r.name == "Bottoms" ? 0.9f : 0.4f);
                k.SetFloat("_Soak", r.name == "Eyes" ? 0f : skin ? soak * 0.5f : r.name == "Tops" ? soak * 0.8f : soak * 0.55f); k.SetFloat("_SoakScale", skin ? 9f : 6f);
                k.SetFloat("_Smoothness", skin ? 0.34f : r.name == "Eyes" ? 0.8f : 0.12f);
            });
            parts.Add((r.name, m, mat));
        }
        Object.DestroyImmediate(d);

        Quaternion toZ = Quaternion.Inverse(Quaternion.LookRotation(up, front));                         // spine -> z, belly -> y
        foreach ((string n, Mesh m, Material mat) in parts)
        {
            m.vertices = m.vertices.Select(p => toZ * (p - mid)).ToArray(); m.RecalculateNormals(); m.RecalculateBounds();
            if (open && (n == "Tops" || n == "Body")) { mat.SetVector("_Wound", new Vector4(0f, 0f, 0f, 1f)); mat.SetVector("_WoundSize", n == "Body" ? new Vector4(0.098f, 0.12f, 0.175f, 0) : new Vector4(0.112f, 0.13f, 0.20f, 0)); }
            Part(g.transform, n, Save(m, name + "_" + n), mat);
        }
        if (open)
        {
            // his ribs: the same skeleton, stretched to his size
            Skel s = new Skel(); Mesh ribs = s.Bake(n => IsRibs(n) && n != "t1" || IsSpine(n) && n[0] != 'c' && n != "neck", 0.0075f);
            Vector3 h2 = s.P("hip"), n2 = s.P("neck"); s.End();
            float k = (neck - hips).magnitude / (n2 - h2).magnitude;
            Vector3[] v = ribs.vertices;
            Vector3 hipZ = toZ * (hips - mid);
            for (int i = 0; i < v.Length; i++) { Vector3 p = (v[i] - h2) * k; v[i] = hipZ + new Vector3(p.x * 0.90f, p.z * 0.88f + 0.022f, p.y); }
            ribs.vertices = v; int[] t = ribs.triangles; ribs.triangles = t; ribs.RecalculateNormals();
            Part(g.transform, "Ribs", Save(ribs, name + "_Ribs"), bone);
            Part(g.transform, "Guts", Save(Tubes(name == "Corpse_Open"), name + "_Guts"), guts);
        }
        Quaternion back = Quaternion.Inverse(toZ);
        GameObject root = new GameObject(); g.transform.SetParent(root.transform, false); g.name = "Body";
        g.transform.localRotation = back; g.transform.localPosition = mid - Vector3.up * low;
        // the middle of the body is the middle of the prefab (seated: his seat)
        Vector3 off = open && name == "Corpse_Slumped" ? hips : mid; off.y = 0f;
        g.transform.localPosition -= off;
        Prefab(root, name);
    }

    /// <summary>Points at the same place get the same normal (no visible seams after the baking).</summary>
    static void Smooth(Mesh m) { m.RecalculateNormals(); }

    /// <summary>What comes out of him.</summary>
    static Mesh Tubes(bool spill)
    {
        Random.InitState(7);
        List<Vector3> path = new List<Vector3>();
        for (int i = 0; i < 34; i++)
        {
            float a = i * 1.9f, z = Mathf.Lerp(-0.155f, 0.02f, Mathf.Repeat(i * 0.31f, 1f));
            path.Add(new Vector3(Mathf.Cos(a) * 0.066f + Random.Range(-0.012f, 0.012f), -0.045f + 0.034f * Mathf.Sin(a * 0.7f) + (i > 20 ? 0.018f : 0f), z + Random.Range(-0.016f, 0.016f)));
        }
        if (spill) foreach (Vector3 p in new[] { new Vector3(0.10f, 0.022f, -0.09f), new Vector3(0.165f, -0.02f, -0.10f), new Vector3(0.20f, -0.10f, -0.07f), new Vector3(0.235f, -0.205f, -0.05f), new Vector3(0.31f, -0.218f, -0.10f), new Vector3(0.34f, -0.218f, -0.20f), new Vector3(0.27f, -0.217f, -0.24f), new Vector3(0.25f, -0.212f, -0.15f), new Vector3(0.33f, -0.196f, -0.13f), new Vector3(0.40f, -0.217f, -0.05f) }) path.Add(p);
        const int sides = 9, per = 6;
        List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<int> t = new List<int>();
        Vector3 At(float u) { int i = Mathf.Clamp((int)u, 0, path.Count - 2); float f = u - i; Vector3 p0 = path[Mathf.Max(0, i - 1)], p1 = path[i], p2 = path[i + 1], p3 = path[Mathf.Min(path.Count - 1, i + 2)]; return 0.5f * (2f * p1 + (p2 - p0) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f * f + (3f * p1 - p0 - 3f * p2 + p3) * f * f * f); }
        int rings = (path.Count - 1) * per; Vector3 side = Vector3.right;
        for (int i = 0; i <= rings; i++)
        {
            float u = i / (float)per; Vector3 c = At(u), d = (At(Mathf.Min(u + 0.05f, path.Count - 1.001f)) - At(Mathf.Max(0f, u - 0.05f))).normalized;
            side = Vector3.ProjectOnPlane(side, d).normalized; Vector3 o = Vector3.Cross(d, side);
            float r = 0.0165f * (1f + 0.16f * Mathf.Sin(i * 1.7f) + 0.10f * Mathf.Sin(i * 0.6f)) * Mathf.Clamp01(Mathf.Min(i, rings - i) / 3f + 0.1f);
            for (int k = 0; k < sides; k++) { float a = k * Mathf.PI * 2f / sides; Vector3 q = side * Mathf.Cos(a) + o * Mathf.Sin(a); v.Add(c + q * r); n.Add(q); }
            if (i == rings) break;
            for (int k = 0; k < sides; k++) { int a = i * sides + k, b = i * sides + (k + 1) % sides; t.AddRange(new[] { a, b, a + sides, b, b + sides, a + sides }); }
        }
        Mesh m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
        return m;
    }

    /// <summary>A flat square on the floor (y is up; a wall needs a turn of 90 degrees).</summary>
    static void Flat(string name, Material m, float w, float l)
    {
        Mesh q = new Mesh { vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }, tangents = new[] { new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1) }, triangles = new[] { 0, 2, 1, 1, 2, 3 } };
        q = Save(q, "Flat");
        GameObject g = new GameObject(); GameObject p = Part(g.transform, "Blood", q, m); p.transform.localScale = new Vector3(w, 1f, l); p.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Prefab(g, name);
    }

    /// <summary>Blood on walls (uv up = up): hands that slid down, a splash that runs, and what the Director wrote with his finger.</summary>
    static void OnWalls(Shader blood)
    {
        for (int i = 0; i < 3; i++) { int k = i; Flat("Blood_Hand_" + (i + 1), Mat("TLC_Blood_Hand_" + (i + 1), blood, m => { m.SetFloat("_Kind", 5f); m.SetFloat("_Old", 0.35f); m.SetFloat("_Seed", 1f + 2.3f * k); }), 0.30f, 0.48f); }
        Flat("Blood_Wall", Mat("TLC_Blood_Wall", blood, m => { m.SetFloat("_Kind", 2f); m.SetFloat("_Run", 1f); m.SetFloat("_Old", 0.35f); m.SetFloat("_Seed", 2f); }), 1.5f, 1.5f);
        string p = Models + "/TLC_Blood_Writing.png"; TextureImporter t = AssetImporter.GetAtPath(p) as TextureImporter; if (t != null) { t.alphaIsTransparency = true; t.wrapMode = TextureWrapMode.Clamp; t.maxTextureSize = 1024; t.SaveAndReimport(); }
        Flat("Blood_Writing", Mat("TLC_Blood_Writing", blood, m => { m.SetFloat("_Kind", 3f); m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(p)); m.SetFloat("_Old", 0.7f); m.SetFloat("_Paint", 0.6f); m.SetFloat("_Run", 0.6f); m.SetFloat("_Seed", 6f); }), 1.9f, 0.95f);
    }
    /// <summary>Only the blood for the walls (menu; the rest stays as it is).</summary>
    public static void Walls() { Directory.CreateDirectory(Res); OnWalls(Shader.Find("TLC/Blood")); AssetDatabase.SaveAssets(); }

    /// <summary>"I saved you the heart."</summary>
    static void Heart()
    {
        const int n = 26, rows = 18; List<Vector3> v = new List<Vector3>(); List<int> t = new List<int>();
        for (int y = 0; y <= rows; y++) for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n, b = y * Mathf.PI / rows; Vector3 d = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a));
                float r = 0.047f * (1f + 0.13f * d.y - 0.20f * Mathf.Exp(-Mathf.Pow((d.x - 0.12f) * 5f, 2f)) * Mathf.Max(0f, d.z + 0.3f) * 0.6f + 0.05f * Mathf.PerlinNoise(d.x * 3f + 5f, d.z * 3f + d.y * 2f + 5f));
                v.Add(new Vector3(d.x * r * 1.0f, d.y * r * 1.32f - 0.012f * Mathf.Max(0f, -d.y), d.z * r * 0.86f));
            }
        for (int y = 0; y < rows; y++) for (int i = 0; i < n; i++) { int a = y * (n + 1) + i, b = a + 1, c = a + n + 1, e = c + 1; t.AddRange(new[] { a, b, c, b, e, c }); }
        void Pipe(Vector3 p0, Vector3 p1, Vector3 p2, float r0)
        {
            int s = v.Count; const int k = 10, m = 7;
            for (int j = 0; j <= m; j++) { float u = j / (float)m; Vector3 c = Vector3.Lerp(Vector3.Lerp(p0, p1, u), Vector3.Lerp(p1, p2, u), u), d = Vector3.Lerp(p1 - p0, p2 - p1, u).normalized, x = Vector3.Cross(d, Vector3.forward).normalized, z = Vector3.Cross(d, x); for (int i = 0; i < k; i++) { float a = i * Mathf.PI * 2f / k; v.Add(c + (x * Mathf.Cos(a) + z * Mathf.Sin(a)) * r0 * (1f - 0.15f * u)); } }
            for (int j = 0; j < m; j++) for (int i = 0; i < k; i++) { int a = s + j * k + i, b = s + j * k + (i + 1) % k; t.AddRange(new[] { a, a + k, b, b, a + k, b + k }); }
        }
        Pipe(new Vector3(0.008f, 0.045f, 0), new Vector3(0.010f, 0.095f, 0), new Vector3(0.048f, 0.088f, 0.006f), 0.0135f); Pipe(new Vector3(-0.018f, 0.045f, 0.006f), new Vector3(-0.022f, 0.078f, 0.008f), new Vector3(-0.047f, 0.084f, 0), 0.010f); Pipe(new Vector3(0.028f, 0.030f, -0.012f), new Vector3(0.045f, 0.055f, -0.016f), new Vector3(0.047f, 0.072f, -0.02f), 0.008f);
        Mesh h = new Mesh(); h.SetVertices(v); h.SetTriangles(t, 0); h.RecalculateNormals(); h = Save(h, "Heart");
        Material q = Mat("TLC_Heart", Shader.Find("TLC/Flesh"), m => { m.SetFloat("_Vein", 0.9f); m.SetFloat("_SoakScale", 14f); m.SetFloat("_Soak", 0.75f); if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.42f, 0.16f, 0.14f)); });
        GameObject g = new GameObject(); Part(g.transform, "Heart", h, q); Prefab(g, "Heart");
    }

    // ------------------------------------------------------------------ candles
    static void Candles()
    {
        Random.InitState(5);
        GameObject g = new GameObject();
        Mesh cyl = Wax();
        cyl = Save(cyl, "Candle"); Mesh fl = Save(Flame(), "Candle_Flame");
        Vector3[] at = { new Vector3(0, 0, 0), new Vector3(0.085f, 0, 0.03f), new Vector3(-0.05f, 0, 0.075f) }; float[] h = { 0.19f, 0.12f, 0.075f };
        for (int i = 0; i < 3; i++)
        {
            Transform c = Part(g.transform, "Candle", cyl, wax).transform; c.localPosition = at[i]; c.localScale = new Vector3(1f, h[i] / 0.15f, 1f); c.localRotation = Quaternion.Euler(0, i * 97f, 0);
            GameObject f = Part(g.transform, "Flame", fl, flame); f.transform.localPosition = at[i] + Vector3.up * (h[i] + 0.004f); f.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Light l = new GameObject("Candle Light").AddComponent<Light>(); l.transform.SetParent(g.transform, false); l.transform.localPosition = new Vector3(0, 0.30f, 0);
        l.type = LightType.Point; l.color = new Color(1f, 0.58f, 0.24f); l.intensity = 1.1f; l.range = 3.6f; l.shadows = LightShadows.None;
        g.AddComponent<CandleFlicker>();
        Prefab(g, "Candles");
    }

    static Mesh Wax()
    {
        const int n = 20, rows = 7; List<Vector3> v = new List<Vector3>(); List<int> t = new List<int>();
        for (int y = 0; y <= rows; y++) for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, k = y / (float)rows, run = Mathf.Max(0f, Mathf.PerlinNoise(i * 0.9f, 3f) - 0.35f);
                float r = 0.021f + run * 0.012f * Mathf.Sin(k * 3f) + (y == 0 ? 0.012f + run * 0.018f : 0f) - (y == rows ? 0.005f : 0f);
                v.Add(new Vector3(Mathf.Cos(a) * r, k * 0.15f + (y == rows ? (Mathf.PerlinNoise(i * 0.4f, 8f) - 0.5f) * 0.014f : 0f), Mathf.Sin(a) * r));
            }
        for (int y = 0; y < rows; y++) for (int i = 0; i < n; i++) { int a = y * n + i, b = y * n + (i + 1) % n; t.AddRange(new[] { a, a + n, b, b, a + n, b + n }); }
        int c = v.Count; v.Add(new Vector3(0, 0.141f, 0)); for (int i = 0; i < n; i++) t.AddRange(new[] { rows * n + i, c, rows * n + (i + 1) % n });
        Mesh m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); return m;
    }

    static Mesh Flame()
    {
        const int n = 8, rows = 6; List<Vector3> v = new List<Vector3>(); List<int> t = new List<int>();
        for (int y = 0; y <= rows; y++) for (int i = 0; i < n; i++) { float k = y / (float)rows, a = i * Mathf.PI * 2f / n, r = 0.0065f * Mathf.Sin(Mathf.Pow(k, 0.62f) * Mathf.PI) + 0.0004f; v.Add(new Vector3(Mathf.Cos(a) * r, k * 0.036f, Mathf.Sin(a) * r)); }
        for (int y = 0; y < rows; y++) for (int i = 0; i < n; i++) { int a = y * n + i, b = y * n + (i + 1) % n; t.AddRange(new[] { a, a + n, b, b, a + n, b + n }); }
        Mesh m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); return m;
    }
}
