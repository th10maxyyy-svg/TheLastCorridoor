#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Keeps the level tidy: the important characters and set pieces are prefabs (Assets/prefabs), and the Hierarchy is divided into
/// sections. Only the order of the root objects changes - names, positions and links stay exactly as they are.
/// Menu: Tools > The Last Corridor > Project > ...
/// </summary>
public static class HierarchySetup
{
    private const string Folder = "Assets/prefabs/";

    private static readonly (string section, string[] objects)[] Sections =
    {
        ("PLAYER", new[] { "Player", "headlamp" }),
        ("JOKER", new[] { "enemy", "ambush manager", "ambush spawn point", "tease triger", "enemy leave target", "point 1 teleport", "point 2 scream", "point 3 scream" }),
        ("CINEMATICS", new[] { "Intro Theatre", "cinematic manager", "cinematic camera", "camera start", "camera end", "cinematic canvas", "escape triger", "ConsumedEndingCinematic" }),
        ("GAME SYSTEMS", new[] { "Game manager", "save manager", "respawn manager", "navmesh manager", "corridor generator", "EventSystem" }),
        ("INTERFACE", new[] { "Canvas", "TLC_UI" }),
        ("LIGHT AND PICTURE", new[] { "Global Volume", "Directional Light", "all basement lights" }),
        ("WORLD", new[] { "Asylum Variant", "start area", "Main Gate Lock", "red key", "door object" }),
    };

    [MenuItem("Tools/The Last Corridor/Project/Make Prefabs And Sort Hierarchy")]
    public static string Run()
    {
        if (Application.isPlaying) return "playing";
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != "neww") return "open the level (neww) first";

        Dictionary<string, GameObject> roots = new Dictionary<string, GameObject>();
        foreach (GameObject g in scene.GetRootGameObjects()) roots[g.name] = g;

        string made = "";
        foreach ((string name, string file) p in new[] { ("enemy", "Joker"), ("Player", "Player"), ("Intro Theatre", "Intro Theatre"), ("Main Gate Lock", "Main Gate Lock"), ("headlamp", "Headlamp") })
        {
            if (!roots.TryGetValue(p.name, out GameObject g) || PrefabUtility.IsPartOfPrefabInstance(g)) continue;
            PrefabUtility.SaveAsPrefabAssetAndConnect(g, Folder + p.file + ".prefab", InteractionMode.AutomatedAction, out bool ok);
            g.name = p.name;                                       // scripts look some of them up by name
            made += p.file + (ok ? " " : "(FAILED) ");
        }

        int index = 0;
        foreach ((string section, string[] objects) s in Sections)
        {
            string title = "----------  " + s.section + "  ----------";
            if (!roots.TryGetValue(title, out GameObject line)) { line = new GameObject(title); line.isStatic = true; }
            line.tag = "EditorOnly";                                // not in the build
            line.transform.SetSiblingIndex(index++);
            foreach (string o in s.objects) if (roots.TryGetValue(o, out GameObject g)) g.transform.SetSiblingIndex(index++);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "prefabs: " + made + " sections=" + Sections.Length;
    }
}
#endif
