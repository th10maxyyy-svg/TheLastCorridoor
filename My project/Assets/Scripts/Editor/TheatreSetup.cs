using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the film show of the first room as real scene objects ("Intro Theatre": film camera, lamps, light beam, projector sound,
/// the clown's places) and connects them with the screen, the video playlist and the opening cinematic.
/// Menu: Tools > The Last Corridor > Intro > Set Up Film Room. Running it again only updates the objects.
/// </summary>
public static class TheatreSetup
{
    private const string Folder = "Assets/Models/Theatre";

    [MenuItem("Tools/The Last Corridor/Intro/Set Up Film Room")]
    public static void RunMenu() => Debug.Log(Run());

    public static string Run()
    {
        VideoPlaylist list = Object.FindAnyObjectByType<VideoPlaylist>(FindObjectsInactive.Include);
        IntroCinematicManager intro = Object.FindAnyObjectByType<IntroCinematicManager>(FindObjectsInactive.Include);
        PlayerController player = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
        GameObject projector = GameObject.Find("FilmProjector");
        if (list == null || intro == null || player == null || projector == null) return "not found: list=" + list + " intro=" + intro + " player=" + player + " projector=" + projector;
        Directory.CreateDirectory(Folder);
        Renderer cloth = list.GetComponent<Renderer>();

        // ---- materials and the picture of the film camera
        Material film = Asset(Folder + "/TLC_OldFilm.mat", () => new Material(Shader.Find("TLC/Old Film")));
        film.SetFloat("_Old", 0.85f);
        Material air = Asset(Folder + "/TLC_LightBeam.mat", () => new Material(Shader.Find("TLC/Light Beam")));
        air.SetFloat("_Strength", 0.011f);
        RenderTexture picture = Asset(Folder + "/FilmPicture.renderTexture", () => new RenderTexture(640, 360, 16, RenderTextureFormat.ARGB32) { name = "FilmPicture" });
        // the screen itself is a real cloth on a stand again; the film is thrown on its white part (before, the whole stand was the
        // film: only a cut-off half of every video could be seen)
        Undo.RecordObject(cloth, "Film room");
        cloth.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Abandoned_Asylum/Materials/ProjectorCloth.mat");

        // ---- the objects
        TheatreFilm t = Object.FindAnyObjectByType<TheatreFilm>(FindObjectsInactive.Include);
        if (t == null) { GameObject g = new GameObject("Intro Theatre"); Undo.RegisterCreatedObjectUndo(g, "Film room"); t = g.AddComponent<TheatreFilm>(); }
        t.gameObject.SetActive(true);
        t.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Bounds stand = cloth.bounds;
        Bounds screen = new Bounds(new Vector3(stand.center.x, stand.max.y - 1.4f, stand.center.z + 0.035f), new Vector3(4.72f, 2.655f, 0.01f));   // 16:9 on the white cloth
        Bounds box = projector.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        Vector3 me = player.transform.position;
        float floor = me.y - 0.98f;
        foreach (RaycastHit h in Physics.RaycastAll(me, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            if (!h.transform.IsChildOf(player.transform)) { floor = h.point.y; break; }
        Vector3 lens = new Vector3(box.center.x, box.center.y + 0.12f, box.min.z - 0.02f);

        t.cloth = Picture(t.transform, screen, film);
        UnityEngine.Video.VideoPlayer vp = list.GetComponent<UnityEngine.Video.VideoPlayer>();
        Undo.RecordObject(vp, "Film room");
        vp.playOnAwake = false;
        vp.renderMode = UnityEngine.Video.VideoRenderMode.MaterialOverride;
        vp.targetMaterialRenderer = t.cloth;
        vp.targetMaterialProperty = "_MainTex";
        EditorUtility.SetDirty(vp);
        t.beam = Beam(t.transform, lens, screen, air);

        t.screenGlow = Lamp(t.transform, "Screen Glow", LightType.Spot, screen.center + new Vector3(0f, 0.25f, 0.5f), new Color(0.80f, 0.88f, 1f), 17f, 15f);
        t.screenGlow.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -0.18f, 1f));
        t.screenGlow.spotAngle = 135f; t.screenGlow.innerSpotAngle = 40f;
        t.screenGlow.shadows = LightShadows.Soft; t.screenGlow.shadowStrength = 0.85f;
        t.projectorLeak = Lamp(t.transform, "Projector Leak", LightType.Point, new Vector3(box.center.x + 0.1f, box.max.y - 0.25f, box.center.z + 0.15f), new Color(1f, 0.86f, 0.66f), 0.5f, 4.5f);

        Transform m = Child(t.transform, "Projector Motor", box.center);
        AudioSource s = m.GetComponent<AudioSource>(); if (s == null) s = m.gameObject.AddComponent<AudioSource>();
        s.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Theatre/Projector_Loop.wav");
        s.loop = true; s.playOnAwake = true; s.spatialBlend = 1f; s.minDistance = 0.8f; s.maxDistance = 14f; s.volume = 0.42f; s.dopplerLevel = 0f;
        t.motor = s;

        // ---- the last reel
        Transform fc = Child(t.transform, "Film Camera", new Vector3(me.x + 0.5f, floor + 2.15f, me.z + 3.0f));
        fc.rotation = Quaternion.LookRotation(new Vector3(me.x + 0.15f, floor + 1.12f, me.z - 0.8f) - fc.position);
        Camera cam = fc.GetComponent<Camera>(); if (cam == null) cam = fc.gameObject.AddComponent<Camera>();
        cam.targetTexture = picture; cam.fieldOfView = 38f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 30f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.depth = -10; cam.enabled = false;
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false; data.renderShadows = true; data.antialiasing = AntialiasingMode.None;
        t.filmCamera = cam; t.filmPicture = picture;
        t.filmLamp = Lamp(fc, "Film Lamp", LightType.Spot, fc.position + Vector3.up * 0.25f, new Color(1f, 0.95f, 0.85f), 7f, 9f);
        t.filmLamp.transform.rotation = fc.rotation; t.filmLamp.spotAngle = 62f; t.filmLamp.innerSpotAngle = 20f; t.filmLamp.enabled = false;

        // ---- the clown's places
        t.besideScreen = Child(t.transform, "Clown Beside Screen", new Vector3(screen.max.x + 0.55f, floor, screen.max.z + 0.9f));
        t.walkFrom = Child(t.transform, "Clown Walk From", new Vector3(me.x + 3.9f, floor, me.z - 0.35f));
        t.besidePlayer = Child(t.transform, "Clown Beside Player", new Vector3(me.x + 0.82f, floor, me.z - 0.12f));
        t.whisper = Voice("Joker_Intro_Hide"); t.counting = Voice("Joker_Intro_Count");

        // ---- connections
        Undo.RecordObject(list, "Film room"); Undo.RecordObject(intro, "Film room");
        list.theatre = t; intro.theatre = t;
        list.startAt = new[] { 1.4f, 6.8f, 0f };        // the face in the dark | "What can you tell us about the incident in Room 24?" | the tunnel
        list.runFor = new[] { 12.5f, 20f, 11.5f };
        intro.maxLookAngleH = 20f; intro.maxLookAngleV = 12f; intro.lookSmoothness = 2f;
        EditorUtility.SetDirty(t); EditorUtility.SetDirty(list); EditorUtility.SetDirty(intro);
        EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
        AssetDatabase.SaveAssets();
        return "film room ok: floor=" + floor.ToString("F2") + " lens=" + lens + " videos=" + string.Join(",", list.videos.Select(v => v != null ? v.name : "-")) + " voices=" + t.whisper + "," + t.counting;
    }

    private static AudioClip Voice(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Joker/Voice/" + name + ".ogg");

    private static T Asset<T>(string path, System.Func<T> make) where T : Object
    {
        T a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null) { a = make(); AssetDatabase.CreateAsset(a, path); }
        EditorUtility.SetDirty(a);
        return a;
    }

    private static Transform Child(Transform parent, string name, Vector3 at)
    {
        Transform c = parent.Find(name);
        if (c == null) { c = new GameObject(name).transform; c.SetParent(parent, false); }
        c.position = at;
        return c;
    }

    private static Light Lamp(Transform parent, string name, LightType type, Vector3 at, Color color, float intensity, float range)
    {
        Transform c = Child(parent, name, at);
        Light l = c.GetComponent<Light>(); if (l == null) l = c.gameObject.AddComponent<Light>();
        l.type = type; l.color = color; l.intensity = intensity; l.range = range; l.lightmapBakeType = LightmapBakeType.Realtime; l.shadows = LightShadows.None;
        return l;
    }

    /// <summary>The place where the film falls on the cloth (seen from the chairs: left = +X).</summary>
    private static Renderer Picture(Transform parent, Bounds s, Material mat)
    {
        Mesh mesh = Asset(Folder + "/FilmPictureQuad.asset", () => new Mesh());
        mesh.Clear(); mesh.name = "FilmPictureQuad";
        mesh.vertices = new[] { new Vector3(s.max.x, s.min.y, s.max.z), new Vector3(s.max.x, s.max.y, s.max.z), new Vector3(s.min.x, s.max.y, s.max.z), new Vector3(s.min.x, s.min.y, s.max.z) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        mesh.normals = Enumerable.Repeat(Vector3.forward, 4).ToArray();
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        Transform t = Child(parent, "Film Picture", Vector3.zero);
        MeshFilter f = t.GetComponent<MeshFilter>(); if (f == null) f = t.gameObject.AddComponent<MeshFilter>();
        MeshRenderer r = t.GetComponent<MeshRenderer>(); if (r == null) r = t.gameObject.AddComponent<MeshRenderer>();
        f.sharedMesh = mesh; r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return r;
    }

    /// <summary>Slices of the light cone from the lens to the screen, close together near the lens.</summary>
    private static Renderer Beam(Transform parent, Vector3 lens, Bounds screen, Material mat)
    {
        const int n = 16;
        Vector3[] v = new Vector3[n * 4]; Vector3[] uv = new Vector3[n * 4]; int[] tri = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            float k = Mathf.Pow((i + 0.6f) / n, 1.5f);
            Vector3 c = Vector3.Lerp(lens, new Vector3(screen.center.x, screen.center.y, screen.max.z + 0.15f), k);
            float w = Mathf.Lerp(0.05f, screen.extents.x * 1.05f, k), h = Mathf.Lerp(0.05f, screen.extents.y * 1.05f, k);
            for (int q = 0; q < 4; q++)
            {
                float x = q == 1 || q == 2 ? 1f : 0f, y = q >= 2 ? 1f : 0f;
                v[i * 4 + q] = c + new Vector3((x * 2f - 1f) * w, (y * 2f - 1f) * h, 0f);
                uv[i * 4 + q] = new Vector3(x, y, k);
            }
            int b = i * 4, o = i * 6;
            tri[o] = b; tri[o + 1] = b + 1; tri[o + 2] = b + 2; tri[o + 3] = b; tri[o + 4] = b + 2; tri[o + 5] = b + 3;
        }
        Mesh mesh = Asset(Folder + "/LightBeam.asset", () => new Mesh());
        mesh.Clear(); mesh.name = "LightBeam"; mesh.vertices = v; mesh.SetUVs(0, uv); mesh.triangles = tri; mesh.RecalculateBounds();
        Transform t = Child(parent, "Light Beam", Vector3.zero);
        MeshFilter f = t.GetComponent<MeshFilter>(); if (f == null) f = t.gameObject.AddComponent<MeshFilter>();
        MeshRenderer r = t.GetComponent<MeshRenderer>(); if (r == null) r = t.gameObject.AddComponent<MeshRenderer>();
        f.sharedMesh = mesh; r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        return r;
    }

    /// <summary>The chair on which the player wakes up in front of the film ("Player Seat" + "Player Chair" under Intro Theatre).</summary>
    [MenuItem("The Last Corridor/Setup Theatre Seat")]
    public static string Seat()
    {
        TheatreFilm t = Object.FindAnyObjectByType<TheatreFilm>(FindObjectsInactive.Include);
        GameObject model = null;
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            if (r.name.StartsWith("ChairSchool") && Mathf.Abs(Mathf.DeltaAngle(r.transform.eulerAngles.y, 0f)) < 1f && Mathf.Abs(Mathf.DeltaAngle(r.transform.eulerAngles.x, 0f)) < 1f) { model = r.gameObject; break; }
        if (t == null || model == null) return "no theatre or no chair";
        foreach (string n in new[] { "Player Seat", "Player Chair" }) { Transform old = t.transform.Find(n); if (old != null) Undo.DestroyObjectImmediate(old.gameObject); }

        Vector3 at = new Vector3(23.05f, 0.03f, -6.3f), to = t.ScreenCentre - at; to.y = 0f;
        Quaternion face = Quaternion.LookRotation(to);
        GameObject seat = new GameObject("Player Seat");
        seat.transform.SetParent(t.transform, false);
        seat.transform.SetPositionAndRotation(at, face);

        GameObject chair = Object.Instantiate(model, t.transform);
        chair.name = "Player Chair";
        foreach (Collider c in chair.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        GameObjectUtility.SetStaticEditorFlags(chair, 0);
        chair.transform.rotation = face * Quaternion.Euler(0f, 180f, 0f);          // (the chairs of the room look to the screen at rotation 0)
        Bounds b = chair.GetComponent<MeshRenderer>().bounds;
        chair.transform.position += new Vector3(at.x, 0.03f, at.z) - new Vector3(b.center.x, b.min.y, b.center.z) - face * Vector3.forward * 0.10f;
        Undo.RegisterCreatedObjectUndo(seat, "Seat"); Undo.RegisterCreatedObjectUndo(chair, "Chair");
        t.seat = seat.transform; t.chair = chair.transform;
        EditorUtility.SetDirty(t);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(t.gameObject.scene);
        return "seat " + seat.transform.position + " chair " + chair.GetComponent<MeshRenderer>().bounds;
    }
}
