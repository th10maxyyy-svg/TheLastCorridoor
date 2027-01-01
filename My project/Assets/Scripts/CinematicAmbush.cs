using UnityEngine;
using UnityEngine.AI;

public class CinematicAmbush : MonoBehaviour
{
    [Header("Enemy Setup")]
    [Tooltip("The Enemy that will ambush the player")]
    public EnemyAI enemy;
    [Tooltip("Where the enemy should spawn when the ambush starts")]
    public Transform ambushSpawnPoint;

    [Header("Tease / Jumpscare Settings")]
    [Tooltip("The scary sound to play right when he spawns!")]
    public AudioClip ambushScream;
    [Tooltip("If true, plays a Jumpscare animation (Tease) instead of chasing.")]
    public bool useTeaseInsteadOfChase = true;
    [Tooltip("How long the enemy yells/teases before walking away")]
    public float teaseDuration = 3f;
    [Tooltip("Optional: Where the enemy walks away to after the jumpscare")]
    public Transform teaseLeaveTarget;

    [Header("Drag to Basement (Story Transition)")]
    [Tooltip("Agar true hai, to enemy player ko maar kar game over nahi karega, balke basement mein phenk dega!")]
    public bool isBasementTransition = false;
    [Tooltip("Wo khali jagah (Empty GameObject) jahan player basement mein giray ga")]
    public Transform basementSpawnPoint;
    [Tooltip("Where he lies when the door opens (blue arrow = his feet)")]
    public Transform wakeBody;
    [Tooltip("The basement corridor through which he drags the player")]
    public Transform laneFrom, laneTo;

    private AudioSource audioSource;
    private bool hasAmbushed = false;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

        // WORLD STATE: respawn ke baad wahi jumpscare / basement drag dobara na chale
        saveFlag = "Ambush_" + SaveManager.GetSceneObjectId(transform);
        if (SaveManager.instance != null && SaveManager.instance.HasFlag(saveFlag)) hasAmbushed = true;

        // RESUME FIX: the game was closed after the Guard Room was unlocked but BEFORE the player reached the basement
        // (e.g. during the jumpscare). The door is open but the event never finished - replay it as soon as the player
        // comes back to that door, instead of leaving him upstairs with the story broken.
        if (isBasementTransition && !hasAmbushed && SaveManager.instance != null)
        {
            pendingDoor = FindStoryDoor();
            if (pendingDoor != null && SaveManager.instance.IsDoorUnlocked(pendingDoor.DoorID))
            {
                pendingRetrigger = true;
                Debug.Log("[Ambush] Resume: the basement event was not finished - it will replay at " + pendingDoor.name);
            }
        }
    }

    private bool pendingRetrigger;
    private DoorController pendingDoor;
    private Transform pendingPlayer;

    private DoorController FindStoryDoor()
    {
        foreach (DoorController d in FindObjectsByType<DoorController>(FindObjectsInactive.Include))
            if (d.ambushToTrigger == this) return d;
        foreach (DoorController d in FindObjectsByType<DoorController>(FindObjectsInactive.Include))
            if (!string.IsNullOrEmpty(d.RequiredKey) && d.RequiredKey.ToLower().Contains("guard")) return d;
        return null;
    }

    void Update()
    {
        if (!pendingRetrigger || hasAmbushed || pendingDoor == null) return;
        if (pendingPlayer == null)
        {
            PlayerController p = FindAnyObjectByType<PlayerController>();
            if (p == null) return;
            pendingPlayer = p.transform;
        }
        Vector3 d = pendingDoor.transform.position - pendingPlayer.position;
        if (Mathf.Abs(d.y) < 2.5f && new Vector2(d.x, d.z).magnitude < 3.5f)
        {
            pendingRetrigger = false;
            TriggerAmbush(true);
        }
    }

    /// <summary>The basement event is only marked as done once the player really lies in the basement.</summary>
    private System.Collections.IEnumerator MarkDoneWhenInBasement(Transform player)
    {
        float timeout = Time.time + 40f;
        while (Time.time < timeout)
        {
            if (player != null && basementSpawnPoint != null && Vector3.Distance(player.position, basementSpawnPoint.position) < 3f)
            {
                if (SaveManager.instance != null && !string.IsNullOrEmpty(saveFlag)) SaveManager.instance.SetFlag(saveFlag);
                AmbushLog("player is in the basement - event saved as done");
                yield break;
            }
            yield return new WaitForSeconds(0.25f);
        }
    }

    private string saveFlag;

    [Header("Trigger Settings")]
    [Tooltip("Agar true hai, to player iske qareeb jayega to ye trigger ho jayega (like hallway jumpscare). Agar false hai to sirf Door khulne par chalega!")]
    public bool triggerOnWalk = false;

    private void OnTriggerEnter(Collider other)
    {
        if (triggerOnWalk && other.CompareTag("Player"))
        {
            TriggerAmbush();
        }
    }

    // Call this from DoorController's "OnLockedInteract" Event or just walk into the Trigger!
    public void TriggerAmbush(bool forceChase = false)
    {
        Debug.Log("TriggerAmbush called on GameObject: " + gameObject.name + " | Force Chase: " + forceChase);
        
        if (hasAmbushed && !forceChase) 
        {
            Debug.LogWarning("Ambush SKIPPED on " + gameObject.name + " because it was already triggered earlier!");
            return; // Only ambush once, unless forced!
        }
        hasAmbushed = true;
        pendingRetrigger = false;
        // the basement event is saved as done only when the player has really been dropped in the basement
        // (if the game is closed during the jumpscare, it replays next time instead of being lost)
        if (!isBasementTransition && SaveManager.instance != null && !string.IsNullOrEmpty(saveFlag)) SaveManager.instance.SetFlag(saveFlag);

        // Play the sudden scream! (not in the basement scene: there he only says his tease line)
        if (ambushScream != null && !isBasementTransition)
        {
            audioSource.PlayOneShot(ambushScream);
        }

        if (enemy != null && ambushSpawnPoint != null)
        {
            NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
            
            // Fix: NavMeshAgent ko pehle band kar ke position set karni parti hai, warna Unity usay disable kar deta hai aur wo putla ban jata hai!
            if (agent != null) agent.enabled = false;
            
            enemy.transform.position = ambushSpawnPoint.position;
            enemy.EnsureActive();
            
            if (agent != null) 
            {
                agent.enabled = true;
                agent.Warp(ambushSpawnPoint.position);
            }

            // Tell the enemy to Jumpscare or Chase!
            Transform playerTransform = null;
            PlayerStats stats = FindAnyObjectByType<PlayerStats>();

            if (stats != null) 
            {
                playerTransform = stats.transform;
            }

            // Tareeqa 2: Name se dhoondo (Hierarchy mein jo naam hai)
            if (playerTransform == null)
            {
                GameObject p = GameObject.Find("Player");
                if (p != null) playerTransform = p.transform;
            }

            // Tareeqa 3: Tag se dhoondo
            if (playerTransform == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) playerTransform = p.transform;
            }

            if (playerTransform != null)
            {
                // NAYA: Story Transition Check!
                if (isBasementTransition && basementSpawnPoint != null)
                {
                    // WORLD STATE: Mark Nightmare as active so the enemy stays awake while player is in basement!
                    ProgressionManager pm = FindAnyObjectByType<ProgressionManager>();
                    if (pm != null) pm.StartNightmarePhase();

                    // Jumpscare karega, uske baad player behosh hoga!
                    StartCoroutine(ExecuteBasementTransition(playerTransform));
                }
                else if (useTeaseInsteadOfChase && !forceChase)
                {
                    enemy.StartTeasing(playerTransform, teaseDuration, teaseLeaveTarget);
                    // WORLD STATE: Mark Nightmare as active even if teasing, so it doesn't go back to sleep!
                    ProgressionManager pm = FindAnyObjectByType<ProgressionManager>();
                    if (pm != null) pm.StartNightmarePhase();
                }
                else
                {
                    enemy.ForceAwaken(playerTransform.position);
                    
                    // WORLD STATE: Mark Nightmare as active so it survives death!
                    ProgressionManager pm = FindAnyObjectByType<ProgressionManager>();
                    if (pm != null) pm.StartNightmarePhase();
                }
            }
            else
            {
                Debug.LogWarning("Ambush script couldn't find the Player by Script, Name, OR Tag!");
            }
            
            Debug.Log("Cinematic Ambush Started!");
        }
        else
        {
            Debug.LogWarning("Ambush script is missing the Enemy or Spawn Point reference!");
        }
    }

    /// <summary>Writes a line to the Console AND to "My project/Logs/AmbushDebug.txt" (so the scene can be checked after a test).</summary>
    public static void AmbushLog(string msg)
    {
        Debug.Log("[Ambush] " + msg);
#if UNITY_EDITOR
        try
        {
            string p = System.IO.Path.Combine(Application.dataPath, "../Logs/AmbushDebug.txt");
            System.IO.File.AppendAllText(p, System.DateTime.Now.ToString("HH:mm:ss.fff") + "  " + msg + "\n");
        }
        catch { }
#endif
    }

    /// <summary>The clown wakes up in the guard room and drags the player into the basement (the scene itself: JokerScenes).</summary>
    private System.Collections.IEnumerator ExecuteBasementTransition(Transform playerTransform)
    {
        PlayerController pc = playerTransform.GetComponent<PlayerController>();
        if (pc == null) yield break;
        pc.isCinematicPlaying = true;
        pc.SetBodyVisible(false);
        AmbushLog("---- THE CLOWN WAKES UP ---- player=" + playerTransform.position);

        DoorController door = FindStoryDoor();
        if (wakeBody == null) door = null;
        yield return JokerScenes.WakeUp(enemy, pc, door, wakeBody);

        pc.isCinematicPlaying = false;
        AmbushLog("drag to the basement");
        pc.TriggerDragToBasementCinematic(basementSpawnPoint, enemy.gameObject, laneFrom, laneTo);
        StartCoroutine(MarkDoneWhenInBasement(playerTransform));
    }
}
