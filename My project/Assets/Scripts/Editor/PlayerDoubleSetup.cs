using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// The player's own body is made for the first person view (no head, arms held up, only a few clips). For everything that shows
/// him from OUTSIDE - the last reel of the film, the clown dragging him, the endings - there is a double: the same model as a
/// human Animator, so every clip of the Moves folder fits him.
///   Resources/PlayerDouble.prefab       (code: PlayerDouble.Make)
/// Menu: The Last Corridor / Setup Player Double
/// </summary>
public static class PlayerDoubleSetup
{
    private const string Model = "Assets/player animation and skin/character.fbx", Folder = "Assets/Models/PlayerDouble/", Prefab = "Assets/Resources/PlayerDouble.prefab";
    private static readonly string[] States = { "Sit", "Terrified", "Strangled", "Crawl Back", "Get Up", "Clown Idle", "Rise Up" };

    [MenuItem("The Last Corridor/Setup Player Double")]
    public static string Run()
    {
        Directory.CreateDirectory(Folder);
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        g.name = "PlayerDouble";
        foreach (Animator old in g.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(old);

        Avatar av = AvatarBuilder.BuildHumanAvatar(g, Describe(g));
        if (!av.isValid || !av.isHuman) { Object.DestroyImmediate(g); return "the avatar is not valid"; }
        av.name = "PlayerDouble Avatar";
        Save(av, Folder + "PlayerDouble Avatar.asset");

        AnimatorController c = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "PlayerDouble.controller") ?? AnimatorController.CreateAnimatorControllerAtPath(Folder + "PlayerDouble.controller");
        AnimatorStateMachine sm = c.layers[0].stateMachine;
        foreach (string s in States.Concat(Directory.GetFiles("Assets/clown/Moves", "Victim *.fbx").Select(Path.GetFileNameWithoutExtension)))
        {
            AnimatorState st = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == s) ?? sm.AddState(s);
            st.motion = JokerMovesSetup.Clip(s);
        }
        EditorUtility.SetDirty(c);

        // the materials of the body in the level
        FirstPersonBody body = Object.FindAnyObjectByType<FirstPersonBody>(FindObjectsInactive.Include);
        foreach (SkinnedMeshRenderer r in g.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            SkinnedMeshRenderer o = body == null ? null : body.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(x => x.name == r.name);
            if (o != null) r.sharedMaterials = o.sharedMaterials;
            r.updateWhenOffscreen = true;
        }
        if (body != null) g.transform.localScale = body.transform.lossyScale;
        Animator a = g.AddComponent<Animator>();
        a.avatar = AssetDatabase.LoadAssetAtPath<Avatar>(Folder + "PlayerDouble Avatar.asset");
        a.runtimeAnimatorController = c;
        a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        PrefabUtility.SaveAsPrefabAsset(g, Prefab);
        Object.DestroyImmediate(g);
        AssetDatabase.SaveAssets();
        return "double ready, " + sm.states.Length + " states";
    }

    private static void Save(Object o, string path)
    {
        Object old = AssetDatabase.LoadMainAssetAtPath(path);
        if (old == null) { AssetDatabase.CreateAsset(o, path); return; }
        EditorUtility.CopySerialized(o, old);
        EditorUtility.SetDirty(old);
    }

    private static HumanDescription Describe(GameObject g)
    {
        Dictionary<string, string> map = new Dictionary<string, string>
        {
            { "Hips", "Hips" }, { "Spine", "Spine" }, { "Chest", "Spine1" }, { "UpperChest", "Spine2" }, { "Neck", "Neck" }, { "Head", "Head" },
        };
        foreach (string s in new[] { "Left", "Right" })
        {
            map[s + "Shoulder"] = s + "Shoulder"; map[s + "UpperArm"] = s + "Arm"; map[s + "LowerArm"] = s + "ForeArm"; map[s + "Hand"] = s + "Hand";
            map[s + "UpperLeg"] = s + "UpLeg"; map[s + "LowerLeg"] = s + "Leg"; map[s + "Foot"] = s + "Foot"; map[s + "Toes"] = s + "ToeBase";
            foreach (var f in new[] { ("Thumb", "Thumb"), ("Index", "Index"), ("Middle", "Middle"), ("Ring", "Ring"), ("Little", "Pinky") })
                for (int i = 0; i < 3; i++) map[s + " " + f.Item1 + " " + new[] { "Proximal", "Intermediate", "Distal" }[i]] = s + "Hand" + f.Item2 + (i + 1);
        }
        Transform[] all = g.GetComponentsInChildren<Transform>(true);
        List<HumanBone> human = new List<HumanBone>();
        foreach (var k in map)
        {
            Transform t = all.FirstOrDefault(x => x.name == "mixamorig:" + k.Value);
            if (t != null) human.Add(new HumanBone { humanName = k.Key, boneName = t.name, limit = new HumanLimit { useDefaultValues = true } });
        }
        return new HumanDescription
        {
            human = human.ToArray(),
            skeleton = all.Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray(),
            upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f, armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false
        };
    }
}
