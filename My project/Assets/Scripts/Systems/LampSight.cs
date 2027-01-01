using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SPEED FOR WEAK PCS: which lamps can be seen from where.
/// The asylum has more than a hundred burning lamps and most of them stand behind walls. The graphics card had to work on all of them.
/// "Tools/Last Corridor/Lamps: what can be seen from where" writes a map: for every square metre of floor the lamps whose light can be seen from there.
/// In the game only those lamps (and the ones of every place within the next steps) are given to the renderer. The picture stays the same.
/// The lamps are not switched off: "enabled" and "intensity" belong to the scripts of the game, only the culling mask is used here.
/// </summary>
public class LampSight : MonoBehaviour
{
    public Light[] lamps;
    public Vector3[] places;            // eye points of the map
    public byte[] seen;                 // one bit for each lamp, place after place
    [Tooltip("Lamps of all places so near are on: nothing can pop up when he steps around a corner (metres)")]
    public float reach = 1.7f;

    public static LampSight Instance { get; private set; }
    /// <summary>For tests: false = every lamp is drawn.</summary>
    public static bool Working = true;
    public int Shown { get; private set; }

    private readonly Dictionary<Vector2Int, List<int>> grid = new Dictionary<Vector2Int, List<int>>();
    private const float Square = 3f;
    private int[] masks;                // what the lamps had before
    private bool[] want, now;
    private Camera[] cams = new Camera[8];
    private readonly List<Vector3> last = new List<Vector3>();
    private bool lastWorking = true;

    private int Row => (lamps.Length + 7) / 8;

    private void OnEnable()
    {
        Instance = this;
        if (lamps == null || places == null || seen == null || seen.Length != Row * places.Length) { enabled = false; return; }
        grid.Clear();
        for (int i = 0; i < places.Length; i++)
        {
            Vector2Int k = Key(places[i]);
            if (!grid.TryGetValue(k, out List<int> l)) grid[k] = l = new List<int>();
            l.Add(i);
        }
        masks = new int[lamps.Length]; want = new bool[lamps.Length]; now = new bool[lamps.Length];
        for (int i = 0; i < lamps.Length; i++) { now[i] = true; masks[i] = lamps[i] != null ? lamps[i].cullingMask : -1; }
        last.Clear();
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
        if (now != null) for (int i = 0; i < now.Length; i++) Show(i, true);
    }

    private static Vector2Int Key(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / Square), Mathf.FloorToInt(p.z / Square));

    private void Show(int i, bool on)
    {
        if (now[i] == on) return;
        now[i] = on;
        if (lamps[i] != null) lamps[i].cullingMask = on ? masks[i] : 0;
    }

    private void LateUpdate()
    {
        int n = Camera.allCamerasCount;
        if (cams.Length < n) cams = new Camera[n + 4];
        n = Camera.GetAllCameras(cams);
        bool moved = last.Count != n || Working != lastWorking;
        for (int i = 0; i < n && !moved; i++) moved = (cams[i].transform.position - last[i]).sqrMagnitude > 0.09f;
        if (!moved) return;
        last.Clear();
        for (int i = 0; i < n; i++) last.Add(cams[i].transform.position);
        lastWorking = Working;

        for (int i = 0; i < want.Length; i++) want[i] = !Working;
        for (int c = 0; c < n && Working; c++)
            if (!Look(last[c])) for (int i = 0; i < want.Length; i++) want[i] = true;       // a camera at a place that is not in the map: all lamps
        Shown = 0;
        for (int i = 0; i < want.Length; i++) { Show(i, want[i]); if (want[i]) Shown++; }
    }

    /// <summary>Adds the lamps of all places around p. False = this place is unknown.</summary>
    private bool Look(Vector3 p)
    {
        bool near = false;
        Vector2Int k = Key(p);
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                if (!grid.TryGetValue(new Vector2Int(k.x + x, k.y + z), out List<int> l)) continue;
                for (int q = 0; q < l.Count; q++)
                {
                    Vector3 d = places[l[q]] - p;
                    if (Mathf.Abs(d.y) > 2.2f) continue;
                    float f = d.x * d.x + d.z * d.z;
                    if (f > reach * reach) continue;
                    if (f < 1.44f) near = true;
                    int row = l[q] * Row;
                    for (int i = 0; i < lamps.Length; i++) if ((seen[row + (i >> 3)] & (1 << (i & 7))) != 0) want[i] = true;
                }
            }
        return near;
    }
}
