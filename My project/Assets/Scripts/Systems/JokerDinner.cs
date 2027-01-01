using System.Collections;
using UnityEngine;

/// <summary>
/// Waits in the dining room until the key is taken from the table, then the host himself appears (JokerTorment, Play.Dinner). Only once per game.
/// Sits on the object that holds the dead of this room; placed by GoreDressing.
/// </summary>
public class JokerDinner : MonoBehaviour
{
    public KeyItem key;
    public Transform dish;
    [Tooltip("The dining room (world)")] public Bounds room = new Bounds(new Vector3(-21.9f, 1.7f, -7.2f), new Vector3(14f, 3.6f, 17.6f));
    public float wait = 1.3f;
    [Tooltip("Where he goes on with his stroll")] public Vector3 exit = new Vector3(-9f, 0f, 12.5f);

    private const string Flag = "TLC_JokerDinner";
    private Vector3 place;
    private bool started, sawKey;

    void Start()
    {
        sawKey = key != null && key.gameObject.activeInHierarchy;
        if (sawKey) place = key.transform.position;
        if (SaveManager.instance != null && SaveManager.instance.HasFlag(Flag)) enabled = false;
    }

    void Update()
    {
        if (started) return;
        // (on a loaded game the key is gone from the start: then he has missed his moment)
        if (!sawKey) { enabled = false; return; }
        if (key != null && key.gameObject.activeInHierarchy && (key.transform.position - place).sqrMagnitude < 0.25f) return;
        started = true;
        StartCoroutine(Serve());
    }

    private IEnumerator Serve()
    {
        yield return new WaitForSeconds(wait);
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        EnemyAI ai = FindAnyObjectByType<EnemyAI>(FindObjectsInactive.Include);
        if (pc == null || ai == null) yield break;
        // he comes when nothing else is going on, and only while the player is still in here
        for (float t = 0f; t < 90f; t += Time.deltaTime)
        {
            JokerTorment j = ai.GetComponent<JokerTorment>();
            bool free = ai.gameObject.activeInHierarchy && ai.isActiveAndEnabled && j != null && j.Current == JokerTorment.Play.None && !BigScares.Playing &&
                        (ai.State == EnemyAI.AIState.Patrol || ai.State == EnemyAI.AIState.Search || ai.State == EnemyAI.AIState.InvestigateSound);
            if (free && room.Contains(pc.transform.position) && !pc.isCinematicPlaying && !pc.isDead && !pc.isHidden && Vector3.Distance(pc.transform.position, dish.position) > 2.6f)
            {
                j.dish = dish; j.guests = transform; j.exit = exit;
                j.Begin(JokerTorment.Play.Dinner);
                if (SaveManager.instance != null) SaveManager.instance.SetFlag(Flag);
                enabled = false;
                yield break;
            }
            yield return null;
        }
    }
}
