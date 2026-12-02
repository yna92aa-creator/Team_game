using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 노트북 화면에 뜨는 "메일관리시스템 v1.4".
/// 화면(UI)은 실행할 때 코드로 만들어지며, 모든 요소가 고정된 좌표에 놓여 있어
/// 메일함/메일을 바꿔도 레이아웃이 절대 흔들리지 않습니다.
/// 메일 내용은 MailDatabase 에셋에서 수정하세요.
/// </summary>
public partial class MailApp : MonoBehaviour
{
    public static MailApp Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.root != null && Instance.root.activeSelf;

    [SerializeField] MailDatabase database;
    [Tooltip("비워 두면 기기에 깔린 한글 폰트를 사용 (윈도우: 맑은 고딕, 안드로이드: Noto Sans CJK)")]
    [SerializeField] Font font;
    [Tooltip("화면이 켜지고 꺼지는 시간(초)")]
    [SerializeField] float fadeTime = 0.15f;

    [Header("노트북 화면에 띄우기")]
    [Tooltip("노트북 화면 가운데에 놓인 기준점. 파란 화살표(Z)가 화면 안쪽, 초록(Y)이 화면 위쪽을 향해야 합니다.\n비워 두면 화면 전체 창으로 뜹니다.")]
    [SerializeField] Transform screenAnchor;
    [Tooltip("노트북 화면의 실제 크기 (가로, 세로 m)")]
    [SerializeField] Vector2 screenSize = new Vector2(0.30f, 0.1846f);
    [Tooltip("카메라가 화면을 얼마나 꽉 채울지 (1 = 딱 맞게, 클수록 테두리가 더 보임)")]
    [SerializeField, Range(1f, 2f)] float zoomMargin = 1.05f;
    [Tooltip("카메라가 노트북으로 다가가는 시간(초)")]
    [SerializeField] float zoomTime = 0.6f;

    [Header("인터넷 연결")]
    [Tooltip("게임 시작 시 인터넷이 연결된 상태인지. 꺼 두면 '인터넷에 연결할 수 없습니다' 화면부터 보입니다.")]
    [SerializeField] bool startOnline = false;
    [Tooltip("'다시 연결' 버튼을 누르면 바로 연결되게 할지 (테스트용). 보통은 끄고, 와이파이 조건을 만족하면 MailApp.SetOnline(true) 를 호출하세요.")]
    [SerializeField] bool reconnectButtonConnects = false;

    [Header("와이파이")]
    [Tooltip("와이파이 목록 (위에서부터 표시)")]
    [SerializeField] string[] wifiNames = { "303", "302", "301", "3FWF" };
    [Tooltip("연결할 수 있는 와이파이 이름")]
    [SerializeField] string correctWifi = "3FWF";
    [Tooltip("그 와이파이의 비밀번호")]
    [SerializeField] string correctPassword = "0098763FWF";
    [Tooltip("노트북 화면 바깥 몇 칸까지를 '노트북'으로 볼지 (그 바깥을 누르면 원래 시점으로)")]
    [SerializeField] float laptopBezel = 90f;

    /// <summary>메일 서버 연결 상태. 와이파이 연결 후 '다시 연결'을 누르면 true.</summary>
    public static bool Online { get; private set; }
    static bool onlineInitialized;

    /// <summary>연결된 와이파이 이름 (없으면 null)</summary>
    public static string ConnectedWifi { get; private set; }
    public static bool WifiConnected => !string.IsNullOrEmpty(ConnectedWifi);

    // 플레이를 새로 시작할 때마다 연결 상태 초기화 (에디터에서 이전 플레이 상태가 남지 않게)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Online = false; onlineInitialized = false; ConnectedWifi = null; Instance = null; }

    /// <summary>와이파이 연결 조건을 만족했을 때 호출 → 메일함 화면이 보이게 됨</summary>
    public static void SetOnline(bool online)
    {
        Online = online;
        onlineInitialized = true;
        if (Instance != null && IsOpen) Instance.ShowView(Instance.view);
    }

    // ── 디자인 기준 크기 (참고 이미지 v1.4, 1127×728 → 1560×960) ──
    const float W = 1560f, H = 960f;
    const float TitleH = 46f;
    const float SideX = 11f, SideY = 162f, SideW = 288f;
    const float ListX = 313f, ListY = 166f, ListW = 1229f, HeaderH = 48f, RowH = 45f, ListRows = 5f;
    const float ContentY = 452f;
    const float StatusY = 912f, StatusH = 36f;
    // 목록 열 경계 (목록 영역 안쪽 x)
    const float ColStar = 66f, ColName = 125f, ColSubject = 368f, ColDate = 974f, ColEnd = 1229f;

    // ── 색 ──
    static readonly Color WindowBg = new Color32(212, 208, 200, 255);
    static readonly Color FaceBg = new Color32(228, 225, 218, 255);
    static readonly Color HeaderBg = new Color32(232, 230, 224, 255);
    static readonly Color SideBg = new Color32(238, 236, 231, 255);
    static readonly Color Navy = new Color32(10, 36, 106, 255);
    static readonly Color TitleLeft = new Color32(10, 36, 106, 255);
    static readonly Color TitleRight = new Color32(120, 160, 220, 255);
    static readonly Color Border = new Color32(128, 128, 128, 255);
    static readonly Color LineGray = new Color32(215, 215, 215, 255);
    static readonly Color TextDark = new Color32(0, 0, 0, 255);
    static readonly Color TextGray = new Color32(95, 95, 95, 255);
    static readonly Color Gold = new Color32(246, 186, 20, 255);

    enum View { Inbox, Sent, Important, Spam }
    class RuntimeMail { public MailItem data; public bool unread; public bool important; }

    GameObject root;
    CanvasGroup group;
    RectTransform window;
    Canvas canvas;
    CanvasScaler scaler;
    readonly List<RuntimeMail> mails = new List<RuntimeMail>();
    readonly List<RuntimeMail> visible = new List<RuntimeMail>();
    View view = View.Inbox;
    RuntimeMail selected;
    string searchText = "";

    readonly Dictionary<View, (Image bg, Text label, Image icon)> folderButtons = new Dictionary<View, (Image, Text, Image)>();
    Text headerName, headerDate;
    RectTransform listContent;
    ScrollRect listScroll, bodyScroll;
    RectTransform bodyContent, bodyRect;
    RectTransform attachmentRow;
    Text attachmentLabel;
    RectTransform attachmentOverlay;
    RawImage attachmentImage;
    AspectRatioFitter attachmentFit;
    const float AttachmentRowHeight = 54f;
    Text fieldLabel1, fieldLabel2, fieldValue1, fieldValue2, fieldValue3, bodyText, emptyText;
    GameObject fieldsBlock;
    GameObject listArea, contentArea, offlinePanel;
    UnityEngine.UI.Button reconnectButton;
    Image netIcon;
    bool reconnecting;

    // 와이파이 창 / 비밀번호 창
    class WifiRow { public string name; public Image bg; public GameObject connectBtn; }
    GameObject wifiPopup;
    RectTransform wifiList;
    readonly List<WifiRow> wifiRows = new List<WifiRow>();
    string hoverWifi;
    InputField pwField;
    static readonly Color WifiBg = new Color32(43, 43, 46, 255);
    static readonly Color WifiHeader = new Color32(32, 58, 110, 255);
    static readonly Color WifiHover = new Color32(42, 78, 140, 255);
    Text statusTotal, statusMiddle;
    InputField searchField;
    Coroutine statusRoutine, fadeRoutine;

    // 카메라 확대
    bool WorldMode => screenAnchor != null;
    Camera zoomCam;
    Transform camParent;
    Vector3 camLocalPos;
    Quaternion camLocalRot;
    bool busy;
    Vector2Int alignedScreen;

    // 플레이어 잠금
    Behaviour lockedWalker;
    Canvas lockedControls;

    // 메일을 보는 동안 카메라 후처리(톤매핑·블룸)를 꺼서 흰색이 회색으로 바래지 않게
    Component mutedCameraData;
    bool mutedCameraPost;

    void Awake()
    {
        Instance = this;
        if (!onlineInitialized) { Online = startOnline; onlineInitialized = true; }
        if (font == null)
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR", "NanumGothic",
                                                           "Segoe UI Symbol", "Noto Sans Symbols", "Noto Sans Symbols2", "Roboto" }, 24);
        if (database != null)
            foreach (var m in database.mails)
                mails.Add(new RuntimeMail { data = m, unread = m.unread, important = m.important });
        Build();
        root.SetActive(false);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    // ───────────────────────── 열기 / 닫기 ─────────────────────────

    public void Open()
    {
        if (IsOpen || busy) return;
        PlayClickSound();
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(OpenRoutine());
    }

    void PlayClickSound()
    {
        if (gameObject.scene.path == OpeningSequence.TeamGameScenePath)
            PCClickTarget.PlayClickSound();
    }

    public void Close()
    {
        if (!IsOpen || busy) return;
        if (attachmentOverlay != null) attachmentOverlay.gameObject.SetActive(false);
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(CloseRoutine());
    }

    IEnumerator OpenRoutine()
    {
        busy = true;
        SetMessengerOpen(false);
        LockPlayer(true);
        searchText = ""; if (searchField) searchField.text = "";

        if (WorldMode)
        {
            // 1) 카메라가 노트북 화면 앞으로 다가감
            zoomCam = Camera.main;
            if (zoomCam != null)
            {
                camParent = zoomCam.transform.parent;
                camLocalPos = zoomCam.transform.localPosition;
                camLocalRot = zoomCam.transform.localRotation;
                zoomCam.transform.SetParent(null, true);
                GetZoomPose(zoomCam, out var pos, out var rot);
                yield return MoveCamera(zoomCam.transform.position, zoomCam.transform.rotation, pos, rot);
            }
            MutePostProcessing(true);
        }

        // 2) 화면이 켜짐 (노트북 화면 위치에 정확히 맞춰서)
        SetWifiPopup(false);
        root.SetActive(true);
        AlignToLaptopScreen();
        ShowView(View.Inbox);
        yield return Fade(true);
        if (gameObject.scene.path == OpeningSequence.TeamGameScenePath && !DetectiveNotebook.HasDeviceRecord("device:laptop"))
            DetectiveNotebook.Record("device:laptop", "노트북",
                images: new Texture[] { Resources.Load<Texture2D>("OpeningCaseImages/NotebookLaptop") });
        busy = false;
        fadeRoutine = null;
    }

    IEnumerator CloseRoutine()
    {
        busy = true;
        yield return Fade(false);
        root.SetActive(false);
        MutePostProcessing(false);

        if (WorldMode && zoomCam != null)
        {
            Vector3 backPos = camParent != null ? camParent.TransformPoint(camLocalPos) : camLocalPos;
            Quaternion backRot = camParent != null ? camParent.rotation * camLocalRot : camLocalRot;
            yield return MoveCamera(zoomCam.transform.position, zoomCam.transform.rotation, backPos, backRot);
            zoomCam.transform.SetParent(camParent, false);
            zoomCam.transform.localPosition = camLocalPos;
            zoomCam.transform.localRotation = camLocalRot;
        }

        LockPlayer(false);
        busy = false;
        fadeRoutine = null;
    }

    IEnumerator Fade(bool show)
    {
        float from = show ? 0f : 1f, to = show ? 1f : 0f;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime))
        {
            float a = Mathf.Lerp(from, to, t);
            group.alpha = a;
            if (!WorldMode) window.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, a);
            yield return null;
        }
        group.alpha = to;
        window.localScale = Vector3.one;
    }

    IEnumerator MoveCamera(Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot)
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, zoomTime))
        {
            float e = t * t * (3f - 2f * t);
            zoomCam.transform.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, e), Quaternion.Slerp(fromRot, toRot, e));
            yield return null;
        }
        zoomCam.transform.SetPositionAndRotation(toPos, toRot);
    }

    /// <summary>노트북 화면이 카메라 시야에 꽉 차도록 (테두리 조금 보이게) 거리 계산</summary>
    void GetZoomPose(Camera cam, out Vector3 pos, out Quaternion rot)
    {
        float halfV = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float halfH = Mathf.Atan(Mathf.Tan(halfV) * cam.aspect);
        float distV = screenSize.y * 0.5f * zoomMargin / Mathf.Tan(halfV);
        float distH = screenSize.x * 0.5f * zoomMargin / Mathf.Tan(halfH);
        float dist = Mathf.Max(distV, distH, cam.nearClipPlane + 0.05f);
        pos = screenAnchor.position - screenAnchor.forward * dist;
        rot = Quaternion.LookRotation(screenAnchor.forward, screenAnchor.up);
    }

    /// <summary>
    /// 메일 화면(일반 화면 UI)을 카메라에 비친 노트북 화면 위치·크기에 딱 맞게 올림.
    /// 메일을 보는 동안 카메라가 움직이지 않으므로 노트북 화면 안에 켜진 것처럼 보입니다.
    /// </summary>
    void AlignToLaptopScreen()
    {
        if (!WorldMode || zoomCam == null) return;
        Vector3 c = screenAnchor.position;
        Vector3 halfR = screenAnchor.right * (screenSize.x * 0.5f);
        Vector3 halfU = screenAnchor.up * (screenSize.y * 0.5f);
        Vector2 left = zoomCam.WorldToScreenPoint(c - halfR), right = zoomCam.WorldToScreenPoint(c + halfR);
        Vector2 bottom = zoomCam.WorldToScreenPoint(c - halfU), top = zoomCam.WorldToScreenPoint(c + halfU);
        Vector2 center = zoomCam.WorldToScreenPoint(c);
        float scale = Mathf.Min(Vector2.Distance(left, right) / W, Vector2.Distance(bottom, top) / H);
        scaler.scaleFactor = Mathf.Max(0.05f, scale);
        // 창 왼쪽 위 모서리가 화면 픽셀에 딱 맞도록 정렬 (픽셀 사이에 걸치면 글자가 번져 보임)
        Vector2 screenHalf = new Vector2(Screen.width, Screen.height) * 0.5f;
        Vector2 topLeft = center - screenHalf + new Vector2(-W, H) * 0.5f * scaler.scaleFactor;
        topLeft = new Vector2(Mathf.Round(topLeft.x), Mathf.Round(topLeft.y));
        window.anchoredPosition = topLeft / scaler.scaleFactor + new Vector2(W, -H) * 0.5f;
        alignedScreen = new Vector2Int(Screen.width, Screen.height);
        UpdateNetIcon();   // 화면 배율이 정해졌으니 아이콘도 그 크기에 맞춰 다시 그림
        FitAllChecks();    // 체크박스도 화면 픽셀에 맞춰 다시 그림
    }

    void MutePostProcessing(bool mute)
    {
        if (mute)
        {
            mutedCameraData = zoomCam != null ? zoomCam.GetComponent("UniversalAdditionalCameraData") : null;
            var prop = mutedCameraData != null ? mutedCameraData.GetType().GetProperty("renderPostProcessing") : null;
            if (prop != null) { mutedCameraPost = (bool)prop.GetValue(mutedCameraData); prop.SetValue(mutedCameraData, false); }
        }
        else if (mutedCameraData != null)
        {
            mutedCameraData.GetType().GetProperty("renderPostProcessing")?.SetValue(mutedCameraData, mutedCameraPost);
            mutedCameraData = null;
        }
    }

    void LockPlayer(bool locked)
    {
        if (locked)
        {
            lockedWalker = FindFirstObjectByType<FirstPersonWalker>();
            if (lockedWalker != null) lockedWalker.enabled = false;
            var joy = FindFirstObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
            lockedControls = joy != null ? joy.GetComponentInParent<Canvas>(true)?.rootCanvas : null;
            if (lockedControls != null) lockedControls.enabled = false;
        }
        else
        {
            var look = FindFirstObjectByType<TouchLookArea>();
            if (look != null) look.ConsumeDelta();
            if (lockedControls != null) lockedControls.enabled = true;
            if (lockedWalker != null) lockedWalker.enabled = true;
        }
    }

    void Update()
    {
        if (!IsOpen || busy) return;
        if (WorldMode && (Screen.width != alignedScreen.x || Screen.height != alignedScreen.y)) AlignToLaptopScreen();
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return;
        if (attachmentOverlay != null && attachmentOverlay.gameObject.activeSelf)
        {
            if (kb.escapeKey.wasPressedThisFrame) CloseAttachment();
            return;
        }
        bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
        if (pwField != null && pwField.isFocused)
        {
            if (enter) SubmitPassword();
            else if (kb.escapeKey.wasPressedThisFrame) { formWifi = null; formWrong = false; RebuildWifiRows(); }
        }
        else if (searchField != null && searchField.isFocused)
        {
            if (enter) ApplySearch();
        }
        else if (kb.escapeKey.wasPressedThisFrame)   // ESC / 안드로이드 뒤로가기
        {
            if (wifiPopup.activeSelf) SetWifiPopup(false);
            else if (messengerWindow.gameObject.activeSelf) SetMessengerOpen(false);
            else Close();
        }
#endif
    }

    // ───────────────────────── 화면 전환 ─────────────────────────

    void ShowView(View v)
    {
        view = v;
        foreach (var kv in folderButtons)
        {
            bool on = kv.Key == v;
            kv.Value.bg.color = on ? Navy : Color.clear;
            kv.Value.label.color = on ? Color.white : TextDark;
            SyncTextShadow(kv.Value.label);
            kv.Value.icon.color = on ? Color.white : TextDark;
        }
        bool sent = v == View.Sent;
        if (sent && WifiConnected && Online && mails.Exists(m => InView(m, v) &&
            ((m.data.personName ?? "").Contains("별빛") || (m.data.subject ?? "").Contains("별빛") ||
             (m.data.body ?? "").Contains("별빛"))))
            DetectiveNotebook.DiscoverDeviceNote("laptop", 0);
        headerName.text = sent ? "받는 사람" : "보낸 사람";
        headerDate.text = sent ? "보낸 날짜 ▼" : "받은 날짜 ▼";

        // 인터넷이 안 되면 메일 목록·내용 대신 '연결할 수 없습니다' 화면
        listArea.SetActive(Online);
        contentArea.SetActive(Online);
        offlinePanel.SetActive(!Online);
        UpdateNetIcon();

        visible.Clear();
        if (Online)
            foreach (var m in mails)
                if (InView(m, v) && Matches(m)) visible.Add(m);
        // 받은 날짜 최신순 ("2026-09-28 10:24" 형식이라 문자열 비교로 정렬됨)
        visible.Sort((a, b) => string.CompareOrdinal(b.data.date, a.data.date));

        selected = visible.Count > 0 ? visible[0] : null;
        if (selected != null) selected.unread = false;
        RebuildRows();
        ShowContent();
        RefreshCounts();
        listScroll.verticalNormalizedPosition = 1f;
    }

    static bool InView(RuntimeMail m, View v) => v switch
    {
        View.Inbox => m.data.folder == MailFolder.Inbox,
        View.Sent => m.data.folder == MailFolder.Sent,
        View.Spam => m.data.folder == MailFolder.Spam,
        View.Important => m.important,
        _ => false
    };

    bool Matches(RuntimeMail m)
    {
        if (string.IsNullOrEmpty(searchText)) return true;
        string s = searchText;
        return (m.data.subject ?? "").Contains(s) || (m.data.listName ?? "").Contains(s)
            || (m.data.personName ?? "").Contains(s) || (m.data.body ?? "").Contains(s);
    }

    void Select(RuntimeMail m)
    {
        selected = m;
        m.unread = false;
        RebuildRows();
        ShowContent();
        RefreshCounts();
    }

    internal bool HasUncollectedMail(System.Predicate<string> collected) =>
        (Online || WifiConnected || reconnectButtonConnects) && mails.Exists(m => !collected(NotebookMailId(m.data)));

    static string NotebookMailId(MailItem mail) => $"mail:{mail.date}:{mail.subject}";

    void ApplySearch()
    {
        searchText = searchField != null ? searchField.text.Trim() : "";
        ShowView(view);
        if (!string.IsNullOrEmpty(searchText)) Flash(visible.Count > 0 ? $"'{searchText}' 검색 결과 {visible.Count}건" : $"'{searchText}' 검색 결과가 없습니다.");
    }

    void RefreshCounts()
    {
        int inbox = 0; foreach (var m in mails) if (InView(m, View.Inbox)) inbox++;
        folderButtons[View.Inbox].label.text = Online ? $"받은 메일함 ({inbox})" : "받은 메일함";
        folderButtons[View.Sent].label.text = "보낸 메일함";
        folderButtons[View.Important].label.text = "중요 메일함";
        folderButtons[View.Spam].label.text = "스팸 메일함";

        int unread = 0; foreach (var m in visible) if (m.unread) unread++;
        statusTotal.text = $"총 {visible.Count}건";
        if (statusRoutine == null) statusMiddle.text = $"읽지 않은 메일 : {unread}건";
    }

    void Flash(string message)
    {
        if (statusRoutine != null) StopCoroutine(statusRoutine);
        statusRoutine = StartCoroutine(FlashRoutine(message));
    }

    IEnumerator FlashRoutine(string message)
    {
        statusMiddle.text = message;
        yield return new WaitForSecondsRealtime(2f);
        statusRoutine = null;
        RefreshCounts();
    }

    // ───────────────────────── 목록 / 내용 ─────────────────────────

    void RebuildRows()
    {
        for (int i = listContent.childCount - 1; i >= 0; i--) Destroy(listContent.GetChild(i).gameObject);
        listContent.sizeDelta = new Vector2(0f, Mathf.Max(visible.Count, 1) * RowH);

        for (int i = 0; i < visible.Count; i++)
        {
            var m = visible[i];
            bool sel = m == selected;
            var row = Rect(listContent, "Row", 0f, i * RowH, ColEnd, RowH);
            row.anchorMax = new Vector2(1f, 1f); row.sizeDelta = new Vector2(0f, RowH);
            var bg = row.gameObject.AddComponent<Image>();
            bg.color = sel ? Navy : Color.white;
            var btn = row.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;
            var cb = btn.colors; cb.highlightedColor = Color.white; cb.pressedColor = new Color(0.85f, 0.88f, 0.95f); cb.selectedColor = Color.white; cb.fadeDuration = 0.05f; btn.colors = cb;
            var captured = m;
            btn.onClick.AddListener(PlayClickSound);
            btn.onClick.AddListener(() => Select(captured));

            Line(row, 0f, RowH - 1f, ColEnd, 1f, LineGray, stretchX: true);
            Checkbox(row, ColStar * 0.5f, RowH * 0.5f, sel);

            var fc = sel ? Color.white : TextDark;
            var st = m.unread ? FontStyle.Bold : FontStyle.Normal;
            Label(row, "Star", m.important ? "★" : "☆", 25, m.important ? Gold : (sel ? Color.white : TextGray), TextAnchor.MiddleCenter, FontStyle.Normal, ColStar, 0f, ColName - ColStar, RowH);
            Label(row, "Name", m.data.listName, 22, fc, TextAnchor.MiddleLeft, st, ColName + 30f, 0f, ColSubject - ColName - 36f, RowH);
            Label(row, "Subject", m.data.subject, 22, fc, TextAnchor.MiddleLeft, st, ColSubject + 24f, 0f, ColDate - ColSubject - 30f, RowH);
            Label(row, "Date", m.data.date, 22, fc, TextAnchor.MiddleCenter, st, ColDate, 0f, ColEnd - ColDate, RowH);
            foreach (var x in new[] { ColStar, ColName, ColSubject, ColDate }) Line(row, x, 0f, 1f, RowH, sel ? new Color(1, 1, 1, 0.25f) : LineGray);
        }
    }

    void ShowContent()
    {
        bool has = selected != null;
        fieldsBlock.SetActive(has);
        bodyText.gameObject.SetActive(has);
        emptyText.gameObject.SetActive(!has);
        bool attached = has && selected.data.attachmentPreview != null;
        attachmentRow.gameObject.SetActive(attached);
        if (attached) attachmentLabel.text = selected.data.attachmentName;
        if (!has) { emptyText.text = string.IsNullOrEmpty(searchText) ? "메일이 없습니다." : "검색 결과가 없습니다."; return; }

        var d = selected.data;
        bool sent = d.folder == MailFolder.Sent;
        if (IsOpen && Online)
            DetectiveNotebook.Record(NotebookMailId(d), $"메일 · {d.subject}",
                $"{(sent ? "받는 사람" : "보낸 사람")}  {d.personName}\n날짜  {d.date}\n\n{d.body}");
        string person = string.IsNullOrEmpty(d.personAddress) ? d.personName : $"{d.personName} <{d.personAddress}>";
        fieldLabel1.text = sent ? "받는 사람 :" : "보낸 사람 :";
        fieldValue1.text = person;
        fieldLabel2.text = sent ? "보낸 날짜 :" : "받은 날짜 :";
        fieldValue2.text = d.date;
        fieldValue3.text = d.subject;

        bodyText.text = d.body;
        float textH = Mathf.Ceil(TextPrefH(bodyText)) + 4f;
        SetTextRect(bodyText, new Vector2(GetTextRect(bodyText).x, textH));
        float contentHeight = textH + 30f;
        if (attached)
        {
            attachmentRow.anchoredPosition = new Vector2(20f, -contentHeight);
            contentHeight += AttachmentRowHeight + 12f;
        }
        bodyContent.sizeDelta = new Vector2(0f, contentHeight);
        bodyScroll.StopMovement();
        bodyContent.anchoredPosition = Vector2.zero;
        bodyScroll.verticalNormalizedPosition = 1f;
    }

    // ───────────────────────── 화면 만들기 ─────────────────────────

    void Build()
    {
        root = new GameObject("MailAppCanvas", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        canvas.pixelPerfect = true;   // 글자를 픽셀에 맞춰 또렷하게
        scaler = root.AddComponent<CanvasScaler>();
        if (WorldMode)
        {
            // 노트북 화면 위치에 맞춰 크기를 직접 정함 (AlignToLaptopScreen)
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 0.5f;
        }
        else
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 1000f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }
        root.AddComponent<GraphicRaycaster>();
        group = root.AddComponent<CanvasGroup>();

        // 창 뒤의 보이지 않는 판: 노트북 바깥을 누르면 원래 시점으로 (전체 창 모드에서는 어둡게)
        var backdrop = Stretch(root.transform, "Backdrop");
        backdrop.gameObject.AddComponent<Image>().color = WorldMode ? new Color(0f, 0f, 0f, 0f) : new Color(0f, 0f, 0f, 0.6f);
        var trigger = backdrop.gameObject.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        entry.callback.AddListener(e => OnBackdropClick((PointerEventData)e));
        trigger.triggers.Add(entry);

        window = new GameObject("Window", typeof(RectTransform)).GetComponent<RectTransform>();
        window.SetParent(root.transform, false);
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.sizeDelta = new Vector2(W, H);
        window.gameObject.AddComponent<Image>().color = new Color32(40, 60, 120, 255);   // 창 테두리
        var inner = Rect(window, "Inner", 3f, 3f, W - 6f, H - 6f);
        inner.gameObject.AddComponent<Image>().color = WindowBg;

        BuildTitleBar();
        BuildMenuBar();
        BuildToolbar();
        BuildSidebar();
        BuildList();
        BuildContent();
        BuildOffline();
        BuildStatusBar();
        BuildMessenger();
        BuildWifiPopup();
    }

    /// <summary>노트북(화면 + 테두리) 바깥을 누르면 메일을 닫고 원래 시점으로</summary>
    void OnBackdropClick(PointerEventData e)
    {
        if (busy) return;
        if (WorldMode && zoomCam != null)
        {
            // 누른 곳으로 카메라에서 광선을 쏴서, 실제 노트북(테두리·키보드 포함)에 맞으면 그대로 둠
            Physics.SyncTransforms();
            if (Physics.Raycast(zoomCam.ScreenPointToRay(e.position), out var hit, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<LaptopMailOpener>() != null)
                return;
        }
        Close();
    }

    void BuildTitleBar()
    {
        var bar = Rect(window, "TitleBar", 3f, 3f, W - 6f, TitleH);
        var bg = bar.gameObject.AddComponent<Image>();
        bg.sprite = MailIcons.Gradient(TitleLeft, TitleRight); bg.type = Image.Type.Simple;
        var icon = Icon(bar, MailIcons.Envelope, 28f, TitleH * 0.5f, 28f); icon.color = Color.white;
        string title = database != null && !string.IsNullOrEmpty(database.windowTitle) ? database.windowTitle : "메일관리시스템 v1.4";
        Label(bar, "Title", title, 25, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, 52f, 0f, 900f, TitleH);

        // 최소화 · 최대화 · 닫기 (윈도우 클래식 입체 버튼 + 직접 그린 아이콘)
        const float bw = 34f, bh = 30f, gap = 5f;
        float bx = W - 6f - 3f * bw - 2f * gap - 10f, by = (TitleH - bh) * 0.5f;
        var min = CaptionButton(bar, bx, by, bw, bh, () => Flash("최소화할 수 없습니다."));
        Bar(min, bw * 0.5f, bh * 0.5f + 5f, 14f, 3f, 0f);                        // ─ (아래쪽 1/3)
        var max = CaptionButton(bar, bx + bw + gap, by, bw, bh, () => Flash("이미 최대 크기입니다."));
        BoxIcon(max, bw * 0.5f, bh * 0.5f, 16f, 13f);                             // □ (윗변 두껍게)
        var close = CaptionButton(bar, bx + 2f * (bw + gap), by, bw, bh, Close);
        Bar(close, bw * 0.5f - 1f, bh * 0.5f - 1f, 23f, 3.5f, 45f);
        Bar(close, bw * 0.5f - 1f, bh * 0.5f - 1f, 23f, 3.5f, -45f);
    }

    /// <summary>
    /// 윈도우 클래식 제목줄 버튼: 밝은 회색 바탕 + 왼쪽·위 흰 하이라이트 + 오른쪽·아래 어두운 그림자.
    /// 아이콘을 붙일 Transform을 돌려줍니다.
    /// </summary>
    Transform CaptionButton(Transform parent, float x, float y, float w, float h, UnityAction onClick)
    {
        var rt = Rect(parent, "CaptionBtn", x, y, w, h);
        var face = rt.gameObject.AddComponent<Image>(); face.color = new Color32(212, 208, 200, 255);
        var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = face;
        var cb = b.colors; cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f); cb.fadeDuration = 0.05f; b.colors = cb;
        b.onClick.AddListener(PlayClickSound);
        b.onClick.AddListener(onClick);
        Color light = Color.white, dark = new Color32(64, 64, 64, 255), mid = new Color32(128, 128, 128, 255);
        Line(rt, 0f, 0f, w, 2f, light);            // 위
        Line(rt, 0f, 0f, 2f, h, light);            // 왼쪽
        Line(rt, 0f, h - 2f, w, 2f, dark);         // 아래
        Line(rt, w - 2f, 0f, 2f, h, dark);         // 오른쪽
        Line(rt, 2f, h - 3f, w - 4f, 1f, mid);     // 안쪽 그림자
        Line(rt, w - 3f, 2f, 1f, h - 4f, mid);
        return rt;
    }

    void BuildMenuBar()
    {
        (string label, float x)[] menus = { ("파일(F)", 18f), ("편집(E)", 122f), ("보기(V)", 226f), ("도구(T)", 330f), ("도움말(H)", 434f) };
        foreach (var m in menus)
            MakeButton(window, m.label, m.x, 54f, 100f, 34f, () => Flash("메뉴를 사용할 수 없습니다."), 22, flat: true, align: TextAnchor.MiddleLeft);
    }

    void BuildToolbar()
    {
        Line(window, 6f, 92f, W - 12f, 1f, Border);
        float y = 99f, h = 46f;
        (Sprite icon, string label, float x, float w, bool drop, UnityAction act)[] tools =
        {
            (MailIcons.Envelope, "새 메일", 19f, 142f, false, () => Flash("새 메일을 작성할 수 없습니다.")),
            (MailIcons.Reply, "답장", 172f, 127f, false, ReplyDenied),
            (MailIcons.LetterPaper, "전체답장", 321f, 154f, false, ReplyDenied),
            (MailIcons.Forward, "전달", 486f, 116f, false, () => Flash(selected != null ? "전달 권한이 없습니다." : "선택된 메일이 없습니다.")),
            (MailIcons.Trash, "삭제", 613f, 114f, false, () => Flash("메일을 삭제할 수 없습니다.")),
            (MailIcons.Folder, "이동", 740f, 135f, true, () => Flash("메일을 이동할 수 없습니다.")),
        };
        foreach (var t in tools) MakeToolButton(window, t.icon, t.label, t.x, y, t.w, h, t.act, 22, 26f, t.drop);

        // 검색창
        float sx = 944f, sw = 482f;
        var box = Rect(window, "Search", sx, y + 4f, sw, h - 8f);
        var boxImg = box.gameObject.AddComponent<Image>(); boxImg.color = Color.white;
        Outline(box.gameObject, Border, 1f);
        Icon(box, MailIcons.Search, 22f, (h - 8f) * 0.5f, 22f);
        var textRt = Rect(box, "Text", 42f, 0f, sw - 50f, h - 8f);
        var input = textRt.gameObject.AddComponent<Text>(); Style(input, "", 20, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal);
        input.supportRichText = false;
        var phRt = Rect(box, "Placeholder", 42f, 0f, sw - 50f, h - 8f);
        var ph = phRt.gameObject.AddComponent<Text>(); Style(ph, "메일 검색 (제목·보낸 사람·내용)", 20, TextGray, TextAnchor.MiddleLeft, FontStyle.Normal);
        PrepareInputText(input); PrepareInputText(ph);
        searchField = box.gameObject.AddComponent<InputField>();
        searchField.textComponent = input; searchField.placeholder = ph; searchField.targetGraphic = boxImg;
        searchField.lineType = InputField.LineType.SingleLine;
        MakeButton(window, "검색", 1437f, y, 102f, h, ApplySearch, 22);
        Line(window, 6f, 154f, W - 12f, 1f, Border);
    }

    void ReplyDenied() => Flash(!Online ? "인터넷에 연결되어 있지 않습니다." : selected != null ? "답장 권한이 없습니다." : "선택된 메일이 없습니다.");

    // ───────────────────────── 인터넷 연결 없음 화면 ─────────────────────────

    void BuildOffline()
    {
        float h = StatusY - 8f - ListY;
        var panel = Rect(window, "Offline", ListX, ListY, ListW, h);
        offlinePanel = panel.gameObject;
        panel.gameObject.AddComponent<Image>().color = new Color32(242, 242, 242, 255);
        Outline(panel.gameObject, Border, 1f);

        reconnectButton = BuildConnectionError(panel, ListW, () => StartCoroutine(Reconnect()));
    }

    Button BuildConnectionError(RectTransform panel, float width, UnityAction retry)
    {
        float cx = width * 0.5f;
        // 모니터 + 지구본, 오른쪽 아래에 빨간 ✕ 배지
        var monitor = Icon(panel, MailIcons.MonitorGlobe, cx, 262f, 190f);
        monitor.color = new Color32(90, 90, 90, 255);
        var badge = Icon(panel, MailIcons.FilledCircle, cx + 62f, 318f, 62f);
        badge.color = new Color32(214, 64, 64, 255);
        var badgeX = Icon(panel, MailIcons.CloseX, cx + 62f, 318f, 34f);
        badgeX.color = Color.white;

        Label(panel, "Title", "인터넷에 연결할 수 없습니다.", 33, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, 0f, 384f, width, 50f);
        Label(panel, "Desc", "네트워크 연결 상태를 확인한 후 다시 시도해 주세요.", 24, new Color32(90, 90, 90, 255), TextAnchor.MiddleCenter, FontStyle.Normal, 0f, 440f, width, 40f);
        return MakeToolButton(panel, MailIcons.Refresh, "다시 연결", cx - 117f, 506f, 234f, 58f, retry, 24, 30f, false);
    }

    IEnumerator Reconnect()
    {
        if (reconnecting) yield break;
        reconnecting = true;
        reconnectButton.interactable = false;
        if (statusRoutine != null) { StopCoroutine(statusRoutine); statusRoutine = null; }
        statusMiddle.text = "연결 중...";
        yield return new WaitForSecondsRealtime(1.2f);
        reconnectButton.interactable = true;
        reconnecting = false;

        if (Online || WifiConnected || reconnectButtonConnects)
        {
            SetOnline(true);
            Flash("서버에 연결되었습니다.");
        }
        else Flash("연결에 실패했습니다. 네트워크 상태를 확인해 주세요.");
    }

    // ───────────────────────── 와이파이 창 (윈도우 10 스타일) ─────────────────────────
    // 비밀번호는 별도 창이 아니라 목록 안에서 그 줄이 펼쳐지며 입력합니다.

    const float ClockRight = 1459f + 84f;   // 오른쪽 아래 시계 칸의 오른쪽 끝
    const float WifiW = 440f, WifiHeaderH = 64f, WifiRowH = 62f, WifiPad = 12f;
    RectTransform wifiPopupRt;
    string formWifi;          // 비밀번호 입력 중인 와이파이 (없으면 null)
    bool formWrong;           // 방금 비밀번호가 틀렸는지
    bool showPassword;        // '암호 표시' 체크
    static readonly Color WifiText2 = new Color32(200, 200, 205, 255);
    static readonly Color WifiFormBg = new Color32(56, 56, 61, 255);
    static readonly Color WifiConnectedBg = new Color32(48, 66, 104, 255);
    static readonly Color WifiBtnBg = new Color32(72, 72, 78, 255);

    GameObject wifiDismiss;

    /// <summary>와이파이 창 열기/닫기 (창 바깥 노트북 화면을 누르면 닫히도록 뒤에 투명 판도 같이)</summary>
    void SetWifiPopup(bool show)
    {
        if (wifiPopup != null) wifiPopup.SetActive(show);
        if (wifiDismiss != null) wifiDismiss.SetActive(show);
    }

    void BuildWifiPopup()
    {
        // 와이파이 창 바깥(노트북 화면)을 누르면 와이파이 창만 닫힘
        var dismiss = Rect(window, "WifiDismiss", 0f, 0f, W, H);
        wifiDismiss = dismiss.gameObject;
        var dImg = dismiss.gameObject.AddComponent<Image>(); dImg.color = new Color(0f, 0f, 0f, 0f);
        var dBtn = dismiss.gameObject.AddComponent<UnityEngine.UI.Button>(); dBtn.targetGraphic = dImg; dBtn.transition = Selectable.Transition.None;
        dBtn.onClick.AddListener(PlayClickSound);
        dBtn.onClick.AddListener(() => SetWifiPopup(false));

        wifiPopupRt = Rect(window, "WifiPopup", ClockRight - WifiW, 300f, WifiW, 300f);
        wifiPopup = wifiPopupRt.gameObject;
        wifiPopup.AddComponent<Image>().color = WifiBg;          // 뒤쪽 클릭이 새지 않게 막아 줌
        Outline(wifiPopup, Border, 1f);   // 시계 칸과 같은 테두리 두께

        // 파란 머리줄: ← Wi-Fi  ······  (켜짐 스위치)
        var head = Rect(wifiPopupRt, "Header", 0f, 0f, WifiW, WifiHeaderH);
        head.gameObject.AddComponent<Image>().color = WifiHeader;
        var back = Icon(head, MailIcons.BackArrow, 30f, WifiHeaderH * 0.5f, 28f);
        back.color = Color.white; back.raycastTarget = true;
        var backBtn = back.gameObject.AddComponent<UnityEngine.UI.Button>(); backBtn.targetGraphic = back;
        backBtn.onClick.AddListener(PlayClickSound);
        backBtn.onClick.AddListener(() => SetWifiPopup(false));   // ← 누르면 와이파이 창 닫힘
        Label(head, "Title", "Wi-Fi", 26, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal, 62f, 0f, 200f, WifiHeaderH);

        wifiList = Rect(wifiPopupRt, "List", 0f, WifiHeaderH + WifiPad, WifiW, 100f);
        RebuildWifiRows();
        SetWifiPopup(false);
    }

    /// <summary>켜짐 상태 스위치 (꽉 찬 파란 알약 + 오른쪽 흰 동그라미 안에 검은 점, 모양만)</summary>
    void BuildToggle(Transform parent, float cx, float cy)
    {
        var blue = new Color32(64, 156, 255, 255);
        const float w = 60f, h = 30f;
        var rt = Rect(parent, "Toggle", cx - w * 0.5f, cy - h * 0.5f, w, h);
        Icon(rt, MailIcons.FilledCircle, h * 0.5f, h * 0.5f, h).color = blue;
        Icon(rt, MailIcons.FilledCircle, w - h * 0.5f, h * 0.5f, h).color = blue;
        Line(rt, h * 0.5f, 0f, w - h, h, blue);
        Icon(rt, MailIcons.FilledCircle, w - h * 0.5f, h * 0.5f, h - 6f).color = Color.white;          // 오른쪽 = 켜짐
        Icon(rt, MailIcons.FilledCircle, w - h * 0.5f, h * 0.5f, h - 16f).color = new Color32(25, 25, 25, 255);
    }

    void ToggleWifiPopup()
    {
        if (busy) return;
        bool show = !wifiPopup.activeSelf;
        if (show) { formWifi = null; formWrong = false; hoverWifi = null; RebuildWifiRows(); }
        SetWifiPopup(show);
        if (show) { wifiDismiss.transform.SetAsLastSibling(); wifiPopup.transform.SetAsLastSibling(); }
    }

    /// <summary>
    /// 와이파이 줄을 새로 만듦 — 연결/입력 상태가 바뀔 때만 부릅니다.
    /// (마우스를 올렸을 때는 색만 바꿈: 줄을 다시 만들면 새 줄 위에 또 마우스가 올라가 무한 반복될 수 있음)
    /// </summary>
    void RebuildWifiRows()
    {
        for (int i = wifiList.childCount - 1; i >= 0; i--) Destroy(wifiList.GetChild(i).gameObject);
        wifiRows.Clear();
        pwField = null;

        var order = new List<string>();
        if (WifiConnected) order.Add(ConnectedWifi);                     // 연결된 와이파이가 맨 위
        foreach (var n in wifiNames) if (n != ConnectedWifi) order.Add(n);

        float y = 0f;
        foreach (var name in order)
        {
            if (name == ConnectedWifi) y += BuildConnectedRow(name, y);
            else if (name == formWifi) y += BuildFormRow(name, y);
            else y += BuildNormalRow(name, y);
        }
        wifiList.sizeDelta = new Vector2(WifiW, y);

        // 창 높이를 내용에 맞추고, 상태줄 바로 위에 붙임
        float h = WifiHeaderH + WifiPad + y + WifiPad;
        wifiPopupRt.sizeDelta = new Vector2(WifiW, h);
        wifiPopupRt.anchoredPosition = new Vector2(ClockRight - WifiW, -(StatusY - 4f - h));
        RefreshWifiHighlight();
    }

    float BuildNormalRow(string name, float y)
    {
        var row = Rect(wifiList, "Wifi_" + name, 0f, y, WifiW, WifiRowH);
        var bg = row.gameObject.AddComponent<Image>(); bg.color = new Color(0f, 0f, 0f, 0f);
        Icon(row, MailIcons.WifiLock, 34f, WifiRowH * 0.5f, 34f).color = Color.white;
        Label(row, "Name", name, 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal, 66f, 0f, 200f, WifiRowH);

        // [연결] 버튼 (마우스를 올리거나 눌렀을 때만 보임)
        var b = Rect(row, "ConnectBtn", WifiW - 132f, WifiRowH * 0.5f - 20f, 112f, 40f);
        var bImg = b.gameObject.AddComponent<Image>(); bImg.color = new Color(1f, 1f, 1f, 0.06f);
        Line(b, 0f, 0f, 112f, 2f, Color.white); Line(b, 0f, 38f, 112f, 2f, Color.white);
        Line(b, 0f, 0f, 2f, 40f, Color.white); Line(b, 110f, 0f, 2f, 40f, Color.white);
        Label(b, "Text", "연결", 21, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal, 0f, 0f, 112f, 40f);
        var btn = b.gameObject.AddComponent<UnityEngine.UI.Button>(); btn.targetGraphic = bImg;
        string target = name;
        btn.onClick.AddListener(PlayClickSound);
        btn.onClick.AddListener(() => { formWifi = target; formWrong = false; showPassword = false; hoverWifi = null; RebuildWifiRows(); FocusPassword(); });
        b.gameObject.SetActive(false);

        var trigger = row.gameObject.AddComponent<EventTrigger>();
        AddTrigger(trigger, EventTriggerType.PointerEnter, _ => { hoverWifi = target; RefreshWifiHighlight(); });
        AddTrigger(trigger, EventTriggerType.PointerExit, _ => { if (hoverWifi == target) hoverWifi = null; RefreshWifiHighlight(); });
        AddTrigger(trigger, EventTriggerType.PointerClick, _ => { hoverWifi = target; RefreshWifiHighlight(); });   // 휴대폰: 누르면 선택

        wifiRows.Add(new WifiRow { name = name, bg = bg, connectBtn = b.gameObject });
        return WifiRowH;
    }

    /// <summary>비밀번호 입력 줄: 이름/보안 → 안내(또는 빨간 오류) → 입력칸 → 암호 표시 → [다음][취소]</summary>
    float BuildFormRow(string name, float y)
    {
        float msgH = formWrong ? 62f : 34f;
        float h = 82f + msgH + 10f + 46f + 14f + 30f + 16f + 54f + 16f;
        var row = Rect(wifiList, "WifiForm_" + name, WifiPad, y, WifiW - WifiPad * 2f, h);
        float rw = WifiW - WifiPad * 2f;
        row.gameObject.AddComponent<Image>().color = WifiFormBg;

        Icon(row, MailIcons.WifiLock, 32f, 36f, 32f).color = Color.white;
        Label(row, "Name", name, 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, 62f, 12f, 260f, 30f);
        Label(row, "Sub", "보안", 20, WifiText2, TextAnchor.MiddleLeft, FontStyle.Normal, 62f, 42f, 260f, 26f);

        float cy = 82f;
        var msg = Label(row, "Message", formWrong ? "네트워크 보안 키가 올바르지 않습니다. 다시 시도하세요." : "네트워크 보안 키를 입력하세요.",
                        21, formWrong ? new Color32(255, 110, 110, 255) : Color.white, TextAnchor.UpperLeft, FontStyle.Normal, 18f, cy, rw - 36f, msgH);
        msg.horizontalOverflow = HorizontalWrapMode.Wrap;
        cy += msgH + 10f;

        // 입력칸
        var field = Rect(row, "Field", 18f, cy, rw - 36f, 46f);
        var fImg = field.gameObject.AddComponent<Image>(); fImg.color = Color.white;
        var tRt = Rect(field, "Text", 12f, 0f, rw - 60f, 46f);
        var t = tRt.gameObject.AddComponent<Text>(); Style(t, "", 23, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal); t.supportRichText = false;
        var pRt = Rect(field, "Placeholder", 12f, 0f, rw - 60f, 46f);
        var p = pRt.gameObject.AddComponent<Text>(); Style(p, "", 22, TextGray, TextAnchor.MiddleLeft, FontStyle.Normal);
        PrepareInputText(t); PrepareInputText(p);
        pwField = field.gameObject.AddComponent<InputField>();
        pwField.textComponent = t; pwField.placeholder = p; pwField.targetGraphic = fImg;
        pwField.lineType = InputField.LineType.SingleLine;
        pwField.contentType = showPassword ? InputField.ContentType.Standard : InputField.ContentType.Password;
        pwField.onValidateInput = (_, __, character) => WifiKey(character);
        pwField.onValueChanged.AddListener(value =>
        {
            var normalized = NormalizeWifiPassword(value);
            if (normalized == value) return;
            int caret = NormalizeWifiPassword(value.Substring(0, Mathf.Clamp(pwField.caretPosition, 0, value.Length))).Length;
            pwField.SetTextWithoutNotify(normalized);
            pwField.caretPosition = caret;
        });
        pwField.asteriskChar = '●';
        cy += 46f + 14f;

        // □ 암호 표시
        var chk = Rect(row, "ShowPassword", 18f, cy, 200f, 30f);
        var chkBg = chk.gameObject.AddComponent<Image>(); chkBg.color = new Color(0f, 0f, 0f, 0f);
        var box = Rect(chk, "Box", 0f, 6f, 18f, 18f);
        box.gameObject.AddComponent<Image>().color = WifiText2;
        Rect(box, "Inner", 2f, 2f, 14f, 14f).gameObject.AddComponent<Image>().color = WifiFormBg;
        var tick = Rect(box, "Tick", 4f, 4f, 10f, 10f); tick.gameObject.AddComponent<Image>().color = WifiText2;
        tick.gameObject.SetActive(showPassword);
        Label(chk, "Text", "암호 표시", 20, WifiText2, TextAnchor.MiddleLeft, FontStyle.Normal, 28f, 0f, 170f, 30f);
        var chkBtn = chk.gameObject.AddComponent<UnityEngine.UI.Button>(); chkBtn.targetGraphic = chkBg;
        chkBtn.onClick.AddListener(PlayClickSound);
        chkBtn.onClick.AddListener(() =>
        {
            showPassword = !showPassword;
            tick.gameObject.SetActive(showPassword);
            pwField.contentType = showPassword ? InputField.ContentType.Standard : InputField.ContentType.Password;
            pwField.ForceLabelUpdate();
        });
        cy += 30f + 16f;

        // [다음] [취소]
        float bw = (rw - 36f - 12f) * 0.5f;
        WifiButton(row, "다음", 18f, cy, bw, 54f, SubmitPassword);
        WifiButton(row, "취소", 18f + bw + 12f, cy, bw, 54f, () => { formWifi = null; formWrong = false; RebuildWifiRows(); });

        return h + WifiPad;
    }

    /// <summary>연결된 와이파이: 파란 칸 + "연결됨, 보안" + ⓘ + [연결 끊기]</summary>
    float BuildConnectedRow(string name, float y)
    {
        const float h = 168f;
        float rw = WifiW - WifiPad * 2f;
        var row = Rect(wifiList, "WifiConnected_" + name, WifiPad, y, rw, h);
        row.gameObject.AddComponent<Image>().color = WifiConnectedBg;
        Icon(row, MailIcons.WifiLock, 32f, 36f, 32f).color = Color.white;
        Label(row, "Name", name, 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, 62f, 12f, 260f, 30f);
        Label(row, "Sub", "연결됨, 보안", 20, WifiText2, TextAnchor.MiddleLeft, FontStyle.Normal, 62f, 42f, 260f, 26f);
        Icon(row, MailIcons.Info, rw - 26f, 24f, 22f).color = new Color32(150, 200, 255, 255);
        WifiButton(row, "연결 끊기", rw - 160f, h - 66f, 144f, 50f, () =>
        {
            ConnectedWifi = null;
            if (Online) SetOnline(false);
            UpdateNetIcon();
            RebuildWifiRows();
            Flash("Wi-Fi 연결이 끊어졌습니다.");
        });
        return h + WifiPad;
    }

    /// <summary>와이파이 창 안의 회색 버튼 (다음 / 취소 / 연결 끊기)</summary>
    void WifiButton(Transform parent, string label, float x, float y, float w, float h, UnityAction onClick)
    {
        var rt = Rect(parent, "Btn_" + label, x, y, w, h);
        var img = rt.gameObject.AddComponent<Image>(); img.color = WifiBtnBg;
        var light = new Color32(110, 110, 116, 255);
        Line(rt, 0f, 0f, w, 1.5f, light); Line(rt, 0f, h - 1.5f, w, 1.5f, light);
        Line(rt, 0f, 0f, 1.5f, h, light); Line(rt, w - 1.5f, 0f, 1.5f, h, light);
        Label(rt, "Text", label, 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal, 0f, 0f, w, h);
        var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>(); b.targetGraphic = img;
        var cb = b.colors; cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f); cb.selectedColor = Color.white; b.colors = cb;
        b.onClick.AddListener(PlayClickSound);
        b.onClick.AddListener(onClick);
    }

    static void AddTrigger(EventTrigger t, EventTriggerType type, UnityAction<BaseEventData> action)
    {
        var e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(action);
        t.triggers.Add(e);
    }

    /// <summary>파란 강조 + [연결] 버튼 보이기 — 색과 표시만 바꿈 (줄은 다시 만들지 않음)</summary>
    void RefreshWifiHighlight()
    {
        foreach (var r in wifiRows)
        {
            bool on = r.name == hoverWifi;
            r.bg.color = on ? WifiHover : new Color(0f, 0f, 0f, 0f);
            if (r.connectBtn != null && r.connectBtn.activeSelf != on) r.connectBtn.SetActive(on);
        }
    }

    void FocusPassword()
    {
        if (pwField == null) return;
        pwField.Select();
        pwField.ActivateInputField();
    }

    static char WifiKey(char character)
    {
        if (character >= '0' && character <= '9') return character;
        if (character >= 'a' && character <= 'z') return char.ToUpperInvariant(character);
        if (character >= 'A' && character <= 'Z') return character;
        const string hangul = "ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔㅁㄴㅇㄹㅎㅗㅓㅏㅣㅋㅌㅊㅍㅠㅜㅡㅃㅉㄸㄲㅆㅒㅖ";
        const string keys = "QWERTYUIOPASDFGHJKLZXCVBNMQWERTOP";
        int index = hangul.IndexOf(character);
        // Preserve composed syllables until the change handler can expand their keystrokes.
        return index >= 0 ? keys[index] : character >= '가' && character <= '힣' ? character : '\0';
    }

    static string NormalizeWifiPassword(string value)
    {
        const string leading = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
        string[] vowels = { "K", "O", "I", "O", "J", "P", "U", "P", "H", "HK", "HO", "HL", "Y", "N", "NJ", "NP", "NL", "B", "M", "ML", "L" };
        string[] endings = { "", "R", "R", "RT", "S", "SW", "SG", "E", "F", "FR", "FA", "FQ", "FT", "FX", "FV", "FG", "A", "Q", "QT", "T", "T", "D", "W", "C", "Z", "X", "V", "G" };
        var result = new System.Text.StringBuilder(value.Length);
        foreach (char character in value)
        {
            if (character >= '가' && character <= '힣')
            {
                int syllable = character - '가';
                result.Append(WifiKey(leading[syllable / 588]));
                result.Append(vowels[syllable / 28 % 21]);
                result.Append(endings[syllable % 28]);
            }
            else
            {
                char key = WifiKey(character);
                if (key != '\0') result.Append(key);
            }
        }
        return result.ToString();
    }

    void SubmitPassword()
    {
        if (formWifi == null || pwField == null) return;
        string input = NormalizeWifiPassword(pwField.text);
        if (formWifi == correctWifi && input == correctPassword)
        {
            ConnectedWifi = formWifi;
            formWifi = null; formWrong = false; hoverWifi = null;
            RebuildWifiRows();                                   // 3FWF가 맨 위로 + '연결됨'
            UpdateNetIcon();
            Flash($"'{ConnectedWifi}'에 연결되었습니다.");
        }
        else
        {
            formWrong = true;                                    // 같은 자리에서 빨간 오류 문구
            RebuildWifiRows();
            FocusPassword();
        }
    }

    void BuildSidebar()
    {
        var side = Rect(window, "Sidebar", SideX, SideY, SideW, StatusY - SideY - 8f);
        side.gameObject.AddComponent<Image>().color = SideBg;
        Outline(side.gameObject, Border, 1f);
        (View v, Sprite icon)[] items = { (View.Inbox, MailIcons.Envelope), (View.Sent, MailIcons.PaperPlane), (View.Important, MailIcons.StarOutline), (View.Spam, MailIcons.Warning) };
        float y = 18f;
        foreach (var it in items)
        {
            var rt = Rect(side, it.v.ToString(), 2f, y, SideW - 4f, 52f);
            var bg = rt.gameObject.AddComponent<Image>(); bg.color = Color.clear;
            var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>(); b.targetGraphic = bg; b.transition = Selectable.Transition.None;
            var view = it.v;
            b.onClick.AddListener(PlayClickSound);
            b.onClick.AddListener(() => { searchText = ""; searchField.text = ""; ShowView(view); });
            var icon = Icon(rt, it.icon, 34f, 26f, 28f);
            var label = Label(rt, "Label", "", 23, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal, 62f, 0f, SideW - 70f, 52f);
            folderButtons[it.v] = (bg, label, icon);
            y += 54f;
        }
    }

    void BuildList()
    {
        float listH = HeaderH + RowH * ListRows + 2f;
        var area = Rect(window, "List", ListX, ListY, ListW, listH);
        listArea = area.gameObject;
        area.gameObject.AddComponent<Image>().color = Color.white;
        Outline(area.gameObject, Border, 1f);

        var header = Rect(area, "Header", 0f, 0f, ListW, HeaderH);
        header.gameObject.AddComponent<Image>().color = HeaderBg;
        Line(header, 0f, HeaderH - 1f, ListW, 1f, Border);
        Checkbox(header, ColStar * 0.5f, HeaderH * 0.5f, false);
        Label(header, "Bang", "!", 23, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, ColStar, 0f, ColName - ColStar, HeaderH);
        headerName = Label(header, "Name", "보낸 사람", 22, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal, ColName + 30f, 0f, 200f, HeaderH);
        Label(header, "Subject", "제목", 22, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal, ColSubject + 24f, 0f, 300f, HeaderH);
        headerDate = Label(header, "Date", "받은 날짜 ▼", 22, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal, ColDate + 24f, 0f, ColEnd - ColDate - 24f, HeaderH);
        foreach (var x in new[] { ColStar, ColName, ColSubject, ColDate }) Line(header, x, 0f, 1f, HeaderH, Border);

        listScroll = ScrollArea(area, 0f, HeaderH, ListW, listH - HeaderH, out listContent, autoHide: true);
    }

    void BuildContent()
    {
        float h = StatusY - 8f - ContentY;
        var area = Rect(window, "Content", ListX, ContentY, ListW, h);
        contentArea = area.gameObject;
        area.gameObject.AddComponent<Image>().color = Color.white;
        Outline(area.gameObject, Border, 1f);

        var head = Rect(area, "Header", 0f, 0f, ListW, 40f);
        head.gameObject.AddComponent<Image>().color = HeaderBg;
        Label(head, "Title", "[메일 내용]", 22, TextDark, TextAnchor.MiddleLeft, FontStyle.Bold, 16f, 0f, 300f, 40f);
        Line(head, 0f, 39f, ListW, 1f, Border);

        // 보낸 사람 : / 받은 날짜 : / 제      목 :
        var fields = Rect(area, "Fields", 0f, 40f, ListW - 26f, 124f);
        fieldsBlock = fields.gameObject;
        fieldLabel1 = Label(fields, "L1", "보낸 사람 :", 22, TextDark, TextAnchor.MiddleLeft, FontStyle.Bold, 30f, 8f, 124f, 32f);
        fieldValue1 = Label(fields, "V1", "", 22, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal, 156f, 8f, ListW - 200f, 32f);
        fieldLabel2 = Label(fields, "L2", "받은 날짜 :", 22, TextDark, TextAnchor.MiddleLeft, FontStyle.Bold, 30f, 41f, 124f, 32f);
        fieldValue2 = Label(fields, "V2", "", 22, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal, 156f, 41f, ListW - 200f, 32f);
        Label(fields, "L3", "제      목 :", 22, TextDark, TextAnchor.MiddleLeft, FontStyle.Bold, 30f, 74f, 124f, 32f);
        fieldValue3 = Label(fields, "V3", "", 22, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal, 156f, 74f, ListW - 200f, 32f);
        Line(fields, 20f, 116f, ListW - 76f, 1f, Border);

        bodyScroll = ScrollArea(area, 0f, 164f, ListW, h - 166f, out bodyContent, autoHide: false);
        attachmentRow = Rect(bodyContent, "Attachment", 20f, 0f, ListW - 64f, AttachmentRowHeight);
        var attachmentBackground = attachmentRow.gameObject.AddComponent<Image>();
        attachmentBackground.color = new Color32(240, 240, 240, 255);
        Outline(attachmentRow.gameObject, Border, 1f);
        var clip = Rect(attachmentRow, "Paperclip", 11f, 11f, 32f, 32f).gameObject.AddComponent<RawImage>();
        clip.texture = Resources.Load<Texture2D>("MailPaperclip");
        clip.enabled = clip.texture != null;
        clip.raycastTarget = false;
        attachmentLabel = Label(attachmentRow, "Filename", "", 23, TextDark,
            TextAnchor.MiddleLeft, FontStyle.Bold, 52f, 0f, 199f, AttachmentRowHeight);
        var previewButton = MakeButton(attachmentRow, "미리보기", 255f, 9f, 120f, 36f,
            OpenAttachment, 19, flat: true);
        previewButton.targetGraphic.color = new Color32(209, 206, 200, 255);
        var previewLabel = previewButton.GetComponentInChildren<Text>();
        previewLabel.GetComponent<UnityEngine.UI.Shadow>().enabled = false;
        var rim = new Color32(111, 110, 106, 255);
        var light = new Color32(246, 245, 241, 255);
        Line(previewButton.transform, 0f, 0f, 120f, 1f, rim);
        Line(previewButton.transform, 0f, 0f, 1f, 36f, rim);
        Line(previewButton.transform, 0f, 35f, 120f, 1f, rim);
        Line(previewButton.transform, 119f, 0f, 1f, 36f, rim);
        Line(previewButton.transform, 1f, 1f, 118f, 1f, light);
        Line(previewButton.transform, 1f, 1f, 1f, 34f, light);
        attachmentRow.gameObject.SetActive(false);
        bodyRect = Rect(bodyContent, "Body", 42f, 8f, ListW - 110f, 100f);
        bodyText = bodyRect.gameObject.AddComponent<Text>();
        Style(bodyText, "", 24, TextDark, TextAnchor.UpperLeft, FontStyle.Normal);
        bodyText.GetComponent<UnityEngine.UI.Shadow>().enabled = false;
        bodyText.supportRichText = true;   // <b>굵게</b>
        bodyText.lineSpacing = 1.25f;

        emptyText = Label(area, "Empty", "메일이 없습니다.", 22, TextGray, TextAnchor.MiddleCenter, FontStyle.Normal, 0f, 40f, ListW, h - 40f);
    }

    void OpenAttachment()
    {
        var texture = selected?.data.attachmentPreview;
        if (texture == null) return;
        if (selected.data.personName?.Contains("이선호") == true)
            DetectiveNotebook.DiscoverDeviceNote("laptop", 1);

        if (attachmentOverlay == null)
        {
            attachmentOverlay = Stretch(root.transform, "Attachment Preview Overlay");
            var backdrop = Stretch(attachmentOverlay, "Preview Backdrop").gameObject.AddComponent<Image>();
            backdrop.color = new Color(0f, 0f, 0f, .58f);
            var dismiss = backdrop.gameObject.AddComponent<UnityEngine.UI.Button>();
            dismiss.targetGraphic = backdrop;
            dismiss.transition = Selectable.Transition.None;
            dismiss.onClick.AddListener(CloseAttachment);

            var safeArea = Stretch(attachmentOverlay, "Preview Margins");
            safeArea.anchorMin = new Vector2(.04f, .04f);
            safeArea.anchorMax = new Vector2(.96f, .96f);
            var picture = Stretch(safeArea, "Will Preview");
            attachmentImage = picture.gameObject.AddComponent<RawImage>();
            attachmentFit = picture.gameObject.AddComponent<AspectRatioFitter>();
            attachmentFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

            var close = Stretch(picture, "Preview Close");
            close.anchorMin = new Vector2(.963f, .945f);
            close.anchorMax = new Vector2(.997f, .998f);
            var hit = close.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = close.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(PlayClickSound);
            button.onClick.AddListener(CloseAttachment);
        }

        attachmentImage.texture = texture;
        attachmentFit.aspectRatio = texture.width / (float)texture.height;
        attachmentOverlay.SetAsLastSibling();
        attachmentOverlay.gameObject.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    void CloseAttachment() => attachmentOverlay.gameObject.SetActive(false);

    void BuildStatusBar()
    {
        var p1 = Rect(window, "StatusTotal", 14f, StatusY, 155f, StatusH); Sunken(p1);
        statusTotal = Label(p1, "T", "", 21, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal, 18f, 0f, 135f, StatusH);
        var p2 = Rect(window, "StatusMiddle", 174f, StatusY, 1140f, StatusH); Sunken(p2);
        // 말풍선 칸 (네트워크 칸 왼쪽)
        var pChat = Rect(window, "StatusChat", 1319f, StatusY, NetBoxW, StatusH); Sunken(pChat);
        chatIcon = Icon(pChat, MailIcons.ChatIconAt(18), NetBoxW * 0.5f, StatusH * 0.5f, NetIconUnits);
        chatIcon.raycastTarget = true;
        var chatBtn = chatIcon.gameObject.AddComponent<UnityEngine.UI.Button>();
        chatBtn.targetGraphic = chatIcon;
        var ccb = chatBtn.colors; ccb.highlightedColor = new Color(0.75f, 0.75f, 0.75f, 1f); ccb.pressedColor = new Color(0.55f, 0.55f, 0.55f, 1f); ccb.selectedColor = Color.white; chatBtn.colors = ccb;
        chatBtn.onClick.AddListener(PlayClickSound);
        chatBtn.onClick.AddListener(() => SetMessengerOpen(true));
        statusMiddle = Label(p2, "T", "", 21, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal, 18f, 0f, 1180f, StatusH);
        // 네트워크 전용 칸 (가운데 칸과 시계 칸 사이): 지구본⊘ / 와이파이 — 누르면 와이파이 창
        var pNet = Rect(window, "StatusNet", 1389f, StatusY, NetBoxW, StatusH); Sunken(pNet);
        netIcon = Icon(pNet, MailIcons.GlobeOffline, NetBoxW * 0.5f, StatusH * 0.5f, NetIconUnits);
        netIcon.raycastTarget = true;
        var netBtn = netIcon.gameObject.AddComponent<UnityEngine.UI.Button>();
        netBtn.targetGraphic = netIcon;
        var ncb = netBtn.colors; ncb.highlightedColor = new Color(0.75f, 0.75f, 0.75f, 1f); ncb.pressedColor = new Color(0.55f, 0.55f, 0.55f, 1f); ncb.selectedColor = Color.white; netBtn.colors = ncb;
        netBtn.onClick.AddListener(PlayClickSound);
        netBtn.onClick.AddListener(ToggleWifiPopup);
        var p3 = Rect(window, "StatusClock", 1459f, StatusY, 84f, StatusH); Sunken(p3);
        Label(p3, "T", database != null ? database.clockText : "11:20", 21, TextDark, TextAnchor.MiddleCenter, FontStyle.Normal, 0f, 0f, 84f, StatusH);
    }

    const float NetBoxW = 65f, NetIconUnits = 29f;

    /// <summary>
    /// 상태줄 네트워크 아이콘(지구본⊘ / 와이파이)을 화면에 보이는 픽셀 크기 그대로 새로 그려서 붙임.
    /// 큰 그림을 줄여 쓰면 뿌옇게 보이므로, 정확한 크기로 그려 또렷하게 만듭니다.
    /// </summary>
    void UpdateNetIcon()
    {
        RefreshMessenger();
        if (netIcon == null || scaler == null) return;
        float s = Mathf.Max(0.05f, UiScale);
        int px = Mathf.Max(8, Mathf.RoundToInt(NetIconUnits * s));
        netIcon.sprite = MailIcons.NetIconAt(Online || WifiConnected, px);
        netIcon.color = new Color32(70, 70, 70, 255);   // 진한 회색 (검정보다 살짝 부드럽게)
        float u = px / s;                                   // 정확히 px 픽셀이 되는 캔버스 크기
        PlaceExact(netIcon.rectTransform, u, s);
        if (chatIcon != null)
        {
            chatIcon.sprite = MailIcons.ChatIconAt(px);
            chatIcon.color = netIcon.color;
            PlaceExact(chatIcon.rectTransform, u, s);
        }
    }

    Image chatIcon;

    /// <summary>칸 가운데에 픽셀 단위로 딱 맞게 배치</summary>
    void PlaceExact(RectTransform rt, float u, float s)
    {
        rt.sizeDelta = new Vector2(u, u);
        rt.anchoredPosition = new Vector2(Mathf.Round((NetBoxW - u) * 0.5f * s) / s, -Mathf.Round((StatusH - u) * 0.5f * s) / s);
    }

    // ───────────────────────── 작은 도우미들 ─────────────────────────

    /// <summary>부모의 왼쪽 위 기준으로 (x, y, w, h) 위치에 고정</summary>
    static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static RectTransform Stretch(Transform parent, string name)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    void Style(Text t, string s, int size, Color c, TextAnchor a, FontStyle st)
    {
        t.font = font; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.fontStyle = st;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.alignByGeometry = true;   // 굵은 글씨도 칸 세로 가운데에 딱 맞게
        // 같은 색 그림자를 오른쪽으로 아주 살짝 → 획이 조금 두꺼워져 글자가 진하고 또렷하게 보임
        var sh = t.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        sh.effectDistance = new Vector2(0.7f, 0f);
        sh.useGraphicAlpha = true;
        SyncTextShadow(t);
    }

    /// <summary>
    /// 입력칸 글자 설정: 입력칸의 커서는 '보통 줄 기준'으로 위치를 계산하므로
    /// 글자도 같은 기준(alignByGeometry 끔)으로 그려야 커서와 글자 높이가 맞습니다.
    /// 커서가 칸 위아래로 삐져나오지 않게 글자 칸 높이도 글자 크기에 맞춰 가운데에 둡니다.
    /// </summary>
    static void PrepareInputText(Text t)
    {
        t.alignByGeometry = false;
        var sh = t.GetComponent<UnityEngine.UI.Shadow>();
        if (sh != null) Destroy(sh);                       // 커서와 겹쳐 번져 보이지 않게
        var rt = t.rectTransform;
        float lineH = Mathf.Ceil(t.fontSize * 1.35f);
        float boxH = rt.sizeDelta.y;
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, rt.anchoredPosition.y - (boxH - lineH) * 0.5f);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, lineH);
    }

    /// <summary>글자색이 바뀌면 진하게 보이게 하는 그림자 색도 같이 맞춤</summary>
    static void SyncTextShadow(Text t)
    {
        var sh = t.GetComponent<UnityEngine.UI.Shadow>();
        if (sh != null) sh.effectColor = new Color(t.color.r, t.color.g, t.color.b, 0.5f);
    }

    Text Label(Transform parent, string name, string s, int size, Color c, TextAnchor a, FontStyle st, float x, float y, float w, float h)
    {
        var rt = Rect(parent, name, x, y, w, h);
        var t = rt.gameObject.AddComponent<Text>();
        Style(t, s, size, c, a, st);
        t.verticalOverflow = VerticalWrapMode.Truncate;   // 칸을 넘치는 글자는 잘라서 옆·아래 칸 침범 방지
        return t;
    }

    static void Line(Transform parent, float x, float y, float w, float h, Color c, bool stretchX = false)
    {
        var rt = Rect(parent, "Line", x, y, w, h);
        if (stretchX) { rt.anchorMax = new Vector2(1f, 1f); rt.sizeDelta = new Vector2(-x, h); }
        var img = rt.gameObject.AddComponent<Image>(); img.color = c; img.raycastTarget = false;
    }

    void Outline(GameObject go, Color c, float d)
    {
        if (WorldMode) d *= 2f;   // 노트북 화면은 작게 보여서 얇은 선이 끊기지 않게 두껍게
        var o = go.AddComponent<UnityEngine.UI.Outline>(); o.effectColor = c; o.effectDistance = new Vector2(d, -d);
    }

    void Sunken(RectTransform rt)
    {
        rt.gameObject.AddComponent<Image>().color = FaceBg;
        Outline(rt.gameObject, Border, 1f);
    }

    /// <summary>테두리가 끊기지 않도록 "진한 사각형 + 안쪽 흰 사각형" 두 겹으로 그리는 체크박스</summary>
    void Checkbox(Transform parent, float cx, float cy, bool onDark)
    {
        // 화면 픽셀 크기에 딱 맞춘 한 장짜리 그림으로 그려서 모든 칸의 테두리 두께가 똑같게
        var rt = Rect(parent, "Check", 0f, 0f, 22f, 22f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(cx, -cy);
        var img = rt.gameObject.AddComponent<Image>(); img.raycastTarget = false;
        checks.RemoveAll(c => c.img == null);
        checks.Add((img, onDark));
        FitCheck(img, onDark);
    }

    readonly List<(Image img, bool dark)> checks = new List<(Image, bool)>();

    void FitCheck(Image img, bool dark)
    {
        float s = Mathf.Max(0.05f, UiScale);
        int px = Mathf.Max(8, Mathf.RoundToInt(22f * s));
        int b = Mathf.Max(1, Mathf.RoundToInt(2f * s));
        img.sprite = CheckSprite(px, b, dark);
        img.rectTransform.sizeDelta = new Vector2(px / s, px / s);
    }

    readonly List<UnityEngine.UI.Shadow> textShadows = new List<UnityEngine.UI.Shadow>();

    void FitAllChecks()
    {
        checks.RemoveAll(c => c.img == null);
        foreach (var c in checks) FitCheck(c.img, c.dark);
    }

    // ── 글자를 화면 픽셀 크기 그대로 그리기 ──
    // 화면 배율(예: 0.6배)이 소수면 글자를 작게 그린 뒤 늘려 붙여서 뿌옇게 보임.
    // 그래서 글자 크기를 '실제 픽셀 크기'로 바꾸고, 그만큼 칸을 줄여(1/배율) 겉보기 크기는 그대로 둠.
    class TextFit { public int size; public Vector2 rect; public float s = 1f; }
    readonly Dictionary<Text, TextFit> textFits = new Dictionary<Text, TextFit>();
    readonly List<Text> textScan = new List<Text>();

    /// <summary>실제 화면 배율 (화면 크기에 맞춰 바뀌는 배율까지 포함한 최종 값)</summary>
    float UiScale => canvas != null ? canvas.scaleFactor : 1f;
    float lastUiScale = -1f;

    void LateUpdate()
    {
        if (canvas != null && Mathf.Abs(canvas.scaleFactor - lastUiScale) > 0.0001f)
        {
            lastUiScale = canvas.scaleFactor;
            FitAllChecks();
            FitAllNoticeBorders();
            UpdateNetIcon();
        }
        // 글자 픽셀 맞춤(FitTexts)은 사용자 요청으로 끔 — 원래 글자 모양 유지
    }

    void FitTexts()
    {
        if (window == null || scaler == null || !window.gameObject.activeInHierarchy) return;
        float s = Mathf.Max(0.05f, UiScale);
        window.GetComponentsInChildren(true, textScan);
        foreach (var t in textScan)
        {
            var rt = t.rectTransform;
            var branch = FindPixelBranch(rt);
            if (branch != null) { RegisterBranch(branch); continue; }
            if (!textFits.TryGetValue(t, out var fi))
            {
                if (rt.anchorMin != rt.anchorMax || t.GetComponentInParent<InputField>(true) != null) { fi = null; }
                else fi = new TextFit { size = t.fontSize, rect = rt.sizeDelta };
                textFits[t] = fi;
            }
            var sh = t.GetComponent<UnityEngine.UI.Shadow>();
            if (fi == null) { if (sh != null) sh.effectDistance = new Vector2(1f / s, 0f); continue; }
            if (Mathf.Abs(fi.s - s) < 0.0001f) continue;
            fi.s = s;
            t.fontSize = Mathf.Max(1, Mathf.RoundToInt(fi.size * s));
            rt.localScale = new Vector3(1f / s, 1f / s, 1f);
            rt.sizeDelta = fi.rect * s;
            if (sh != null) sh.effectDistance = new Vector2(1f, 0f);   // 화면 픽셀 정확히 1칸
        }
        FitBranches();
    }

    // ── 카드(알림·말풍선) 통째로 실제 픽셀 크기로 그리기 ──
    // 카드 전체를 1/배율로 키운 뒤 안쪽 위치·크기·글자 크기를 배율만큼 줄여 정수 픽셀로 맞춤
    // → 테두리 1픽셀 선, 파란 칸, 글자가 모두 화면 픽셀에 딱 맞아 또렷함
    static readonly string[] PixelBranchNames = { "BankNotice", "Sent", "Received" };
    class BranchBase { public Vector2 pos, size; public int font; }
    readonly Dictionary<RectTransform, float> branchScale = new Dictionary<RectTransform, float>();
    readonly Dictionary<RectTransform, BranchBase> branchBase = new Dictionary<RectTransform, BranchBase>();

    RectTransform FindPixelBranch(Transform t)
    {
        for (var p = t; p != null && p != window; p = p.parent)
            foreach (var n in PixelBranchNames) if (p.name == n) return p as RectTransform;
        return null;
    }

    void RegisterBranch(RectTransform root)
    {
        if (branchScale.ContainsKey(root)) return;
        foreach (var rt in root.GetComponentsInChildren<RectTransform>(true))
        {
            var t = rt.GetComponent<Text>();
            branchBase[rt] = new BranchBase { pos = rt.anchoredPosition, size = rt.sizeDelta, font = t != null ? t.fontSize : 0 };
            var img = rt.GetComponent<Image>();
            if (img != null && img.type == Image.Type.Sliced) img.pixelsPerUnitMultiplier = 1f;
        }
        branchScale[root] = 0f;
    }

    void FitBranches()
    {
        float s = Mathf.Max(0.05f, UiScale);
        var roots = new List<RectTransform>(branchScale.Keys);
        foreach (var root in roots)
        {
            if (root == null) { branchScale.Remove(root); continue; }
            if (Mathf.Abs(branchScale[root] - s) < 0.0001f) continue;
            branchScale[root] = s;
            foreach (var rt in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (!branchBase.TryGetValue(rt, out var b)) continue;
                if (rt == root)
                {
                    rt.localScale = new Vector3(1f / s, 1f / s, 1f);
                    rt.sizeDelta = new Vector2(Mathf.Round(b.size.x * s), Mathf.Round(b.size.y * s));
                }
                else
                {
                    rt.anchoredPosition = new Vector2(Mathf.Round(b.pos.x * s), Mathf.Round(b.pos.y * s));
                    rt.sizeDelta = new Vector2(Mathf.Round(b.size.x * s), Mathf.Round(b.size.y * s));
                }
                var t = rt.GetComponent<Text>();
                if (t != null) t.fontSize = Mathf.Max(1, Mathf.RoundToInt(b.font * s));
                var img = rt.GetComponent<Image>();
                if (img != null && img.type == Image.Type.Sliced) img.pixelsPerUnitMultiplier = 1f / s;   // 둥근 모서리 크기는 그대로
            }
        }
    }

    /// <summary>글자 높이(겉보기 단위). 픽셀 맞춤이 적용된 글자도 올바르게 계산</summary>
    static float TextPrefH(Text t) => t.preferredHeight * t.rectTransform.localScale.y;

    /// <summary>글자 칸 크기 바꾸기(겉보기 단위). 픽셀 맞춤이 적용된 글자도 올바르게 반영</summary>
    void SetTextRect(Text t, Vector2 size)
    {
        if (textFits.TryGetValue(t, out var fi) && fi != null) { fi.rect = size; t.rectTransform.sizeDelta = size * fi.s; }
        else t.rectTransform.sizeDelta = size;
    }

    Vector2 GetTextRect(Text t) => textFits.TryGetValue(t, out var fi) && fi != null ? fi.rect : t.rectTransform.sizeDelta;

    static readonly Dictionary<string, Sprite> checkSprites = new Dictionary<string, Sprite>();
    static Sprite CheckSprite(int px, int b, bool dark)
    {
        string key = px + "_" + b + "_" + dark;
        if (checkSprites.TryGetValue(key, out var sp) && sp != null) return sp;
        var tex = new Texture2D(px, px, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var edge = dark ? new Color32(255, 255, 255, 255) : new Color32(70, 70, 70, 255);
        var cols = new Color32[px * px];
        for (int y = 0; y < px; y++)
            for (int x = 0; x < px; x++)
                cols[y * px + x] = (x < b || y < b || x >= px - b || y >= px - b) ? edge : new Color32(255, 255, 255, 255);
        tex.SetPixels32(cols); tex.Apply(false, true);
        sp = Sprite.Create(tex, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), 100f);
        checkSprites[key] = sp;
        return sp;
    }

    /// <summary>(cx, cy)를 중심으로 하는 막대 하나 (회전 가능)</summary>
    static void Bar(Transform parent, float cx, float cy, float w, float h, float angle)
    {
        var rt = Rect(parent, "IconBar", 0f, 0f, w, h);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(cx, -cy);
        rt.localRotation = Quaternion.Euler(0f, 0f, angle);
        var img = rt.gameObject.AddComponent<Image>(); img.color = TextDark; img.raycastTarget = false;
    }

    /// <summary>윗변이 두꺼운 창 모양 사각형 (최대화 아이콘)</summary>
    static void BoxIcon(Transform parent, float cx, float cy, float w, float h)
    {
        Bar(parent, cx, cy - h * 0.5f + 2f, w, 4f, 0f);
        Bar(parent, cx, cy + h * 0.5f - 1f, w, 2f, 0f);
        Bar(parent, cx - w * 0.5f + 1f, cy, 2f, h, 0f);
        Bar(parent, cx + w * 0.5f - 1f, cy, 2f, h, 0f);
    }

    /// <summary>(cx, cy)를 중심으로 하는 아이콘 이미지</summary>
    static Image Icon(Transform parent, Sprite sprite, float cx, float cy, float size)
    {
        var rt = Rect(parent, "Icon", cx - size * 0.5f, cy - size * 0.5f, size, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite; img.color = TextDark; img.preserveAspect = true; img.raycastTarget = false;
        return img;
    }

    UnityEngine.UI.Button MakeButton(Transform parent, string label, float x, float y, float w, float h, UnityAction onClick, int size,
                                     bool flat = false, bool bold = false, TextAnchor align = TextAnchor.MiddleCenter)
    {
        var rt = Rect(parent, "Btn_" + label, x, y, w, h);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = flat ? new Color(1f, 1f, 1f, 0f) : FaceBg;
        if (!flat) Outline(rt.gameObject, Border, 1.5f);
        var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.normalColor = Color.white; cb.highlightedColor = Color.white; cb.selectedColor = Color.white;
        cb.pressedColor = flat ? new Color(0.6f, 0.6f, 0.6f, 1f) : new Color(0.78f, 0.78f, 0.78f, 1f);
        cb.fadeDuration = 0.05f; b.colors = cb;
        b.onClick.AddListener(PlayClickSound);
        b.onClick.AddListener(onClick);
        if (!string.IsNullOrEmpty(label))
            Label(rt, "Text", label, size, TextDark, align, bold ? FontStyle.Bold : FontStyle.Normal, 0f, 0f, w, h);
        return b;
    }

    /// <summary>[아이콘 + 글자 (+ ▼)] 묶음을 버튼 가운데에 놓는 도구 버튼</summary>
    UnityEngine.UI.Button MakeToolButton(Transform parent, Sprite icon, string label, float x, float y, float w, float h,
                                         UnityAction onClick, int size, float iconSize, bool dropdown)
    {
        var b = MakeButton(parent, "", x, y, w, h, onClick, size);
        b.name = "Btn_" + label;
        var text = Label(b.transform, "Label", label, size, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal, 0f, 0f, w, h);
        float textW = Mathf.Ceil(text.preferredWidth);
        const float gap = 8f, dropSize = 16f, dropGap = 8f;
        float total = iconSize + gap + textW + (dropdown ? dropGap + dropSize : 0f);
        float left = Mathf.Round((w - total) * 0.5f);

        Icon(b.transform, icon, left + iconSize * 0.5f, h * 0.5f, iconSize);
        var trt = (RectTransform)text.transform;
        trt.anchoredPosition = new Vector2(left + iconSize + gap, 0f);
        trt.sizeDelta = new Vector2(textW + 4f, h);
        if (dropdown) Icon(b.transform, MailIcons.DropDown, left + iconSize + gap + textW + dropGap + dropSize * 0.5f, h * 0.5f + 1f, dropSize);
        return b;
    }

    ScrollRect ScrollArea(Transform parent, float x, float y, float w, float h, out RectTransform content, bool autoHide)
    {
        var area = Rect(parent, "Scroll", x, y, w, h);
        var sr = area.gameObject.AddComponent<ScrollRect>();
        sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;

        float viewW = autoHide ? w : w - 24f;
        var viewport = Rect(area, "Viewport", 0f, 0f, viewW, h);
        var vImg = viewport.gameObject.AddComponent<Image>(); vImg.color = new Color(1f, 1f, 1f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();

        content = Rect(viewport, "Content", 0f, 0f, viewW, h);
        content.anchorMax = new Vector2(1f, 1f); content.sizeDelta = new Vector2(0f, h);

        // 윈도우 스타일 스크롤바 (위▲ / 아래▼ 화살표 칸 포함)
        var bar = Rect(area, "Scrollbar", w - 24f, 0f, 24f, h);
        bar.gameObject.AddComponent<Image>().color = FaceBg;
        Outline(bar.gameObject, Border, 1f);
        Label(bar, "Up", "▲", 14, TextDark, TextAnchor.MiddleCenter, FontStyle.Normal, 0f, 0f, 24f, 24f);
        Label(bar, "Down", "▼", 14, TextDark, TextAnchor.MiddleCenter, FontStyle.Normal, 0f, h - 24f, 24f, 24f);
        var slide = Rect(bar, "Sliding", 3f, 26f, 18f, h - 52f);
        var handle = Stretch(slide, "Handle");
        var hImg = handle.gameObject.AddComponent<Image>(); hImg.color = new Color32(200, 200, 200, 255);
        Outline(handle.gameObject, Border, 1f);
        var sb = bar.gameObject.AddComponent<Scrollbar>();
        sb.handleRect = handle; sb.targetGraphic = hImg; sb.direction = Scrollbar.Direction.BottomToTop;

        sr.viewport = viewport; sr.content = content; sr.verticalScrollbar = sb;
        sr.verticalScrollbarVisibility = autoHide ? ScrollRect.ScrollbarVisibility.AutoHide : ScrollRect.ScrollbarVisibility.Permanent;
        return sr;
    }
}
