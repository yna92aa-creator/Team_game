using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 단서 서류를 화면 가운데에 크게 보여주는 창. 사진이 아니라 코드로 종이와 글자를 그린다
// (문구를 고칠 때는 아래 Build… 함수의 문장만 바꾸면 된다). 스마트폰에서도 읽히도록 글자를 크게.
// 닫기: 오른쪽 위 X, 종이 바깥 클릭, Esc
// partial: 구석방(서브 DJ) 물건들은 DocumentViewer.SubDJ.cs 에 있다
public partial class DocumentViewer : MonoBehaviour
{
    public const string Receipt = "receipt", Contract = "contract", Approval = "approval", Resignation = "resignation";
    public const string WriterResignation = "writer_resignation";
    public const string TodayCueSheet = "cuesheet_today", OldCueSheet = "cuesheet_0520";
    public const string StudioBroadcastChecklist = "studio_broadcast_checklist";
    public const string StoreReceipt = "receipt_store", BusinessCards = "business_cards";
    public const string SoheuiScript = "script_soheui_1027";   // 문소희 서랍: 10/27 클로징 원본 원고 (JSON)

    // JSON 으로 내용을 적는 서류: 서류 종류 → Resources 경로
    static readonly (string docId, string resource)[] JsonScripts =
    {
        (SoheuiScript, "DocumentData/Soheui_OriginalScript"),
    };

    // 인물 이름 (바꾸면 모든 서류에 한 번에 반영)
    const string WriterB = "양명진";   // 메인 작가
    const string PdC = "오승재";       // 담당 PD
    const string PrLead = "류진호";    // 한결건설 홍보팀장

    public static DocumentViewer Instance { get; private set; }
    public static bool IsOpen { get; private set; }
    public static int LastCloseFrame { get; private set; } = -1;
    public static bool JustClosed
    {
        get { int d = Time.frameCount - LastCloseFrame; return d >= 0 && d <= 1; }
    }

    // Domain Reload 가 꺼진 프로젝트라 Play 시작마다 static 값을 초기화한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        IsOpen = false;
        LastCloseFrame = -1;
    }

    const float MaxPaperH = 980f;   // 1920x1080 기준 종이 최대 높이 (더 길면 통째로 줄임)

    static readonly Color Ink = new Color32(30, 30, 34, 255);
    static readonly Color Gray = new Color32(110, 110, 118, 255);
    static readonly Color StampRed = new Color32(200, 40, 40, 230);
    static readonly Color RuleInk = new Color32(70, 70, 76, 255);
    static readonly Color HeadFill = new Color32(226, 222, 210, 255);
    static readonly Color MarkPink = new Color32(250, 206, 216, 255);   // 3D 클립보드의 분홍 형광펜과 같은 줄
    static readonly Color PenBlue = new Color32(35, 55, 150, 255);

    Canvas canvas;
    RectTransform holder, paperRt;
    Text hintText;
    bool scrollable;   // 화면보다 긴 서류: 줄이지 않고 위아래로 끌어서 읽는다
    CanvasGroup group;
    Font font, cur;
    Sprite ring;
    float width, pad, y;

    MonoBehaviour[] disabled;
    bool[] disabledWasEnabled;
    CursorLockMode prevLock;
    bool prevCursorVisible;

    // ------------------------------------------------------------ 열기 / 닫기

    public static DocumentViewer Get()
    {
        if (Instance == null)
        {
            Instance = FindAnyObjectByType<DocumentViewer>();
            if (Instance == null) Instance = new GameObject("DocumentViewer").AddComponent<DocumentViewer>();
        }
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Build();
        canvas.gameObject.SetActive(false);
    }

    public void Show(string docId, MonoBehaviour[] disableWhileOpen)
    {
        if (IsOpen) return;
        canvas.gameObject.SetActive(true);
        switch (docId)
        {
            case Receipt: BuildReceipt(); break;
            case Contract: BuildContract(); break;
            case Approval: BuildApproval(); break;
            case Resignation: BuildResignation(); break;
            case WriterResignation: BuildResignation(WriterB, "메인 작가", "2026년   11월   24일"); break;
            case TodayCueSheet: BuildTodayCueSheet(); break;
            case StudioBroadcastChecklist: BuildStudioBroadcastChecklist(); break;
            case OldCueSheet: BuildOldCueSheet(); break;
            case StoreReceipt: BuildStoreReceipt(); break;
            case BusinessCards: BuildBusinessCards(); break;
            case SoheuiScript:
                if (!BuildJsonScript(ResourceFor(docId))) { canvas.gameObject.SetActive(false); return; }
                break;
            default:
                if (TryBuildExtra(docId)) break;   // 구석방 물건 등 (DocumentViewer.SubDJ.cs)
                Debug.LogWarning($"[Documents] 알 수 없는 서류 '{docId}'");
                canvas.gameObject.SetActive(false);
                return;
        }

        disabled = disableWhileOpen ?? new MonoBehaviour[0];
        disabledWasEnabled = new bool[disabled.Length];
        for (int i = 0; i < disabled.Length; i++)
        {
            if (disabled[i] == null) continue;
            disabledWasEnabled[i] = disabled[i].enabled;
            disabled[i].enabled = false;
        }
        prevLock = Cursor.lockState;
        prevCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        IsOpen = true;
        shownDocId = docId;
        DetectiveNotebook.Record("document:" + docId, docId switch
        {
            Receipt => "영수증",
            Contract => "계약서",
            Approval => "결재 서류",
            Resignation => "사직서",
            WriterResignation => "메인 작가 사직서",
            TodayCueSheet => "당일 큐시트",
            OldCueSheet => "5월 20일 큐시트",
            StudioBroadcastChecklist => "방송 체크리스트",
            StoreReceipt => "편의점 영수증",
            BusinessCards => "명함",
            SoheuiScript => "문소희의 클로징 원고",
            SubDJTermination => "계약 해지 통보서",
            SubDJBadge => "방문증",
            SubDJCamera => "카메라 속 사진",
            SubDJNotebook => "기획 노트",
            SubDJCueSheets => "큐시트 묶음",
            SubDJDoorNotice => "구석방 출입 안내문",
            StudioBrokenUSB => "부서진 USB",
            StudioScrapbook => "방송 스크랩북",
            StudioListenerReport => "청취자 보고서",
            StudioArchive0520 => "5월 20일 방송 아카이브",
            WritersWhiteboard => "작가실 화이트보드",
            WritersBinders => "작가실 바인더",
            _ => docId
        }, reopen: () =>
        {
            var detective = FirstPersonDetective.Instance;
            Get().Show(docId, detective ? new MonoBehaviour[] { detective } : null);
        });
        StartCoroutine(PopIn());
    }

    public void Close()
    {
        if (!IsOpen) return;
        canvas.gameObject.SetActive(false);
        for (int i = 0; i < disabled.Length; i++)
            if (disabled[i] != null) disabled[i].enabled = disabledWasEnabled[i];
        Cursor.lockState = prevLock;
        Cursor.visible = prevCursorVisible;
        IsOpen = false;
        LastCloseFrame = Time.frameCount;
    }

    void Update()
    {
        if (IsOpen && PhoneInput.EscDown()) Close();
    }

    IEnumerator PopIn()
    {
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.18f)
        {
            float k = 1 - (1 - t) * (1 - t);
            group.alpha = k;
            holder.localScale = Vector3.one * Fit() * Mathf.Lerp(0.92f, 1f, k);
            yield return null;
        }
        group.alpha = 1f;
        holder.localScale = Vector3.one * Fit();
        if (IsOpen) StartCoroutine(CaptureNotebookCard(shownDocId));
    }

    string shownDocId;

    // 탐정노트 카드용: 처음 열었을 때 보이는 종이 화면을 그대로 찍어 둔다 (긴 서류는 윗부분만)
    IEnumerator CaptureNotebookCard(string docId)
    {
        string id = "document:" + docId;
        if (!DetectiveNotebook.NeedsCardImage(id)) yield break;
        yield return new WaitForEndOfFrame();
        if (!IsOpen || shownDocId != docId) yield break;
        var corners = new Vector3[4];
        paperRt.GetWorldCorners(corners);
        float x0 = Mathf.Clamp(corners[0].x, 0, Screen.width), x1 = Mathf.Clamp(corners[2].x, 0, Screen.width);
        float y0 = Mathf.Clamp(corners[0].y, 0, Screen.height), y1 = Mathf.Clamp(corners[2].y, 0, Screen.height);
        float w = x1 - x0, h = y1 - y0;
        if (w < 8 || h < 8) yield break;
        var page = new Texture2D(Mathf.FloorToInt(w), Mathf.FloorToInt(h), TextureFormat.RGB24, false);
        page.ReadPixels(new Rect(x0, y0, page.width, page.height), 0, 0);
        page.Apply(false);
        Texture2D card = page;
        if (page.height > page.width * 1.3f)
        {
            // 카드에는 윗부분만
            int cropH = Mathf.FloorToInt(page.width * 1.3f);
            card = new Texture2D(page.width, cropH, TextureFormat.RGB24, false);
            card.SetPixels(page.GetPixels(0, page.height - cropH, page.width, cropH));
            card.Apply(false, true);
        }
        DetectiveNotebook.SetDocumentImages(id, card, page);
    }

    float Fit() => scrollable
        ? Mathf.Min(1f, (CanvasW - 200f) / Mathf.Max(1f, holder.sizeDelta.x))
        : Mathf.Min(1f, MaxPaperH / Mathf.Max(1f, holder.sizeDelta.y));

    // 캔버스 크기 (CanvasScaler 가 높이 1080 에 맞추므로 화면 비율로 바로 계산. 처음 열 때 rect 가 아직 안 잡혀 있어도 맞게)
    const float CanvasH = 1080f;
    static float CanvasW => CanvasH * Screen.width / Mathf.Max(1f, Screen.height);

    // 긴 서류를 위아래로 옮긴다 (+ 면 종이가 위로 올라가 아래쪽이 보임). 종이 위·아래 끝이 화면 안에 머물게
    void ScrollPaper(float dy)
    {
        if (!scrollable) return;
        float h = holder.sizeDelta.y * Fit(), half = CanvasH * 0.5f;
        float top = -h / 2f + half - 50f;      // 종이 맨 위가 보이는 위치
        float bottom = h / 2f - half + 90f;    // 종이 맨 아래가 보이는 위치 (아래 안내 문구 위)
        float yPos = bottom < top ? 0f : Mathf.Clamp(holder.anchoredPosition.y + dy, top, bottom);
        holder.anchoredPosition = new Vector2(0f, yPos);
    }

    // 종이 위에서의 끌기·휠
    class PaperScroll : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        public DocumentViewer owner;
        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e) => owner.ScrollPaper(e.delta.y / owner.canvas.scaleFactor);
        public void OnScroll(PointerEventData e)
        {
            if (!Mathf.Approximately(e.scrollDelta.y, 0f)) owner.ScrollPaper(-Mathf.Sign(e.scrollDelta.y) * 90f);
        }
    }

    // ------------------------------------------------------------ 서류 내용 (문구를 고칠 때는 여기만)

    // 원형 테이블 위 야식 배달 영수증
    void BuildReceipt()
    {
        Begin(660, new Color32(255, 255, 251, 255), font, 44);
        T("배달의밤", 40, TextAnchor.MiddleCenter, true, gap: 2);
        T("주문 영수증", 28, TextAnchor.MiddleCenter, gap: 18);
        Rule(dashed: true);
        Row("주문번호", "B2611-2058-0417", 26);
        Row("주문일시", "2026-11-24 20:58", 26);
        Row("가게", "신당즉석떡볶이 마포점", 26);
        Row("배달주소", "한빛방송 본관 7층", 26);
        Row("요청사항", "작가실로 갖다주세요", 26);
        Rule(dashed: true);
        Row("즉석떡볶이(대) x1", "24,000", 26);
        Row("모둠튀김 x1", "8,000", 26);
        Row("콜라 캔 x1", "2,000", 26);
        Row("사이다 캔 x1", "2,000", 26);
        Rule(dashed: true);
        Row("합계", "36,000원", 30, true);
        Row("결제", "카드 일시불", 26);
        Row("카드", "****-****-****-1182", 26);
        Row("주문자", WriterB, 26);
        Rule(dashed: true);
        T("배달 완료  21:32", 24, TextAnchor.MiddleCenter, color: Gray, gap: 4);
        T("이용해 주셔서 감사합니다", 24, TextAnchor.MiddleCenter, color: Gray, gap: 0);
        End();
    }

    // 양명진 휴지통 속 구겨진 영수증 (사내 1층 편의점)
    void BuildStoreReceipt()
    {
        Begin(600, new Color32(255, 255, 250, 255), font, 42);
        T("24시 편의점", 36, TextAnchor.MiddleCenter, true, gap: 2);
        T("한빛방송 본관 1층점", 26, TextAnchor.MiddleCenter, gap: 16);
        Rule(dashed: true);
        Row("일시", "2026-11-24 20:16:42", 26);
        Row("POS", "02  /  0381", 26);
        Rule(dashed: true);
        Row("생수 500ml x1", "1,000", 26);
        Row("민트껌 x1", "1,200", 26);
        Rule(dashed: true);
        Row("합계", "2,200원", 30, true);
        Row("결제", "신용카드", 26);
        Row("카드", "****-****-****-1182", 26);
        Rule(dashed: true);
        T("교환·환불은 영수증 지참 시 7일 이내", 22, TextAnchor.MiddleCenter, color: Gray, gap: 0);
        End();
    }

    // 양명진 책상 위 오늘 큐시트
    void BuildTodayCueSheet()
    {
        Begin(1180, new Color32(252, 251, 246, 255), font, 60);
        ApprovalBox(PdC);
        T("비 오는 밤의 라디오  큐시트", 44, TextAnchor.MiddleLeft, true, gap: 10);
        T("방송일 :  2026년 11월 24일 (화)      방송 시간 :  20:00 ~ 21:25", 26, gap: 4);
        T($"작성 :  {WriterB}", 26, gap: 22);
        Table(new[] { 140f, 320f, 640f }, new[] { "시각", "코너", "내용" }, new[]
        {
            new[] { "20:00", "오프닝", "DJ 오프닝 멘트" },
            new[] { "20:04", "음악 특집 1부", "비 오는 날 듣기 좋은 노래" },
            new[] { "20:28", "협찬 고지", "한결건설" },
            new[] { "20:30", "2부 오프닝", "오늘의 날씨 멘트" },
            new[] { "20:58", "광고", "" },
            new[] { "21:00", "음악 특집 3부", "90년대 라디오 명곡" },
            new[] { "21:10", "DJ 재량 (5분)", "DJ 요청 - 비워 둘 것" },
            new[] { "21:15", "클로징", "협찬 고지 (한결건설)" },
        }, 6, 24);
        T("※ 이번 주는 음악 특집으로 청취자 문자 코너를 쉽니다.", 24, color: Gray, gap: 0);
        End();
    }

    void BuildStudioBroadcastChecklist()
    {
        Begin(1000, new Color32(249, 245, 229, 255), font, 60);
        T("비 오는 밤의 라디오", 42, bold: true, gap: 6);
        T("송출 체크표", 36, bold: true, gap: 16);
        T("2026년 11월 24일 (화)  ·  20:00~21:25", 26, gap: 8);
        T("진행 · 콘솔 조작 · 송출 — 서도윤", 28, bold: true, gap: 24);
        Table(new[] { 60f, 140f, 680f }, new[] { "", "시각", "항목" }, new[]
        {
            new[] { "□", "20:00", "오프닝 · 마이크 켜기" },
            new[] { "□", "20:04", "음악 특집 1부 · 첫 곡 재생 후 마이크 끄기" },
            new[] { "□", "21:10", "DJ 재량 5분" },
            new[] { "□", "21:15", "클로징 · 한결건설 협찬 고지" },
            new[] { "□", "21:25", "송출 종료" },
        }, -1, 24);
        T("첫 곡 재생 누르고 나서 마이크 끄기. 순서 헷갈리지 말 것.", 26, italic: true, gap: 0);
        End();
    }

    // 양명진 서랍 2 지난 큐시트 (5/20, 가을 개편 전 시간대). 채택자·작성자는 적혀 있지 않다.
    void BuildOldCueSheet()
    {
        Begin(1180, new Color32(246, 241, 226, 255), font, 60);
        T("비 오는 밤의 라디오  큐시트", 44, TextAnchor.MiddleLeft, true, gap: 10);
        T("방송일 :  2026년 5월 20일 (수)      방송 시간 :  22:00 ~ 23:15  (가을 개편 전)", 26, gap: 22);
        Table(new[] { 140f, 320f, 640f }, new[] { "시각", "코너", "내용" }, new[]
        {
            new[] { "22:00", "오프닝", "DJ 오프닝 멘트" },
            new[] { "22:10", "사연과 음악", "청취자 사연 소개" },
            new[] { "22:30", "협찬 고지", "한결건설" },
            new[] { "22:32", "신청곡", "" },
            new[] { "22:50", "청취자 문자", "아래 문자 소개" },
            new[] { "23:15", "클로징", "협찬 고지 (한결건설)" },
        }, -1, 24);
        T("청취자 문자", 28, bold: true, gap: 10);
        Table(new[] { 120f, 220f, 760f }, new[] { "시각", "닉네임", "내용" }, new[]
        {
            new[] { "22:44", "밤산책", "퇴근길에 들으니까 하루가 다 풀려요" },
            new[] { "22:51", "야근간호사", "오늘도 야간 근무 화이팅입니다!" },
            new[] { "22:58", "현장의 민재", "내일 비 오면 작업 쉰대요. 도윤D, 비 좀 오게 해주세요ㅎㅎ" },
            new[] { "23:02", "수험생", "모의고사 끝났어요! 신청곡 부탁드려요" },
        }, -1, 22);
        y -= 14;
        End();
    }

    // 양명진 서랍 1 명함꽂이: 평범한 명함들 사이에 한결건설 홍보팀장 명함 (뒷면에 개인 번호)
    void BuildBusinessCards()
    {
        Begin(1140, new Color32(62, 46, 36, 255), font, 50);
        T("명함꽂이", 30, color: new Color32(235, 225, 210, 255), bold: true, gap: 18);
        float cw = 330f, ch = 190f, gx = (width - pad * 2 - cw * 3) / 2f;
        float top = y;
        Card(pad, top, cw, ch, Color.white, Ink,
             "한빛방송 라디오제작국", $"작가  {WriterB}", "myeongjin.yang@hanbit.fm", "010-7311-2046");
        Card(pad + cw + gx, top, cw, ch, Color.white, Ink,
             "한빛방송 라디오제작국", $"PD  {PdC}", "seungjae.oh@hanbit.fm", "02-780-1234");
        Card(pad + (cw + gx) * 2, top, cw, ch, new Color32(240, 150, 70, 255), Color.white,
             "카페 비 오는 날", "스탬프 쿠폰", "● ● ● ○ ○ ○ ○ ○ ○ ○", "10개 모으면 아메리카노 1잔");
        y = top + ch + 40;
        top = y;
        Card(pad, top, cw * 1.3f, ch, new Color32(28, 44, 92, 255), Color.white,
             "한결건설 주식회사  홍보팀", $"팀장  {PrLead}", "jinho.ryu@hangyeol.co.kr", "02-3410-7700");
        var back = Card(pad + cw * 1.3f + gx * 2, top, cw * 1.3f, ch, new Color32(250, 249, 245, 255), Ink);
        MakeText(back, "개인 연락처", 24, 30, cw * 1.3f - 48, 40, 24, PenBlue, TextAnchor.UpperLeft, false, true, font);
        MakeText(back, "010-5528-3190", 24, 78, cw * 1.3f - 48, 60, 36, PenBlue, TextAnchor.UpperLeft, true, true, font);
        y = top + ch + 12;
        var cap = new Color32(215, 205, 190, 255);
        MakeText(paperRt, "↑ 앞", pad, y, cw * 1.3f, 30, 22, cap, TextAnchor.MiddleCenter, false, false, font);
        MakeText(paperRt, "↑ 같은 명함의 뒷면", pad + cw * 1.3f + gx * 2, y, cw * 1.3f, 30, 22, cap, TextAnchor.MiddleCenter, false, false, font);
        y += 30;
        End();
    }

    // 오승재 서랍 1: 한결건설 협찬 재계약 서류
    void BuildContract()
    {
        Begin(1180, new Color32(250, 248, 240, 255), font, 64);
        BoxLabel(width - pad - 130, pad - 18, 130, 50, "대외비", StampRed);
        T("협찬 계약 갱신서 (안)", 46, TextAnchor.MiddleCenter, true, gap: 26);
        Rule(3);
        T("갑 :  한결건설 주식회사 (대표이사 최○○)", 30);
        T("을 :  한빛방송 라디오제작국", 30);
        T("프로그램 :  「비 오는 밤의 라디오」", 30);
        T("계약 기간 :  2027년 1월 1일 ~ 2027년 12월 31일", 30);
        T("협찬 금액 :  연 180,000,000원 (전년 대비 20% 증액)", 30, gap: 20);
        Rule(2);
        T("제5조 (광고 고지)  을은 매 회차 오프닝과 클로징에 갑의 기업명을 고지한다.", 28);
        T("제7조 (방송 내용)  을은 갑의 기업 이미지를 훼손할 우려가 있는 내용을 방송하지 아니한다. " +
          "이를 위반한 경우 갑은 본 계약을 즉시 해지하고 이미 지급한 협찬금의 반환을 청구할 수 있다.", 28);
        T("제9조 (비밀 유지)  갑과 을은 본 계약의 내용을 제3자에게 누설하지 아니한다.", 28, gap: 24);
        Rule(1);
        T("※ 2026.11.24 (화) 20:10  재계약 화상회의 안건", 24, color: Gray, gap: 16);
        T("편성팀 내부 검토", 26, bold: true, gap: 8);
        T("협찬이 끊기면 내년 편성에서 프로그램을 제외한다. 인터뷰 삭제 승인과 원본 삭제 지시가 확인될 경우, 오승재 PD를 제작에서 배제하고 징계 심사에 회부한다.", 26, gap: 0);
        scrollable = true;
        End();
    }

    // 오승재 서랍 2: 인터뷰 편집 결재서
    void BuildApproval()
    {
        Begin(1180, new Color32(250, 248, 240, 255), font, 64);

        // 오른쪽 위 결재란 (기안 / 검토 / 승인)
        float bw = 140f, hh = 44f, sh = 120f, x0 = width - pad - bw * 3, y0 = pad;
        string[] heads = { "기안", "검토", "승인" };
        string[] stamps = { WriterB, null, PdC };
        for (int k = 0; k < 3; k++)
        {
            float x = x0 + k * bw;
            Frame(x, y0, bw, hh + sh, 2);
            Frame(x, y0, bw, hh, 2);
            MakeText(paperRt, heads[k], x, y0, bw, hh, 24, Ink, TextAnchor.MiddleCenter, true, false, cur);
            if (stamps[k] != null) Stamp(x + bw / 2, y0 + hh + sh / 2, stamps[k], 96);
            else Bar(x + 20, y0 + hh + sh / 2, bw - 40, 2, Gray);   // 검토 없음
        }
        MakeText(paperRt, "방송 편집 결재서", pad, y0 + 40, x0 - pad - 20, 90, 48, Ink, TextAnchor.MiddleLeft, true, false, cur);
        y = y0 + hh + sh + 30;

        T("문서번호 :  라디오제작-2026-0731", 28);
        T($"기안일 :  2026년 7월 28일          기안자 :  작가 {WriterB}", 28);
        T("프로그램 :  비 오는 밤의 라디오          방송일 :  2026년 7월 29일", 28, gap: 18);
        Rule(2);
        T("제목 :  「유가족 인터뷰 - 정선희 님」 편집 건", 30, bold: true, gap: 18);
        T("편집 내용 :  인터뷰 중 협찬사(한결건설) 관련 발언 구간 삭제 (12분 40초 ~ 16분 15초)", 28);
        T($"삭제 사유 :  협찬사 리스크 (작가 {WriterB} 건의)", 28, bold: true);
        T($"후속 조치 :  원본 음원 서버 삭제 (담당 PD {PdC})", 28, gap: 18);
        Rule(2);
        T("위와 같이 편집하고자 하오니 승인하여 주시기 바랍니다.", 28, gap: 0);
        End();
    }

    // 오승재 서랍 3: 사직서
    void BuildResignation(string person = PdC, string role = "PD", string date = "2026년   8월   3일")
    {
        Begin(940, new Color32(252, 251, 247, 255), font, 72);
        y += 10;
        T("사   직   서", 60, TextAnchor.MiddleCenter, true, gap: 34);
        Rule(2);
        T("소     속 :   라디오제작국", 30);
        T($"직     위 :   {role}", 30);
        T($"성     명 :   {person}", 30, gap: 26);
        T("사직 사유", 30, bold: true, gap: 8);
        T("일신상의 사유로 인하여 사직하고자 하오니 허락하여 주시기 바랍니다.", 30, gap: 56);
        T(date, 30, TextAnchor.MiddleCenter, gap: 26);
        T($"성명 :   {person}          (인)", 30, TextAnchor.MiddleRight, gap: 34);
        T("한빛방송 사장 귀하", 32, TextAnchor.MiddleCenter, true, gap: 0);
        End();
    }

    // ------------------------------------------------------------ 종이 위에 쓰는 도구

    void Begin(float w, Color paperColor, Font f, float padding)
    {
        for (int i = paperRt.childCount - 1; i >= 0; i--) Destroy(paperRt.GetChild(i).gameObject);
        paperRt.GetComponent<Image>().color = paperColor;
        width = w; pad = padding; y = padding; cur = f;
        scrollable = false;
    }

    void End()
    {
        holder.sizeDelta = new Vector2(width, y + pad);
        holder.localScale = Vector3.one * Fit();
        holder.anchoredPosition = Vector2.zero;
        if (scrollable) ScrollPaper(-1e6f);   // 맨 위부터 보이게
        hintText.text = scrollable && holder.sizeDelta.y * Fit() > CanvasH - 140f
            ? "종이를 위아래로 끌거나 휠을 굴려서 읽어요 · 바깥을 누르거나 Esc 를 누르면 닫혀요"
            : "바깥을 누르거나 Esc 를 누르면 닫혀요";
    }

    // ------------------------------------------------------------ JSON 방송 원고

    static string ResourceFor(string docId)
    {
        foreach (var (id, res) in JsonScripts) if (id == docId) return res;
        return null;
    }

    // 방송 원고 한 장: 위쪽 정보(프로그램·방송일·작성자·최종 수정·구분), 본문, 손글씨 수정 흔적, 쪽 번호.
    // 어떤 문장도 따로 강조하지 않는다 (지운 줄·호흡 표시는 여러 문장에 고르게).
    bool BuildJsonScript(string resource)
    {
        var asset = string.IsNullOrEmpty(resource) ? null : Resources.Load<TextAsset>(resource);
        if (asset == null)
        {
            Debug.LogError($"[Documents] Resources/{resource}.json 을 찾을 수 없습니다.");
            return false;
        }
        ScriptDocument doc;
        try { doc = JsonUtility.FromJson<ScriptDocument>(asset.text); }
        catch (System.Exception e)
        {
            Debug.LogError($"[Documents] {resource}.json 을 읽지 못했습니다: {e.Message}");
            return false;
        }

        Begin(1280, new Color32(253, 253, 250, 255), font, 80);
        scrollable = true;

        T(doc.program, 44, bold: true, gap: 6);
        T("방송 원고", 26, color: Gray, gap: 22);
        Rule(3, gap: 14);
        float half = (width - pad * 2) / 2f;
        InfoPair("프로그램", doc.program, "구분", doc.section, half);
        InfoPair("방송일", doc.airDate, "작성자", doc.author, half);
        InfoPair("최종 수정", doc.lastModified, null, null, half);
        Rule(1, gap: 34);

        float bodyW = width - pad * 2;
        foreach (var line in doc.lines)
        {
            if (!string.IsNullOrEmpty(line.cue))
                T(line.cue, 26, color: PenBlue, italic: true, gap: 10);
            if (!string.IsNullOrEmpty(line.struck))
                StruckText(line.struck, 30, bodyW);
            if (!string.IsNullOrEmpty(line.text))
            {
                var t = MakeText(paperRt, line.text, pad, y, bodyW, 10, 31, Ink, TextAnchor.UpperLeft, false, false, cur);
                t.lineSpacing = 1.25f;
                float h = Height(t, bodyW);
                Place(t.rectTransform, pad, y, bodyW, h);
                y += h + (string.IsNullOrEmpty(line.note) ? 26 : 4);
            }
            if (!string.IsNullOrEmpty(line.note))
                T(line.note, 25, TextAnchor.UpperRight, color: PenBlue, italic: true, gap: 22);
        }

        y += 16;
        Rule(1, gap: 12);
        T(doc.page, 24, TextAnchor.MiddleCenter, color: Gray, gap: 0);
        End();
        return true;
    }

    // "항목 : 값" 두 개를 한 줄에
    void InfoPair(string k1, string v1, string k2, string v2, float half)
    {
        MakeText(paperRt, $"{k1} :  {v1}", pad, y, half - 20, 40, 27, Ink, TextAnchor.MiddleLeft, false, false, cur);
        if (k2 != null)
            MakeText(paperRt, $"{k2} :  {v2}", pad + half, y, half, 40, 27, Ink, TextAnchor.MiddleLeft, false, false, cur);
        y += 48;
    }

    // 펜으로 줄을 그어 지운 문장 (한 줄마다 가로줄)
    void StruckText(string s, int size, float w)
    {
        var t = MakeText(paperRt, s, pad, y, w, 10, size, new Color32(120, 120, 126, 255), TextAnchor.UpperLeft, false, false, cur);
        float h = Height(t, w);
        Place(t.rectTransform, pad, y, w, h);
        var gen = t.cachedTextGeneratorForLayout;
        float textW = Mathf.Min(gen.GetPreferredWidth(s, t.GetGenerationSettings(Vector2.zero)) / t.pixelsPerUnit, w);
        int lines = Mathf.Max(1, Mathf.RoundToInt(h / (size * 1.1f * 1.15f)));
        float lineH = h / lines;
        for (int i = 0; i < lines; i++)
            Bar(pad - 6, y + lineH * (i + 0.5f), (lines == 1 ? textW : w) + 12, 3, PenBlue);
        y += h + 8;
    }

    // 한 줄(또는 여러 줄) 글을 쓰고 아래로 내려간다
    Text T(string s, int size, TextAnchor anchor = TextAnchor.UpperLeft, bool bold = false,
           Color? color = null, float gap = 12f, bool italic = false)
    {
        float w = width - pad * 2;
        var t = MakeText(paperRt, s, pad, y, w, 10, size, color ?? Ink, anchor, bold, italic, cur);
        float h = Height(t, w);
        Place(t.rectTransform, pad, y, w, h);
        y += h + gap;
        return t;
    }

    // 왼쪽 글 + 오른쪽 끝에 붙은 글 (영수증 항목처럼)
    void Row(string left, string right, int size, bool bold = false, float gap = 10f)
    {
        float w = width - pad * 2;
        var l = MakeText(paperRt, left, pad, y, w, 10, size, Ink, TextAnchor.UpperLeft, bold, false, cur);
        var r = MakeText(paperRt, right, pad, y, w, 10, size, Ink, TextAnchor.UpperRight, bold, false, cur);
        float h = Mathf.Max(Height(l, w), Height(r, w));
        Place(l.rectTransform, pad, y, w, h);
        Place(r.rectTransform, pad, y, w, h);
        y += h + gap;
    }

    // 표 (큐시트). colW 는 비율, highlight 줄은 분홍 형광펜
    void Table(float[] colW, string[] head, string[][] rows, int highlight, int size, bool boldHeader = true)
    {
        float w = width - pad * 2, total = 0f;
        foreach (var c in colW) total += c;
        float scale = w / total, rh = size + 26f, top = y;

        Bar(pad, y, w, rh, HeadFill);
        Cells(head, colW, scale, y, rh, size, boldHeader);
        y += rh;
        for (int r = 0; r < rows.Length; r++)
        {
            float h = rh;
            // 글이 길면 줄을 높인다
            for (int c = 0; c < colW.Length; c++)
            {
                var probe = MakeText(paperRt, c < rows[r].Length ? rows[r][c] : "", 0, 0, colW[c] * scale - 20, 10,
                                     size, Ink, TextAnchor.UpperLeft, false, false, cur);
                h = Mathf.Max(h, Height(probe, colW[c] * scale - 20) + 20);
                Destroy(probe.gameObject);
            }
            if (r == highlight) Bar(pad, y, w, h, MarkPink);
            Cells(rows[r], colW, scale, y, h, size, false);
            Bar(pad, y, w, 1, RuleInk);
            y += h;
        }
        Frame(pad, top, w, y - top, 2);
        float x = pad;
        for (int c = 0; c < colW.Length - 1; c++)
        {
            x += colW[c] * scale;
            Bar(x, top, 1, y - top, RuleInk);
        }
        y += 18;
    }

    void Cells(string[] vals, float[] colW, float scale, float yy, float h, int size, bool bold)
    {
        float x = pad;
        for (int c = 0; c < colW.Length; c++)
        {
            float cw = colW[c] * scale;
            MakeText(paperRt, c < vals.Length ? vals[c] : "", x + 10, yy, cw - 20, h, size, Ink,
                     TextAnchor.MiddleLeft, bold, false, cur);
            x += cw;
        }
    }

    // 오른쪽 위 작은 결재란 (도장 하나)
    void ApprovalBox(string stamper)
    {
        float bw = 150f, hh = 40f, sh = 110f, x0 = width - pad - bw, y0 = pad;
        Frame(x0, y0, bw, hh + sh, 2);
        Frame(x0, y0, bw, hh, 2);
        MakeText(paperRt, "결재", x0, y0, bw, hh, 22, Ink, TextAnchor.MiddleCenter, true, false, cur);
        Stamp(x0 + bw / 2, y0 + hh + sh / 2, stamper, 90);
    }

    // 명함 한 장 (lines: 회사, 이름, 메일, 전화)
    RectTransform Card(float x, float yy, float w, float h, Color fill, Color ink, params string[] lines)
    {
        var shadow = NewRect("CardShadow", paperRt).gameObject.AddComponent<Image>();
        Place(shadow.rectTransform, x + 6, yy + 6, w, h);
        shadow.color = new Color(0, 0, 0, 0.35f);
        shadow.raycastTarget = false;
        var card = NewRect("Card", paperRt);
        Place(card, x, yy, w, h);
        var img = card.gameObject.AddComponent<Image>();
        img.color = fill;
        img.raycastTarget = false;
        float ty = 22f;
        for (int i = 0; i < lines.Length; i++)
        {
            int size = i == 1 ? 34 : 22;
            MakeText(card, lines[i], 22, ty, w - 44, size + 12, size, ink, TextAnchor.UpperLeft, i == 1, false, font);
            ty += i == 1 ? 58 : 34;
        }
        return card;
    }

    // 가로줄 (dashed 면 점선)
    void Rule(float thickness = 2f, bool dashed = false, float gap = 16f)
    {
        float w = width - pad * 2;
        y += 4;
        if (!dashed) Bar(pad, y, w, thickness, RuleInk);
        else for (float x = 0; x < w; x += 22) Bar(pad + x, y, Mathf.Min(14, w - x), thickness, RuleInk);
        y += thickness + gap;
    }

    RectTransform Bar(float x, float yy, float w, float h, Color c)
    {
        var img = NewRect("Line", paperRt).gameObject.AddComponent<Image>();
        Place(img.rectTransform, x, yy, w, h);
        img.color = c;
        img.raycastTarget = false;
        return img.rectTransform;
    }

    // 테두리만 있는 사각형
    void Frame(float x, float yy, float w, float h, float t)
    {
        Bar(x, yy, w, t, RuleInk);
        Bar(x, yy + h - t, w, t, RuleInk);
        Bar(x, yy, t, h, RuleInk);
        Bar(x + w - t, yy, t, h, RuleInk);
    }

    // 테두리 안에 글자 ("대외비" 같은 표시)
    void BoxLabel(float x, float yy, float w, float h, string label, Color c)
    {
        Bar(x, yy, w, 3, c); Bar(x, yy + h - 3, w, 3, c); Bar(x, yy, 3, h, c); Bar(x + w - 3, yy, 3, h, c);
        MakeText(paperRt, label, x, yy, w, h, 26, c, TextAnchor.MiddleCenter, true, false, font);
    }

    // 빨간 도장 (동그라미 안에 이름). 글자가 많을수록 작게
    void Stamp(float cx, float cy, string label, float size)
    {
        var rt = NewRect("Stamp", paperRt);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(cx, -cy);
        rt.sizeDelta = new Vector2(size, size);
        rt.localRotation = Quaternion.Euler(0, 0, -8f);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = ring;
        img.color = StampRed;
        img.raycastTarget = false;
        float k = label.Length <= 1 ? 0.42f : label.Length == 2 ? 0.3f : 0.24f;
        MakeText(rt, label, 0, 0, size, size, (int)(size * k), StampRed, TextAnchor.MiddleCenter, true, false, font);
    }

    // ------------------------------------------------------------ UI 만들기

    void Build()
    {
        font = GameFonts.Korean;
        ring = MakeRing(96, 7f);
        EnsureEventSystem();

        var cgo = new GameObject("DocumentCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 520;
        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;
        group = cgo.AddComponent<CanvasGroup>();

        // 뒤 배경 (누르면 닫힘)
        var dim = NewRect("Dim", cgo.transform);
        dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;
        var dimImg = dim.gameObject.AddComponent<Image>();
        dimImg.color = new Color(0, 0, 0, 0.65f);
        Btn(dimImg, Close);

        // 종이 (그림자 + 종이)
        holder = NewRect("Paper", cgo.transform);
        holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.5f);
        holder.pivot = new Vector2(0.5f, 0.5f);
        var shadow = NewRect("Shadow", holder);
        shadow.anchorMin = Vector2.zero; shadow.anchorMax = Vector2.one;
        shadow.offsetMin = new Vector2(14, -14); shadow.offsetMax = new Vector2(14, -14);
        var sImg = shadow.gameObject.AddComponent<Image>();
        sImg.color = new Color(0, 0, 0, 0.35f);
        sImg.raycastTarget = false;
        paperRt = NewRect("Sheet", holder);
        paperRt.anchorMin = Vector2.zero; paperRt.anchorMax = Vector2.one;
        paperRt.offsetMin = paperRt.offsetMax = Vector2.zero;
        var paper = paperRt.gameObject.AddComponent<Image>();
        paper.raycastTarget = true;   // 종이를 눌러도 닫히지 않게
        paperRt.gameObject.AddComponent<PaperScroll>().owner = this;   // 긴 서류는 끌어서 위아래로 (짧은 서류는 그대로)

        // 닫기 버튼 (종이 오른쪽 위 바깥)
        var close = NewRect("Close", holder);
        close.anchorMin = close.anchorMax = new Vector2(1, 1);
        close.pivot = new Vector2(0, 1);
        close.anchoredPosition = new Vector2(18, 0);
        close.sizeDelta = new Vector2(84, 84);
        var cImg = close.gameObject.AddComponent<Image>();
        cImg.sprite = MakeRing(96, 48f);
        cImg.color = new Color(0.15f, 0.14f, 0.2f, 0.95f);
        Btn(cImg, Close);
        MakeText(close, "X", 0, 0, 84, 84, 40, Color.white, TextAnchor.MiddleCenter, true, false, font);

        // 안내
        var hint = NewRect("Hint", cgo.transform);
        hint.anchorMin = new Vector2(0, 0); hint.anchorMax = new Vector2(1, 0);
        hint.pivot = new Vector2(0.5f, 0);
        hint.anchoredPosition = new Vector2(0, 14);
        hint.sizeDelta = new Vector2(0, 50);
        var ht = hint.gameObject.AddComponent<Text>();
        ht.font = font; ht.fontSize = 26; ht.color = new Color(1, 1, 1, 0.8f);
        ht.alignment = TextAnchor.MiddleCenter; ht.raycastTarget = false;
        ht.text = "바깥을 누르거나 Esc 를 누르면 닫혀요";
        hintText = ht;
    }

    // ------------------------------------------------------------ 도우미

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // 부모의 왼쪽 위를 (0,0) 으로 하는 픽셀 좌표로 배치
    static void Place(RectTransform rt, float x, float yy, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -yy);
        rt.sizeDelta = new Vector2(w, h);
    }

    static Text MakeText(Transform parent, string s, float x, float yy, float w, float h, int size, Color c,
                         TextAnchor anchor, bool bold, bool italic, Font f)
    {
        var rt = NewRect("Text", parent);
        Place(rt, x, yy, w, h);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = f;
        t.text = s;
        t.fontSize = size;
        t.fontStyle = bold && italic ? FontStyle.BoldAndItalic : bold ? FontStyle.Bold : italic ? FontStyle.Italic : FontStyle.Normal;
        t.color = c;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.lineSpacing = 1.1f;
        t.raycastTarget = false;
        return t;
    }

    static float Height(Text t, float w)
    {
        var gen = t.cachedTextGeneratorForLayout;
        return gen.GetPreferredHeight(t.text, t.GetGenerationSettings(new Vector2(w, 0))) / t.pixelsPerUnit;
    }

    static void Btn(Graphic target, UnityAction action)
    {
        target.raycastTarget = true;
        var b = target.gameObject.AddComponent<Button>();
        b.targetGraphic = target;
        b.onClick.AddListener(action);
    }

    // thickness 가 반지름 이상이면 꽉 찬 원
    static Sprite MakeRing(int size, float thickness)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float r = size / 2f;
        for (int yy = 0; yy < size; yy++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, yy + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d + 0.5f) * Mathf.Clamp01(d - (r - thickness) + 0.5f);
                px[yy * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }
}
