#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// The scene behind the main menu, made from the level itself:
///   Joker_Actor.prefab     the joker without his AI
///   Menu Corridor.prefab   the long corridor of the ground floor (only what a camera at its west end can see)
/// and in "main menue": the swinging lamp, the chair, the water on the floor, his places, sounds, cameras (MenuShow).
/// The interface is built by MainMenuSetup. Menu: The Last Corridor > Setup Main Menu > ...
/// </summary>
public static class MenuRoomSetup
{
    private const string Actor = "Assets/Prefabs/Joker_Actor.prefab", Corridor = "Assets/Prefabs/Menu Corridor.prefab";
    private const string Level = "Assets/Scenes/neww.unity", Menu = "Assets/Scenes/main menue.unity";
    private const string Folder = "Assets/Models/Menu";
    private const string Props = "Assets/Abandoned_Asylum/Prefabs/";

    [MenuItem("The Last Corridor/Setup Main Menu/1 Copy joker and corridor from the level")]
    public static string FromLevel()
    {
        if (Application.isPlaying) return "playing";
        if (SceneManager.GetActiveScene().path != Level) EditorSceneManager.OpenScene(Level);
        MakeActor();
        return MakeCorridor();
    }

    private static void MakeActor()
    {
        EnemyAI enemy = Object.FindAnyObjectByType<EnemyAI>(FindObjectsInactive.Include);
        Scene preview = EditorSceneManager.NewPreviewScene();        // the level itself is not touched
        GameObject g = Object.Instantiate(enemy.gameObject);
        SceneManager.MoveGameObjectToScene(g, preview);
        g.name = "Joker_Actor";
        Transform body = g.GetComponentInChildren<SkinnedMeshRenderer>(true).transform.parent;
        float feet = -body.localPosition.y;
        foreach (string n in new[] { "Taser Sparks" }) { Transform t = g.transform.Find(n); if (t != null) Object.DestroyImmediate(t.gameObject); }
        foreach (System.Type t in new[] { typeof(JokerMind), typeof(JokerTorment), typeof(JokerBody), typeof(EnemyFootIK), typeof(EnemyHorrorFX), typeof(EnemyAI), typeof(NavMeshAgent), typeof(CapsuleCollider), typeof(AudioReverbZone), typeof(MeshRenderer), typeof(MeshFilter) })
            foreach (Component c in g.GetComponents(t)) Object.DestroyImmediate(c);
        AudioSource own = g.GetComponent<AudioSource>();
        if (own != null) { own.playOnAwake = false; own.clip = null; }
        foreach (Transform t in g.transform) t.localPosition += Vector3.up * feet;     // the origin is between his feet
        g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        g.SetActive(true);
        PrefabUtility.SaveAsPrefabAsset(g, Actor);
        EditorSceneManager.ClosePreviewScene(preview);
    }

    /// <summary>Only the look (mesh + materials) of everything that stands in the west half of the ground floor corridor.</summary>
    private static string MakeCorridor()
    {
        Bounds box = new Bounds();
        box.SetMinMax(new Vector3(-27f, -0.05f, 8.7f), new Vector3(14f, 3.6f, 16.2f));
        string[] skip = { "KitchenA", "KitchenStock", "HallUnderground", "OfficeA", "Fridge", "Cupboard", "PHBM", "TV_Retro", "Table_Bed", "Tap", "Sink", "Pot", "Fuse", "fuse", "VisitRoom_f", "GuardRoom_f", "Gatehouse_f" };
        GameObject root = new GameObject("Menu Corridor");
        int n = 0;
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            MeshFilter f = r.GetComponent<MeshFilter>();
            if (!r.enabled || f == null || f.sharedMesh == null || !r.bounds.Intersects(box) || skip.Any(s => r.name.StartsWith(s))) continue;
            GameObject g = new GameObject(r.name);
            g.transform.SetParent(root.transform, false);
            g.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
            g.transform.localScale = r.transform.lossyScale;
            g.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
            MeshRenderer m = g.AddComponent<MeshRenderer>();
            m.sharedMaterials = r.sharedMaterials; m.shadowCastingMode = r.shadowCastingMode;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
            n++;
        }
        PrefabUtility.SaveAsPrefabAsset(root, Corridor);
        Object.DestroyImmediate(root);
        return "corridor: " + n + " pieces";
    }

    // ------------------------------------------------------------------------------------------------ meshes
    private static T Asset<T>(string path, System.Func<T> make) where T : Object
    {
        T a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null) { a = make(); AssetDatabase.CreateAsset(a, path); }
        return a;
    }

    /// <summary>A ring-shaped surface: radius r[i] at height y[i].</summary>
    private static void Turn(Mesh m, float[] r, float[] y, int around, bool bothSides)
    {
        List<Vector3> v = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> tri = new List<int>();
        for (int i = 0; i < r.Length; i++)
            for (int k = 0; k <= around; k++)
            {
                float a = k * Mathf.PI * 2f / around;
                v.Add(new Vector3(Mathf.Cos(a) * r[i], y[i], Mathf.Sin(a) * r[i])); uv.Add(new Vector2(k / (float)around, i / (r.Length - 1f)));
            }
        for (int i = 0; i < r.Length - 1; i++)
            for (int k = 0; k < around; k++)
            {
                int a = i * (around + 1) + k, b = a + around + 1;
                tri.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                if (bothSides) tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        m.Clear(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        EditorUtility.SetDirty(m);
    }

    private static GameObject Child(Transform parent, string name, Vector3 at)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = at;
        return g;
    }

    private static Renderer Piece(Transform parent, string name, Vector3 at, Mesh mesh, Material mat, bool shadow)
    {
        GameObject g = Child(parent, name, at);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return r;
    }

    private static Light Spot(Transform parent, string name, Vector3 from, Vector3 to, Color c, float power, float range, float angle, LightShadows s)
    {
        Light l = Child(parent, name, from).AddComponent<Light>();
        l.transform.rotation = Quaternion.LookRotation(to - from);
        l.type = LightType.Spot; l.color = c; l.intensity = power; l.range = range; l.spotAngle = angle; l.innerSpotAngle = angle * 0.4f; l.shadows = s;
        return l;
    }

    private static AudioSource Sound(Transform parent, string name, Vector3 at, string clip, float volume, bool loop, float space)
    {
        AudioSource a = Child(parent, name, at).AddComponent<AudioSource>();
        a.clip = clip == null ? null : Clip(clip); a.volume = volume; a.loop = loop; a.playOnAwake = loop && name != "Music" && name != "Lamp Buzz"; a.spatialBlend = space;
        a.minDistance = 1.5f; a.maxDistance = 30f;
        return a;
    }

    private static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/HorrorAudio/" + name + ".ogg");

    // ------------------------------------------------------------------------------------------------ the scene
    [MenuItem("The Last Corridor/Setup Main Menu/2 Build the menu scene")]
    public static string Run()
    {
        if (Application.isPlaying) return "playing";
        if (SceneManager.GetActiveScene().path != Menu) EditorSceneManager.OpenScene(Menu);
        Scene scene = SceneManager.GetActiveScene();
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Models", "Menu");

        // the old room stays in the scene for reference, but is switched off and never goes into the build
        foreach (string n in new[] { "3d mm desighn", "3d mm desighn (1)", "Menu Stalker", "Statue Lamp", "Moonlight 1", "Moonlight 2", "introstartpoint", "Canvas" })
            foreach (GameObject g in scene.GetRootGameObjects().Where(x => x.name == n)) { g.SetActive(false); g.tag = "EditorOnly"; g.name = "(old) " + n; }
        foreach (GameObject g in scene.GetRootGameObjects().Where(x => x.name == "Menu Scene")) Object.DestroyImmediate(g);

        Transform root = new GameObject("Menu Scene").transform;
        MenuShow show = root.gameObject.AddComponent<MenuShow>();
        GameObject corridor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Corridor), scene);
        corridor.transform.SetParent(root, false);

        // he sits right of the middle; the list stands on the left
        Vector3 sit = new Vector3(-18.6f, 0f, 11.95f);
        Vector3 eye = new Vector3(-22.75f, 1.02f, 12.75f);

        // ------ chair
        GameObject chair = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Props + "ChairSchool.prefab"), scene);
        chair.name = "His Chair";
        chair.transform.SetParent(root, false);
        chair.transform.localScale *= 1.12f;
        chair.transform.rotation = Quaternion.identity;
        Vector3 toEye = eye - sit; toEye.y = 0f;
        Quaternion facing = Quaternion.LookRotation(toEye) * Quaternion.Euler(0f, 9f, 0f);       // not quite straight to you
        // (which way the chair looks is found from its back rest: the high part of the mesh)
        MeshFilter cf = chair.GetComponentInChildren<MeshFilter>();
        Vector3 high = Vector3.zero, low = Vector3.zero; int nh = 0, nl = 0;
        float top = cf.sharedMesh.vertices.Max(p => cf.transform.TransformPoint(p).y), bottom = cf.sharedMesh.vertices.Min(p => cf.transform.TransformPoint(p).y);
        foreach (Vector3 p in cf.sharedMesh.vertices) { Vector3 w = cf.transform.TransformPoint(p); if (w.y > Mathf.Lerp(bottom, top, 0.7f)) { high += w; nh++; } else { low += w; nl++; } }
        Vector3 back = high / nh - low / nl; back.y = 0f;
        chair.transform.rotation = Quaternion.FromToRotation(-back.normalized, facing * Vector3.forward) * chair.transform.rotation;
        Bounds cb = chair.GetComponentsInChildren<Renderer>()[0].bounds;
        Vector3 hips = sit - facing * Vector3.forward * 0.16f;
        chair.transform.position += new Vector3(hips.x - cb.center.x, -cb.min.y, hips.z - cb.center.z);
        show.chair = chair.transform;

        // ------ the joker
        GameObject joker = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Actor), scene);
        joker.transform.SetParent(root, false);
        joker.transform.SetPositionAndRotation(sit, facing);
        show.joker = joker;
        Transform places = Child(root, "Places", Vector3.zero).transform;
        show.seat = Child(places, "Seat", sit).transform; show.seat.rotation = facing;
        show.farPlace = Child(places, "Far away", new Vector3(-8.6f, 0f, 12.3f)).transform;
        show.behindChair = Child(places, "Behind the chair", sit - facing * Vector3.forward * 0.72f).transform;
        show.dashFrom = Child(places, "Dash from", new Vector3(-9.6f, 0f, 15.6f)).transform;
        show.dashTo = Child(places, "Dash to", new Vector3(-8.2f, 0f, 8.9f)).transform;
        show.wideView = Child(places, "First view", new Vector3(-25.0f, 0.78f, 12.95f)).transform;
        show.wideView.rotation = Quaternion.LookRotation(new Vector3(-14f, 1.35f, 12.6f) - show.wideView.position);
        show.menuView = Child(places, "Menu view", eye).transform;
        show.menuView.rotation = Quaternion.LookRotation(new Vector3(-18.6f, 1.12f, 13.02f) - eye);

        // ------ the swinging lamp
        Material tin = Asset(Folder + "/Lamp Tin.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
        tin.SetColor("_BaseColor", new Color(0.09f, 0.10f, 0.095f)); tin.SetFloat("_Metallic", 0.6f); tin.SetFloat("_Smoothness", 0.42f); tin.SetFloat("_Cull", 0f); tin.doubleSidedGI = true;
        Material glass = Asset(Folder + "/Lamp Bulb.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
        glass.EnableKeyword("_EMISSION"); glass.SetColor("_BaseColor", new Color(0.2f, 0.17f, 0.13f)); glass.SetColor("_EmissionColor", new Color(1f, 0.52f, 0.20f) * 1.5f); glass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        Material air = Asset(Folder + "/Lamp Air.mat", () => new Material(Shader.Find("TLC/Light Cone")));
        air.SetColor("_Color", new Color(1f, 0.83f, 0.58f)); air.SetFloat("_Strength", 0.15f);
        Mesh shade = Asset(Folder + "/Lamp Shade.asset", () => new Mesh()); Turn(shade, new[] { 0.025f, 0.03f, 0.055f, 0.07f, 0.17f, 0.225f, 0.23f }, new[] { 0.13f, 0.08f, 0.07f, 0.03f, -0.03f, -0.085f, -0.10f }, 40, false);
        Mesh wire = Asset(Folder + "/Lamp Wire.asset", () => new Mesh()); Turn(wire, new[] { 0.006f, 0.006f }, new[] { 0f, -1.0f }, 8, false);
        Mesh cone = Asset(Folder + "/Lamp Cone.asset", () => new Mesh()); Turn(cone, new[] { 0.16f, 0.62f, 1.08f, 1.54f }, new[] { 0f, -0.72f, -1.44f, -2.2f }, 48, false);
        float ceiling = 3.42f;
        Vector3 hang = sit + facing * Vector3.forward * 0.28f; hang.y = ceiling;
        Transform pivot = Child(root, "Lamp (swings here)", hang).transform;
        show.lampPivot = pivot;
        Piece(pivot, "Wire", hang, wire, tin, false);
        Vector3 lampAt = hang + Vector3.down * 1.08f;
        Piece(pivot, "Shade", lampAt, shade, tin, true);
        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(ball.GetComponent<Collider>());
        ball.name = "Bulb"; ball.transform.SetParent(pivot, false); ball.transform.position = lampAt + Vector3.down * 0.075f; ball.transform.localScale = new Vector3(0.075f, 0.095f, 0.075f);
        show.bulb = ball.GetComponent<Renderer>(); show.bulb.sharedMaterial = glass; show.bulb.shadowCastingMode = ShadowCastingMode.Off;
        show.cone = Piece(pivot, "Light in the air", lampAt + Vector3.down * 0.06f, cone, air, false);
        show.lamp = Spot(pivot, "Lamp Light", lampAt + Vector3.down * 0.05f, lampAt + Vector3.down * 2f, new Color(1f, 0.80f, 0.55f), 17f, 7.5f, 112f, LightShadows.Soft);
        show.lamp.shadowStrength = 1f; show.lamp.shadowNearPlane = 0.12f;
        Light glow = Child(pivot, "Lamp Glow", lampAt + Vector3.down * 0.16f).AddComponent<Light>();
        glow.type = LightType.Point; glow.color = new Color(1f, 0.74f, 0.47f); glow.intensity = 0.9f; glow.range = 7.5f; glow.shadows = LightShadows.None;
        show.lampGlow = glow;

        // ------ cold light: a little moon from behind him (a rim on his shoulders), and the far lamp
        Spot(root, "Moon behind him", new Vector3(-14.8f, 2.9f, 14.6f), sit + Vector3.up * 1.2f, new Color(0.55f, 0.68f, 0.90f), 30f, 9f, 46f, LightShadows.None);
        Light fill = Spot(root, "Fill from the camera", new Vector3(-22.6f, 1.9f, 10.4f), sit + Vector3.up * 1.15f, new Color(0.80f, 0.80f, 0.85f), 12f, 8f, 36f, LightShadows.None);
        fill.innerSpotAngle = 8f;
        show.farLamp = Spot(root, "Far Lamp", new Vector3(-8.4f, 3.25f, 12.0f), new Vector3(-8.6f, 0f, 12.2f), new Color(0.80f, 0.95f, 0.88f), 26f, 7f, 92f, LightShadows.Soft);
        Light eyeL = Child(root, "Face Light", eye).AddComponent<Light>();
        eyeL.type = LightType.Point; eyeL.color = new Color(1f, 0.86f, 0.72f); eyeL.intensity = 0.42f; eyeL.range = 2.2f; eyeL.shadows = LightShadows.None; eyeL.enabled = false;
        show.eyeLight = eyeL;

        // moonlight through windows that are out of the picture: pale panes on the floor, one behind the other
        TextureImporter ck = AssetImporter.GetAtPath("Assets/Art/Menu/Window_Cookie.png") as TextureImporter;
        if (ck != null && (ck.sRGBTexture || ck.wrapMode != TextureWrapMode.Clamp)) { ck.sRGBTexture = false; ck.wrapMode = TextureWrapMode.Clamp; ck.mipmapEnabled = true; ck.SaveAndReimport(); }
        Texture pane = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Menu/Window_Cookie.png");
        float[] mx = { -14.2f, -9.2f, -3.6f, 3.4f }, mi = { 30f, 34f, 38f, 46f };
        for (int i = 0; i < mx.Length; i++)
        {
            Light w = Spot(root, "Moonlight " + (i + 1), new Vector3(mx[i] + 1.2f, 3.3f, 9.6f), new Vector3(mx[i], 0f, 13.1f), new Color(0.68f, 0.78f, 0.95f), mi[i] * 1.7f, 10f, 44f, i < 2 ? LightShadows.Soft : LightShadows.None);
            w.innerSpotAngle = 43f; w.cookie = pane;
        }

        // the neon tubes of the corridor are dead here (own material), one still works
        MeshRenderer[] tubes = corridor.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("NeonLamp")).ToArray();
        MeshRenderer near = tubes.OrderBy(r => Vector3.Distance(r.bounds.center, show.farLamp.transform.position)).FirstOrDefault();
        foreach (MeshRenderer r in tubes)
        {
            Material[] ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
            {
                if (ms[i] == null || !ms[i].IsKeywordEnabled("_EMISSION")) continue;
                Material src = ms[i];
                Material dead = Asset(Folder + "/" + src.name + (r == near ? " (far lamp).mat" : " (dead).mat"), () => new Material(src));
                if (r != near) { dead.DisableKeyword("_EMISSION"); dead.SetColor("_EmissionColor", Color.black); if (dead.HasProperty("_BaseColor")) dead.SetColor("_BaseColor", new Color(0.35f, 0.37f, 0.36f)); }
                ms[i] = dead;
            }
            r.sharedMaterials = ms;
        }
        show.farTube = near;

        // ------ morning at the far end (after an escape)
        GameObject morning = Child(root, "Morning (after an escape)", new Vector3(6f, 2.2f, 12.5f));
        Light day = Spot(morning.transform, "Daylight", new Vector3(9f, 2.6f, 12.6f), new Vector3(-6f, 0f, 12.6f), new Color(0.72f, 0.84f, 1f), 160f, 26f, 60f, LightShadows.Soft);
        day.innerSpotAngle = 20f;
        morning.SetActive(false);
        show.morning = morning;

        // ------ the floor is wet: darker and shiny, the lamps leave long streaks on it
        foreach (MeshRenderer r in corridor.GetComponentsInChildren<MeshRenderer>().Where(x => x.name.Contains("floor")))
        {
            Material[] ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
            {
                if (ms[i] == null) continue;
                Material src = ms[i], wet = Asset(Folder + "/" + src.name + " (wet).mat", () => new Material(src));
                wet.CopyPropertiesFromMaterial(src);
                if (wet.HasProperty("_BaseColor")) wet.SetColor("_BaseColor", src.GetColor("_BaseColor") * new Color(0.42f, 0.42f, 0.44f, 1f));
                wet.SetFloat("_Smoothness", 0.86f); wet.SetFloat("_GlossMapScale", 0.9f);
                ms[i] = wet;
            }
            r.sharedMaterials = ms;
        }

        // ------ dust in the light
        ParticleSystem dust = Child(root, "Dust", sit + Vector3.up * 1.25f).AddComponent<ParticleSystem>();
        dust.Stop();
        ParticleSystem.MainModule dm = dust.main; dm.startLifetime = 9f; dm.startSpeed = 0.03f; dm.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.012f); dm.maxParticles = 160; dm.prewarm = true; dm.startColor = new Color(1f, 0.9f, 0.75f, 0.5f); dm.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.EmissionModule de = dust.emission; de.rateOverTime = 16f;
        ParticleSystem.ShapeModule ds = dust.shape; ds.shapeType = ParticleSystemShapeType.Box; ds.scale = new Vector3(1.9f, 1.9f, 1.9f);
        ParticleSystem.NoiseModule dn = dust.noise; dn.enabled = true; dn.strength = 0.05f; dn.frequency = 0.4f;
        ParticleSystem.ColorOverLifetimeModule dc = dust.colorOverLifetime; dc.enabled = true;
        Gradient fade = new Gradient(); fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) }); dc.color = fade;
        Material speck = Asset(Folder + "/Dust.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
        speck.SetFloat("_Surface", 1f); speck.SetFloat("_Blend", 2f); speck.SetFloat("_SrcBlend", 5f); speck.SetFloat("_DstBlend", 1f); speck.SetFloat("_ZWrite", 0f); speck.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); speck.renderQueue = 3000;
        speck.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
        dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = speck;
        dust.Play();
        show.dust = dust;

        // ------ camera and picture
        Camera cam = Camera.main;
        foreach (AudioSource a in cam.GetComponents<AudioSource>()) Object.DestroyImmediate(a);
        MenuCameraSway sway = cam.GetComponent<MenuCameraSway>(); if (sway != null) Object.DestroyImmediate(sway);
        cam.transform.SetPositionAndRotation(show.wideView.position, show.wideView.rotation);
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.fieldOfView = 40f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 45f;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        show.cam = cam;
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.010f, 0.012f, 0.017f);
        RenderSettings.skybox = null; RenderSettings.reflectionIntensity = 0.15f;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.045f; RenderSettings.fogColor = Color.black;
        Volume vol = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include).FirstOrDefault(v => v.isGlobal);
        if (vol != null)
        {
            VolumeProfile level = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/TLC_Horror_Look.asset");
            AssetDatabase.DeleteAsset("Assets/Settings/TLC_Menu_Look.asset");
            AssetDatabase.CopyAsset("Assets/Settings/TLC_Horror_Look.asset", "Assets/Settings/TLC_Menu_Look.asset");
            VolumeProfile look = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/TLC_Menu_Look.asset");
            if (look.TryGet(out ColorAdjustments ca)) { ca.postExposure.Override(0f); }
            if (look.TryGet(out Bloom bloom)) { bloom.intensity.Override(0.55f); bloom.threshold.Override(0.95f); bloom.scatter.Override(0.72f); }
            if (!look.TryGet(out DepthOfField dof)) { dof = look.Add<DepthOfField>(true); AssetDatabase.AddObjectToAsset(dof, look); }
            dof.mode.Override(DepthOfFieldMode.Gaussian); dof.gaussianStart.Override(7.5f); dof.gaussianEnd.Override(22f); dof.gaussianMaxRadius.Override(0.9f); dof.active = true;
            EditorUtility.SetDirty(look);
            vol.sharedProfile = look; EditorUtility.SetDirty(vol);
        }

        // ------ sounds
        Transform sounds = Child(root, "Sounds", eye).transform;
        show.music = Sound(sounds, "Music", eye, "TLC_Menu_MusicBox_01", 0.34f, true, 0f);
        Sound(sounds, "Room", eye, "TLC_Ambience_Drone", 0.30f, true, 0f);
        show.buzz = Sound(sounds, "Lamp Buzz", lampAt, "TLC_Lamp_Buzz", 0.16f, true, 1f);
        show.sfx = Sound(sounds, "Effects", eye, null, 1f, false, 0f);
        show.crackle = Clip("TLC_Scare_Bulb"); show.sting = Clip("TLC_Sting_02"); show.breathIn = Clip("TLC_Scare_Whispers");
        JokerVoice jv = joker.GetComponent<JokerVoice>(); show.heavySteps = jv != null ? jv.steps : null;

        string ui = MainMenuSetup.Build(scene, show);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return "menu scene ready; tubes " + tubes.Length + " far=" + (near != null ? near.bounds.center.ToString("0.0") : "-") + " music=" + (show.music.clip != null) + " steps=" + (show.heavySteps != null ? show.heavySteps.Length : 0) + " chair back " + back.ToString("0.00") + "; " + ui;
    }
}
#endif
