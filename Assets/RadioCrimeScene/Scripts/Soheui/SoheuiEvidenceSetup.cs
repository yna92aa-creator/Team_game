using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 문소희 자리(책상 4)의 증거물을 Play 시작 때 준비한다. 씬에 따로 놓을 것은 없다.
///  - Soheui_Phone          : 책상 위 휴대폰. 누르면 기존 휴대폰 화면(PhoneUI)이 문소희 폰 내용(JSON)으로 열린다.
///  - Soheui_OriginalScript : 책상 서랍 속 10/27 클로징 원본 원고. 누르면 DocumentViewer 로 크게 읽는다.
/// 같은 이름의 오브젝트가 이미 씬(Blender 모델)에 있으면 새로 만들지 않고 그 오브젝트에 기능만 붙인다.
/// 기존 오브젝트의 위치·크기·회전·재질은 바꾸지 않는다 (새로 만든 물건만 놓는다).
/// </summary>
public class SoheuiEvidenceSetup : MonoBehaviour
{
    public const string PhoneObjectName = "Soheui_Phone";
    public const string ScriptObjectName = "Soheui_OriginalScript";
    public const string PhoneData = "PhoneData/Soheui";   // Resources/PhoneData/Soheui_*.json

    // 문소희 자리. 책상 1 = 오승재(C_), 책상 3 = 양명진(B_), 책상 2 = 테스트폰·공용 PC → 남은 책상 4
    const string DeskName = "책상 4";
    const string ContactNoticeName = "StaffContactNotice";
    const string WhiteboardName = "진행표";
    const string KeyboardName = "책상 4 키보드";
    const string CabinetName = "책상 4 서랍장";
    const string ChairName = "사무용 의자 4";
    const string ScriptDrawerName = "책상 4 서랍 2";

    const float PhoneW = 0.072f, PhoneT = 0.008f, PhoneL = 0.152f;   // 휴대폰 크기 (m)
    const float PhoneFromKeyboard = 0.34f;                            // 키보드 가운데에서 서랍장 쪽으로 떨어진 거리
    const float PaperW = 0.21f, PaperL = 0.297f, PaperT = 0.0015f;    // A4

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        var go = new GameObject("[SoheuiEvidenceSetup]");
        DontDestroyOnLoad(go);
        go.AddComponent<SoheuiEvidenceSetup>();
    }

    Coroutine routine;

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void Start() => Restart();
    void OnSceneLoaded(Scene s, LoadSceneMode m) => Restart();

    // Start 와 sceneLoaded 가 겹쳐도 한 번만 돌게 (두 번 돌면 휴대폰이 두 대 생김)
    void Restart()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(SetupWhenReady());
    }

    // DrawerAutoSetup(서랍 기능)과 FirstPersonDetective(책상 콜라이더)가 먼저 세팅되도록 몇 프레임 기다린다
    IEnumerator SetupWhenReady()
    {
        for (int i = 0; i < 3; i++) yield return null;
        routine = null;   // 여기부터는 멈추지 않고 끝까지 (이름으로 찾으니 다시 돌아도 중복 생성 없음)
        var byName = CollectByName();
        SetupPhone(byName);
        SetupContactNotice(byName);
        for (int i = 0; i < 30; i++)   // 서랍에 DrawerToggle 이 붙을 때까지 (보통 바로)
        {
            if (byName.TryGetValue(ScriptDrawerName, out var d) && d != null && d.GetComponent<Openable>() != null) break;
            yield return null;
        }
        SetupScript(byName);
    }

    static void SetupContactNotice(Dictionary<string, Transform> byName)
    {
        if (!byName.TryGetValue(WhiteboardName, out var board) ||
            board.Find(ContactNoticeName) != null || !TryGetBounds(board, out var bounds)) return;

        var notice = new GameObject(ContactNoticeName);
        notice.transform.SetPositionAndRotation(
            new Vector3(bounds.center.x + 0.18f, bounds.center.y + 0.12f, bounds.max.z + 0.005f),
            Quaternion.Euler(0f, 180f, 0f));
        SceneManager.MoveGameObjectToScene(notice, board.gameObject.scene);
        notice.transform.SetParent(board, true);
        Part(notice.transform, "Paper", Vector3.zero, new Vector3(0.29f, 0.19f, 0.003f),
             MakeMaterial(board, new Color32(255, 249, 219, 255), null));

        var contacts = DocumentViewer.LoadWritersContacts();
        if (contacts == null) return;

        var print = new GameObject("ContactList", typeof(RectTransform), typeof(Canvas));
        var printRect = print.GetComponent<RectTransform>();
        printRect.SetParent(notice.transform, false);
        printRect.localPosition = new Vector3(0f, 0f, -0.004f);
        printRect.localScale = Vector3.one * 0.0005f;
        printRect.sizeDelta = new Vector2(540f, 350f);
        print.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

        for (int i = 0; i < contacts.Length; i++)
        {
            var row = new GameObject("Contact", typeof(RectTransform), typeof(Text));
            var rect = row.GetComponent<RectTransform>();
            rect.SetParent(printRect, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -62f - i * 74f);
            rect.sizeDelta = new Vector2(460f, 58f);
            var text = row.GetComponent<Text>();
            text.font = GameFonts.Korean;
            text.fontSize = 33;
            text.fontStyle = FontStyle.Bold;
            text.color = new Color32(42, 61, 77, 255);
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            text.text = contacts[i];
        }
    }

    static Dictionary<string, Transform> CollectByName()
    {
        var byName = new Dictionary<string, Transform>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (!byName.ContainsKey(t.name)) byName[t.name] = t;
        }
        return byName;
    }

    // ───────────────────────── 휴대폰 ─────────────────────────

    static void SetupPhone(Dictionary<string, Transform> byName)
    {
        GameObject phone;
        if (byName.TryGetValue(PhoneObjectName, out var existing))
        {
            phone = existing.gameObject;   // 모델에 이미 있으면 그대로 쓴다
        }
        else
        {
            if (!byName.TryGetValue(DeskName, out var desk) || !TryGetBounds(desk, out var deskB))
            {
                Debug.LogWarning($"[Soheui] '{DeskName}' 을(를) 찾지 못해 문소희 휴대폰을 놓지 못했습니다.");
                return;
            }
            phone = BuildPhone(byName, desk, deskB);
        }

        var target = phone.GetComponent<PhoneClickTarget>();
        if (target == null) target = phone.AddComponent<PhoneClickTarget>();
        target.UseContentResource(PhoneData);
        Debug.Log($"[Soheui] 문소희 휴대폰 '{phone.name}' 준비 완료 (내용: Resources/{PhoneData}_*.json)", phone);
    }

    static GameObject BuildPhone(Dictionary<string, Transform> byName, Transform desk, Bounds deskB)
    {
        // 책상 앞쪽 = 책상 가운데 → 의자 방향
        Vector3 front = Vector3.back;
        if (byName.TryGetValue(ChairName, out var chair) && TryGetBounds(chair, out var chairB))
            front = Flat(chairB.center - deskB.center, Vector3.back);

        // 키보드 옆 (서랍장 쪽) 빈자리. 키보드를 못 찾으면 책상 앞쪽 가장자리 근처
        Vector3 pos;
        if (byName.TryGetValue(KeyboardName, out var kb) && TryGetBounds(kb, out var kbB))
        {
            Vector3 side = Vector3.right;
            if (byName.TryGetValue(CabinetName, out var cab) && TryGetBounds(cab, out var cabB))
                side = Flat(cabB.center - kbB.center, Vector3.right);
            pos = kbB.center + side * PhoneFromKeyboard;
        }
        else pos = deskB.center + front * (Vector3.Scale(deskB.extents, Abs(front)).magnitude * 0.55f);

        // 책상 윗면 높이: 위에서 아래로 쏴서 책상에 맞으면 그 높이, 아니면 책상 크기의 맨 위
        float top = deskB.max.y;
        if (Physics.Raycast(new Vector3(pos.x, deskB.max.y + 0.3f, pos.z), Vector3.down, out var hit, 0.6f,
                            ~0, QueryTriggerInteraction.Ignore) && hit.transform.IsChildOf(desk))
            top = hit.point.y;
        pos.y = top;

        var phone = new GameObject(PhoneObjectName);
        phone.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(front, Vector3.up) * Quaternion.Euler(0f, -14f, 0f));
        SceneManager.MoveGameObjectToScene(phone, desk.gameObject.scene);

        // (Unity 오브젝트는 ?? 로 비교하지 않는다)
        var bodyMat = FindMaterial("Phone_Body");
        if (bodyMat == null) bodyMat = MakeMaterial(desk, new Color32(32, 32, 38, 255), null);
        var screenMat = FindMaterial("Phone_Screen");
        if (screenMat == null) screenMat = MakeMaterial(desk, new Color32(10, 12, 18, 255), null);
        Part(phone.transform, "Body", new Vector3(0, PhoneT / 2f, 0), new Vector3(PhoneW, PhoneT, PhoneL), bodyMat);
        Part(phone.transform, "Screen", new Vector3(0, PhoneT + 0.0004f, 0), new Vector3(PhoneW - 0.006f, 0.0008f, PhoneL - 0.012f), screenMat);

        // 누르기 쉽게 조금 넉넉한 상자 하나 (부품 콜라이더는 없앴음)
        var box = phone.AddComponent<BoxCollider>();
        box.center = new Vector3(0, 0.01f, 0);
        box.size = new Vector3(PhoneW + 0.02f, 0.03f, PhoneL + 0.02f);
        return phone;
    }

    // ───────────────────────── 원본 원고 ─────────────────────────

    static void SetupScript(Dictionary<string, Transform> byName)
    {
        GameObject paper;
        if (byName.TryGetValue(ScriptObjectName, out var existing))
        {
            paper = existing.gameObject;
        }
        else
        {
            if (!byName.TryGetValue(ScriptDrawerName, out var drawer) || !TryGetBounds(drawer, out var db))
            {
                Debug.LogWarning($"[Soheui] '{ScriptDrawerName}' 을(를) 찾지 못해 원본 원고를 놓지 못했습니다.");
                return;
            }
            paper = BuildPaper(drawer, db);
        }

        var doc = paper.GetComponent<DocumentClickTarget>();
        if (doc == null) doc = paper.AddComponent<DocumentClickTarget>();
        doc.docId = DocumentViewer.SoheuiScript;
        // 서랍 속이면 서랍이 열렸을 때만 눌리게 (닫힌 서랍 앞판을 눌렀는데 원고가 열리지 않도록)
        if (paper.transform.parent != null && paper.transform.parent.GetComponentInParent<Openable>() != null &&
            paper.GetComponent<ClickableWhenOpen>() == null)
            paper.AddComponent<ClickableWhenOpen>();
        Debug.Log($"[Soheui] 원본 원고 '{paper.name}' 준비 완료 ({ScriptDrawerName})", paper);
    }

    static GameObject BuildPaper(Transform drawer, Bounds db)
    {
        Vector3 depthDir = Vector3.forward;
        var toggle = drawer.GetComponent<DrawerToggle>();
        if (toggle != null && toggle.openDirection.sqrMagnitude > 0.01f) depthDir = Flat(toggle.openDirection, Vector3.forward);

        float floor = DrawerAutoSetup.FindDrawerFloor(drawer, db);
        var pos = new Vector3(db.center.x, floor + PaperT / 2f + 0.0008f, db.center.z);

        var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
        paper.name = ScriptObjectName;
        paper.layer = drawer.gameObject.layer;
        // 종이 윗부분이 서랍 안쪽을 향하게 (서랍을 열고 앞에서 보면 바로 읽히는 방향), 살짝 비뚤게
        paper.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-depthDir, Vector3.up) * Quaternion.Euler(0f, 4f, 0f));
        paper.transform.localScale = new Vector3(PaperW, PaperT, PaperL);
        paper.transform.SetParent(drawer, true);   // 서랍과 함께 움직인다
        var mr = paper.GetComponent<MeshRenderer>();
        mr.sharedMaterial = MakeMaterial(drawer, Color.white, PrintedPageTexture());
        return paper;
    }

    // ───────────────────────── 도우미 ─────────────────────────

    static void Part(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // 기존 휴대폰(TestPhone)과 같은 재질을 쓴다 (모양이 어울리게). 재질은 공유만 하고 바꾸지 않는다.
    static Material FindMaterial(string name)
    {
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            foreach (var m in r.sharedMaterials)
                if (m != null && m.name == name) return m;
        return null;
    }

    // 새 재질 (씬의 다른 재질과 같은 셰이더 = URP Lit)
    static Material MakeMaterial(Transform reference, Color color, Texture tex)
    {
        Shader shader = null;
        var r = reference != null ? reference.GetComponentInChildren<Renderer>() : null;
        if (r != null && r.sharedMaterial != null) shader = r.sharedMaterial.shader;
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var mat = new Material(shader) { color = color };
        if (tex != null) mat.mainTexture = tex;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
        return mat;
    }

    // 멀리서 보면 인쇄된 원고처럼 보이는 종이 무늬 (회색 글줄 + 파란 펜 자국 몇 개)
    static Texture2D PrintedPageTexture()
    {
        const int W = 210, H = 297;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[W * H];
        var paper = new Color32(250, 250, 246, 255);
        var ink = new Color32(150, 150, 156, 255);
        var pen = new Color32(70, 90, 170, 255);
        for (int i = 0; i < px.Length; i++) px[i] = paper;
        var rng = new System.Random(1027);
        void Rect(int x0, int y0, int w, int h, Color32 c)
        {
            for (int yy = y0; yy < y0 + h && yy < H; yy++)
                for (int xx = x0; xx < x0 + w && xx < W; xx++)
                    if (xx >= 0 && yy >= 0) px[yy * W + xx] = c;
        }
        // 텍스처는 아래가 0 → 위쪽(H 쪽)에 제목
        Rect(20, H - 34, 120, 7, new Color32(90, 90, 96, 255));
        Rect(20, H - 50, 170, 2, ink);
        for (int row = 0; row < 3; row++) Rect(20, H - 64 - row * 9, 70 + rng.Next(40), 3, ink);
        Rect(20, H - 96, 170, 1, ink);
        for (int yy = H - 112; yy > 30; yy -= 9)
        {
            if (rng.Next(6) == 0) { yy -= 6; continue; }   // 문단 사이
            Rect(20, yy, 110 + rng.Next(60), 3, ink);
            if (rng.Next(9) == 0) Rect(16, yy + 1, 120, 1, pen);            // 줄 그어 지운 자국
            if (rng.Next(11) == 0) Rect(150 + rng.Next(30), yy - 1, 14, 2, pen);   // 여백 메모
        }
        Rect(98, 14, 14, 3, ink);   // 쪽 번호
        tex.SetPixels32(px);
        tex.Apply(true);
        return tex;
    }

    static Vector3 Flat(Vector3 v, Vector3 fallback)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-6f ? v.normalized : fallback;
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    static bool TryGetBounds(Transform t, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        {
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found;
    }
}
