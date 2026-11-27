using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 조이스틱이 아닌 화면 영역을 드래그하면 시점을 돌립니다.
/// 투명한 Image(Raycast Target 켜짐)에 붙여서 사용합니다.
/// 에디터에서는 마우스 드래그로도 동작합니다.
/// </summary>
public class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    const int NoPointer = int.MinValue;
    int activePointer = NoPointer;
    Vector2 accumulated;

    /// <summary>지난 프레임 이후 드래그한 양(픽셀). 읽으면 0으로 초기화됩니다.</summary>
    public Vector2 ConsumeDelta()
    {
        Vector2 d = accumulated;
        accumulated = Vector2.zero;
        return d;
    }

    Vector2 downPos;
    float downTime;

    public void OnPointerDown(PointerEventData e)
    {
        if (activePointer != NoPointer) return;
        activePointer = e.pointerId;
        downPos = e.position;
        downTime = Time.unscaledTime;
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId == activePointer) accumulated += e.delta;
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId != activePointer) return;
        activePointer = NoPointer;
        // 짧게 "톡" 누른 거면 탭 → 서랍 열기 같은 상호작용
        if (TapInput.IsTap(downPos, e.position, downTime)) TapInput.Raise(e.position);
    }

    void OnDisable()
    {
        activePointer = NoPointer;
        accumulated = Vector2.zero;
    }
}
