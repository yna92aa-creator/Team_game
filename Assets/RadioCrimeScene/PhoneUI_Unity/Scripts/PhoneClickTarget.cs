using UnityEngine;

// 방 안의 휴대폰 오브젝트(TestPhone)에 붙인다.
// 조준점(화면 가운데)으로 이 폰을 보고 클릭하면 휴대폰 화면이 열린다.
public class PhoneClickTarget : MonoBehaviour
{
    [Tooltip("이 거리 안에서만 클릭된다 (미터)")]
    [SerializeField] float maxDistance = 2.5f;

    [Tooltip("휴대폰 화면이 열려 있는 동안 꺼둘 스크립트 (플레이어 이동/시점 스크립트, 조사 클릭 스크립트 등)")]
    [SerializeField] MonoBehaviour[] disableWhileOpen;

    [Tooltip("이 폰에 들어 있는 내용")]
    [SerializeField] PhoneContent content = PhoneContent.TestPhone();

    [Tooltip("비워 두지 않으면 위 내용 대신 Resources 의 JSON 을 읽는다. 예: PhoneData/Soheui → Resources/PhoneData/Soheui_PhoneMessages.json …")]
    [SerializeField] string contentResource = "";

    bool resourceLoaded;

    // 코드로 만든 휴대폰(SoheuiEvidenceSetup)이 JSON 경로를 정할 때 쓴다
    public void UseContentResource(string prefix)
    {
        contentResource = prefix;
        resourceLoaded = false;
    }

    [Tooltip("확대해서 보는 동안 방 안의 폰을 숨길지 (집어 든 것처럼 보임)")]
    [SerializeField] bool hideWhileOpen = true;

    Renderer[] renderers;

    internal Vector3 InteractionPoint
    {
        get
        {
            renderers ??= GetComponentsInChildren<Renderer>();
            return renderers.Length > 0 ? renderers[0].bounds.center : transform.position;
        }
    }

    // 휴대폰 화면을 연다. 마우스는 아래 Update 가, 터치 탭은 FirstPersonDetective 가 부른다.
    public void PickUp()
    {
        if (PhoneUI.IsOpen) return;
        var phoneContent = GetContent();
        Vector3 center = InteractionPoint;
        if (hideWhileOpen) SetVisible(false);
        // 코드로 자동으로 붙은 경우(DrawerAutoSetup) 비어 있으므로, 1인칭 플레이어를 꺼서 화면을 보는 동안 시점/클릭이 움직이지 않게 한다
        var toDisable = disableWhileOpen;
        if ((toDisable == null || toDisable.Length == 0) && FirstPersonDetective.Instance != null)
            toDisable = new MonoBehaviour[] { FirstPersonDetective.Instance };
        PhoneUI.Get().Open(phoneContent, toDisable, center, () => SetVisible(true));
    }

    PhoneContent GetContent()
    {
        // JSON 은 처음 열 때 한 번만 읽는다 (열 때마다 다시 만들지 않음)
        if (!resourceLoaded && !string.IsNullOrEmpty(contentResource))
        {
            resourceLoaded = true;
            var loaded = PhoneDataLoader.Load(contentResource);
            if (loaded != null) content = loaded;
        }
        return content;
    }

    internal bool HasUncollectedConversation(System.Predicate<string> collected)
    {
        var conversations = GetContent()?.conversations;
        if (conversations == null) return false;
        for (int i = 0; i < conversations.Count; i++)
            if (!collected($"radio-chat:{i}:{conversations[i].title}")) return true;
        return false;
    }

    void SetVisible(bool visible)
    {
        if (renderers == null) return;
        foreach (var r in renderers) if (r != null) r.enabled = visible;
    }

    void Start()
    {
        // 클릭을 받으려면 콜라이더가 필요하다. 없으면 모양에 맞는 상자 콜라이더를 붙인다.
        if (GetComponentInChildren<Collider>() == null)
            gameObject.AddComponent<BoxCollider>();
    }

    void Update()
    {
        // 1인칭 플레이어가 있으면 클릭·탭은 모두 FirstPersonDetective.Interact 가 처리한다.
        // (여기서도 받으면 Esc 뒤 "조작으로 복귀" 클릭이나 다른 창을 닫는 클릭에 휴대폰이 같이 열렸음)
        // 아래는 1인칭 플레이어 없이 이 스크립트만 쓸 때의 예비 처리.
        if (FirstPersonDetective.Instance != null || MobileTouchControls.Active) return;
        if (Cursor.lockState != CursorLockMode.Locked) return;
        if (PhoneUI.IsOpen || PhoneUI.JustClosed || !PhoneInput.ClickDown()) return;

        var cam = Camera.main;
        if (cam == null) return;

        var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (Physics.Raycast(ray, out var hit, maxDistance, ~0, QueryTriggerInteraction.Collide))
        {
            if (hit.transform == transform || hit.transform.IsChildOf(transform))
                PickUp();
        }
    }
}
