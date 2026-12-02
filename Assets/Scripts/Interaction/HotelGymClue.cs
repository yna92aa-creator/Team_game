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

    internal Vector3 PromptPosition(Vector3 fallback) => evidence.GetPromptPosition(index, fallback);

    internal void DrawOutline(Camera camera) => evidence.DrawClueOutline(camera, index, this);

    public void Interact() => evidence.Open(index, GetComponent<Renderer>());
}
