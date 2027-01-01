using UnityEngine;

/// <summary>
/// One more shot for the taser. Lies on tables and shelves in different rooms, can be picked up before or after the taser
/// itself is found, and stays taken for the rest of the game (save flag).
/// Placed by the menu: Tools / The Last Corridor / Taser / Set Up Taser.
/// </summary>
public class TaserCartridge : MonoBehaviour, IInteractable
{
    public AudioClip pickupSound;

    private string Flag => "TaserCartridge_" + SaveManager.GetSceneObjectId(transform);

    void Start()
    {
        if (SaveManager.instance != null && SaveManager.instance.HasFlag(Flag)) { Destroy(gameObject); return; }
        if (GetComponent<ItemGlint>() == null) gameObject.AddComponent<ItemGlint>();
    }

    public string GetInteractPrompt() => "Press E to take the taser cartridge   (+1 shot)";

    public void Interact(PlayerStats playerStats)
    {
        if (SaveManager.instance != null) SaveManager.instance.SetFlag(Flag);
        TaserGun.AddCartridge();
        if (pickupSound != null) PlayerFeel.Sound(pickupSound, 0.8f);
        int n = TaserGun.Shots;
        InteractionRaycast.Notify(playerStats, TaserGun.Equipped != null
            ? "Taser cartridge.  Shots: " + n
            : "Taser cartridge. Somewhere here must be the taser it belongs to.", 3f);
        Destroy(gameObject);
    }
}
