using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

// 공용 책상 모니터에 붙는다. 조준점으로 모니터를 보고 클릭하면 문자 관리 시스템 화면이 열린다.
// Play 를 누르면 지정된 모니터 오브젝트를 찾아 자동으로 붙는다.
public class PCClickTarget : MonoBehaviour
{
    public const string AutoAttachName = "책상 2 모니터";
    const string StudioMonitorName = "모니터 1";

    [Tooltip("이 거리 안에서만 클릭된다 (미터)")]
    [SerializeField] float maxDistance = 2.5f;

    [Tooltip("화면에 보이는 문자들")]
    [SerializeField] PCMessageContent content = PCMessageContent.Default();

    bool lockedLastFrame;

    static readonly Regex Spaces = new Regex(@"\s+");

    // Blender 에서 온 이름은 눈에 똑같아 보여도 특수 공백(줄바꿈 없는 공백 등)이나
    // 한글 조합 방식이 달라서 글자 그대로 비교하면 다르게 나올 수 있다 → 정리한 뒤 비교
    static string Clean(string s) =>
        Spaces.Replace(s.Normalize(NormalizationForm.FormC), " ").Trim();

    static bool reported;   // 이번 Play 에서 성공/실패를 이미 알렸는지

    // Domain Reload 가 꺼진 프로젝트라 Play 시작마다 static 값을 초기화한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => reported = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        // 씬이 여러 개 열려 있으면 (crime_scene + SampleScene) 모니터가 있는 씬이 나중에 로드될 수 있다
        // → 씬이 로드될 때마다 다시 찾는다
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AutoAttach();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AutoAttach();

    static void AutoAttach()
    {
        string target = Clean(AutoAttachName);
        int count = 0;
        bool allLoaded = true;
        var similar = new List<string>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) { allLoaded = false; continue; }
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string name = Clean(t.name);
                if (name != target && name != StudioMonitorName)
                {
                    if (name.Contains("모니터")) similar.Add($"'{t.name}' (글자 수 {t.name.Length})");
                    continue;
                }
                if (t.GetComponent<PCClickTarget>() == null) t.gameObject.AddComponent<PCClickTarget>();
                count++;
            }
        }
        if (reported) return;
        if (count > 0)
        {
            reported = true;
            Debug.Log($"[PC] 문자 관리 시스템을 모니터 {count}대에 연결했습니다.");
            return;
        }
        if (!allLoaded) return;   // 아직 로드 중인 씬이 있으면 그 씬이 로드된 뒤 다시 찾는다
        reported = true;
        Debug.LogWarning($"[PC] '{AutoAttachName}', '{StudioMonitorName}' 오브젝트를 찾지 못했습니다. 씬에 있는 모니터: " +
                         (similar.Count > 0 ? string.Join(", ", similar) : "없음"));
    }

    void Start()
    {
        if (GetComponentInChildren<Collider>() == null)
            gameObject.AddComponent<BoxCollider>();
    }

    void Update()
    {
        // 1인칭 플레이어가 있으면 클릭·탭은 모두 FirstPersonDetective.Interact 가 처리한다 (아래는 예비 처리)
        if (FirstPersonDetective.Instance != null || MobileTouchControls.Active) return;

        // 커서가 잠긴(조작 중인) 상태에서의 클릭만 받는다. 다른 화면이 열려 있으면 무시.
        bool ready = lockedLastFrame && !PCMessageUI.IsOpen && !PCMessageUI.JustClosed && !PhoneUI.IsOpen;
        if (!ready || !PhoneInput.ClickDown()) return;

        var cam = Camera.main;
        if (cam == null) return;
        var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (Physics.Raycast(ray, out var hit, maxDistance, ~0, QueryTriggerInteraction.Ignore) &&
            (hit.transform == transform || hit.transform.IsChildOf(transform)))
            Open();
    }

    public bool CanPlugUsb =>
        RFIDUsbTarget.HasCarriedUsb && (Clean(name) == AutoAttachName || Clean(name) == StudioMonitorName);

    // 문자 관리 시스템 화면을 연다 (마우스 클릭은 위 Update, 터치 탭은 FirstPersonDetective 가 부름)
    public void Open()
    {
        if (PCMessageUI.IsOpen || PhoneUI.IsOpen) return;
        PlayClickSound();
        if (CanPlugUsb)
        {
            int n = RFIDUsbTarget.PlugCarriedUsb(this);
            RFIDUsbNotice.Show(n > 1 ? $"USB {n}개를 꽂았다." : "USB 를 꽂았다.");
        }
        var r = GetComponentInChildren<Renderer>();
        Vector3 center = r != null ? r.bounds.center : transform.position;
        var toDisable = FirstPersonDetective.Instance != null
            ? new MonoBehaviour[] { FirstPersonDetective.Instance } : null;
        bool studio = Clean(name) == StudioMonitorName;
        PCMessageUI.Get().Open(content, toDisable, center, this, studio);
        DetectiveNotebook.RecordRadioDevice("radio-pc:" + name, studio ? "라디오룸 컴퓨터" : "작가실 컴퓨터");
    }

    internal static void PlayClickSound() => FirstPersonDetective.PlayInteractionSound("ComputerMouseClick");

    void LateUpdate() => lockedLastFrame = Cursor.lockState == CursorLockMode.Locked;
}
