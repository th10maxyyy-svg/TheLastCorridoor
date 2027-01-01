using UnityEngine;

public class OvenDial : MonoBehaviour, IInteractable
{
    [Header("Settings")]
    public int[] availableTemperatures = { 0, 100, 200, 300, 400, 500 };
    public int currentIndex = 0;
    
    [Tooltip("The visual dial object that will rotate")]
    public Transform dialTransform;
    
    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip clickSound;

    public OvenPuzzleManager puzzleManager;
    [Tooltip("The iron oven this dial belongs to (needle, fire, sounds)")] public IronOven oven;

    private bool isLocked = false;

    void Start()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        
        UpdateDialVisual();
    }

    public string GetInteractPrompt()
    {
        if (isLocked) return "The dial does not move any more";
        return "Press E to turn the dial   " + GetCurrentTemp() + "°";
    }

    public void Interact(PlayerStats playerStats)
    {
        if (isLocked) return;

        currentIndex++;
        if (currentIndex >= availableTemperatures.Length)
        {
            currentIndex = 0; // Reset to 0
        }

        UpdateDialVisual();

        if (clickSound != null) audioSource.PlayOneShot(clickSound, 0.6f);

        if (puzzleManager != null)
        {
            puzzleManager.CheckPuzzle();
        }
    }

    public int GetCurrentTemp()
    {
        return availableTemperatures[currentIndex];
    }

    public void LockDial()
    {
        isLocked = true;
    }

    private bool shown;
    private void UpdateDialVisual()
    {
        if (oven != null) { oven.Set(currentIndex, availableTemperatures.Length, GetCurrentTemp(), !shown); shown = true; }
        if (dialTransform != null)
        {
            // Simple rotation logic (dividing 360 degrees by number of options)
            float anglePerStep = 360f / availableTemperatures.Length;
            float targetAngle = currentIndex * anglePerStep;
            
            // Assuming the dial rotates on the Z axis
            dialTransform.localRotation = Quaternion.Euler(0, 0, -targetAngle);
        }
    }
}
