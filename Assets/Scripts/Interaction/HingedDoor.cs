using UnityEngine;

public class HingedDoor : MonoBehaviour, IInteractable
{
    [SerializeField] float openAngle = 95f;
    [SerializeField, Min(0.01f)] float duration = 0.35f;
    [SerializeField] HingedDoor pairedDoor;
    [SerializeField] bool startsOpen;

    Quaternion closedRotation;
    float progress;
    MeshRenderer gapSeal;
    AudioSource openAudio, closeAudio;

    public bool IsOpen { get; private set; }

    internal void ReverseOpeningDirection() => openAngle = -openAngle;

    internal void SetOpeningSound(string resource) =>
        openAudio = FirstPersonDetective.CreateCaseAudio(gameObject, resource, .28f, false);

    internal void SetClosingSound(string resource) =>
        closeAudio = FirstPersonDetective.CreateCaseAudio(gameObject, resource, .28f, false);

    void Awake()
    {
        closedRotation = transform.localRotation;
        if (startsOpen)
        {
            IsOpen = true;
            progress = 1f;
            transform.localRotation = closedRotation * Quaternion.AngleAxis(openAngle, Vector3.up);
        }
        if (gameObject.scene.path == OpeningSequence.TeamGameScenePath)
        {
            SetOpeningSound("StorageRoomDoorOpen");
            SetClosingSound("StorageRoomDoorClose");
        }
    }

    void Start()
    {
        if (pairedDoor == null) return;
        var firstPanel = GetComponentInChildren<MeshRenderer>();
        var secondPanel = pairedDoor.GetComponentInChildren<MeshRenderer>();
        if (firstPanel == null || secondPanel == null) return;

        Bounds opening = firstPanel.bounds;
        opening.Encapsulate(secondPanel.bounds);
        Vector3 size = opening.size;
        bool thinAlongX = size.x < size.z;
        if (size.y < 1f || Mathf.Min(size.x, size.z) > .45f) return;

        // Put the opaque seal inside the door thickness, slightly overlapping the jambs.
        var seal = GameObject.CreatePrimitive(PrimitiveType.Cube);
        seal.name = "Closed Double Door Gap Seal";
        seal.transform.SetParent(transform.parent, false);
        seal.transform.position = opening.center;
        Vector3 worldSize = thinAlongX
            ? new Vector3(.012f, size.y + .12f, size.z + .12f)
            : new Vector3(size.x + .12f, size.y + .12f, .012f);
        seal.transform.rotation = Quaternion.identity;
        Vector3 scale = seal.transform.lossyScale;
        seal.transform.localScale = new Vector3(
            worldSize.x / Mathf.Abs(scale.x),
            worldSize.y / Mathf.Abs(scale.y),
            worldSize.z / Mathf.Abs(scale.z));
        var collider = seal.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        gapSeal = seal.GetComponent<MeshRenderer>();
        gapSeal.sharedMaterial = firstPanel.sharedMaterial;
        gapSeal.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void LateUpdate()
    {
        if (gapSeal != null)
            gapSeal.enabled = progress == 0f && pairedDoor.progress == 0f;
    }

    public void Interact()
    {
        IsOpen = !IsOpen;
        if (IsOpen && openAudio) openAudio.Play();
    }

    void Update()
    {
        float target = IsOpen ? 1f : 0f;
        if (progress == target) return;

        progress = Mathf.MoveTowards(progress, target, Time.deltaTime / duration);
        // 문이 완전히 닫히는 순간 '탁' 소리
        if (progress == 0f && !IsOpen && closeAudio) closeAudio.Play();
        float eased = Mathf.SmoothStep(0f, 1f, progress);
        transform.localRotation = closedRotation * Quaternion.AngleAxis(openAngle * eased, Vector3.up);
    }
}
