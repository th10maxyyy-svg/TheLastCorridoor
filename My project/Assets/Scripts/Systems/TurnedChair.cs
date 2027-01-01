using UnityEngine;

/// <summary>A chair that may stand differently when the player comes back into the room (AsylumMotion). Chosen and measured by LifeSetup.</summary>
public class TurnedChair : MonoBehaviour
{
    [Tooltip("The side one sits down from, in the chair's own space")]
    public Vector3 front;
    [Tooltip("The size of the mesh, in the chair's own space")]
    public Bounds box;
}
