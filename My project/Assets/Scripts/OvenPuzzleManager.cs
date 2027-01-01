using UnityEngine;
using UnityEngine.Events;

public class OvenPuzzleManager : MonoBehaviour
{
    [Header("Oven Dials")]
    public OvenDial oven1;
    public OvenDial oven2;
    public OvenDial oven3;

    [Header("Target Recipe (Clues)")]
    public int targetTemp1 = 400;
    public int targetTemp2 = 200;
    public int targetTemp3 = 500;

    [Header("Climax Settings")]
    public GameObject charredCorpsePrefab;
    public Transform corpseSpawnPoint;
    public GameObject classroomKey;
    public AudioSource audioSource;
    public AudioClip ovenBurstSound;
    public ParticleSystem fireBurstParticle;

    [Tooltip("The iron ovens and what they do to the player")] public OvenFinale horror;

    [Header("Events")]
    public UnityEvent onPuzzleSolved;

    private bool isSolved = false;
    /// <summary>Read by the objective / achievement system (GameProgress).</summary>
    public bool IsSolved => isSolved;
    private string SaveFlag => "OvenDone_" + SaveManager.GetSceneObjectId(transform);

    void Start()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

        if (SaveManager.instance != null && SaveManager.instance.HasFlag(SaveFlag))
        {
            isSolved = true;
            if (oven1 != null) oven1.LockDial();
            if (oven2 != null) oven2.LockDial();
            if (oven3 != null) oven3.LockDial();
            if (classroomKey != null) classroomKey.SetActive(true);
            if (horror != null) horror.Afterwards();
            return;
        }
        
        if (classroomKey != null) classroomKey.SetActive(false); // Hide the key initially
    }

    /// <summary>With the iron ovens the needle has to arrive first - and each right oven gives its own sign.</summary>
    private bool Right(OvenDial d, int target) => d != null && d.oven != null && d.GetCurrentTemp() == target && d.oven.Settled;
    private int stage;
    private float nextSign;

    void Update()
    {
        if (isSolved || horror == null || Time.time < nextSign) return;
        bool one = Right(oven1, targetTemp1), two = Right(oven2, targetTemp2);
        if (stage < 1 && one) { stage = 1; nextSign = Time.time + 5f; horror.Sign(0); return; }
        if (stage < 2 && one && two) { stage = 2; nextSign = Time.time + 3.8f; horror.Sign(1); return; }
        if (one && two && Right(oven3, targetTemp3)) SolvePuzzle();
    }

    public void CheckPuzzle()
    {
        if (isSolved || horror != null) return;

        if (oven1.GetCurrentTemp() == targetTemp1 &&
            oven2.GetCurrentTemp() == targetTemp2 &&
            oven3.GetCurrentTemp() == targetTemp3)
        {
            SolvePuzzle();
        }
    }

    private void SolvePuzzle()
    {
        isSolved = true;
        if (SaveManager.instance != null) SaveManager.instance.SetFlag(SaveFlag);
        Debug.Log("Oven Puzzle Solved! Burn them!");

        // Lock all dials so player can't mess with them anymore
        oven1.LockDial();
        oven2.LockDial();
        oven3.LockDial();

        if (horror != null)
        {
            horror.StartCoroutine(horror.Play());
            if (onPuzzleSolved != null) onPuzzleSolved.Invoke();
            return;
        }

        // Play burst effects
        if (ovenBurstSound != null) audioSource.PlayOneShot(ovenBurstSound);
        if (fireBurstParticle != null) fireBurstParticle.Play();

        // Spawn the charred corpse
        if (charredCorpsePrefab != null && corpseSpawnPoint != null)
        {
            Instantiate(charredCorpsePrefab, corpseSpawnPoint.position, corpseSpawnPoint.rotation);
        }

        // Show the Classroom Key inside or near the oven
        if (classroomKey != null)
        {
            classroomKey.SetActive(true);
        }

        // Trigger any cinematic events (like Ambush or Lights flickering)
        if (onPuzzleSolved != null)
        {
            onPuzzleSolved.Invoke();
        }
    }
}
