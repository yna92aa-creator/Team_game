using UnityEngine;

public class HingedDoor : MonoBehaviour, IInteractable
{
    [SerializeField] float openAngle = 95f;
    [SerializeField, Min(0.01f)] float duration = 0.35f;

    Quaternion closedRotation;
    float progress;

    public bool IsOpen { get; private set; }

    void Awake() => closedRotation = transform.localRotation;

    public void Interact() => IsOpen = !IsOpen;

    void Update()
    {
        float target = IsOpen ? 1f : 0f;
        if (progress == target) return;

        progress = Mathf.MoveTowards(progress, target, Time.deltaTime / duration);
        float eased = Mathf.SmoothStep(0f, 1f, progress);
        transform.localRotation = closedRotation * Quaternion.AngleAxis(openAngle * eased, Vector3.up);
    }
}
