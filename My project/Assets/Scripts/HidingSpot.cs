using System.Collections;
using UnityEngine;

/// <summary>
/// A PLACE TO HIDE.
///   Nook    he slips in and crouches (the first two of the game)
///   Locker  he pulls the door open, steps in, turns round and pulls it shut - then he looks out through the slits of the door
///   Low     under a bed or a table: down on the floor, in, turn round - he sees the room from the height of a rat, and feet
/// PlayerController moves the player, EnemyAI searches for him, this knows the place (doors, slits, eyes that get used to the dark).
/// New ones are laid out by "Tools/Last Corridor/Hiding places".
/// </summary>
public class HidingSpot : MonoBehaviour, IInteractable
{
    public enum Kind { Nook, Locker, Low }

    [SerializeField] private Transform hidePosition;
    [SerializeField] private Transform exitPosition;

    [Header("What kind of place")]
    public Kind kind = Kind.Nook;
    [Tooltip("\"in the locker\", \"under the bed\"")]
    public string place = "";
    [Tooltip("Height of the eyes over the floor (Nook: the crouch height of the player is used)")]
    public float eyeHeight = 1.5f;
    public float lookYaw = 55f, lookUp = 35f, lookDown = 35f;
    [Header("Locker")]
    public DoorController door;
    [Tooltip("The clown likes to rip this one open first")]
    public DoorController neighbour;

    public Transform HidePoint => hidePosition;
    public Transform ExitPoint => exitPosition;
    /// <summary>Out of the hiding spot, into the room.</summary>
    public Vector3 Outward { get { Vector3 d = exitPosition.position - hidePosition.position; d.y = 0f; return d.normalized; } }

    public void Set(Transform hide, Transform exit) { hidePosition = hide; exitPosition = exit; }

    public string GetInteractPrompt()
    {
        return string.IsNullOrEmpty(place) ? "Press E to hide" : "Press E to hide " + place;
    }

    public void Interact(PlayerStats player)
    {
        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc != null && !pc.isHidden)
        {
            if (hidePosition == null || exitPosition == null)
            {
                Debug.LogWarning("HidingSpot: hidePosition ya exitPosition assign nahi hai!");
                return;
            }

            pc.EnterHiding(this);
            PlayerBehaviorTracker.ReportHide(this); // ADAPTIVE AI: remember where the player likes to hide
            GameProgress.PlayerHid();               // statistics + "Hide and Seek" achievement
        }
    }

    // ------------------------------------------------------------------ the door
    private float doorAt;
    private Coroutine moving;

    public void MoveDoor(float to, float time, bool sound = true)
    {
        if (door == null) return;
        if (moving != null) StopCoroutine(moving);
        moving = StartCoroutine(DoorRoutine(to, time, sound));
    }

    private IEnumerator DoorRoutine(float to, float time, bool sound)
    {
        float from = doorAt;
        if (sound && to > from) door.FurnitureSound(true, 0.55f);
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            doorAt = Mathf.Lerp(from, to, to < from ? k * k * (3f - 2f * k) : 1f - (1f - k) * (1f - k));
            door.Hold(doorAt);
            yield return null;
        }
        doorAt = to;
        door.Hold(to);
        if (sound && to < from) door.FurnitureSound(false, 0.5f);
        if (to <= 0f && !inside) door.Let(false);
        moving = null;
    }

    // ------------------------------------------------------------------ inside
    private bool inside;
    private GameObject slats;
    private Light night;
    private float nightTo;
    [Tooltip("How well he sees once his eyes are used to the dark")]
    public float strength = 3.6f;

    /// <summary>He is in, the door is shut: he sees the room through the slits, and his eyes get used to the dark.</summary>
    public void Inside(bool on)
    {
        if (kind == Kind.Nook) return;
        inside = on;
        if (kind == Kind.Locker && door != null)
        {
            if (on && slats == null) slats = BuildSlats();
            if (slats != null) slats.SetActive(on);
            Renderer r = door.GetComponent<Renderer>();
            if (r != null) r.enabled = !on;
        }
        if (night == null)
        {
            night = new GameObject("Eyes in the dark").AddComponent<Light>();
            night.transform.SetParent(transform, false);
            // from above his head into the room: it falls on whoever comes, and not on the inside of the door
            float floor = exitPosition.position.y - 0.98f;
            Vector3 front = kind == Kind.Locker && door != null ? new Vector3(door.GetComponent<Renderer>().bounds.center.x, 0f, door.GetComponent<Renderer>().bounds.center.z) + Outward * 0.12f : new Vector3(exitPosition.position.x, 0f, exitPosition.position.z) - Outward * 0.35f;
            night.transform.position = front + Vector3.up * (floor + (kind == Kind.Locker ? 2.25f : 1.15f));
            night.transform.rotation = Quaternion.LookRotation(Outward - Vector3.up * (kind == Kind.Locker ? 0.45f : 0.12f));
            night.type = LightType.Spot; night.spotAngle = 135f; night.innerSpotAngle = 60f; night.range = 9f; night.color = new Color(0.52f, 0.66f, 0.88f); night.shadows = LightShadows.None; night.intensity = 0f;
        }
        nightTo = on ? strength : 0f;
    }

    void Update()
    {
        if (night == null) return;
        night.intensity = Mathf.MoveTowards(night.intensity, nightTo, Time.deltaTime * (nightTo > 0f ? strength * 0.6f : 6f));
        night.enabled = night.intensity > 0.005f;
    }

    void OnDisable()
    {
        if (door != null && (inside || moving != null)) { Inside(false); door.Let(false); }
    }

    /// <summary>The clown tears the door open (locker) - what is left between them is nothing.</summary>
    public void TearOpen()
    {
        if (kind == Kind.Locker && door != null)
        {
            if (moving != null) { StopCoroutine(moving); moving = null; }
            Inside(false);
            doorAt = 1f;
            door.RipOpen();
        }
        else Inside(false);
    }

    /// <summary>Everything as it was (he is out, he died, the level starts again).</summary>
    public void Leave()
    {
        Inside(false);
        if (kind == Kind.Locker && door != null && !door.IsOpen) MoveDoor(0f, 0.5f);
    }

    // the door from inside: a sheet with real slits (the mesh of the door has them only as relief). Made in the space of the door leaf.
    private GameObject BuildSlats()
    {
        GameObject g = new GameObject("Slits");
        g.transform.SetParent(door.transform, false);
        MeshFilter f = g.AddComponent<MeshFilter>();
        MeshRenderer r = g.AddComponent<MeshRenderer>();
        MeshRenderer src = door.GetComponent<MeshRenderer>();
        r.sharedMaterial = src.sharedMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Bounds b = door.GetComponent<MeshFilter>().sharedMesh.bounds;
        float eye = door.transform.InverseTransformPoint(new Vector3(door.transform.position.x, hidePosition.position.y - 0.98f + eyeHeight, door.transform.position.z)).y;
        System.Collections.Generic.List<Vector3> v = new System.Collections.Generic.List<Vector3>();
        System.Collections.Generic.List<Vector2> uv = new System.Collections.Generic.List<Vector2>();
        System.Collections.Generic.List<int> t = new System.Collections.Generic.List<int>();
        float x0 = b.min.x - 0.03f, x1 = b.max.x + 0.03f, y0 = b.min.y - 0.02f, y1 = b.max.y + 0.02f, edge = 0.075f, z = b.center.z;
        const int slits = 6; const float gap = 0.027f, bar = 0.021f;
        float low = eye - (slits * gap + (slits - 1) * bar) * 0.5f - 0.004f, high = low + slits * gap + (slits - 1) * bar;
        Box(v, uv, t, new Vector3(x0, y0, z), new Vector3(x1, low, z), 0.012f, 0f);
        Box(v, uv, t, new Vector3(x0, high, z), new Vector3(x1, y1, z), 0.012f, 0f);
        Box(v, uv, t, new Vector3(x0, low, z), new Vector3(x0 + edge, high, z), 0.012f, 0f);
        Box(v, uv, t, new Vector3(x1 - edge, low, z), new Vector3(x1, high, z), 0.012f, 0f);
        for (int i = 0; i < slits - 1; i++)
        {
            float y = low + gap + i * (gap + bar);
            Box(v, uv, t, new Vector3(x0 + edge - 0.004f, y, z), new Vector3(x1 - edge + 0.004f, y + bar, z), 0.007f, 0.016f);
        }
        Mesh m = new Mesh { name = "Slits" };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        f.sharedMesh = m;
        return g;
    }

    private static void Box(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<Vector2> uv, System.Collections.Generic.List<int> t, Vector3 a, Vector3 b, float thick, float lean)
    {
        // 8 corners; 'lean' pushes the upper edge back like the blade of a shutter
        Vector3[] c = new Vector3[8];
        for (int i = 0; i < 8; i++) c[i] = new Vector3((i & 1) == 0 ? a.x : b.x, (i & 2) == 0 ? a.y : b.y, a.z + ((i & 4) == 0 ? -thick : thick) + ((i & 2) == 0 ? -lean : lean) * 0.5f);
        int[] q = { 0, 2, 3, 1, 5, 7, 6, 4, 4, 6, 2, 0, 1, 3, 7, 5, 2, 6, 7, 3, 4, 0, 1, 5 };
        for (int i = 0; i < 24; i += 4)
        {
            int s = v.Count;
            for (int k = 0; k < 4; k++) { Vector3 p = c[q[i + k]]; v.Add(p); uv.Add(new Vector2(0.30f + p.x * 0.35f, 0.62f + p.y * 0.12f)); }
            t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
        }
    }
}
