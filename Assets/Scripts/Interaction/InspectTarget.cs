using System.Collections;
using UnityEngine;

/// <summary>
/// 탭하면 카메라가 정해 둔 영역(예: 게시판의 공지 2장)으로 다가가 화면 가득 크게 보여 주고,
/// 다시 탭하면(화면 아무 곳이나) 원래 시점으로 돌아갑니다.
/// 보는 동안에는 이동과 조이스틱이 잠깁니다.
///
/// 콜라이더가 있는 오브젝트(예: Corridor_Board)에 붙이고
/// focusCenter / focusSize / viewDirection을 정해 주세요.
/// </summary>
public class InspectTarget : MonoBehaviour, IInteractable
{
    /// <summary>지금 확대해서 보고 있는 대상 (없으면 null)</summary>
    public static InspectTarget Active { get; private set; }
    /// <summary>카메라가 이동 중이면 true (이때는 탭을 무시)</summary>
    public static bool IsTransitioning { get; private set; }

    [Header("보여 줄 영역 (월드 좌표)")]
    [Tooltip("화면 가운데에 올 지점")]
    [SerializeField] Vector3 focusCenter;
    [Tooltip("화면에 꽉 차게 보여 줄 가로·세로 크기 (m)")]
    [SerializeField] Vector2 focusSize = new Vector2(0.8f, 0.4f);
    [Tooltip("대상 → 카메라 방향 (대상 앞면이 바라보는 쪽)")]
    [SerializeField] Vector3 viewDirection = Vector3.left;
    [Tooltip("가장자리 여백 (1 = 딱 맞게, 1.15 = 15% 여유)")]
    [SerializeField, Range(1f, 2f)] float margin = 1.12f;

    [Header("연출")]
    [SerializeField] float duration = 0.6f;

    Camera cam;
    Transform originalParent;
    Vector3 originalLocalPos;
    Quaternion originalLocalRot;
    FirstPersonWalker walker;
    VirtualJoystick joystick;
    TouchLookArea lookArea;

    public void Interact()
    {
        if (IsTransitioning) return;
        if (Active == null) StartCoroutine(Enter());
        else if (Active == this) StartCoroutine(Exit());
    }

    /// <summary>다른 스크립트에서 확대 상태를 끝내고 싶을 때</summary>
    public static void ExitActive()
    {
        if (Active != null && !IsTransitioning) Active.StartCoroutine(Active.Exit());
    }

    IEnumerator Enter()
    {
        cam = Camera.main;
        if (cam == null) yield break;

        Active = this;
        string targetName = name;
        DetectiveNotebook.Record("inspect:" + targetName, "게시판 공지", reopen: () =>
        {
            foreach (var target in FindObjectsByType<InspectTarget>())
                if (target.name == targetName)
                {
                    target.Interact();
                    return;
                }
        });
        IsTransitioning = true;

        walker = FindFirstObjectByType<FirstPersonWalker>();
        joystick = FindFirstObjectByType<VirtualJoystick>();
        lookArea = FindFirstObjectByType<TouchLookArea>();
        if (walker != null) walker.enabled = false;
        if (joystick != null) joystick.gameObject.SetActive(false);

        originalParent = cam.transform.parent;
        originalLocalPos = cam.transform.localPosition;
        originalLocalRot = cam.transform.localRotation;
        cam.transform.SetParent(null, true);

        GetFocusPose(out var targetPos, out var targetRot);
        yield return Move(cam.transform.position, cam.transform.rotation, targetPos, targetRot);

        IsTransitioning = false;
    }

    IEnumerator Exit()
    {
        IsTransitioning = true;

        Vector3 backPos = originalParent != null ? originalParent.TransformPoint(originalLocalPos) : originalLocalPos;
        Quaternion backRot = originalParent != null ? originalParent.rotation * originalLocalRot : originalLocalRot;
        yield return Move(cam.transform.position, cam.transform.rotation, backPos, backRot);

        cam.transform.SetParent(originalParent, false);
        cam.transform.localPosition = originalLocalPos;
        cam.transform.localRotation = originalLocalRot;

        if (lookArea != null) lookArea.ConsumeDelta();   // 보는 동안 드래그한 양은 버림
        if (joystick != null) joystick.gameObject.SetActive(true);
        if (walker != null) walker.enabled = true;

        Active = null;
        IsTransitioning = false;
    }

    IEnumerator Move(Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, duration))
        {
            float e = t * t * (3f - 2f * t);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, e), Quaternion.Slerp(fromRot, toRot, e));
            yield return null;
        }
        cam.transform.SetPositionAndRotation(toPos, toRot);
    }

    /// <summary>focusSize가 화면에 꽉 차도록 카메라 거리를 계산합니다 (세로·가로 화면 모두 대응).</summary>
    void GetFocusPose(out Vector3 pos, out Quaternion rot)
    {
        Vector3 dir = viewDirection.sqrMagnitude > 0.0001f ? viewDirection.normalized : Vector3.left;
        float halfV = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float halfH = Mathf.Atan(Mathf.Tan(halfV) * cam.aspect);
        float distV = focusSize.y * 0.5f * margin / Mathf.Tan(halfV);
        float distH = focusSize.x * 0.5f * margin / Mathf.Tan(halfH);
        float dist = Mathf.Max(distV, distH, cam.nearClipPlane + 0.05f);
        pos = focusCenter + dir * dist;
        rot = Quaternion.LookRotation(-dir, Vector3.up);
    }

    void OnDisable()
    {
        if (Active == this) { Active = null; IsTransitioning = false; }
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Vector3 dir = viewDirection.sqrMagnitude > 0.0001f ? viewDirection.normalized : Vector3.left;
        Quaternion r = Quaternion.LookRotation(-dir, Vector3.up);
        Gizmos.color = Color.yellow;
        Gizmos.matrix = Matrix4x4.TRS(focusCenter, r, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(focusSize.x, focusSize.y, 0.01f));
        Gizmos.matrix = Matrix4x4.identity;
        Gizmos.DrawLine(focusCenter, focusCenter + dir * 0.5f);
    }
#endif
}
