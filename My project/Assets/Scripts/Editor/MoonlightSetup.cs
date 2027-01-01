using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// THE FIRST ROOM OF THE GAME: moonlight through the high windows of the Day Room.
/// Without it the player wakes up in a black picture. Window panes of cold light lie on the floor, a weak glow shows the walls and the chairs.
/// The lamps have no shadows, so they cost next to nothing. During the projector film they are off (TheatreFilm.moonlight).
/// Run "Lamps: what can be seen from where" afterwards.
/// </summary>
public static class MoonlightSetup
{
    private const string Root = "Day Room Moonlight";

    [MenuItem("The Last Corridor/Setup Day Room Moonlight")]
    public static void Build()
    {
        GameObject old = GameObject.Find(Root);
        if (old != null) Object.DestroyImmediate(old);
        Transform root = new GameObject(Root).transform;
        Texture pane = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Menu/Window_Cookie.png");

        foreach (float z in new[] { -2.55f, -7f, -11.45f })
        {
            Light l = Spot(root, "Moon pane", new Vector3(14.9f, 4.9f, z), new Vector3(20.2f, 0f, z - 0.9f), 95f, 14f, 40f, 39f);
            l.cookie = pane;
        }
        Spot(root, "Moon fill", new Vector3(15.1f, 4.4f, -7f), new Vector3(27f, 1f, -7f), 10f, 22f, 130f, 40f);

        // the two chandeliers under the ceiling
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            if (l.name == "Point light (4)" || l.name == "Point light (5)") { l.intensity = 2f; EditorUtility.SetDirty(l); }

        TheatreFilm film = Object.FindAnyObjectByType<TheatreFilm>(FindObjectsInactive.Include);
        if (film != null) { film.moonlight = root.gameObject; EditorUtility.SetDirty(film); }
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Debug.Log("Day Room moonlight: 4 lamps" + (film == null ? " (TheatreFilm not found!)" : ""));
    }

    private static Light Spot(Transform root, string name, Vector3 from, Vector3 to, float intensity, float range, float angle, float inner)
    {
        Light l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(root);
        l.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
        l.type = LightType.Spot; l.color = new Color(0.60f, 0.72f, 0.95f);
        l.intensity = intensity; l.range = range; l.spotAngle = angle; l.innerSpotAngle = inner; l.shadows = LightShadows.None;
        return l;
    }
}
