using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

// 단서 서류(영수증, 계약서, 결재서, 사직서, 큐시트, 명함, 구석방 물건, 스튜디오 물건)에 붙는다. 클릭(터치)하면 DocumentViewer 가 크게 보여준다.
// Play 를 누르면 아래 표의 이름(Blender 오브젝트 이름)으로 찾아 자동으로 붙는다.
// 클릭 처리는 FirstPersonDetective.Interact 가 한다 (서랍 안에 있어도 서랍을 여닫지 않고 서류를 연다).
public class DocumentClickTarget : MonoBehaviour
{
    // Blender 오브젝트 이름 → 서류 종류. 이름이 다르면 여기만 고치면 된다.
    static readonly (string objectName, string docId)[] Map =
    {
        ("Delivery_Receipt",        DocumentViewer.Receipt),          // 원형 테이블 위 배달 영수증
        ("C_Drawer1_Contract",      DocumentViewer.Contract),         // 오승재 서랍 1
        ("C_Drawer2_Approval",      DocumentViewer.Approval),         // 오승재 서랍 2
        ("C_Drawer3_Resignation",   DocumentViewer.Resignation),      // 오승재 서랍 3
        ("B_CueSheet",              DocumentViewer.TodayCueSheet),    // 양명진 책상 위 오늘 큐시트
        ("Trash_Paper_1",           DocumentViewer.StoreReceipt),     // 양명진 휴지통 속 사내 1층 편의점 영수증
        ("trash",                   DocumentViewer.StoreReceipt),     // 휴지통 본체를 눌러도 같은 영수증을 연다
        ("B_Drawer1_CardHolder",    DocumentViewer.BusinessCards),    // 양명진 서랍 1 명함꽂이
        ("B_Drawer2_OldCueSheets",  DocumentViewer.OldCueSheet),      // 양명진 서랍 2 지난 큐시트 (5/20)
        ("SubDJ_TerminationNotice", DocumentViewer.SubDJTermination), // 구석방 짐 상자 위 계약 해지 통보서
        ("SubDJ_VisitorBadge",      DocumentViewer.SubDJBadge),       // 구석방 방문증
        ("SubDJ_Camera",            DocumentViewer.SubDJCamera),      // 구석방 카메라
        ("SubDJ_IdeaNotebook",      DocumentViewer.SubDJNotebook),    // 구석방 기획 노트
        ("SubDJ_LateCueSheets",     DocumentViewer.SubDJCueSheets),   // 구석방 문 밑 큐시트 뭉치
        ("SubDJ_DoorNotice",        DocumentViewer.SubDJDoorNotice),  // 구석방 문 바깥 안내문
        ("Studio_BrokenUSB",        DocumentViewer.StudioBrokenUSB),  // 스튜디오 시신 옆 부서진 USB
        ("Studio_Scrapbook",        DocumentViewer.StudioScrapbook),
        ("Studio_ListenerReport",   DocumentViewer.StudioListenerReport),
        ("Studio_Archive_0520",     DocumentViewer.StudioArchive0520),
        ("진행표",                    DocumentViewer.WritersWhiteboard), // 스튜디오 문 옆 화이트보드
        ("Cabinet_Binders",         DocumentViewer.WritersBinders),
    };

    [Tooltip("DocumentViewer 의 서류 종류 이름")]
    public string docId;

    static readonly Regex Spaces = new Regex(@"\s+");
    static string Clean(string s) => Spaces.Replace(s.Normalize(NormalizationForm.FormC), " ").Trim();

    static bool reported;   // 이번 Play 에서 결과를 이미 알렸는지

    // Domain Reload 가 꺼진 프로젝트라 Play 시작마다 static 값을 초기화한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => reported = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        // 씬이 여러 개 열려 있으면 (crime_scene + SampleScene) 서류가 있는 씬이 나중에 로드될 수 있다
        // → 씬이 로드될 때마다 다시 찾는다
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AutoAttach();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AutoAttach();

    static void AutoAttach()
    {
        var found = new List<string>();
        var matched = new HashSet<string>();   // 'B_CueSheet.002' 처럼 같은 이름이 여러 개여도 한 종류로 센다
        bool allLoaded = true;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) { allLoaded = false; continue; }
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string name = Clean(t.name);
                foreach (var (objectName, docId) in Map)
                {
                    // Blender 에서 다시 만들어 'C_Drawer1_Contract.001' 처럼 됐어도 찾는다
                    if (name != objectName && !name.StartsWith(objectName + ".")) continue;
                    // (Unity 오브젝트는 ?? 로 비교하면 안 된다: 에디터에서 '가짜 null' 이 나올 수 있음)
                    var target = t.GetComponent<DocumentClickTarget>();
                    if (target == null) target = t.gameObject.AddComponent<DocumentClickTarget>();
                    target.docId = docId;
                    if (docId == DocumentViewer.WritersWhiteboard && !t.TryGetComponent<WritersWhiteboardProps>(out _))
                        t.gameObject.AddComponent<WritersWhiteboardProps>();
                    if (docId == DocumentViewer.StudioBrokenUSB)
                        StudioSceneEvidence.EnsureBodyMarker(t);
                    found.Add(t.name);
                    matched.Add(objectName);
                }
            }
        }
        // 아직 로드 중인 씬이 있고 다 찾지 못했으면, 그 씬이 로드된 뒤 다시 찾고 그때 알린다
        if (reported || (!allLoaded && matched.Count < Map.Length)) return;
        reported = true;
        if (matched.Count == Map.Length)
            Debug.Log($"[Documents] 서류 {found.Count}개를 연결했습니다: {string.Join(", ", found)}");
        else
            Debug.LogWarning($"[Documents] 서류 {Map.Length}종류 중 {matched.Count}종류만 찾았습니다: {string.Join(", ", found)}. " +
                             "DocumentClickTarget.cs 의 Map 이름을 씬의 오브젝트 이름과 맞춰 주세요.");
    }

    internal static void PlaceWriterResignation(DrawerToggle drawer, Bounds bounds, float floor)
    {
        const string objectName = "B_Resignation";
        if (drawer.transform.Find(objectName) != null) return;

        const float thickness = 0.003f;
        Vector3 front = drawer.openDirection.normalized;
        Vector3 position = bounds.center + front * 0.06f;
        position.y = floor + thickness / 2f + 0.001f;
        var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
        paper.name = objectName;
        paper.layer = drawer.gameObject.layer;
        paper.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-front));
        paper.transform.localScale = new Vector3(0.19f, thickness, 0.26f);
        paper.transform.SetParent(drawer.transform, true);
        paper.AddComponent<DocumentClickTarget>().docId = DocumentViewer.WriterResignation;
        paper.AddComponent<ClickableWhenOpen>();
    }

    void Start()
    {
        if (GetComponentInChildren<Collider>() == null) gameObject.AddComponent<BoxCollider>();
        if (docId == DocumentViewer.Receipt) PlaceLeftoverChicken();
    }

    Material[] chickenMaterials;

    void PlaceLeftoverChicken()
    {
        var model = Resources.Load<GameObject>("LeftoverChicken");
        if (!model) return;

        var receipt = GetComponentInChildren<Renderer>();
        Vector3 tableSurface = receipt ? receipt.bounds.center : transform.position;
        var chicken = Instantiate(model, tableSurface + new Vector3(-.28f, 0, .18f),
                                  Quaternion.Euler(0, 11, 0), transform);
        chicken.name = model.name;

        var renderer = chicken.GetComponentInChildren<MeshRenderer>();
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!renderer || !shader) return;

        var materials = renderer.sharedMaterials;
        chickenMaterials = new Material[materials.Length];
        for (int i = 0; i < materials.Length; i++)
        {
            var source = materials[i];
            if (!source || source.shader == shader) continue;
            var material = new Material(shader) { color = source.color };
            material.SetFloat("_Smoothness", .18f);
            chickenMaterials[i] = materials[i] = material;
        }
        renderer.sharedMaterials = materials;
    }

    void OnDestroy()
    {
        if (chickenMaterials == null) return;
        foreach (var material in chickenMaterials)
            if (material) Destroy(material);
    }

    public void Open()
    {
        var toDisable = FirstPersonDetective.Instance != null
            ? new MonoBehaviour[] { FirstPersonDetective.Instance } : null;
        FirstPersonDetective.PlayInteractionSound("ItemPickup");
        DocumentViewer.Get().Show(docId, toDisable);
    }
}
