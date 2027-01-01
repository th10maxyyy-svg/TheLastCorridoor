using Unity.AI.Navigation;
using UnityEngine;

/// <summary>
/// A doorway the joker can walk through. The NavMesh was baked with closed doors, so most rooms were islands: a player who
/// slipped into the kitchen or the surgery was safe for ever. This link joins both sides of the door. It is open for him as
/// soon as the player has opened the door once (DoorController.PlayerDiscovered) and it is not locked.
/// Placed by: The Last Corridor > Setup Joker Doorways
/// </summary>
[RequireComponent(typeof(NavMeshLink))]
public class JokerDoorway : MonoBehaviour
{
    [Tooltip("The door leaf / leaves of this doorway")]
    public DoorController[] doors;
    [Tooltip("The way down: only after he has broken into the basement")]
    public bool basementGate;

    private NavMeshLink link;
    private float next;
    private EnemyAI joker;

    void Awake()
    {
        link = GetComponent<NavMeshLink>();
        link.activated = false;
    }

    void Update()
    {
        if (Time.time < next) return;
        next = Time.time + 0.4f;
        bool open = false;
        foreach (DoorController d in doors) if (d != null && !d.IsLocked && (d.PlayerDiscovered || d.IsOpen)) open = true;
        if (basementGate && open)
        {
            if (joker == null) joker = FindAnyObjectByType<EnemyAI>(FindObjectsInactive.Include);
            open = joker != null && joker.MayEnterBasement;
        }
        if (link.activated != open) link.activated = open;
    }
}
