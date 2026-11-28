using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 화면 위 가상 조이스틱. Direction(-1~1)을 다른 스크립트가 읽어 갑니다.
///
/// [떠다니는 조이스틱] 이 스크립트를 "터치 영역"(예: 화면 왼쪽 절반, 투명 Image)에 붙이고
/// background를 그 자식으로 두면, 영역 안 아무 곳이나 누른 자리에 조이스틱이 나타납니다.
/// 손을 떼면 원래 자리(restPosition)로 돌아가 흐릿해집니다.
/// floating을 끄면 background 위치에 고정된 일반 조이스틱으로 동작합니다.
/// </summary>
public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [SerializeField] RectTransform background;
    [SerializeField] RectTransform handle;

    [Header("떠다니는 조이스틱")]
    [Tooltip("켜면 터치 영역 안에서 손가락을 댄 자리에 조이스틱이 나타납니다")]
    [SerializeField] bool floating = true;
    [Tooltip("손을 뗐을 때 조이스틱이 보이는 정도 (0 = 숨김)")]
    [SerializeField, Range(0f, 1f)] float idleAlpha = 0.45f;
    [SerializeField, Range(0f, 1f)] float activeAlpha = 1f;

    [Header("조작감")]
    [Tooltip("손잡이가 배경 반지름의 몇 배까지 움직일 수 있는지")]
    [SerializeField, Range(0.2f, 1f)] float handleRange = 0.8f;
    [Tooltip("이 값보다 작게 밀면 0으로 처리 (손떨림 방지)")]
    [SerializeField, Range(0f, 0.5f)] float deadZone = 0.1f;
    [Tooltip("이만큼만 밀어도 최대 속도 (끝까지 안 밀어도 됨)")]
    [SerializeField, Range(0.3f, 1f)] float fullSpeedAt = 0.75f;

    public Vector2 Direction { get; private set; }
    public bool IsPressed => activePointer != NoPointer;

    const int NoPointer = int.MinValue;
    int activePointer = NoPointer;
    RectTransform zone;
    Vector2 restPosition;
    CanvasGroup group;
    Vector2 downPos;
    float downTime;

    void Awake()
    {
        zone = (RectTransform)transform;
        if (background == null) background = zone;
        restPosition = background.anchoredPosition;

        if (background != zone)
        {
            group = background.GetComponent<CanvasGroup>();
            if (group == null) group = background.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;   // 터치는 영역(zone)이 받습니다
            group.alpha = idleAlpha;
        }
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (activePointer != NoPointer) return;
        activePointer = e.pointerId;
        downPos = e.position;
        downTime = Time.unscaledTime;

        if (floating && background != zone && background.parent == zone)
        {
            // 누른 자리로 조이스틱을 옮기되, 화면 밖으로 잘리지 않게 안쪽으로 당깁니다.
            RectTransformUtility.ScreenPointToLocalPointInRectangle(zone, e.position, e.pressEventCamera, out var local);
            Rect r = zone.rect;
            Vector2 half = background.rect.size * 0.5f;
            local.x = Mathf.Clamp(local.x, r.xMin + half.x, r.xMax - half.x);
            local.y = Mathf.Clamp(local.y, r.yMin + half.y, r.yMax - half.y);
            background.anchoredPosition = LocalToAnchored(local);
        }

        if (group != null) group.alpha = activeAlpha;
        OnDrag(e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId != activePointer) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(background, e.position, e.pressEventCamera, out var local);
        Vector2 radius = background.rect.size * 0.5f;
        Vector2 raw = new Vector2(local.x / radius.x, local.y / radius.y);
        if (raw.magnitude > 1f) raw.Normalize();

        if (handle != null) handle.anchoredPosition = raw * radius * handleRange;

        // 데드존 이후부터 fullSpeedAt까지를 0~1로 다시 매핑 → 살짝만 밀어도 편하게 걷습니다.
        float m = raw.magnitude;
        float strength = Mathf.InverseLerp(deadZone, fullSpeedAt, m);
        Direction = m > 0.0001f ? raw / m * strength : Vector2.zero;
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId != activePointer) return;
        Release();
        // 왼쪽 화면에서도 짧게 "톡" 누르면 탭으로 처리 (서랍 등)
        if (TapInput.IsTap(downPos, e.position, downTime)) TapInput.Raise(e.position);
    }

    void OnDisable() => Release();

    void Release()
    {
        activePointer = NoPointer;
        Direction = Vector2.zero;
        if (handle != null) handle.anchoredPosition = Vector2.zero;
        if (background != null && background != zone) background.anchoredPosition = restPosition;
        if (group != null) group.alpha = idleAlpha;
    }

    // zone 로컬 좌표(피벗 기준) → background의 anchoredPosition
    Vector2 LocalToAnchored(Vector2 local)
    {
        Rect r = zone.rect;
        Vector2 anchorCenter = new Vector2(
            Mathf.Lerp(r.xMin, r.xMax, (background.anchorMin.x + background.anchorMax.x) * 0.5f),
            Mathf.Lerp(r.yMin, r.yMax, (background.anchorMin.y + background.anchorMax.y) * 0.5f));
        return local - anchorCenter;
    }
}
