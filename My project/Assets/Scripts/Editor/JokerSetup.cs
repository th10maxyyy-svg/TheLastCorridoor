using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Sets the joker up in the open scene (safe to run again at any time):
///   - animator: breathing idle, a walk that fits his speed, "Creep Walk" for searching, "Call Out" for taunts
///   - face shapes (JokerFaceBuilder) + JokerFace
///   - JokerVoice with the children Voice / Breath / Feet and all clips from Assets/Audio/Joker
///   - the spark effect for the taser
/// Menu: Tools / The Last Corridor / Joker / Set Up Joker
/// </summary>
public static class JokerSetup
{
    private const string Controller = "Assets/clown/clownanimator.controller";
    private const string Clips = "Assets/clown/Whiteclown N Hallin@";
    private const string VoiceFolder = "Assets/Audio/Joker/Voice", StepFolder = "Assets/Audio/Joker/Steps";
    private const string SparkMat = "Assets/Models/Joker/Taser_Spark.mat";

    [MenuItem("Tools/The Last Corridor/Joker/Set Up Joker")]
    public static void Run()
    {
        ImportAudio();
        SetUpAnimator();
        JokerFaceBuilder.Build();
        foreach (EnemyAI e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include)) { SetUp(e); SetUpScares(); }
        AssetDatabase.SaveAssets();
        Debug.Log("[TLC] Joker is ready.");
    }

    // ------------------------------------------------------------------ animator
    private static void SetUpAnimator()
    {
        // this clip pulled his hips down until the feet were under the floor: keep the feet on the ground
        ModelImporter yell = AssetImporter.GetAtPath(Clips + "Standing Yell.fbx") as ModelImporter;
        ModelImporterClipAnimation[] yc = yell.clipAnimations.Length > 0 ? yell.clipAnimations : yell.defaultClipAnimations;
        if (!yc[0].heightFromFeet || !yc[0].lockRootHeightY)
        {
            yc[0].lockRootHeightY = true; yc[0].keepOriginalPositionY = false; yc[0].heightFromFeet = true;
            yell.clipAnimations = yc;
            yell.SaveAndReimport();
        }

        AnimatorController c = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
        if (!c.parameters.Any(p => p.name == "Creep")) c.AddParameter("Creep", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine sm = c.layers[0].stateMachine;

        AnimatorState idle = State(sm, "Male Standing Pose", Clip("Mutant Breathing Idle"), Vector3.zero);
        idle.speed = 0.85f;
        AnimatorState walk = State(sm, "Walking", Clip("Brutal To Happy Walk"), Vector3.zero);
        AnimatorState run = State(sm, "Run", Clip("Run"), Vector3.zero);
        AnimatorState creep = State(sm, "Creep Walk", Clip("Crouched Walk"), new Vector3(300, 420, 0));
        AnimatorState call = State(sm, "Call Out", Clip("Standing Yell"), new Vector3(300, 480, 0));

        if (creep.transitions.Length == 0)
        {
            Link(creep, idle, 0.3f, ("Speed", AnimatorConditionMode.Less, 0.1f));
            Link(creep, run, 0.2f, ("Speed", AnimatorConditionMode.Greater, 2.5f));
            Link(creep, walk, 0.45f, ("Creep", AnimatorConditionMode.IfNot, 0f));
            Link(walk, creep, 0.45f, ("Creep", AnimatorConditionMode.If, 0f), ("Speed", AnimatorConditionMode.Greater, 0.1f));
            Link(call, walk, 0.35f, ("Speed", AnimatorConditionMode.Greater, 0.1f));
            AnimatorStateTransition done = call.AddTransition(idle);
            done.hasExitTime = true; done.exitTime = 0.93f; done.duration = 0.35f; done.hasFixedDuration = true;
        }
        EditorUtility.SetDirty(c);
    }

    private static AnimatorState State(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 pos)
    {
        AnimatorState s = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == name);
        if (s == null) s = sm.AddState(name, pos);
        if (s.motion is BlendTree) return s;                    // his gaits (JokerMovesSetup) must never be thrown away again
        if (clip != null) s.motion = clip;
        else Debug.LogWarning("[TLC] Joker: no clip for state " + name);
        return s;
    }

    private static void Link(AnimatorState from, AnimatorState to, float seconds, params (string p, AnimatorConditionMode m, float v)[] when)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = false; t.hasFixedDuration = true; t.duration = seconds;
        foreach (var w in when) t.AddCondition(w.m, w.v, w.p);
    }

    private static AnimationClip Clip(string file)
    {
        return AssetDatabase.LoadAllAssetsAtPath(Clips + file + ".fbx").OfType<AnimationClip>().FirstOrDefault(x => !x.name.StartsWith("__"));
    }

    // ------------------------------------------------------------------ audio files
    private static void ImportAudio()
    {
        List<string> files = new List<string>();
        foreach (string f in new[] { VoiceFolder, StepFolder, "Assets/Audio/Player/Steps" })
            if (Directory.Exists(f)) files.AddRange(Directory.GetFiles(f, "*.ogg").Select(x => x.Replace('\\', '/')));
        files.Add("Assets/Resources/HorrorAudio/Peek_a_boo_I_finally_found.mp3");
        files.Add("Assets/Resources/HorrorAudio/Joker_You_Stay_Here.mp3");
        foreach (string f in files)
        {
            AudioImporter i = AssetImporter.GetAtPath(f) as AudioImporter;
            if (i == null) continue;
            AudioImporterSampleSettings s = i.defaultSampleSettings;
            // decompressed: JokerFace reads the loudness from the samples
            if (s.loadType == AudioClipLoadType.DecompressOnLoad && i.forceToMono && s.preloadAudioData) continue;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.75f;
            s.preloadAudioData = true;
            i.defaultSampleSettings = s;
            i.forceToMono = true;
            i.SaveAndReimport();
        }
    }

    private static AudioClip[] Load(string folder, string start)
    {
        return Directory.GetFiles(folder, start + "*.ogg").OrderBy(x => x).Select(x => AssetDatabase.LoadAssetAtPath<AudioClip>(x.Replace('\\', '/'))).Where(x => x != null).ToArray();
    }

    // ------------------------------------------------------------------ the joker in the scene
    private static void SetUp(EnemyAI e)
    {
        GameObject g = e.gameObject;
        JokerVoice v = g.GetComponent<JokerVoice>();
        if (v == null) v = Undo.AddComponent<JokerVoice>(g);
        v.mouth = Source(g.transform, "Voice", 0.75f, 1.5f, 38f, false, null);
        v.feet = Source(g.transform, "Feet", -1f, 1.2f, 26f, false, null);
        v.breath = Source(g.transform, "Breath", 0.75f, 0.6f, 7f, true, AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceFolder + "/Joker_Breath.ogg"));
        v.steps = Load(StepFolder, "Joker_Step_");

        List<JokerVoice.Group> groups = new List<JokerVoice.Group>();
        void Add(JokerVoice.Line l, string start, float volume) => groups.Add(new JokerVoice.Group { line = l, volume = volume, clips = Load(VoiceFolder, "Joker_" + start) });
        Add(JokerVoice.Line.Stroll, "Stroll_", 0.95f);
        Add(JokerVoice.Line.Whistle, "Whistle_", 0.8f);
        Add(JokerVoice.Line.Chuckle, "Chuckle_", 0.85f);
        Add(JokerVoice.Line.Laugh, "Laugh_", 1f);
        Add(JokerVoice.Line.Search, "Search_", 0.95f);
        Add(JokerVoice.Line.Spotted, "Spotted_0", 1f);
        groups[groups.Count - 1].clips = groups[groups.Count - 1].clips.Where(c => c.name != "Joker_Spotted_00").ToArray();   // that one is only for the first meeting
        Add(JokerVoice.Line.Chase, "Chase_", 1f);
        Add(JokerVoice.Line.Lost, "Lost_", 0.9f);
        Add(JokerVoice.Line.Hiding, "Hide_", 0.8f);
        Add(JokerVoice.Line.Hurt, "Hurt_", 1f);
        Add(JokerVoice.Line.Rise, "Rise_", 1f);
        Add(JokerVoice.Line.Kill, "Kill_", 1f);
        Add(JokerVoice.Line.Life, "Life_", 1f);
        Add(JokerVoice.Line.Scene, "End_", 1f);
        groups[groups.Count - 1].clips = groups[groups.Count - 1].clips.Concat(Load(VoiceFolder, "Joker_Oven_")).Concat(Load(VoiceFolder, "Joker_Clock_")).Concat(Load(VoiceFolder, "Joker_Eat_Chew")).ToArray();
        Add(JokerVoice.Line.Toy, "Toy_", 1f);
        groups[groups.Count - 1].clips = groups[groups.Count - 1].clips.Concat(Load(VoiceFolder, "Joker_Behind_")).Concat(Load(VoiceFolder, "Joker_Menu_")).ToArray();
        Add(JokerVoice.Line.Scare, "Scare_", 1f);
        Add(JokerVoice.Line.Eat, "Eat_0", 0.95f);
        Add(JokerVoice.Line.Dance, "Dance_", 0.95f);
        Add(JokerVoice.Line.Sway, "Sway_", 1f);
        AudioClip peek = AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceFolder + "/Joker_Spotted_00.ogg");
        EnemyAI ai = v.GetComponent<EnemyAI>();
        if (peek != null && ai != null) 
        {
            SerializedObject brain = new SerializedObject(ai);
            SerializedProperty lines = brain.FindProperty("teaseVoiceLines");
            lines.arraySize = 1;
            lines.GetArrayElementAtIndex(0).objectReferenceValue = peek;
            brain.ApplyModifiedPropertiesWithoutUndo();
        }
        v.groups = groups.ToArray();

        JokerFace f = g.GetComponent<JokerFace>();
        if (f == null) f = Undo.AddComponent<JokerFace>(g);
        f.face = g.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "WhiteClown");

        EnemyHorrorFX fx = g.GetComponent<EnemyHorrorFX>();
        if (fx == null) fx = Undo.AddComponent<EnemyHorrorFX>(g);

        // the second mind and the cat-and-mouse game
        JokerMind mind = g.GetComponent<JokerMind>();
        if (mind == null) mind = Undo.AddComponent<JokerMind>(g);
        mind.noise = Source(g.transform, "Pipe", 0.4f, 1.5f, 30f, false, null);
        mind.pipe = new[] { Horror("TLC_Pipe_Drag_01"), Horror("TLC_Pipe_Drag_02") };
        if (g.GetComponent<JokerBody>() == null) Undo.AddComponent<JokerBody>(g);
        JokerTorment torment = g.GetComponent<JokerTorment>();
        if (torment == null) torment = Undo.AddComponent<JokerTorment>(g);
        torment.stabs = Stabs();
        torment.step = v.steps.Length > 0 ? v.steps[0] : null;

        e.shockEffect = Sparks(g.transform);
        SerializedObject so = new SerializedObject(e);
        so.FindProperty("minVoiceDelay").floatValue = 5f;
        so.FindProperty("maxVoiceDelay").floatValue = 12f;
        so.FindProperty("chaseMusic").objectReferenceValue = null;   // his own voice (JokerVoice) and AmbientMusic carry the chase
        so.ApplyModifiedProperties();

        EditorUtility.SetDirty(g);
        EditorSceneManager.MarkSceneDirty(g.scene);
    }

    private static AudioClip Horror(string clip) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/HorrorAudio/" + clip + ".ogg");
    private static AudioClip[] Stabs() => new[] { Horror("TLC_Sting_04"), Horror("TLC_Sting_01"), Horror("TLC_Sting_03"), Horror("TLC_Sting_02") };

    /// <summary>The object "Big Scares" in the level.</summary>
    private static void SetUpScares()
    {
        BigScares b = Object.FindAnyObjectByType<BigScares>(FindObjectsInactive.Include);
        if (b == null)
        {
            GameObject o = new GameObject("Big Scares");
            Undo.RegisterCreatedObjectUndo(o, "Big Scares");
            b = o.AddComponent<BigScares>();
        }
        b.stabs = Stabs();
        b.poundingClips = new[] { Horror("TLC_DoorPound_01"), Horror("TLC_DoorPound_02") };
        b.boots = Horror("TLC_Boots_Run");
        b.riser = Horror("TLC_Riser_01");
        b.breath = AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceFolder + "/Joker_Breath.ogg");
        EditorUtility.SetDirty(b);
    }

    private static AudioSource Source(Transform parent, string name, float height, float near, float far, bool loop, AudioClip clip)
    {
        Transform t = parent.Find(name);
        if (t == null)
        {
            t = new GameObject(name).transform;
            Undo.RegisterCreatedObjectUndo(t.gameObject, "Joker " + name);
            t.SetParent(parent, false);
        }
        t.localPosition = new Vector3(0f, height, 0f);
        AudioSource s = t.GetComponent<AudioSource>();
        if (s == null) s = t.gameObject.AddComponent<AudioSource>();
        if (t.GetComponent<AudioLowPassFilter>() == null) t.gameObject.AddComponent<AudioLowPassFilter>();
        s.playOnAwake = loop; s.loop = loop; s.clip = clip;
        s.spatialBlend = 1f; s.dopplerLevel = 0f; s.spread = 25f; s.priority = 10;
        s.rolloffMode = AudioRolloffMode.Custom;
        s.minDistance = near; s.maxDistance = far;
        // loud near him, still a whisper at the end of the corridor, silent at the maximum
        s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(near / far, 1f, 0f, -3.2f), new Keyframe(0.35f, 0.42f, -1.1f, -1.1f), new Keyframe(1f, 0f, -0.25f, 0f)));
        return s;
    }

    private static GameObject Sparks(Transform parent)
    {
        Transform old = parent.Find("Taser Sparks");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        Material m = AssetDatabase.LoadAssetAtPath<Material>(SparkMat);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);   // transparent, additive
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            AssetDatabase.CreateAsset(m, SparkMat);
        }
        m.SetColor("_BaseColor", new Color(0.55f, 0.95f, 2.4f, 1f));
        EditorUtility.SetDirty(m);

        GameObject g = new GameObject("Taser Sparks");
        Undo.RegisterCreatedObjectUndo(g, "Joker sparks");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        ParticleSystem p = g.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = p.main;
        main.duration = 1f; main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 3.2f); main.startSize = new ParticleSystem.MinMaxCurve(0.0025f, 0.006f);
        main.gravityModifier = 0.8f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 160;
        ParticleSystem.EmissionModule em = p.emission;
        em.rateOverTime = 25f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18, 30, 0, 0.23f) });
        ParticleSystem.ShapeModule sh = p.shape;
        sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.45f, 1.3f, 0.3f);
        ParticleSystem.NoiseModule no = p.noise;
        no.enabled = true; no.strength = 1.6f; no.frequency = 2.5f;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 2f; r.velocityScale = 0.022f;
        r.sharedMaterial = m;

        GameObject lg = new GameObject("Spark Light");
        lg.transform.SetParent(g.transform, false);
        lg.transform.localPosition = new Vector3(0f, 0.3f, 0.45f);
        Light l = lg.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(0.45f, 0.65f, 1f); l.range = 4.5f; l.intensity = 2.2f; l.shadows = LightShadows.None;
        lg.AddComponent<SparkFlicker>();
        g.SetActive(false);
        return g;
    }
}
