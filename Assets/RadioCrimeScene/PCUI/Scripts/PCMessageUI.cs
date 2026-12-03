using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 공용 PC 의 문자 관리 시스템 화면. 오래된 사내 프로그램처럼 투박한 클래식 윈도우 모양.
// 스마트폰에서도 읽히도록 글자를 크게 (1920x1080 기준). 처음 필요할 때 스스로 만들어진다.
//  - 줄을 누르면 아래 [선택한 문자] 칸에 전체 내용
//  - 검색칸에 닉네임/번호/내용을 넣고 찾기(또는 Enter): 지난 날짜 문자까지 검색
//  - 새로고침: 오늘 문자로 돌아감
//  - X 버튼 / 바깥 클릭 / Esc: 닫기
//  - 챙긴 RFID 리더기 USB 는 작업 표시줄의 이동식 디스크로 열어 본다 (PCMessageUI.Usb.cs)
public partial class PCMessageUI : MonoBehaviour
{
    public static PCMessageUI Instance { get; private set; }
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

    // ---------------- 크기와 위치 (1920x1080 기준) ----------------
    const float MW = 1610f, MH = 1044f, MX = -65f;          // 모니터 크기, 화면 가운데에서 가로로 옮긴 값
    const float SXo = 26f, SYo = 22f, SW = 1558f, SH = 992f; // 모니터 안 화면
    const float WW = 1550f, WH = 940f;                       // 프로그램 창
    const float ROWH = 56f, HEADH = 42f; const int VISIBLE = 9;
    const float SB = 30f;                                    // 스크롤바 너비
    const int T_TITLE = 24, T_UI = 22, T_BODY = 26;          // 글자 크기
    static readonly float[] ColW = { 225f, 230f, 200f, 0f };   // 시각, 발신번호, 닉네임, 내용(나머지)
    static readonly string[] ColName = { "시각", "발신번호", "닉네임", "내용" };

    [SerializeField] float zoomDuration = 0.35f;

    static readonly Color Face = new Color32(212, 208, 200, 255);
    static readonly Color Light = Color.white;
    static readonly Color Shadow = new Color32(128, 128, 128, 255);
    static readonly Color DkShadow = new Color32(64, 64, 64, 255);
    static readonly Color Navy = new Color32(10, 36, 106, 255);
    static readonly Color Grid = new Color32(220, 220, 220, 255);
    static readonly Color Ink = Color.black;

    Canvas canvas;
    RectTransform canvasRect, pcRoot, listContent;
    CanvasGroup pcGroup;
    Image dimImg;
    ScrollRect scroll;
    InputField searchField;
    Text detailInfo, detailText, statusTotal, statusServer, clockText, taskbarApp;
    GameObject desktopApps, messageWindow, broadcastWindow;
    Slider broadcastTimeline;
    Text broadcastTime, broadcastEntry;
    AudioSource closingPreview;
    BroadcastLog broadcastLog;
    int[] broadcastSeconds;
    int broadcastIndex;
    bool messageWindowInitialized;
    bool messagesOnly;
    PCClickTarget activeComputer;
    Text taskbarExit;
    Font font;
    Sprite gradient, circle, rounded;
    float contentW;

    PCMessageContent content;
    IReadOnlyList<PCMessage> messages;
    Text dateScopeText;
    bool allDates;
    readonly List<PCMessage> shown = new List<PCMessage>();
    readonly List<Image> rowBgs = new List<Image>();
    readonly List<List<Text>> rowTexts = new List<List<Text>>();
    int selected = -1;

    MonoBehaviour[] disabled;
    bool[] disabledWasEnabled;
    CursorLockMode prevLock;
    bool prevCursorVisible;
    Coroutine zoomRoutine, noticeRoutine;
    Vector2 originPos;
    bool closing;

    static readonly Vector2 HomePos = new Vector2(MX, 0f);

    // ------------------------------------------------------------ 열기 / 닫기

    public static PCMessageUI Get()
    {
        if (Instance == null)
        {
            Instance = FindAnyObjectByType<PCMessageUI>();
            if (Instance == null) Instance = new GameObject("PCMessageUI").AddComponent<PCMessageUI>();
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

    public void Open(PCMessageContent c, MonoBehaviour[] disableWhileOpen, Vector3 worldPoint, PCClickTarget computer, bool messagesOnly)
    {
        content = c;
        activeComputer = computer;
        this.messagesOnly = messagesOnly;
        messages = c.WithListenerMessages();
        closing = false;
        clockText.text = c.clock;
        statusServer.text = $"서버: {c.server} 연결됨";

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

        canvas.gameObject.SetActive(true);
        messageWindowInitialized = false;
        ShowDesktopApp(messagesOnly ? messageWindow : null);
        RefreshUsbDrives();
        originPos = ScreenToCanvas(worldPoint);
        IsOpen = true;
        if (zoomRoutine != null) StopCoroutine(zoomRoutine);
        zoomRoutine = StartCoroutine(Zoom(true));
    }

    public void Close()
    {
        if (!IsOpen || closing) return;
        closing = true;
        if (closingPreview != null) closingPreview.Stop();
        if (zoomRoutine != null) StopCoroutine(zoomRoutine);
        zoomRoutine = StartCoroutine(Zoom(false));
    }

    void FinishClose()
    {
        canvas.gameObject.SetActive(false);
        activeComputer = null;
        for (int i = 0; i < disabled.Length; i++)
            if (disabled[i] != null) disabled[i].enabled = disabledWasEnabled[i];
        Cursor.lockState = prevLock;
        Cursor.visible = prevCursorVisible;
        IsOpen = false;
        closing = false;
        LastCloseFrame = Time.frameCount;
    }

    void Update()
    {
        if (!IsOpen || !PhoneInput.EscDown()) return;
        if (UsbWindowOpen) CloseUsbWindow();   // 메모장 창이 떠 있으면 그 창만 닫는다
        else Close();
    }

    Vector2 ScreenToCanvas(Vector3 worldPoint)
    {
        var cam = Camera.main;
        if (cam == null) return new Vector2(0, -300);
        Vector3 sp = cam.WorldToScreenPoint(worldPoint);
        if (sp.z < 0) return new Vector2(0, -300);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out var local);
        return local;
    }

    IEnumerator Zoom(bool opening)
    {
        pcGroup.interactable = false;
        float from = opening ? 0f : 1f, to = opening ? 1f : 0f;
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, zoomDuration))
        {
            ApplyZoom(Mathf.SmoothStep(0, 1, Mathf.Lerp(from, to, t)));
            yield return null;
        }
        ApplyZoom(to);
        if (opening) pcGroup.interactable = true;
        else FinishClose();
    }

    void ApplyZoom(float k)
    {
        pcRoot.anchoredPosition = Vector2.Lerp(originPos, HomePos, k);
        pcRoot.localScale = Vector3.one * Mathf.Lerp(0.05f, 1f, k);
        dimImg.color = new Color(0, 0, 0, 0.6f * k);
    }

    // ------------------------------------------------------------ 목록

    void ShowToday()
    {
        allDates = false;
        DoSearch();
    }

    void DoSearch()
    {
        string q = searchField.text.Trim();
        dateScopeText.text = allDates ? "전체 기간" : content.today;
        bool exactNickname = q.Length > 0 && System.Linq.Enumerable.Any(messages,
            m => string.Equals(m.nickname, q, System.StringComparison.OrdinalIgnoreCase));
        shown.Clear();
        foreach (var m in messages)
        {
            if (!allDates && m.date != content.today) continue;
            bool matches = exactNickname
                ? string.Equals(m.nickname, q, System.StringComparison.OrdinalIgnoreCase)
                : q.Length == 0 || Has(m.nickname, q) || Has(m.number, q) || Has(m.text, q);
            if (matches) shown.Add(m);
        }
        shown.Sort(Compare);
        FillList();
        SelectRow(shown.Count - 1);
        if (q.Length > 0)
            Notice($"'{q}' 검색 결과 {shown.Count}건 ({dateScopeText.text})");
    }

    static bool Has(string s, string q) =>
        !string.IsNullOrEmpty(s) && s.IndexOf(q, System.StringComparison.OrdinalIgnoreCase) >= 0;

    static int Compare(PCMessage a, PCMessage b)
    {
        int c = string.CompareOrdinal(a.date, b.date);
        return c != 0 ? c : string.CompareOrdinal(a.time, b.time);
    }

    string TimeLabel(PCMessage m)
    {
        string time = m.time != null && m.time.Length == 8 && m.time[5] == ':' ? m.time.Substring(0, 5) : m.time;
        return m.date == content.today ? time : $"{m.date.Substring(5).Replace('-', '/')} {time}";
    }

    void FillList()
    {
        for (int i = listContent.childCount - 1; i >= 0; i--) Destroy(listContent.GetChild(i).gameObject);
        rowBgs.Clear();
        rowTexts.Clear();
        selected = -1;

        for (int i = 0; i < shown.Count; i++)
        {
            int index = i;
            var m = shown[i];
            var bg = Img(listContent, "Row", 0, i * ROWH, contentW, ROWH, null, Color.white, true);
            Btn(bg, () => SelectRow(index));
            var texts = new List<Text>();
            string[] vals = { TimeLabel(m), m.number, m.nickname, m.text };
            float x = 0;
            for (int c = 0; c < vals.Length; c++)
            {
                float w = ColWidth(c);
                var t = Txt(bg.transform, "", x + 10, 0, w - 16, ROWH, T_BODY, Ink, TextAnchor.MiddleLeft, false);
                t.text = Fit(t, vals[c], w - 18);
                texts.Add(t);
                if (c > 0) Img(bg.transform, "Grid", x, 0, 1, ROWH, null, Grid);
                x += w;
            }
            Img(bg.transform, "Line", 0, ROWH - 1, contentW, 1, null, Grid);
            rowBgs.Add(bg);
            rowTexts.Add(texts);
        }
        listContent.sizeDelta = new Vector2(0, Mathf.Max(shown.Count * ROWH, 1));

        statusTotal.text = $"총 {shown.Count}건";

        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 0f;   // 맨 아래(최근)부터 보이게
    }

    void SelectRow(int index)
    {
        for (int i = 0; i < rowBgs.Count; i++)
        {
            bool on = i == index;
            rowBgs[i].color = on ? Navy : Color.white;
            foreach (var t in rowTexts[i]) t.color = on ? Color.white : Ink;
        }
        selected = index;
        if (index < 0 || index >= shown.Count)
        {
            detailInfo.text = "";
            detailText.text = "";
            return;
        }
        var m = shown[index];
        string nick = string.IsNullOrEmpty(m.nickname) ? "(없음)" : m.nickname;
        detailInfo.text = $"수신 {m.date} {m.time}    발신 {m.number}    닉네임 {nick}";
        detailText.text = m.text;
    }

    float ColWidth(int c)
    {
        if (ColW[c] > 0) return ColW[c];
        float rest = contentW;
        foreach (var w in ColW) rest -= w;
        return rest;
    }

    // 칸보다 긴 글자는 뒤를 잘라 … 로 줄인다
    static string Fit(Text t, string s, float width)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var gen = t.cachedTextGeneratorForLayout;
        var settings = t.GetGenerationSettings(Vector2.zero);
        if (gen.GetPreferredWidth(s, settings) / t.pixelsPerUnit <= width) return s;
        for (int n = s.Length - 1; n > 0; n--)
        {
            string cut = s.Substring(0, n) + "…";
            if (gen.GetPreferredWidth(cut, settings) / t.pixelsPerUnit <= width) return cut;
        }
        return "…";
    }

    void ScrollBy(float rows)
    {
        float total = listContent.rect.height - ((RectTransform)scroll.viewport).rect.height;
        if (total <= 0) return;
        scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + rows * ROWH / total);
    }

    // 상태 표시줄 오른쪽 칸에 잠깐 안내 문구
    void Notice(string message)
    {
        if (noticeRoutine != null) StopCoroutine(noticeRoutine);
        noticeRoutine = StartCoroutine(NoticeRoutine(message));
    }

    IEnumerator NoticeRoutine(string message)
    {
        statusServer.text = message;
        yield return new WaitForSecondsRealtime(2.5f);
        statusServer.text = $"서버: {content.server} 연결됨";
    }

    // ------------------------------------------------------------ UI 만들기

    void Build()
    {
        font = GameFonts.Korean;
        gradient = MakeGradientSprite(Navy, new Color32(166, 202, 240, 255));
        circle = MakeCircleSprite(64, 0f);
        rounded = MakeRoundedSprite(64, 20);
        EnsureEventSystem();

        var cgo = new GameObject("PCCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.GetComponent<Canvas>();
        canvasRect = (RectTransform)cgo.transform;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 510;
        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        var dim = Stretch("Dim", cgo.transform);
        dimImg = dim.gameObject.AddComponent<Image>();
        dimImg.color = new Color(0, 0, 0, 0.6f);
        Btn(dimImg, Close);

        // 모니터
        pcRoot = NewRect("Monitor", cgo.transform);
        pcRoot.anchorMin = pcRoot.anchorMax = new Vector2(0.5f, 0.5f);
        pcRoot.pivot = new Vector2(0.5f, 0.5f);
        pcRoot.sizeDelta = new Vector2(MW, MH);
        pcRoot.anchoredPosition = HomePos;
        var bezel = pcRoot.gameObject.AddComponent<Image>();
        bezel.color = new Color32(30, 30, 33, 255);
        pcGroup = pcRoot.gameObject.AddComponent<CanvasGroup>();
        Img(pcRoot, "Power", MW - 40, MH - 20, 8, 8, circle, new Color32(90, 200, 90, 255));

        var screen = Img(pcRoot, "Desktop", SXo, SYo, SW, SH, null, new Color32(58, 110, 165, 255));
        BuildWindow(screen.transform);
        BuildDesktopApps(screen.transform);
        BuildBroadcastWindow(screen.transform);
        BuildUsbWindow(screen.transform);
        BuildTaskbar(screen.transform);
    }

    void BuildWindow(Transform screen)
    {
        var win = Bevel(screen, "Window", 4, 4, WW, WH, false, Face).transform;
        messageWindow = win.gameObject;

        // 제목 막대
        Img(win, "TitleBar", 3, 3, WW - 6, 38, gradient, Color.white);
        Txt(win, "문자관리시스템 v2.3 - [#7700 비오는밤의라디오]", 14, 3, 1100, 38, T_TITLE, Color.white, TextAnchor.MiddleLeft, true);
        string[] caps = { "_", "□", "X" };
        for (int k = 0; k < 3; k++)
            ClassicButton(win, caps[k], WW - 104 + k * 32, 8, 28, 26, ExitDesktopApp, 16, true);

        // 메뉴 (눌러도 아무 일 없음)
        string[] menus = { "파일(F)", "편집(E)", "보기(V)", "도구(T)", "도움말(H)" };
        for (int k = 0; k < menus.Length; k++)
            Txt(win, menus[k], 14 + k * 104, 46, 100, 32, T_UI, Ink, TextAnchor.MiddleLeft, false);
        Img(win, "MenuLine1", 3, 80, WW - 6, 1, null, Shadow);
        Img(win, "MenuLine2", 3, 81, WW - 6, 1, null, Light);

        // 도구 막대
        float ty = 90;
        ClassicButton(win, "새로고침", 10, ty, 112, 48, () => { searchField.text = ""; ShowToday(); Notice("새로고침 완료"); });
        ClassicButton(win, "삭제", 130, ty, 112, 48, () => Notice("읽기 전용 계정입니다 (삭제 권한 없음)"));
        ClassicButton(win, "보관", 250, ty, 112, 48, () => Notice("읽기 전용 계정입니다 (보관 권한 없음)"));
        Txt(win, "날짜", 390, ty, 60, 48, T_UI, Ink, TextAnchor.MiddleLeft, false);
        var dateBox = Bevel(win, "DateBox", 446, ty + 4, 136, 40, true, Color.white);
        dateScopeText = Txt(dateBox.transform, "", 0, 0, 136, 40, T_UI, Ink, TextAnchor.MiddleCenter, false);
        ClassicButton(win, "모든 날짜", 588, ty, 116, 48, () =>
        {
            allDates = true;
            DoSearch();
        });
        ClassicButton(win, "오늘만", 710, ty, 92, 48, ShowToday);
        Txt(win, "검색", 822, ty, 60, 48, T_UI, Ink, TextAnchor.MiddleLeft, false);
        float fw = WW - 120 - 878;
        var field = Bevel(win, "SearchField", 878, ty + 4, fw, 40, true, Color.white);
        field.raycastTarget = true;
        var input = Txt(field.transform, "", 10, 0, fw - 20, 40, T_UI, Ink, TextAnchor.MiddleLeft, false);
        input.horizontalOverflow = HorizontalWrapMode.Overflow;
        input.supportRichText = false;
        var placeholder = Txt(field.transform, "닉네임 · 번호 · 내용", 10, 0, fw - 20, 40, T_UI, Shadow, TextAnchor.MiddleLeft, false);
        searchField = field.gameObject.AddComponent<InputField>();
        searchField.textComponent = input;
        searchField.placeholder = placeholder;
        searchField.lineType = InputField.LineType.SingleLine;
        searchField.onEndEdit.AddListener(_ => DoSearch());
        ClassicButton(win, "찾기", WW - 110, ty, 98, 48, DoSearch);

        // 목록
        float ly = 150, lw = WW - 16, lh = HEADH + ROWH * VISIBLE + 6;
        var list = Bevel(win, "List", 8, ly, lw, lh, true, Color.white).transform;
        contentW = lw - 4 - SB;
        float x = 2;
        for (int c = 0; c < ColName.Length; c++)
        {
            float w = ColWidth(c);
            var head = Bevel(list, "Head", x, 2, w, HEADH - 2, false, Face);
            Txt(head.transform, ColName[c], 10, 0, w - 12, HEADH - 2, T_UI, Ink, TextAnchor.MiddleLeft, false);
            x += w;
        }
        var viewport = NewRect("Viewport", list);
        Place(viewport, 2, HEADH, contentW, ROWH * VISIBLE + 4);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0);
        listContent = NewRect("Rows", viewport);
        listContent.anchorMin = new Vector2(0, 1); listContent.anchorMax = new Vector2(1, 1);
        listContent.pivot = new Vector2(0.5f, 1); listContent.anchoredPosition = Vector2.zero;
        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport; scroll.content = listContent;
        scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        // 전체 기간의 오래된 문자로 바로 이동할 수 있는 스크롤바
        var track = Bevel(list, "ScrollTrack", lw - SB - 2, 30, SB, lh - 60, true, Face);
        track.raycastTarget = true;
        var slidingArea = Stretch("SlidingArea", track.transform);
        slidingArea.offsetMin = new Vector2(2, 0);
        slidingArea.offsetMax = new Vector2(-2, 0);
        var handle = Img(slidingArea, "Handle", 0, 0, SB - 4, 24, null, Shadow);
        handle.rectTransform.offsetMin = Vector2.zero;
        handle.rectTransform.offsetMax = Vector2.zero;
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handle.rectTransform;
        scrollbar.targetGraphic = handle;
        scroll.verticalScrollbar = scrollbar;
        ClassicButton(list, "▲", lw - SB - 2, 2, SB, 28, () => ScrollBy(3), 12);
        ClassicButton(list, "▼", lw - SB - 2, lh - 30, SB, 28, () => ScrollBy(-3), 12);

        // 선택한 문자
        float gy = ly + lh + 10;
        Txt(win, "[선택한 문자]", 8, gy, 400, 30, T_UI, Ink, TextAnchor.MiddleLeft, true);
        var detail = Bevel(win, "Detail", 8, gy + 32, lw, 118, true, Color.white).transform;
        detailInfo = Txt(detail, "", 14, 8, lw - 28, 36, T_UI, new Color32(60, 60, 60, 255), TextAnchor.MiddleLeft, false);
        detailText = Txt(detail, "", 14, 48, lw - 28, 66, T_BODY + 2, Ink, TextAnchor.UpperLeft, false);

        // 상태 표시줄
        float sy = WH - 38;
        statusTotal = StatusPanel(win, 4, sy, 186);
        StatusPanel(win, 194, sy, 266).text = "시각 표시: 분 단위";
        statusServer = StatusPanel(win, 464, sy, WW - 4 - 464 - 4);
    }

    Text StatusPanel(Transform win, float x, float y, float w)
    {
        var p = Bevel(win, "Status", x, y, w, 32, true, Face);
        return Txt(p.transform, "", 10, 0, w - 16, 32, T_UI - 2, Ink, TextAnchor.MiddleLeft, false);
    }

    void BuildTaskbar(Transform screen)
    {
        float ty = SH - 44;
        var bar = Bevel(screen, "Taskbar", 0, ty, SW, 44, false, Face).transform;
        taskbarExit = ClassicButton(bar, "바탕 화면", 4, 5, 140, 34, ExitDesktopApp, T_UI, true);
        var app = Bevel(bar, "App", 154, 5, 310, 34, true, Face);
        taskbarApp = Txt(app.transform, "", 12, 0, 290, 34, T_UI - 2, Ink, TextAnchor.MiddleLeft, false);
        var clock = Bevel(bar, "Clock", SW - 100, 5, 96, 34, true, Face);
        clockText = Txt(clock.transform, "", 0, 0, 96, 34, T_UI - 2, Ink, TextAnchor.MiddleCenter, false);
        BuildUsbTaskbar(bar);
    }

    void ShowDesktopApp(GameObject app)
    {
        taskbarExit.text = messagesOnly ? "닫기" : "바탕 화면";
        desktopApps.SetActive(app == null);
        messageWindow.SetActive(app == messageWindow);
        broadcastWindow.SetActive(app == broadcastWindow);
        taskbarApp.text = app == null ? "공용 데스크탑"
            : app == messageWindow ? "문자관리시스템 v2.3" : "방송 송출 기록";
        if (app == messageWindow && !messageWindowInitialized)
        {
            searchField.text = "";
            ShowToday();
            messageWindowInitialized = true;
        }
    }

    void ExitDesktopApp()
    {
        if (messagesOnly) Close();
        else ShowDesktopApp(null);
    }

    void BuildDesktopApps(Transform screen)
    {
        var apps = Stretch("DesktopApps", screen);
        desktopApps = apps.gameObject;
        Txt(apps, "공용 데스크탑", 64, 58, 800, 72, 42, Light, TextAnchor.MiddleLeft, true);
        ClassicButton(apps, "문자 관리 시스템", 64, 174, 340, 108, () =>
        {
            ShowDesktopApp(messageWindow);
            DetectiveNotebook.RecordRadioNote("shared-messages");
        }, 30, true);
        ClassicButton(apps, "방송 녹음 기록", 432, 174, 340, 108, () =>
        {
            ShowDesktopApp(broadcastWindow);
            DetectiveNotebook.RecordRadioNote("shared-broadcast");
            if (broadcastSeconds != null)
            {
                broadcastTimeline.SetValueWithoutNotify(broadcastTimeline.minValue);
                ShowBroadcastTime((int)broadcastTimeline.minValue);
            }
        }, 30, true);
    }

    void BuildBroadcastWindow(Transform screen)
    {
        var panelColor = new Color32(21, 28, 37, 255);
        var muted = new Color32(176, 192, 210, 255);
        var panel = Img(screen, "BroadcastWindow", 32, 28, SW - 64, 890, rounded, panelColor).transform;
        broadcastWindow = panel.gameObject;
        Txt(panel, "방송 송출 기록 관리 시스템", 38, 24, 1150, 62, 38, Light, TextAnchor.MiddleLeft, true);
        ClassicButton(panel, "닫기", 1320, 30, 130, 48, () => ShowDesktopApp(null));
        Img(panel, "Divider", 38, 105, 1418, 2, null, new Color32(57, 73, 90, 255));

        broadcastLog = BroadcastLog.Load();
        if (broadcastLog?.entries == null || broadcastLog.entries.Length == 0)
        {
            Txt(panel, "방송 기록을 불러올 수 없습니다.", 38, 140, 1418, 60, 28, muted, TextAnchor.MiddleLeft, false);
            return;
        }

        var entries = broadcastLog.entries;
        var seconds = new int[entries.Length];
        for (int i = 0; i < entries.Length; i++)
            seconds[i] = (int)System.TimeSpan.ParseExact(entries[i].time, @"hh\:mm\:ss", System.Globalization.CultureInfo.InvariantCulture).TotalSeconds;
        int start = seconds[0] / 60 * 60;
        int end = seconds[seconds.Length - 1];
        broadcastSeconds = seconds;
        Txt(panel, broadcastLog.fileName, 38, 126, 1418, 48, 28, muted, TextAnchor.MiddleLeft, false);
        Txt(panel, $"전체 기록 {entries.Length}건 · {FormatBroadcastTime(end - start)}", 38, 175, 1418, 48, 28, Light, TextAnchor.MiddleLeft, false);
        broadcastTime = Txt(panel, "", 38, 234, 1418, 70, 50, Light, TextAnchor.MiddleLeft, true);

        var track = Img(panel, "Timeline", 38, 324, 1418, 46, rounded, new Color32(41, 52, 67, 255), true);
        var handleArea = Stretch("HandleArea", track.transform);
        handleArea.offsetMin = new Vector2(23, 0);
        handleArea.offsetMax = new Vector2(-23, 0);
        var handle = Img(handleArea, "Handle", 0, 2, 42, 42, circle, Light, true);
        handle.rectTransform.pivot = new Vector2(0.5f, 1f);
        handle.rectTransform.anchoredPosition = new Vector2(0, -2);
        broadcastTimeline = track.gameObject.AddComponent<Slider>();
        broadcastTimeline.targetGraphic = handle;
        broadcastTimeline.handleRect = handle.rectTransform;
        broadcastTimeline.wholeNumbers = true;
        broadcastTimeline.minValue = start;
        broadcastTimeline.maxValue = end;
        broadcastTimeline.onValueChanged.AddListener(value => ShowBroadcastTime((int)value));
        Txt(panel, FormatBroadcastTime(start), 38, 380, 400, 44, 25, muted, TextAnchor.MiddleLeft, false);
        Txt(panel, FormatBroadcastTime(end), 1056, 380, 400, 44, 25, muted, TextAnchor.MiddleRight, false);

        var card = Img(panel, "Transcript", 38, 440, 1418, 314, rounded, new Color32(12, 17, 24, 255)).transform;
        broadcastEntry = Txt(card, "", 28, 25, 1362, 264, 32, Light, TextAnchor.UpperLeft, false);
        broadcastEntry.supportRichText = false;
        ClassicButton(panel, "이전 기록", 38, 784, 190, 64, () => StepBroadcast(-1), 27);
        ClassicButton(panel, "다음 기록", 244, 784, 190, 64, () => StepBroadcast(1), 27);

        int closingIndex = System.Array.FindIndex(entries, entry => entry.time == "21:14:50" && entry.type == "DJ");
        if (closingIndex >= 0)
        {
            closingPreview = panel.gameObject.AddComponent<AudioSource>();
            closingPreview.playOnAwake = false;
            closingPreview.clip = Resources.Load<AudioClip>("20261124_ClosingRecording");
            var play = ClassicButton(panel, "방송 녹음본 재생", 482, 784, 300, 64, () =>
            {
                broadcastTimeline.value = seconds[closingIndex];
                closingPreview.Play();
            }, 27);
            play.GetComponentInParent<Button>().interactable = closingPreview.clip != null;
            ClassicButton(panel, "정지", 798, 784, 112, 64, () => closingPreview.Stop(), 27);
        }
        ShowBroadcastTime(start);
    }

    static string FormatBroadcastTime(int seconds) => System.TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss");

    void ShowBroadcastTime(int seconds)
    {
        broadcastIndex = System.Array.BinarySearch(broadcastSeconds, seconds);
        if (broadcastIndex < 0) broadcastIndex = ~broadcastIndex - 1;
        broadcastTime.text = FormatBroadcastTime(seconds);
        if (broadcastIndex < 0)
        {
            broadcastEntry.text = "방송 시작 대기 중";
            return;
        }

        var entry = broadcastLog.entries[broadcastIndex];
        broadcastEntry.text = $"{entry.time}  ·  {entry.type}\n\n{entry.text}";
    }

    void StepBroadcast(int direction)
    {
        int index = Mathf.Clamp(broadcastIndex + direction, 0, broadcastSeconds.Length - 1);
        broadcastTimeline.value = broadcastSeconds[index];
    }

    // ------------------------------------------------------------ 도우미

    // 클래식 윈도우의 볼록/오목한 상자
    Image Bevel(Transform parent, string name, float x, float y, float w, float h, bool sunken, Color fill)
    {
        var img = Img(parent, name, x, y, w, h, null, fill);
        Color tl = sunken ? Shadow : Light, br = sunken ? Light : DkShadow;
        Img(img.transform, "EdgeT", 0, 0, w, 2, null, tl);
        Img(img.transform, "EdgeL", 0, 0, 2, h, null, tl);
        Img(img.transform, "EdgeB", 0, h - 2, w, 2, null, br);
        Img(img.transform, "EdgeR", w - 2, 0, 2, h, null, br);
        return img;
    }

    Text ClassicButton(Transform parent, string label, float x, float y, float w, float h, UnityAction action, int size = T_UI, bool bold = false)
    {
        var b = Bevel(parent, "Button", x, y, w, h, false, Face);
        var text = Txt(b.transform, label, 0, 0, w, h, size, Ink, TextAnchor.MiddleCenter, bold);
        Btn(b, action);
        return text;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static RectTransform Stretch(string name, Transform parent)
    {
        var rt = NewRect(name, parent);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    // 부모의 왼쪽 위를 (0,0) 으로 하는 픽셀 좌표로 배치
    static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    Image Img(Transform parent, string name, float x, float y, float w, float h, Sprite sprite, Color color, bool raycast = false)
    {
        var rt = NewRect(name, parent);
        Place(rt, x, y, w, h);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = raycast;
        if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
        return img;
    }

    Text Txt(Transform parent, string text, float x, float y, float w, float h, int size, Color color, TextAnchor anchor, bool bold)
    {
        var rt = NewRect("Text", parent);
        Place(rt, x, y, w, h);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        t.color = color;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static void Btn(Graphic target, UnityAction action)
    {
        target.raycastTarget = true;
        var b = target.gameObject.AddComponent<Button>();
        b.targetGraphic = target;
        b.onClick.AddListener(PCClickTarget.PlayClickSound);
        b.onClick.AddListener(action);
    }

    static Sprite MakeGradientSprite(Color a, Color b)
    {
        var tex = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int x = 0; x < 256; x++) tex.SetPixel(x, 0, Color.Lerp(a, b, x / 255f));
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 256, 1), new Vector2(0.5f, 0.5f));
    }

    // thickness 0 이면 꽉 찬 원, 아니면 가운데가 뚫린 고리
    static Sprite MakeCircleSprite(int size, float thickness)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float r = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d + 0.5f);
                if (thickness > 0) a *= Mathf.Clamp01(d - (r - thickness) + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    static Sprite MakeRoundedSprite(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(radius - dist + 0.5f) * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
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
