using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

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
    internal Camera ViewCamera => viewCamera != null ? viewCamera : Camera.main;

    void OnEnable() => TapInput.Tapped += OnTap;
    void OnDisable() => TapInput.Tapped -= OnTap;

#if ENABLE_INPUT_SYSTEM
    void Update()
    {
        if (!FirstPersonWalker.UsesDesktopMouse || InspectTarget.Active == null) return;
        if (Mouse.current.leftButton.wasPressedThisFrame || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            InspectTarget.ExitActive();
    }
#endif

    void OnTap(Vector2 screenPos)
    {
        if (FirstPersonWalker.UsesDesktopMouse || DetectiveNotebook.BlocksInput || PortablePhone.PhoneUI.IsOpen || PortablePhone.PhoneUI.JustClosed) return;
        // 게시판 등을 확대해서 보고 있을 때는 화면 아무 곳이나 탭하면 원래대로
        if (InspectTarget.Active != null) { InspectTarget.ExitActive(); return; }
        if (CaseReportHUD.IsOpen || TeamGameSoundSettings.IsOpen || DialogueTarget.IsTalking) return;   // 보고서·대화 중에는 뒤쪽 물건 안 눌림

        var cam = ViewCamera;
        if (cam == null) return;

        // 방금 움직인 서랍 등의 콜라이더 위치를 최신으로 맞춘 뒤 검사
        Physics.SyncTransforms();
        FindTarget(cam.ScreenPointToRay(screenPos))?.Interact();
    }

    internal IInteractable GetTargetAtCenter() => isActiveAndEnabled ? TargetAtCenter() : null;

    internal void InteractAtCenter()
    {
        if (!isActiveAndEnabled || DetectiveNotebook.BlocksInput || CaseReportHUD.IsOpen || TeamGameSoundSettings.IsOpen || DialogueTarget.IsTalking) return;
        Physics.SyncTransforms();
        TargetAtCenter()?.Interact();
    }

    IInteractable TargetAtCenter()
    {
        var cam = ViewCamera;
        return cam == null ? null : FindTarget(cam.ViewportPointToRay(new Vector3(.5f, .5f, 0f)));
    }

    internal IInteractable FindTarget(Ray ray)
    {
        if (!Physics.Raycast(ray, out var hit, Mathf.Max(reach, DistantTapReach), layers, QueryTriggerInteraction.Ignore)) return null;

        var target = hit.collider.GetComponentInParent<IInteractable>();
        if (target is SlidingDrawer drawer && drawer.IsOpen && hit.distance <= reach &&
            gameObject.scene.path == OpeningSequence.TeamGameScenePath && Vector3.Dot(hit.normal, Vector3.up) > .5f)
        {
            var contents = EvidenceInsideDrawer(ray, hit, drawer);
            if (contents != null) return contents;
        }
        if (target is DialogueTarget dialogue && hit.distance <= reach)
        {
            string phoneName = dialogue.name == "Hall_Student" ? "Bench_Phone"
                : dialogue.name == "Lounge_Female" ? "Sofa_Phone" : null;
            var phone = phoneName != null ? NearbyPhone(ray, dialogue, phoneName) : null;
            if (phone != null) return phone;
        }
        if (hit.distance > reach && !(target is PhotoViewer viewer && viewer.AllowDistantTap)) return null;
        return target;
    }

    PhotoViewer EvidenceInsideDrawer(Ray ray, RaycastHit drawerHit, SlidingDrawer drawer)
    {
        PhotoViewer evidence = null;
        float nearest = Mathf.Min(reach, drawerHit.distance + .24f);
        foreach (var hit in Physics.RaycastAll(ray, nearest, layers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == drawerHit.collider || hit.distance >= nearest)
                continue;
            nearest = hit.distance;
            var candidate = hit.collider.GetComponentInParent<PhotoViewer>();
            evidence = candidate && candidate.transform.IsChildOf(drawer.transform) ? candidate : null;
        }
        return evidence;
    }

    PortablePhone.PortablePhoneTarget NearbyPhone(Ray ray, DialogueTarget dialogue, string phoneName)
    {
            // The student's dialogue box can extend in front of the phone on the bench.
            RaycastHit nearest = default;
            float distance = reach;
            foreach (var candidate in Physics.RaycastAll(ray, reach, layers, QueryTriggerInteraction.Ignore))
            {
                if (candidate.distance >= distance || candidate.collider.GetComponentInParent<DialogueTarget>() == dialogue)
                    continue;
                nearest = candidate;
                distance = candidate.distance;
            }
            if (nearest.collider != null && nearest.collider.name == phoneName &&
                nearest.collider.TryGetComponent<PortablePhone.PortablePhoneTarget>(out var phone))
                return phone;
        return null;
    }
}
