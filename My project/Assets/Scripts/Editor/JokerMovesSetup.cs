using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// The joker's body language: motion-capture clips from Mixamo (Assets/clown/Moves) are imported for his skeleton and put
/// into his animator (Assets/clown/clownanimator.controller).
///   GAITS     "Walking", "Creep Walk", "Run" and the idle are blend trees now. The parameters WalkGait / RunGait / IdleGait
///             (JokerBody sets them) decide HOW he walks, runs and stands - always the same states, so the AI does not change.
///   GESTURES  wave, bow, clap, dance, laugh, count, choke... - one state each, started by name (JokerBody.Do).
/// Menu: The Last Corridor / Setup Joker Moves
/// </summary>
public static class JokerMovesSetup
{
    private const string Folder = "Assets/clown/Moves/";
    private const string Controller = "Assets/clown/clownanimator.controller";
    private const string Old = "Assets/clown/Whiteclown N Hallin@";

    // clip, loop, "in place" (small steps of the clip stay in the picture instead of being thrown away)
    private static readonly (string name, bool loop, bool stay)[] Files =
    {
        ("Clown Walk", true, false), ("Sneak", true, false), ("All Fours", true, false), ("Silly Run", true, false), ("Drag", true, false), ("Sprint", true, false),
        ("Clown Idle", true, true), ("Twitch", true, true), ("Plot", true, true), ("Terrified", true, true), ("Sit", true, true),
        ("Skip Away", false, false), ("Laugh Big", true, true), ("Choke Lift", false, true), ("Twist", true, true), ("Bow", false, true),
        ("Arms Back", false, true), ("Wrist", false, true), ("Kick", false, true), ("Wave", true, true), ("Count", false, true), ("Strangle", false, false),
        ("Strangled", false, false), ("Leap", false, false), ("Clap", true, true), ("Sit Clap", false, true), ("Sit Laugh", true, true),
        ("Rise Up", false, true), ("Peek", false, true), ("Crawl Back", true, false), ("Get Up", false, true),
        // the madman: he eats, he dances, he sways, he pushes the bed
        ("Feed", true, true), ("Feed Down", false, true), ("Rummage", true, true), ("Turn And Stand", false, true), ("Squat", true, true), ("Crazy", false, true),
        ("Sway", true, true), ("Stagger", true, false), ("Push", true, false), ("Charleston", true, true), ("Ballet", true, true), ("Can Can", true, true),
        ("Victim Seizure", true, true), ("Victim Slumped", true, true), ("Victim Face Down", false, true), ("Victim On Back", true, true),
    };

    [MenuItem("The Last Corridor/Setup Joker Moves")]
    public static void Run()
    {
        foreach (var f in Files) Import(Folder + f.name + ".fbx", f.name, f.loop, f.stay);
        foreach (string g in AssetDatabase.FindAssets("t:Model", new[] { "Assets/clown" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            if (!path.Contains("@") || !(AssetImporter.GetAtPath(path) is ModelImporter o) || o.animationCompression == ModelImporterAnimationCompression.Off) continue;
            o.animationCompression = ModelImporterAnimationCompression.Off;
            o.SaveAndReimport();
        }
        AnimatorController c = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
        foreach (string p in new[] { "WalkGait", "RunGait", "IdleGait" })
            if (!c.parameters.Any(x => x.name == p)) c.AddParameter(new AnimatorControllerParameter { name = p, type = AnimatorControllerParameterType.Float, defaultFloat = p == "RunGait" ? 1f : 0f });
        AnimatorStateMachine sm = c.layers[0].stateMachine;

        Tree(c, sm, "Walking", "WalkGait", OldClip("Brutal To Happy Walk"), Clip("Clown Walk"), Clip("Sneak"));
        Tree(c, sm, "Run", "RunGait", Clip("Silly Run"), Clip("Sprint"), Clip("All Fours"));
        Tree(c, sm, "Male Standing Pose", "IdleGait", OldClip("Mutant Breathing Idle"), Clip("Twitch"), Clip("Clown Idle"), Clip("Plot"));

        AnimatorState idle = sm.states.Select(x => x.state).First(x => x.name == "Male Standing Pose");
        int i = 0;
        foreach (string n in new[] { "Laugh Big", "Choke Lift", "Twist", "Bow", "Arms Back", "Wrist", "Kick", "Wave", "Count", "Strangle", "Leap", "Clap",
                                     "Sit Clap", "Sit", "Sit Laugh", "Rise Up", "Peek", "Skip Away", "Drag", "Terrified",
                                     "Feed", "Feed Down", "Rummage", "Turn And Stand", "Squat", "Crazy", "Sway", "Stagger", "Push", "Charleston", "Ballet", "Can Can" })
        {
            AnimatorState s = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == n);
            if (s == null) s = sm.AddState(n, new Vector3(620 + 240 * (i % 3), 40 + 60 * (i / 3)));
            i++;
            s.motion = Clip(n);
            if (s.transitions.Length > 0 || s.motion == null || s.motion.isLooping || n == "Choke Lift") continue;
            AnimatorStateTransition t = s.AddTransition(idle);
            t.hasExitTime = true; t.exitTime = 0.94f; t.duration = 0.3f; t.hasFixedDuration = true;
        }
        // from standing straight into the run, and out of it straight into standing (never through a stroll on the spot)
        AnimatorState runs = sm.states.Select(x => x.state).First(x => x.name == "Run");
        idle.transitions = idle.transitions.OrderBy(x => x.destinationState == runs ? 0 : 1).ToArray();
        foreach (AnimatorStateTransition x in idle.transitions) if (x.destinationState == runs) x.duration = 0.16f;
        AnimatorStateTransition stop = runs.transitions.FirstOrDefault(x => x.destinationState == idle);
        if (stop == null) { stop = runs.AddTransition(idle); stop.AddCondition(AnimatorConditionMode.Less, 0.5f, "Speed"); }
        stop.hasExitTime = false; stop.hasFixedDuration = true; stop.duration = 0.24f;
        runs.transitions = runs.transitions.OrderBy(x => x.destinationState == idle ? 0 : 1).ToArray();
        EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
        Debug.Log("[TLC] Joker moves are ready.");
    }

    private static void Tree(AnimatorController c, AnimatorStateMachine sm, string state, string parameter, params AnimationClip[] clips)
    {
        AnimatorState s = sm.states.Select(x => x.state).First(x => x.name == state);
        BlendTree t = s.motion as BlendTree;
        if (t == null) t = s.motion ==  null ? null : AssetDatabase.LoadAllAssetsAtPath(Controller).OfType<BlendTree>().FirstOrDefault(x => x.name == state);
        if (t != null) s.motion = t;
        if (t == null)
        {
            t = new BlendTree { name = state, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(t, c);
            s.motion = t;
        }
        t.blendType = BlendTreeType.Simple1D;
        t.blendParameter = parameter;
        t.useAutomaticThresholds = false;
        t.children = clips.Select((x, i) => new ChildMotion { motion = x, threshold = i, timeScale = 1f }).ToArray();
        EditorUtility.SetDirty(t);
    }

    public static AnimationClip Clip(string name) => First(Folder + name + ".fbx");
    private static AnimationClip OldClip(string name) => First(Old + name + ".fbx");
    private static AnimationClip First(string path)
    {
        AnimationClip a = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(x => !x.name.StartsWith("__"));
        if (a == null) Debug.LogWarning("[TLC] no clip in " + path);
        return a;
    }

    private static void Import(string path, string name, bool loop, bool stay)
    {
        ModelImporter m = AssetImporter.GetAtPath(path) as ModelImporter;
        if (m == null) { Debug.LogWarning("[TLC] missing " + path); return; }
        if (m.animationType == ModelImporterAnimationType.Human && m.animationCompression == ModelImporterAnimationCompression.Off && m.clipAnimations.Length == 1 && m.clipAnimations[0].name == name && m.clipAnimations[0].loopTime == loop && m.clipAnimations[0].lockRootPositionXZ == stay && m.clipAnimations[0].keepOriginalOrientation == (stay || name == "Sneak")) return;
        m.materialImportMode = ModelImporterMaterialImportMode.None;
        m.importBlendShapes = false; m.importCameras = false; m.importLights = false;
        m.animationType = ModelImporterAnimationType.Human;
        m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        m.animationCompression = ModelImporterAnimationCompression.Off;       // compressed feet tremble and slide
        m.SaveAndReimport();
        ModelImporterClipAnimation[] a = m.defaultClipAnimations;
        if (a.Length == 0) { Debug.LogWarning("[TLC] no motion in " + path); return; }
        ModelImporterClipAnimation k = a[0];
        k.name = name;
        k.loopTime = loop; k.loopPose = loop && !stay;
        k.lockRootRotation = true; k.keepOriginalOrientation = stay || name == "Sneak";
        k.lockRootHeightY = true; k.keepOriginalPositionY = true; k.heightFromFeet = false;
        k.lockRootPositionXZ = stay; k.keepOriginalPositionXZ = false;
        m.clipAnimations = new[] { k };
        m.SaveAndReimport();
    }
}
