using UnityEngine;

public class RoomPassage : MonoBehaviour
{
    [SerializeField] Transform writersRoom;
    [SerializeField] Transform studio;
    [SerializeField] string writersRoomExitSign = "나가기";
    [SerializeField] string studioExitSign = "나가기";

    public Renderer WritersFloor { get; private set; }
    public Renderer StudioFloor { get; private set; }
    public Bounds StudioWalkableBounds { get; private set; }

    Transform _writersDoor;
    Transform _studioDoor;

    public void Initialize(string floorName, CharacterController player)
    {
        WritersFloor = FindInRoom(writersRoom, floorName)?.GetComponent<Renderer>();
        StudioFloor = FindInRoom(studio, floorName)?.GetComponent<Renderer>();
        _writersDoor = FindInRoom(writersRoom, "출입문");
        var leftDoor = FindInRoom(studio, "Left_Studio_Door");
        _studioDoor = leftDoor == null ? null : FindInRoom(leftDoor, "Door_Panel");

        if (WritersFloor == null || StudioFloor == null || _writersDoor == null || _studioDoor == null)
            Debug.LogWarning("[RoomPassage] 두 방의 바닥과 출입문을 확인하세요.", this);

        if (StudioFloor != null) ConfigureStudioEntrance(player);
        ConfigureDoorSigns();
    }

    public bool TryGetDestination(Vector3 position, out Renderer floor, out Transform door, out string direction)
    {
        if (IsNearDoor(position, _writersDoor))
        {
            floor = StudioFloor;
            door = _studioDoor;
            direction = "라디오룸으로";
        }
        else if (IsNearDoor(position, _studioDoor))
        {
            floor = WritersFloor;
            door = _writersDoor;
            direction = "직원실로";
        }
        else
        {
            floor = null;
            door = null;
            direction = null;
        }
        return floor != null && door != null;
    }

    static bool IsNearDoor(Vector3 position, Transform door)
    {
        if (door == null || !door.TryGetComponent<Renderer>(out var renderer)) return false;
        Vector3 closest = renderer.bounds.ClosestPoint(position);
        return (position - closest).sqrMagnitude <= 1.25f * 1.25f;
    }

    void ConfigureStudioEntrance(CharacterController player)
    {
        Bounds floor = StudioFloor.bounds;
        StudioWalkableBounds = floor;
        var door = FindInRoom(studio, "출입문");
        var frame = FindInRoom(studio, "문틀")?.GetComponent<Renderer>();
        var annex = FindInRoom(studio, "조정실 벽")?.GetComponent<Renderer>();
        if (door == null || !door.TryGetComponent<Renderer>(out var leaf) || frame == null || annex == null)
        {
            Debug.LogWarning("[RoomPassage] 라디오룸 출입문과 조정실 모델을 확인하세요.", this);
            return;
        }

        Bounds annexFloor = annex.bounds;
        Bounds combined = floor;
        combined.Encapsulate(new Vector3(annexFloor.min.x, floor.max.y, annexFloor.min.z));
        combined.Encapsulate(new Vector3(annexFloor.max.x, floor.max.y, annexFloor.max.z));
        StudioWalkableBounds = combined;

        var sign = FindInRoom(studio, "문패 글자");
        if (sign != null) sign.SetParent(door, true);
        var backdrop = FindInRoom(studio, "문 뒤 그림자")?.GetComponent<Renderer>();
        if (backdrop != null) backdrop.enabled = false;

        // The FBX exports this leaf 32 degrees ajar, with its origin on the hinge.
        Vector3 fromHinge = Vector3.ProjectOnPlane(leaf.bounds.center - door.position, Vector3.up);
        Vector3 towardJamb = Vector3.ProjectOnPlane(frame.bounds.center - door.position, Vector3.up);
        float closeAngle = 32f * Mathf.Sign(Vector3.SignedAngle(fromHinge, towardJamb, Vector3.up));
        door.RotateAround(door.position, Vector3.up, closeAngle);
        var toggle = door.gameObject.AddComponent<DoorToggle>();
        toggle.hingePoint = door.position;
        toggle.openAngle = -95f * Mathf.Sign(closeAngle);
        if (!door.TryGetComponent<Collider>(out var doorCollider))
            doorCollider = door.gameObject.AddComponent<BoxCollider>();
        toggle.ConfigurePassageCollision(player, doorCollider);

        // Support the controller from inside the door frame to the annex slab.
        float side = Mathf.Sign(annexFloor.center.z - floor.center.z);
        float edge = side > 0f ? frame.bounds.min.z : frame.bounds.max.z;
        float annexEdge = side > 0f ? annexFloor.min.z : annexFloor.max.z;
        float farEdge = annexEdge + side * player.radius;
        var threshold = new GameObject("Control Room Threshold").AddComponent<BoxCollider>();
        threshold.transform.SetParent(transform, false);
        threshold.transform.position = new Vector3(frame.bounds.center.x, floor.max.y - 0.05f, (edge + farEdge) * 0.5f);
        threshold.size = new Vector3(frame.bounds.size.x, 0.1f, Mathf.Abs(edge - farEdge));
    }

    void ConfigureDoorSigns()
    {
        Font nameplateFont = Resources.Load<Font>("Fonts/April16Promise");
        if (nameplateFont == null) nameplateFont = GameFonts.Korean;
        if (nameplateFont == null) return;

        var signs = new[]
        {
            CreateDoorSign(FindInRoom(writersRoom, "문패 글자"), WritersFloor, nameplateFont, writersRoomExitSign),
            CreateDoorSign(FindInRoom(studio, "Door_Nameplate"), StudioFloor, nameplateFont, studioExitSign, keepPlate: true),
            CreateDoorSign(FindInRoom(studio, "문패 글자"), StudioFloor, nameplateFont, "대기실")
        };

        float sharedScale = float.PositiveInfinity;
        foreach (var (text, fitScale) in signs)
            if (text != null) sharedScale = Mathf.Min(sharedScale, fitScale);
        foreach (var (text, _) in signs)
            if (text != null) text.localScale *= sharedScale;
    }

    static (Transform text, float fitScale) CreateDoorSign(
        Transform sign, Renderer floor, Font font, string label, bool keepPlate = false)
    {
        if (floor == null || sign == null || !sign.TryGetComponent<MeshFilter>(out var filter) ||
            filter.sharedMesh == null || !sign.TryGetComponent<MeshRenderer>(out var oldText)) return default;

        Bounds bounds = filter.sharedMesh.bounds;
        Vector3 center = sign.TransformPoint(bounds.center);
        Vector3 normal = bounds.size.x < bounds.size.z ? sign.right : sign.forward;
        if (Vector3.Dot(normal, floor.bounds.center - center) < 0f) normal = -normal;
        Quaternion rotation = Quaternion.LookRotation(-normal, Vector3.up);
        Vector3 sizeX = sign.TransformVector(Vector3.right * bounds.size.x);
        Vector3 sizeY = sign.TransformVector(Vector3.up * bounds.size.y);
        Vector3 sizeZ = sign.TransformVector(Vector3.forward * bounds.size.z);

        float Extent(Vector3 axis) => Mathf.Abs(Vector3.Dot(sizeX, axis)) +
            Mathf.Abs(Vector3.Dot(sizeY, axis)) + Mathf.Abs(Vector3.Dot(sizeZ, axis));

        var text = new GameObject("Korean Door Sign").AddComponent<TextMesh>();
        text.transform.SetPositionAndRotation(center + normal * (Extent(normal) * 0.5f + 0.002f), rotation);
        text.font = font;
        text.fontSize = 64;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = new Color32(55, 38, 28, 255);
        text.text = label;
        var renderer = text.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = text.font.material;

        Vector3 textSize = renderer.localBounds.size;
        if (textSize.x <= 0f || textSize.y <= 0f)
        {
            Destroy(text.gameObject);
            return default;
        }

        float fitScale = Mathf.Min(Extent(rotation * Vector3.right) / textSize.x,
            Extent(rotation * Vector3.up) / textSize.y) * 0.94f;
        text.transform.SetParent(sign, true);
        if (!keepPlate) oldText.enabled = false;
        return (text.transform, fitScale);
    }

    static Transform FindInRoom(Transform room, string name)
    {
        if (room == null) return null;
        foreach (var item in room.GetComponentsInChildren<Transform>())
            if (item.name == name) return item;
        return null;
    }
}
