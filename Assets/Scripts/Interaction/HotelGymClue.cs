using UnityEngine;

public sealed class HotelGymClue : MonoBehaviour, IInteractable
{
    HotelGymEvidence evidence;
    int index;

    internal void Initialize(HotelGymEvidence owner, int clueIndex)
    {
        evidence = owner;
        index = clueIndex;
    }

    public void Interact() => evidence.Open(index, GetComponent<Renderer>());
}
