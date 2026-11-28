using UnityEngine;

/// <summary>
/// 화면을 탭하면 카메라에서 그 지점으로 광선을 쏘아,
/// 맞은 물건(또는 부모)에 IInteractable이 있으면 Interact()를 호출합니다.
/// Player에 붙여 둡니다.
/// </summary>
public class TapInteractor : MonoBehaviour
{
    [Tooltip("비워 두면 Main Camera")]
    [SerializeField] Camera viewCamera;
    [Tooltip("손이 닿는 거리(m). 이보다 멀면 반응하지 않습니다")]
    [SerializeField] float reach = 2.5f;
    [SerializeField] LayerMask layers = ~0;
    const float DistantTapReach = 100f;   // 멀리서도 눌리는 물건(CCTV 등)은 보이기만 하면 반응

    void OnEnable() => TapInput.Tapped += OnTap;
    void OnDisable() => TapInput.Tapped -= OnTap;

    void OnTap(Vector2 screenPos)
    {
        // 게시판 등을 확대해서 보고 있을 때는 화면 아무 곳이나 탭하면 원래대로
        if (InspectTarget.Active != null) { InspectTarget.ExitActive(); return; }
        if (CaseReportHUD.IsOpen || DialogueTarget.IsTalking) return;   // 보고서·대화 중에는 뒤쪽 물건 안 눌림

        var cam = viewCamera != null ? viewCamera : Camera.main;
        if (cam == null) return;

        // 방금 움직인 서랍 등의 콜라이더 위치를 최신으로 맞춘 뒤 검사
        Physics.SyncTransforms();
        Ray ray = cam.ScreenPointToRay(screenPos);
        if (!Physics.Raycast(ray, out var hit, Mathf.Max(reach, DistantTapReach), layers, QueryTriggerInteraction.Ignore)) return;

        var target = hit.collider.GetComponentInParent<IInteractable>();
        if (hit.distance > reach && !(target is PhotoViewer viewer && viewer.AllowDistantTap)) return;
        target?.Interact();
    }
}
