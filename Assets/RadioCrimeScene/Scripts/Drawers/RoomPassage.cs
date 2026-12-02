using UnityEngine;

public class RoomPassage : MonoBehaviour
{
    const float StudioEntryRange = 1.25f;
    const float WritersRoomEntryRange = 0.9f;

    [SerializeField] Transform writersRoom;
    [SerializeField] Transform studio;

    public Renderer WritersFloor { get; private set; }
    public Renderer StudioFloor { get; private set; }
    public Bounds StudioWalkableBounds { get; private set; }

    Transform _writersDoor;
    Transform _studioDoor;

    internal string ClueLocation(Transform target)
    {
        if (writersRoom && target.IsChildOf(writersRoom)) return "직원실";
        if (studio && target.IsChildOf(studio)) return "라디오룸";
        return "방송국 현장";
    }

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
        var studioWrite = FindInRoom(studio, "write");
        if (studioWrite != null) studioWrite.gameObject.SetActive(false);
    }

    public bool TryGetDestination(Vector3 position, out Renderer floor, out Transform door, out string direction)
    {
        if (IsNearDoor(position, _writersDoor, StudioEntryRange))
        {
            floor = StudioFloor;
            door = _studioDoor;
            direction = "라디오룸으로";
        }
        else if (IsNearDoor(position, _studioDoor, WritersRoomEntryRange, horizontalOnly: true))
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

    static bool IsNearDoor(Vector3 position, Transform door, float range, bool horizontalOnly = false)
    {
        if (door == null || !door.TryGetComponent<Renderer>(out var renderer)) return false;
        Vector3 closest = renderer.bounds.ClosestPoint(position);
        Vector3 offset = position - closest;
        if (horizontalOnly) offset.y = 0f;
        return offset.sqrMagnitude <= range * range;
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

    static Transform FindInRoom(Transform room, string name)
    {
        if (room == null) return null;
        foreach (var item in room.GetComponentsInChildren<Transform>())
            if (item.name == name) return item;
        return null;
    }
}
