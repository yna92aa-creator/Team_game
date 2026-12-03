using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 휴대폰 화면 UI. 처음 필요할 때 스스로 만들어지므로 씬에 따로 놓을 필요가 없다.
// 이미지는 Assets/Resources/PhoneUI/ 폴더의 PNG를 쓴다 (phone_ui.zip 안의 파일들).
// 흐름: 잠금 화면 → (아무 데나 클릭) 홈 화면 → 메시지 → 대화
//       홈 화면 → 인터넷 (포털 첫 화면) → 방문 기록 → 저장된 기사 (내용이 PhoneContent.browser 에 있을 때만)
// 휴대폰 옆에 떠 있는 돋보기 버튼 → 확대 모드 (정해진 배율, 좌우 고정, 드래그·휠로 위아래만, 돋보기/Esc 로 끝)
public class PhoneUI : MonoBehaviour
{
    public static PhoneUI Instance { get; private set; }
    public static bool IsOpen { get; private set; }
    public static int LastCloseFrame { get; private set; } = -1;   // 닫은 그 클릭으로 다시 열리지 않게
    // 방금(이번 프레임이나 바로 전 프레임) 닫혔는지. 다른 스크립트가 닫는 클릭을 무시할 때 쓴다.
    // d >= 0 조건: 이전 Play 에서 남은 큰 LastCloseFrame 때문에 계속 "방금 닫힘"이 되지 않게
    public static bool JustClosed
    {
        get { int d = Time.frameCount - LastCloseFrame; return d >= 0 && d <= 1; }
    }

    // 프로젝트가 Domain Reload 를 끈 상태라 static 값이 이전 Play 에서 그대로 남는다 → Play 시작마다 초기화
    // (안 하면 휴대폰을 닫은 뒤 다시 Play 했을 때 클릭이 전부 막힘)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        IsOpen = false;
        LastCloseFrame = -1;
        missedCallFrom = null;
    }

    const string SpriteFolder = "PhoneUI/";
    const float PW = 836f, PH = 1600f;            // 휴대폰 원본 크기 (부품 이미지 기준)
    const float SX = 22f, SW = 792f, SH = 1556f;  // 화면 위치와 크기
     // 위치 조절용 숫자 (화면 왼쪽 위가 0, 숫자가 클수록 아래)
    const float NavY = 1462f;                     // 아래 버튼 세 개의 높이 (숫자가 클수록 아래)
    const float NavButtonSize = 64f;
    const float AppY = 1290f;                     // 홈 화면 앱 아이콘 높이 (숫자가 클수록 아래, 점 두 개도 같이 움직임)
    const float DateY = 540f;                     // 잠금 화면 날짜 높이 (시간과의 간격, 숫자가 클수록 아래)

    // 확대 모드: 휴대폰 가운데 부분만 보이게 크게 키우고 휴대폰은 그 자리에 고정.
    // 모든 화면(잠금·홈·문자 목록·대화)의 내용이 위아래로 스크롤된다 (드래그·휠). 휴대폰 안 버튼도 그대로 눌린다.
    const float FixedMagnify = 2.2f;              // 확대 배율 (화면 너비를 넘으면 너비에 맞춰 줄인다)
    const float MagnifyBarSpace = 130f;           // 화면 아래 안내 막대가 차지하는 높이 (내용이 그 뒤로 숨지 않게)
    const float MagnifyWheelStep = 90f;           // 휠 한 칸에 움직이는 거리 (휴대폰 좌표)
    const float MagnifyBottomGap = 8f;
    // 휴대폰 옆에 떠 있는 돋보기 버튼 위치 (화면 가운데가 0, 오른쪽/위가 +, 1920x1080 기준)
    const float FloatBtnX = 330f, FloatBtnY = 300f, FloatBtnSize = 96f;

    [SerializeField] float phoneHeightOnScreen = 900f;   // 1080p 기준 화면에 보이는 휴대폰 높이
    [SerializeField] float zoomDuration = 0.35f;         // 방 안의 폰에서 화면 가운데로 커지는 시간

    static readonly Color Dark = new Color32(45, 42, 58, 255);
    static readonly Color Gray = new Color32(130, 126, 140, 255);
    static readonly Color Accent = new Color32(120, 108, 200, 255);

    static readonly Color Line = new Color32(228, 226, 234, 255);
    static readonly Color Link = new Color32(40, 38, 52, 255);

    Canvas canvas;
    RectTransform phoneRoot, screen, listContent, threadContent, navBar, homeApps;
    GameObject lockPage, homePage, listPage, threadPage, browserPage, callPage, toastBox;
    GameObject dialPad;
    Text dialNumber, callHistory, missedCallNotice;
    const string TestPhoneNumber = "010-2847-5519";
    const string SoheuiNumber = "010-3952-7184";
    static string missedCallFrom;
    string builtAppsKey;

    // 인터넷 앱 (가상 브라우저)
    RectTransform browserContent;
    ScrollRect browserScroll;
    Text addressText;
    // 지나온 화면 (맨 뒤가 지금 화면). 뒤로 가기는 하나씩 꺼낸다. scroll 은 돌아왔을 때 보던 자리
    class BrowserView { public string kind, id; public float scroll = 1f; }
    readonly List<BrowserView> browserStack = new List<BrowserView>();
    Image messageBackground;
    readonly List<Image> statusIcons = new List<Image>();
    Text statusLeft, batteryText, lockTime, lockDate, myNumberText, threadTitle, toastText;
    ScrollRect threadScroll, listScroll;
    Font font;
    Sprite rounded, circle, ring;

    PhoneContent content;
    MonoBehaviour[] disabled;
    bool[] disabledWasEnabled;
    CursorLockMode prevLock;
    bool prevCursorVisible;
    Coroutine toastRoutine, zoomRoutine;
    RectTransform canvasRect;
    Image dimImg;
    CanvasGroup phoneGroup;
    Vector2 originPos;
    bool closing;
    System.Action onClosed;

    // 확대 모드 상태
    GameObject magnifyBar;
    RectTransform screenContent;   // 휴대폰 화면 속 내용 전체 (확대 모드에서 위아래로 움직임)
    float screenOffset;            // 내용을 아래로 내린 정도 (휴대폰 좌표, + 면 위쪽이 보임)
    CanvasGroup floatBtnGroup;
    RectTransform floatBtnRt;
    Text floatBtnLabel;
    bool magnifying;
    float magnify = 1f;
    float BaseScale => phoneHeightOnScreen / PH;

    // ------------------------------------------------------------ 열기 / 닫기

    public static PhoneUI Get()
    {
        if (Instance == null)
        {
            Instance = FindAnyObjectByType<PhoneUI>();
            if (Instance == null) Instance = new GameObject("PhoneUI").AddComponent<PhoneUI>();
        }
        return Instance;
    }

    AudioSource uiAudio;
    AudioClip pickupClip, inspectClip, backClip;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Build();
        canvas.gameObject.SetActive(false);
        pickupClip = Resources.Load<AudioClip>("ItemPickup");
        inspectClip = Resources.Load<AudioClip>("PhoneInspectTap");
        backClip = Resources.Load<AudioClip>("PhoneBackPress");
        uiAudio = gameObject.AddComponent<AudioSource>();
        uiAudio.playOnAwake = false;
        uiAudio.spatialBlend = 0f;
        TeamGameSoundSettings.Register(uiAudio);
    }

    // worldPoint: 방 안 휴대폰의 위치. 그 자리에서 화면 가운데로 커지며 열린다.
    public void Open(PhoneContent c, MonoBehaviour[] disableWhileOpen, Vector3 worldPoint, System.Action closed = null)
    {
        content = c;
        onClosed = closed;
        closing = false;
        statusLeft.text = c.carrier;
        batteryText.text = c.battery;
        bool lowBattery = int.TryParse(c.battery.Replace("%", "").Trim(), out int batteryLevel) && batteryLevel <= 20;
        bool showConnections = c.myNumber != SoheuiNumber && !lowBattery;
        foreach (var icon in statusIcons)
            if (icon.name == "icon_alarm" || icon.name == "icon_wifi")
                icon.gameObject.SetActive(showConnections);
        LayoutStatusBar(lowBattery);
        lockTime.text = c.clock;
        lockDate.text = c.date;
        myNumberText.text = c.myNumber == TestPhoneNumber ? "" : "내 번호  " + c.myNumber;
        missedCallNotice.text = c.myNumber == SoheuiNumber && missedCallFrom != null
            ? $"부재중 전화\n{missedCallFrom}"
            : "";
        BuildApps(c.apps);
        browserStack.Clear();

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
        magnifying = false;
        magnify = 1f;
        SetMagnifyUI(false);
        originPos = ScreenToCanvas(worldPoint);
        ShowLock();
        IsOpen = true;
        if (zoomRoutine != null) StopCoroutine(zoomRoutine);
        zoomRoutine = StartCoroutine(Zoom(true));
        if (pickupClip != null) uiAudio.PlayOneShot(pickupClip);
    }

    public void Close()
    {
        if (!IsOpen || closing) return;
        closing = true;
        PlayBackSound();
        if (magnifying) ExitMagnify();
        if (zoomRoutine != null) StopCoroutine(zoomRoutine);
        zoomRoutine = StartCoroutine(Zoom(false));   // 원래 자리로 작아지며 닫힘
    }

    void FinishClose()
    {
        canvas.gameObject.SetActive(false);
        for (int i = 0; i < disabled.Length; i++)
            if (disabled[i] != null) disabled[i].enabled = disabledWasEnabled[i];
        Cursor.lockState = prevLock;
        Cursor.visible = prevCursorVisible;
        IsOpen = false;
        closing = false;
        LastCloseFrame = Time.frameCount;
        onClosed?.Invoke();
    }

    void Update()
    {
        if (!IsOpen || !PhoneInput.EscDown()) return;
        if (magnifying)
        {
            PlayBackSound();
            ExitMagnify();
        }
        else Close();
    }

    // 방 안의 폰 위치(화면 좌표) → 캔버스 좌표
    Vector2 ScreenToCanvas(Vector3 worldPoint)
    {
        var cam = Camera.main;
        if (cam == null) return new Vector2(0, -400);
        Vector3 sp = cam.WorldToScreenPoint(worldPoint);
        if (sp.z < 0) return new Vector2(0, -400);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out var local);
        return local;
    }

    IEnumerator Zoom(bool opening)
    {
        float target = BaseScale;
        float small = target * 0.06f;
        phoneGroup.interactable = false;          // 움직이는 동안은 클릭 안 됨
        float from = opening ? 0f : 1f, to = opening ? 1f : 0f;
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, zoomDuration))
        {
            ApplyZoom(Mathf.SmoothStep(0, 1, Mathf.Lerp(from, to, t)), small, target);
            yield return null;
        }
        ApplyZoom(to, small, target);
        if (opening) phoneGroup.interactable = true;
        else FinishClose();
    }

    void ApplyZoom(float k, float small, float target)
    {
        phoneRoot.anchoredPosition = Vector2.Lerp(originPos, Vector2.zero, k);
        phoneRoot.localScale = Vector3.one * Mathf.Lerp(small, target, k);
        dimImg.color = new Color(0, 0, 0, 0.55f * k);
        floatBtnGroup.alpha = k;                      // 돋보기 버튼도 휴대폰과 같이 나타나고 사라진다
        floatBtnGroup.interactable = k > 0.99f;
        floatBtnGroup.blocksRaycasts = k > 0.99f;
    }

    // 상태 표시줄: 배터리 아이콘 바로 옆에 % 글자, 그 왼쪽으로 아이콘들을 붙여 놓는다.
    // 배터리가 적으면(20% 이하) 거의 빈 배터리 그림을 쓴다.
    Sprite fullBattery, lowBatterySprite;

    void LayoutStatusBar(bool lowBattery)
    {
        var battery = statusIcons.Find(i => i.name == "icon_battery");
        if (fullBattery == null) fullBattery = battery.sprite;
        if (lowBatterySprite == null) lowBatterySprite = Load("icon_battery_low");
        battery.sprite = lowBattery && lowBatterySprite != null ? lowBatterySprite : fullBattery;

        float right = battery.rectTransform.anchoredPosition.x - 6f;   // 배터리 아이콘 왼쪽 끝 바로 앞
        var textRt = batteryText.rectTransform;
        batteryText.alignment = TextAnchor.MiddleRight;
        textRt.anchoredPosition = new Vector2(right - textRt.sizeDelta.x, textRt.anchoredPosition.y);
        float x = right - Mathf.Min(textRt.sizeDelta.x, batteryText.preferredWidth) - 12f;
        foreach (var name in new[] { "icon_signal", "icon_wifi", "icon_alarm" })
        {
            var icon = statusIcons.Find(i => i.name == name);
            if (icon == null || !icon.gameObject.activeSelf) continue;
            var rt = icon.rectTransform;
            rt.anchoredPosition = new Vector2(x - rt.sizeDelta.x, rt.anchoredPosition.y);
            x -= rt.sizeDelta.x + 10f;
        }
    }

    // ------------------------------------------------------------ 확대 모드 (돋보기)

    void ToggleMagnify()
    {
        if (magnifying) ExitMagnify();
        else EnterMagnify();
    }

    // 확대: 휴대폰 가운데 부분만 보이게 크게 키우고 그 자리에 고정한다 (휴대폰 틀은 움직이지 않음).
    // 화면 속 내용(잠금·홈·문자 목록·대화 어느 화면이든)만 위아래로 스크롤된다.
    void EnterMagnify()
    {
        if (magnifying) return;
        magnifying = true;
        SetMagnifyUI(true);

        Vector2 canvasSize = canvasRect.rect.size;
        float fitWidth = canvasSize.x * 0.92f / (PW * BaseScale);
        magnify = Mathf.Max(1f, Mathf.Min(FixedMagnify, fitWidth));
        phoneRoot.localScale = Vector3.one * BaseScale * magnify;
        SetScreenOffset(0f);

        // 돋보기 버튼이 커진 휴대폰을 가리지 않게 휴대폰 오른쪽 바깥으로 옮긴다
        float phoneHalfW = PW * BaseScale * magnify * 0.5f;
        float x = Mathf.Min(phoneHalfW + FloatBtnSize * 0.5f + 30f, canvasSize.x * 0.5f - FloatBtnSize * 0.5f - 20f);
        floatBtnRt.anchoredPosition = new Vector2(x, FloatBtnY);
    }

    void ExitMagnify()
    {
        magnifying = false;
        magnify = 1f;
        phoneRoot.localScale = Vector3.one * BaseScale;
        SetScreenOffset(0f);
        SetMagnifyUI(false);
    }

    void SetMagnifyUI(bool on)
    {
        magnifyBar.SetActive(on);
        floatBtnLabel.text = on ? "축소하기" : "확대하기";
        floatBtnRt.anchoredPosition = new Vector2(FloatBtnX, FloatBtnY);   // 확대 중에는 EnterMagnify 가 옮긴다
    }

    // 화면 속 내용을 offset 만큼 아래로 내린다 (휴대폰 좌표). 확대 중이면 화면에 보이는 범위 안으로 제한
    void SetScreenOffset(float offset)
    {
        if (!magnifying) offset = 0f;
        else
        {
            // 03처럼 휴대폰 전체(틀 포함)를 위아래로 움직인다: 위쪽 끝 ~ 아래 버튼이 안내 막대 위에 보일 때까지
            float scale = BaseScale * magnify;
            float halfCanvas = canvasRect.rect.height * .5f;
            float halfPhone = PH * .5f;
            float showTop = halfPhone - halfCanvas / scale;
            float navBottom = SX + NavY + NavButtonSize;
            float showBottom = halfPhone - navBottom
                + (halfCanvas - MagnifyBarSpace - MagnifyBottomGap) / scale;
            offset = showBottom > showTop
                ? (showBottom + showTop) * .5f
                : Mathf.Clamp(offset, showBottom, showTop);
        }
        screenOffset = offset;
        phoneRoot.anchoredPosition = Vector2.down * (offset * BaseScale * magnify);
    }

    // 끌기: 손가락(마우스)을 따라 위아래로만
    void OnScreenDrag(PointerEventData e)
    {
        if (!magnifying) return;
        SetScreenOffset(screenOffset - e.delta.y / canvas.scaleFactor / (BaseScale * magnify));
    }

    // 휠: 위로 굴리면 위쪽 내용이 보인다
    void OnScreenWheel(PointerEventData e)
    {
        if (!magnifying || Mathf.Approximately(e.scrollDelta.y, 0f)) return;
        SetScreenOffset(screenOffset + Mathf.Sign(e.scrollDelta.y) * MagnifyWheelStep);
    }

    // 휴대폰 위에서의 끌기·휠을 받는다
    class DragScroll : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        public System.Action<PointerEventData> onDrag, onScroll;
        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e) => onDrag?.Invoke(e);
        public void OnScroll(PointerEventData e) => onScroll?.Invoke(e);
    }

    // 대화창 스크롤. 더 스크롤할 문자가 없는 쪽으로 끌면(휠을 굴리면) 화면 전체 스크롤로 넘긴다
    // → 대화창 안을 끌어도 위쪽 제목·아래쪽 버튼까지 이어서 볼 수 있다
    class NestedScrollRect : ScrollRect
    {
        bool toParent;

        // dy > 0: 손가락이 위로 (아래쪽 문자를 보려는 것)
        bool CanScroll(float dy)
        {
            if (content == null || viewport == null) return false;
            if (content.rect.height <= viewport.rect.height + 1f) return false;
            return dy > 0f ? verticalNormalizedPosition > 0.001f : verticalNormalizedPosition < 0.999f;
        }

        GameObject Parent => transform.parent != null ? transform.parent.gameObject : null;

        public override void OnBeginDrag(PointerEventData e)
        {
            toParent = !CanScroll(e.delta.y) && Parent != null;
            if (toParent) ExecuteEvents.ExecuteHierarchy(Parent, e, ExecuteEvents.beginDragHandler);
            else base.OnBeginDrag(e);
        }

        public override void OnDrag(PointerEventData e)
        {
            if (toParent) ExecuteEvents.ExecuteHierarchy(Parent, e, ExecuteEvents.dragHandler);
            else base.OnDrag(e);
        }

        public override void OnEndDrag(PointerEventData e)
        {
            if (toParent) ExecuteEvents.ExecuteHierarchy(Parent, e, ExecuteEvents.endDragHandler);
            else base.OnEndDrag(e);
            toParent = false;
        }

        public override void OnScroll(PointerEventData e)
        {
            if (!CanScroll(-e.scrollDelta.y) && Parent != null) ExecuteEvents.ExecuteHierarchy(Parent, e, ExecuteEvents.scrollHandler);
            else base.OnScroll(e);
        }
    }

    // ------------------------------------------------------------ 화면 전환

    void SetPage(GameObject page)
    {
        foreach (var p in new[] { lockPage, homePage, listPage, threadPage, browserPage, callPage }) p.SetActive(p == page);
        navBar.gameObject.SetActive(page != lockPage);
        bool showingMessages = page == listPage || page == threadPage || page == browserPage || page == callPage;
        messageBackground.gameObject.SetActive(showingMessages);
        Color statusColor = showingMessages ? (Color)new Color32(23, 24, 33, 255) : Color.white;
        statusLeft.color = batteryText.color = statusColor;
        foreach (var icon in statusIcons) icon.color = statusColor;
        statusLeft.text = page == lockPage ? content.carrier : content.clock;
    }

    void ShowLock() => SetPage(lockPage);
    void ShowHome() => SetPage(homePage);

    void Back()
    {
        if (browserPage.activeSelf) BrowserBack();
        else if (threadPage.activeSelf) BackToMessageList();
        else if (listPage.activeSelf || callPage.activeSelf)
        {
            PlayBackSound();
            ShowHome();
        }
        else Close();
    }

    void BackToMessageList()
    {
        PlayBackSound();
        ShowList();
    }

    void PlayBackSound()
    {
        if (backClip != null) uiAudio.PlayOneShot(backClip, 0.45f);
    }

    void BuildCallPage()
    {
        callPage = Page("CallPage");
        Txt(callPage.transform, "전화", 36, 114, 720, 64, 44, Dark, TextAnchor.MiddleLeft, true);
        callHistory = Txt(callPage.transform, "", 36, 230, 720, 160, 38, Dark, TextAnchor.UpperLeft, false);

        var pad = NewRect("DialPad", callPage.transform);
        Place(pad, 0, 0, SW, SH);
        dialPad = pad.gameObject;
        Txt(pad, "전화번호", 56, 222, 680, 60, 32, Gray, TextAnchor.MiddleCenter, false);
        dialNumber = Txt(pad, "", 56, 288, 680, 100, 56, Dark, TextAnchor.MiddleCenter, true);

        const string keys = "123456789 0";
        for (int i = 0; i < keys.Length; i++)
        {
            char digit = keys[i];
            if (digit == ' ') continue;
            var key = Img(pad, "Digit", 162 + i % 3 * 164, 420 + i / 3 * 146, 140, 120, rounded, Color.white, true);
            Txt(key.transform, digit.ToString(), 0, 0, 140, 120, 50, Dark, TextAnchor.MiddleCenter, true);
            Btn(key, () =>
            {
                if (dialNumber.text.Length < 11) dialNumber.text += digit;
            });
        }
        var erase = Img(pad, "Erase", 490, 858, 140, 120, rounded, Color.white, true);
        Txt(erase.transform, "⌫", 0, 0, 140, 120, 46, Dark, TextAnchor.MiddleCenter, false);
        Btn(erase, () =>
        {
            if (dialNumber.text.Length > 0)
                dialNumber.text = dialNumber.text.Substring(0, dialNumber.text.Length - 1);
        });
        var call = Img(pad, "Dial", 246, 1020, 300, 110, rounded, new Color32(39, 135, 88, 255), true);
        Txt(call.transform, "전화 걸기", 0, 0, 300, 110, 38, Color.white, TextAnchor.MiddleCenter, true);
        Btn(call, DialSoheui);
    }

    void OpenCalls()
    {
        bool isTestPhone = content.myNumber == TestPhoneNumber;
        if (!isTestPhone && content.myNumber != SoheuiNumber)
        {
            Toast("통화 기록이 없습니다");
            return;
        }

        dialPad.SetActive(isTestPhone);
        callHistory.gameObject.SetActive(!isTestPhone);
        callHistory.text = missedCallFrom == null ? "통화 기록이 없습니다" : $"부재중 전화\n{missedCallFrom}";
        dialNumber.text = "";
        SetPage(callPage);
    }

    void DialSoheui()
    {
        if (dialNumber.text != SoheuiNumber.Replace("-", ""))
        {
            Toast("연결할 수 없는 번호입니다");
            return;
        }

        missedCallFrom = content.myNumber;
        Toast("상대방이 전화를 받지 않습니다");
    }

    void ShowList()
    {
        bool returning = threadPage.activeSelf;
        float scroll = returning ? listScroll.verticalNormalizedPosition : 1f;
        Clear(listContent);
        for (int i = 0; i < content.conversations.Count; i++)
        {
            int index = i;
            var conv = content.conversations[i];
            var row = Img(listContent, "Row", 10, i * 174, 772, 160, rounded, Color.white, true);
            Btn(row, () => ShowThread(index));

            var avatar = Img(row.transform, "Avatar", 28, 37, 86, 86, circle, new Color32(196, 186, 232, 255));
            var initial = string.IsNullOrEmpty(conv.title) ? "?" : conv.title.Substring(0, 1);
            Txt(avatar.transform, initial, 0, 0, 86, 86, 37, Color.white, TextAnchor.MiddleCenter, true);

            Txt(row.transform, conv.title, 140, 24, 420, 51, 43, Dark, TextAnchor.MiddleLeft, true);
            var last = conv.messages.Count > 0 ? conv.messages[conv.messages.Count - 1] : null;
            if (last != null)
            {
                string body = (last.text ?? "").Replace('\n', ' ');
                if (conv.group && !last.sent && !string.IsNullOrEmpty(last.sender)) body = last.sender + ": " + body;
                string preview = body.Length > 21 ? body.Substring(0, 21) + "…" : body;
                var secondary = new Color32(40, 38, 50, 255);
                Txt(row.transform, preview, 140, 80, 602, 50, 34, secondary, TextAnchor.MiddleLeft, false);
                // 날짜가 따로 있으면 목록에는 날짜를 보여 준다 (지난 대화는 휴대폰도 날짜로 표시)
                string when = string.IsNullOrEmpty(last.date) ? last.time : ShortDate(last.date);
                Txt(row.transform, when, 546, 24, 198, 49, 33, secondary, TextAnchor.MiddleRight, false);
            }
        }
        listContent.sizeDelta = new Vector2(0, Mathf.Max(150, content.conversations.Count * 174));
        SetPage(listPage);
        Canvas.ForceUpdateCanvases();
        listScroll.StopMovement();
        listScroll.verticalNormalizedPosition = scroll;
    }

    void ShowThread(int index)
    {
        var conv = content.conversations[index];
        threadTitle.text = conv.title;
        SetPage(threadPage);
        FillBubbles(threadContent, conv, SW, 500f, 45, 29);
        Canvas.ForceUpdateCanvases();
        threadScroll.verticalNormalizedPosition = 0f;   // 최신 문자가 보이게 맨 아래로
    }

    // 대화 말풍선을 parent 안에 채운다. width: 칸 너비, maxTextW: 말풍선 안 글자 최대 너비
    void FillBubbles(RectTransform parent, PhoneConversation conv, float width, float maxTextW, int fontSize, int timeSize)
    {
        Clear(parent);
        float k = fontSize / 30f;                 // 휴대폰 화면(30) 기준 비율로 여백도 키운다
        float padX = 26f * k, padY = 18f * k, side = 28f * k;
        float y = 24f * k;
        string lastDate = null, lastSender = null;
        for (int i = 0; i < conv.messages.Count; i++)
        {
            var m = conv.messages[i];

            // 날짜가 바뀌면 가운데에 날짜 구분선
            if (!string.IsNullOrEmpty(m.date) && m.date != lastDate)
            {
                lastDate = m.date;
                lastSender = null;
                y += 10f * k;
                Img(parent, "DateLine", side, y + 22f * k, width - side * 2, 2, null, Line);
                string label = LongDate(m.date);
                float lw = label.Length * timeSize * 1.05f + 48f * k;
                var pill = Img(parent, "DatePill", (width - lw) / 2, y, lw, 46f * k, rounded, new Color32(218, 230, 238, 255));
                Txt(pill.transform, label, 0, 0, lw, 46f * k, timeSize, new Color32(100, 97, 112, 255), TextAnchor.MiddleCenter, false);
                y += 46f * k + 24f * k;
            }

            // 단톡방: 받은 문자 위에 보낸 사람 이름 (같은 사람이 이어서 보내면 한 번만)
            if (conv.group && !m.sent && !string.IsNullOrEmpty(m.sender) && m.sender != lastSender)
            {
                Txt(parent, m.sender, side + 6f * k, y, 400, timeSize * 1.5f, timeSize + 2, Dark, TextAnchor.UpperLeft, true);
                y += timeSize * 1.6f;
            }
            lastSender = m.sent ? null : m.sender;

            // 글자 크기를 먼저 재서 말풍선 크기를 정한다
            var bubble = Img(parent, "Bubble", 0, 0, 10, 10, rounded,
                             m.sent ? Accent : (Color)new Color32(236, 234, 242, 255), true);
            var t = Txt(bubble.transform, m.text, padX, padY, maxTextW, 10, fontSize,
                        m.sent ? Color.white : Dark, TextAnchor.UpperLeft, false);
            var gen = t.cachedTextGeneratorForLayout;
            float w = Mathf.Min(gen.GetPreferredWidth(m.text, t.GetGenerationSettings(Vector2.zero)) / t.pixelsPerUnit + 4f, maxTextW);
            float h = gen.GetPreferredHeight(m.text, t.GetGenerationSettings(new Vector2(w, 0))) / t.pixelsPerUnit;

            float bw = w + padX * 2, bh = h + padY * 2;
            float bx = m.sent ? width - side - bw : side;
            Place(bubble.rectTransform, bx, y, bw, bh);
            Place(t.rectTransform, padX, padY, w, h);

            // 같은 사람이 같은 분에 이어 보낸 문자는 마지막 것에만 시각을 단다 (실제 휴대폰처럼)
            var next = i + 1 < conv.messages.Count ? conv.messages[i + 1] : null;
            bool sameRun = next != null && !string.IsNullOrEmpty(m.date) && next.date == m.date &&
                           next.time == m.time && next.sent == m.sent && next.sender == m.sender;
            if (sameRun)
            {
                y += bh + 10f * k;
                continue;
            }
            Txt(parent, m.time, m.sent ? width - side - 300 : side, y + bh + 4, 300, timeSize * 1.5f, timeSize, new Color32(100, 97, 112, 255),
                m.sent ? TextAnchor.UpperRight : TextAnchor.UpperLeft, false);
            y += bh + timeSize * 2.4f;
        }
        parent.sizeDelta = new Vector2(0, y + 20);
    }

    static readonly string[] Weekdays = { "일", "월", "화", "수", "목", "금", "토" };

    static bool TryDate(string s, out System.DateTime d) =>
        System.DateTime.TryParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                                      System.Globalization.DateTimeStyles.None, out d);

    // "2026-10-22" → "2026년 10월 22일 목요일"
    static string LongDate(string s) =>
        TryDate(s, out var d) ? $"{d.Year}년 {d.Month}월 {d.Day}일 {Weekdays[(int)d.DayOfWeek]}요일" : s;

    // "2026-10-22" → "10월 22일"
    static string ShortDate(string s) => TryDate(s, out var d) ? $"{d.Month}월 {d.Day}일" : s;

    // "2026-10-22" → "10월 22일 (목)"
    static string DayHeader(string s) =>
        TryDate(s, out var d) ? $"{d.Month}월 {d.Day}일 ({Weekdays[(int)d.DayOfWeek]})" : s;

    void Toast(string message)
    {
        toastText.text = message;
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine());
    }

    IEnumerator ToastRoutine()
    {
        toastBox.SetActive(true);
        yield return new WaitForSecondsRealtime(1.6f);
        toastBox.SetActive(false);
    }

    // ------------------------------------------------------------ UI 만들기

    void Build()
    {
        font = GameFonts.Korean;
        rounded = MakeRoundedSprite(64, 24);
        circle = MakeRoundedSprite(64, 32);
        ring = MakeRingSprite(64, 9);
        EnsureEventSystem();

        var cgo = new GameObject("PhoneCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.GetComponent<Canvas>();
        canvasRect = (RectTransform)cgo.transform;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        canvas.pixelPerfect = true;
        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        // 뒤 배경을 어둡게 (클릭하면 닫힘)
        var dim = NewRect("Dim", cgo.transform);
        dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;
        dimImg = dim.gameObject.AddComponent<Image>();
        dimImg.color = new Color(0, 0, 0, 0.55f);
        Btn(dimImg, Close, playTap: false);

        // 휴대폰 본체
        phoneRoot = NewRect("Phone", cgo.transform);
        phoneRoot.anchorMin = phoneRoot.anchorMax = new Vector2(0.5f, 0.5f);
        phoneRoot.pivot = new Vector2(0.5f, 0.5f);
        phoneRoot.sizeDelta = new Vector2(PW, PH);
        phoneRoot.localScale = Vector3.one * BaseScale;
        phoneRoot.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);   // 휴대폰 위 클릭이 뒤로 새지 않게
        phoneGroup = phoneRoot.gameObject.AddComponent<CanvasGroup>();
        // 확대 모드에서 휴대폰 위 어디를 끌든(휠을 굴리든) 화면 내용이 위아래로 스크롤되게
        var scroller = phoneRoot.gameObject.AddComponent<DragScroll>();
        scroller.onDrag = OnScreenDrag;
        scroller.onScroll = OnScreenWheel;

        var wall = Img(phoneRoot, "Screen", SX, SX, SW, SH, Load("wallpaper"), Color.white, false);
        wall.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        // 배경화면: 03처럼 비율을 지키고 가운데를 잘라서 채운다 (늘어나지 않게)
        var wallpaperRect = NewRect("Wallpaper", wall.rectTransform);
        Place(wallpaperRect, 0, 0, SW, SH);
        var wallpaper = wallpaperRect.gameObject.AddComponent<RawImage>();
        wallpaper.raycastTarget = false;
        var wallpaperSprite = Load("wallpaper");
        if (wallpaperSprite != null)
        {
            wallpaper.texture = wallpaperSprite.texture;
            float aspect = wallpaper.texture.width / (float)wallpaper.texture.height, screenAspect = SW / SH;
            float cropW = Mathf.Min(1f, screenAspect / aspect), cropH = Mathf.Min(1f, aspect / screenAspect);
            wallpaper.uvRect = new Rect((1f - cropW) * .5f, (1f - cropH) * .5f, cropW, cropH);
        }
        messageBackground =Img(wall.rectTransform, "MessageBackground", 0, 0, SW, SH, null, new Color32(248, 247, 251, 255), false);
        messageBackground.gameObject.SetActive(false);
        // 화면에 보이는 모든 것(상태 표시줄·각 화면·아래 버튼)은 이 판 위에 올린다. 확대 모드에서는 이 판만 위아래로 움직인다
        screenContent = NewRect("ScreenContent", wall.rectTransform);
        Place(screenContent, 0, 0, SW, SH);
        screen = screenContent;

        // 상태 표시줄
        statusLeft = Txt(screen, "", 48, 38, 220, 55, 41, Color.white, TextAnchor.MiddleLeft, true);
        statusIcons.Add(Img(screen, "icon_alarm", 414, 48.5f, 34, 34, Load("icon_alarm"), Color.white));
        statusIcons.Add(Img(screen, "icon_wifi", 459, 45.5f, 52, 40,
            Resources.Load<Sprite>("PortablePhoneUI/ref_icon_wifi"), Color.white));
        statusIcons.Add(Img(screen, "icon_signal", 520, 42.5f, 56, 46,
            Resources.Load<Sprite>("PortablePhoneUI/ref_icon_signal"), Color.white));
        batteryText = Txt(screen, "", 587, 38, 94, 55, 38, Color.white, TextAnchor.MiddleLeft, true);
        statusIcons.Add(Img(screen, "icon_battery", 684, 45, 76, 41,
            Resources.Load<Sprite>("PortablePhoneUI/ref_icon_battery"), Color.white));

        // 잠금 화면: 아무 데나 누르면 홈으로
        lockPage = Page("LockPage");
        Btn(Img(lockPage.transform, "TapArea", 0, 100, SW, SH - 100, null, new Color(0, 0, 0, 0), false), ShowHome);
        statusIcons.Add(Img(lockPage.transform, "Lock", 378, 188, 36, 36, Load("icon_lock"), Color.white));
        lockTime = Txt(lockPage.transform, "", 0, 268, SW, 240, 190, Color.white, TextAnchor.MiddleCenter, false);
        lockDate = Txt(lockPage.transform, "", 0, DateY, SW, 70, 40, Color.white, TextAnchor.MiddleCenter, true);
        missedCallNotice = Txt(lockPage.transform, "", 56, 675, SW - 112, 160, 42, Color.white, TextAnchor.MiddleCenter, true);
        statusIcons.Add(Img(lockPage.transform, "SwipeUp", 364, 1318, 64, 64, Load("icon_swipe_up"), Color.white));

        // 홈 화면: 앱 네 개
        homePage = Page("HomePage");
        Img(homePage.transform, "Dot1", 382, AppY - 42, 12, 12, circle, new Color32(90, 84, 110, 220));
        Img(homePage.transform, "Dot2", 400, AppY - 42, 12, 12, circle, new Color32(90, 84, 110, 90));
        // 앱 아이콘은 폰마다 다를 수 있어 Open 때 BuildApps 가 채운다
        homeApps = NewRect("Apps", homePage.transform);
        Place(homeApps, 0, 0, SW, SH);

        // 메시지 목록
        listPage = Page("MessageList");
        var listPanel = NewRect("Panel", listPage.transform);
        Place(listPanel, 0, 92, SW, SH - 92 - 200);
        Txt(listPanel.transform, "메시지", 42, 14, 400, 78, 51, Dark, TextAnchor.MiddleLeft, true);
        myNumberText = Txt(listPanel.transform, "", 38, 84, 600, 36, 24, Gray, TextAnchor.MiddleLeft, false);
        var listViewport = NewRect("Viewport", listPanel.transform);
        Place(listViewport, 0, 140, SW, SH - 92 - 200 - 140 - 12);
        listViewport.gameObject.AddComponent<RectMask2D>();
        listViewport.gameObject.AddComponent<Image>().color = Color.clear;
        listContent = NewRect("List", listViewport);
        listContent.anchorMin = new Vector2(0, 1); listContent.anchorMax = new Vector2(1, 1);
        listContent.pivot = new Vector2(.5f, 1); listContent.anchoredPosition = Vector2.zero;
        listScroll = listViewport.gameObject.AddComponent<NestedScrollRect>();
        listScroll.viewport = listViewport; listScroll.content = listContent;
        listScroll.horizontal = false; listScroll.scrollSensitivity = 30f;

        // 대화 화면
        threadPage = Page("MessageThread");
        var threadPanel = NewRect("Panel", threadPage.transform);
        Place(threadPanel, 0, 92, SW, SH - 92 - 200);
        var backText = Txt(threadPanel.transform, "‹", 14, 8, 70, 80, 64, Dark, TextAnchor.MiddleCenter, false);
        backText.raycastTarget = true;
        Btn(backText, BackToMessageList, playTap: false);
        threadTitle = Txt(threadPanel.transform, "", 88, 18, 640, 60, 43, Dark, TextAnchor.MiddleLeft, true);

        var viewport = NewRect("Viewport", threadPanel.transform);
        Place(viewport, 0, 100, SW, SH - 92 - 200 - 110);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);   // 스크롤 드래그 받기
        threadContent = NewRect("Content", viewport);
        threadContent.anchorMin = new Vector2(0, 1); threadContent.anchorMax = new Vector2(1, 1);
        threadContent.pivot = new Vector2(0.5f, 1); threadContent.anchoredPosition = Vector2.zero;
        threadScroll = viewport.gameObject.AddComponent<NestedScrollRect>();   // 끝까지 스크롤하면 화면 전체 스크롤로 넘김
        threadScroll.viewport = viewport; threadScroll.content = threadContent;
        threadScroll.horizontal = false; threadScroll.scrollSensitivity = 30f;

        BuildBrowserPage();
        BuildCallPage();

        // 아래 내비게이션 버튼
        navBar = NewRect("NavBar", screen);
        Place(navBar, 0, 0, SW, SH);
        AddNavButton("nav_recent", 168, () => Toast("최근 실행한 앱이 없습니다"));
        AddNavButton("nav_home", 364, ShowHome);
        AddNavButton("nav_back", 560, Back, playTap: false);

        // 토스트 (잠깐 뜨는 안내 문구)
        const float toastWidth = 568f, toastHeight = 84f;
        var tb = Img(screen, "Toast", (SW - toastWidth) * 0.5f, AppY - toastHeight - 14f, toastWidth, toastHeight, rounded,
                     new Color32(42, 39, 49, 248));
        toastText = Txt(tb.transform, "", 18, 0, toastWidth - 36f, toastHeight, 37, Color.white, TextAnchor.MiddleCenter, false);
        toastBox = tb.gameObject;
        toastBox.SetActive(false);

        // 맨 위에 테두리
        Img(phoneRoot, "Frame", 0, 0, PW, PH, Load("phone_frame"), Color.white);

        BuildMagnifyUI(cgo.transform);
    }

    // ------------------------------------------------------------ 홈 화면 앱

    static readonly string[] DefaultApps = { "phone", "message", "internet", "gallery" };

    // 폰마다 앱 목록이 다를 수 있다. 목록이 바뀌었을 때만 다시 만든다 (열 때마다 중복 생성하지 않음)
    void BuildApps(List<string> ids)
    {
        var list = ids == null || ids.Count == 0 ? new List<string>(DefaultApps) : ids;
        string key = string.Join(",", list);
        if (key == builtAppsKey) return;
        builtAppsKey = key;
        Clear(homeApps);

        // 03처럼 가운데 정렬 (네 개 이하면 크게, 다섯 개면 조금 작게)
        int n = list.Count;
        float size = n <= 4 ? 145f : 112f;
        float spacing = n <= 4 ? 32f : 24f;
        float step = size + spacing;
        float x0 = (SW - n * size - (n - 1) * spacing) * 0.5f;
        for (int k = 0; k < n; k++)
        {
            string id = list[k];
            float x = x0 + k * step, y = AppY + (145f - size) / 2f;
            Image icon;
            UnityAction action;
            switch (id)
            {
                case "phone":
                    icon = Img(homeApps, "app_phone", x, y, size, size,
                        LoadHomeIcon("app_phone"), Color.white, true);
                    action = OpenCalls;
                    break;
                case "message":  icon = AppIcon("app_message", x, y, size); action = ShowList; break;
                case "internet": icon = AppIcon("app_internet", x, y, size); action = OpenBrowser; break;
                case "gallery":  icon = AppIcon("app_gallery", x, y, size); action = () => Toast("저장된 사진이 없습니다"); break;
                case "settings": icon = SettingsIcon(x, y, size); action = () => Toast("설정을 변경할 수 없습니다"); break;
                default:
                    Debug.LogWarning($"[PhoneUI] 알 수 없는 앱 '{id}'");
                    continue;
            }
            Btn(icon, action);
        }
    }

    Image AppIcon(string sprite, float x, float y, float size) =>
        Img(homeApps, sprite, x, y, size, size, LoadHomeIcon(sprite), Color.white, true);

    static Sprite LoadHomeIcon(string name) => Resources.Load<Sprite>("PortablePhoneUI/ref_" + name);

    // 설정 앱: 그림 파일이 없어 코드로 톱니바퀴를 그린다
    Image SettingsIcon(float x, float y, float size)
    {
        var bg = Img(homeApps, "app_settings", x, y, size, size, rounded, new Color32(118, 116, 132, 255), true);
        float c = size / 2f;
        for (int t = 0; t < 8; t++)
        {
            float a = t * 45f * Mathf.Deg2Rad;
            var tooth = NewRect("Tooth", bg.transform);
            tooth.anchorMin = tooth.anchorMax = new Vector2(0, 1);
            tooth.pivot = new Vector2(0.5f, 0.5f);
            tooth.sizeDelta = new Vector2(size * 0.13f, size * 0.13f);
            tooth.anchoredPosition = new Vector2(c + Mathf.Cos(a) * size * 0.27f, -c + Mathf.Sin(a) * size * 0.27f);
            tooth.localRotation = Quaternion.Euler(0, 0, t * 45f);
            var ti = tooth.gameObject.AddComponent<Image>();
            ti.color = Color.white;
            ti.raycastTarget = false;
        }
        Img(bg.transform, "Wheel", c - size * 0.27f, c - size * 0.27f, size * 0.54f, size * 0.54f, circle, Color.white);
        Img(bg.transform, "Hole", c - size * 0.12f, c - size * 0.12f, size * 0.24f, size * 0.24f, circle, new Color32(118, 116, 132, 255));
        return bg;
    }

    // ------------------------------------------------------------ 인터넷 앱 (가상 브라우저)

    void BuildBrowserPage()
    {
        browserPage = Page("Browser");
        var panel = NewRect("Panel", browserPage.transform);
        float panelH = SH - 92 - 200;
        Place(panel, 0, 92, SW, panelH);

        // 위쪽 도구 막대: 뒤로 / 주소창 / 홈 / 방문 기록
        ToolButton(panel, 12f, "뒤로", Load("nav_back"), BrowserBack, playTap: false);
        var field = Img(panel, "Address", 104, 12, 468, 72, rounded, new Color32(236, 234, 242, 255), true);
        Btn(field, () => Toast("네트워크에 연결되어 있지 않습니다"));
        addressText = Txt(field.transform, "", 26, 0, 468 - 52, 72, 24, Gray, TextAnchor.MiddleLeft, false);
        ToolButton(panel, 584f, "홈", Load("nav_home"), () => BrowserGo("home", null));
        var history = ToolButton(panel, 676f, "기록", ring, () => BrowserGo("history", null));
        ClockHands(history.rectTransform, 50f);
        Img(panel, "ToolbarLine", 0, 98, SW, 2, null, Line);

        var viewport = NewRect("Viewport", panel);
        Place(viewport, 0, 100, SW, panelH - 100);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);   // 스크롤 드래그 받기
        browserContent = NewRect("Content", viewport);
        browserContent.anchorMin = new Vector2(0, 1); browserContent.anchorMax = new Vector2(1, 1);
        browserContent.pivot = new Vector2(0.5f, 1); browserContent.anchoredPosition = Vector2.zero;
        browserScroll = viewport.gameObject.AddComponent<NestedScrollRect>();
        browserScroll.viewport = viewport; browserScroll.content = browserContent;
        browserScroll.horizontal = false; browserScroll.scrollSensitivity = 40f;
    }

    // 아이콘 + 아래 작은 글씨 버튼 (도구 막대 한 칸: 너비 80)
    Image ToolButton(RectTransform parent, float x, string label, Sprite sprite, UnityAction action, bool playTap = true)
    {
        var hit = Img(parent, label, x, 0, 80, 96, null, new Color(0, 0, 0, 0), true);
        Btn(hit, action, playTap);
        var icon = Img(hit.transform, "Icon", 15, 8, 50, 50, sprite, Dark);
        Txt(hit.transform, label, 0, 62, 80, 28, 18, Gray, TextAnchor.MiddleCenter, false);
        return icon;
    }

    // 방문 기록 아이콘: 동그라미(ring) 안에 시계 바늘 두 개
    void ClockHands(RectTransform face, float size)
    {
        for (int k = 0; k < 2; k++)
        {
            var hand = NewRect("Hand", face);
            hand.anchorMin = hand.anchorMax = new Vector2(0.5f, 0.5f);
            hand.pivot = new Vector2(0.5f, 0f);
            hand.sizeDelta = new Vector2(5f, size * (k == 0 ? 0.3f : 0.22f));
            hand.anchoredPosition = Vector2.zero;
            hand.localRotation = Quaternion.Euler(0, 0, k == 0 ? 0f : -90f);
            var img = hand.gameObject.AddComponent<Image>();
            img.color = Dark;
            img.raycastTarget = false;
        }
    }

    void OpenBrowser()
    {
        if (content.browser == null) { Toast("인터넷에 연결할 수 없습니다"); return; }
        if (browserStack.Count == 0) browserStack.Add(new BrowserView { kind = "home" });
        SetPage(browserPage);
        RenderBrowser(true);
    }

    // 새 화면으로 이동 (지금 화면은 뒤로 가기용으로 남겨 둔다)
    void BrowserGo(string kind, string id)
    {
        var top = browserStack.Count > 0 ? browserStack[browserStack.Count - 1] : null;
        if (top != null && top.kind == kind && top.id == id)
        {
            browserScroll.StopMovement();
            browserScroll.verticalNormalizedPosition = 1f;   // 같은 화면이면 맨 위로만
            return;
        }
        if (top != null) top.scroll = browserScroll.verticalNormalizedPosition;
        browserStack.Add(new BrowserView { kind = kind, id = id });
        RenderBrowser(false);
    }

    // 바로 이전 화면으로. 브라우저 첫 화면에서 누르면 휴대폰 홈 화면으로 나간다
    void BrowserBack()
    {
        PlayBackSound();
        if (browserStack.Count <= 1)
        {
            browserStack.Clear();
            ShowHome();
            return;
        }
        browserStack.RemoveAt(browserStack.Count - 1);
        RenderBrowser(true);
    }

    void RenderBrowser(bool restoreScroll)
    {
        var view = browserStack[browserStack.Count - 1];
        Clear(browserContent);
        float h;
        switch (view.kind)
        {
            case "history": h = RenderHistory(); break;
            case "article": h = RenderArticle(content.browser.FindArticle(view.id)); break;
            case "search":
            case "page": h = RenderUnavailable(FindEntry(view.id)); break;
            default: h = RenderBrowserHome(); break;
        }
        browserContent.sizeDelta = new Vector2(0, h);
        Canvas.ForceUpdateCanvases();
        browserScroll.StopMovement();
        browserScroll.verticalNormalizedPosition = restoreScroll ? view.scroll : 1f;
    }

    BrowserHistoryEntry FindEntry(string id)
    {
        foreach (var e in content.browser.history.entries) if (e.id == id) return e;
        return null;
    }

    void SetAddress(string url)
    {
        url = url ?? "";
        addressText.text = url.Length > 30 ? url.Substring(0, 30) + "…" : url;
    }

    // 브라우저 첫 화면: 평범한 검색 포털
    float RenderBrowserHome()
    {
        var hist = content.browser.history;
        SetAddress(hist.homeUrl);
        var p = browserContent;
        float y = 70;
        Txt(p, hist.homeTitle, 0, y, SW, 100, 76, Accent, TextAnchor.MiddleCenter, true);
        y += 130;
        var box = Img(p, "SearchBox", 48, y, SW - 96, 88, rounded, new Color32(242, 241, 247, 255), true);
        Btn(box, () => Toast("네트워크에 연결되어 있지 않습니다"));
        Txt(box.transform, "검색어를 입력하세요", 34, 0, SW - 200, 88, 28, Gray, TextAnchor.MiddleLeft, false);
        Img(box.transform, "Lens", SW - 96 - 70, 24, 40, 40, ring, Accent);
        y += 128;

        if (!string.IsNullOrEmpty(hist.homeWeather))
        {
            var card = Img(p, "Weather", 48, y, SW - 96, 92, rounded, new Color32(234, 240, 250, 255));
            Txt(card.transform, hist.homeWeather, 34, 0, SW - 160, 92, 28, Dark, TextAnchor.MiddleLeft, false);
            y += 128;
        }

        if (hist.homeHeadlines != null && hist.homeHeadlines.Count > 0)
        {
            Txt(p, "많이 본 뉴스", 48, y, 500, 50, 30, Dark, TextAnchor.MiddleLeft, true);
            y += 66;
            for (int i = 0; i < hist.homeHeadlines.Count; i++)
            {
                float top = y;
                var row = Img(p, "Headline", 0, top, SW, 10, null, new Color(0, 0, 0, 0), true);
                Btn(row, () => Toast("네트워크에 연결되어 있지 않습니다"));
                Txt(p, (i + 1).ToString(), 48, top + 16, 40, 40, 28, Accent, TextAnchor.UpperLeft, true);
                Para(p, hist.homeHeadlines[i], 96, top + 16, SW - 96 - 48, 28, Link, false, out float th);
                float rh = th + 32;
                Place(row.rectTransform, 0, top, SW, rh);
                Img(p, "Line", 48, top + rh - 1, SW - 96, 1, null, Line);
                y += rh;
            }
        }
        y += 50;
        Txt(p, hist.homeTitle + "  ·  이용약관  ·  개인정보처리방침", 0, y, SW, 40, 20, Gray, TextAnchor.MiddleCenter, false);
        return y + 90;
    }

    // 방문 기록: 날짜별, 최신이 위. 검색어와 방문한 페이지를 아이콘으로 구분한다 (어느 항목도 따로 강조하지 않음)
    float RenderHistory()
    {
        SetAddress("기록");
        var p = browserContent;
        float y = 26;
        Txt(p, "방문 기록", 36, y, 500, 60, 40, Dark, TextAnchor.MiddleLeft, true);
        y += 80;

        var entries = new List<BrowserHistoryEntry>(content.browser.history.entries);
        entries.Sort((a, b) =>
        {
            int d = string.CompareOrdinal(b.date, a.date);
            return d != 0 ? d : string.CompareOrdinal(b.time, a.time);
        });

        string lastDate = null;
        float textX = 190, textW = SW - 190 - 36;
        foreach (var e in entries)
        {
            if (e.date != lastDate)
            {
                lastDate = e.date;
                y += 16;
                Txt(p, DayHeader(e.date), 36, y, 500, 44, 26, Gray, TextAnchor.MiddleLeft, true);
                y += 56;
            }

            float top = y;
            var row = Img(p, "Entry", 0, top, SW, 10, null, new Color(0, 0, 0, 0), true);
            var entry = e;
            Btn(row, () => OpenHistoryEntry(entry));

            Txt(p, e.time, 36, top + 16, 90, 36, 24, Gray, TextAnchor.UpperLeft, false);
            if (e.IsSearch) Img(p, "SearchIcon", 132, top + 14, 38, 38, ring, Gray);
            else
            {
                var fav = Img(p, "Favicon", 130, top + 12, 42, 42, circle, new Color32(214, 210, 228, 255));
                Txt(fav.transform, SiteLetter(e.url), 0, 0, 42, 42, 22, Dark, TextAnchor.MiddleCenter, true);
            }
            Para(p, e.title, textX, top + 14, textW, 28, Link, false, out float th);
            string sub = e.IsSearch ? "검색" : e.url ?? "";
            if (sub.Length > 38) sub = sub.Substring(0, 38) + "…";
            Txt(p, sub, textX, top + 14 + th + 4, textW, 30, 20, Gray, TextAnchor.UpperLeft, false);

            float rh = th + 4 + 30 + 26;
            Place(row.rectTransform, 0, top, SW, rh);
            Img(p, "Line", textX, top + rh - 1, textW, 1, null, Line);
            y += rh;
        }
        return y + 60;
    }

    void OpenHistoryEntry(BrowserHistoryEntry e)
    {
        if (e.IsSearch) BrowserGo("search", e.id);
        else if (content.browser.FindArticle(e.pageId) != null) BrowserGo("article", e.pageId);
        else BrowserGo("page", e.id);
    }

    static string SiteLetter(string url)
    {
        if (string.IsNullOrEmpty(url)) return "·";
        string host = url;
        int slash = host.IndexOf('/');
        if (slash >= 0) host = host.Substring(0, slash);
        var parts = host.Split('.');
        string name = parts.Length >= 2 && (parts[0] == "m" || parts[0] == "www") ? parts[1] : parts[0];
        return name.Length > 0 ? name.Substring(0, 1).ToUpperInvariant() : "·";
    }

    // 오프라인이라 불러올 수 없는 검색 결과 / 페이지
    float RenderUnavailable(BrowserHistoryEntry e)
    {
        var p = browserContent;
        float y = 40;
        if (e == null) { SetAddress(""); return 400; }
        if (e.IsSearch)
        {
            SetAddress(e.url);
            var box = Img(p, "SearchBox", 36, y, SW - 72, 84, rounded, new Color32(242, 241, 247, 255));
            Txt(box.transform, e.title, 30, 0, SW - 150, 84, 28, Dark, TextAnchor.MiddleLeft, false);
            y += 120;
        }
        else
        {
            SetAddress(e.url);
            Para(p, e.title, 36, y, SW - 72, 32, Dark, true, out float th);
            y += th + 40;
        }
        y += 120;
        Txt(p, e.IsSearch ? "검색 결과를 불러올 수 없습니다" : "페이지를 불러올 수 없습니다",
            0, y, SW, 50, 30, Dark, TextAnchor.MiddleCenter, true);
        y += 64;
        Txt(p, "네트워크 연결 상태를 확인해 주세요.", 0, y, SW, 40, 24, Gray, TextAnchor.MiddleCenter, false);
        return y + 200;
    }

    // 저장된 기사 페이지 (모바일 뉴스 화면처럼). 어떤 문장도 따로 강조하지 않는다
    float RenderArticle(NewsArticle a)
    {
        var p = browserContent;
        if (a == null) { SetAddress(""); return 400; }
        SetAddress(a.url);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        float x = 40, w = SW - 80, y = 26;

        Txt(p, a.press, x, y, w, 50, 34, Dark, TextAnchor.MiddleLeft, true);
        y += 64;
        Img(p, "Line", 0, y, SW, 2, null, Dark);
        y += 26;
        Txt(p, a.category, x, y, w, 34, 22, Accent, TextAnchor.MiddleLeft, true);
        y += 46;
        Para(p, a.title, x, y, w, 40, Dark, true, out float h, 1.1f);
        y += h + 22;
        Txt(p, $"{a.reporter}   ·   {a.publishedAt}", x, y, w, 32, 21, Gray, TextAnchor.MiddleLeft, false);
        y += 50;
        Img(p, "Line", x, y, w, 1, null, Line);
        y += 36;

        foreach (var para in a.paragraphs)
        {
            Para(p, para, x, y, w, 29, new Color32(44, 42, 54, 255), false, out h, 1.35f);
            y += h + 34;
        }

        y += 10;
        Img(p, "Line", x, y, w, 1, null, Line);
        y += 28;
        Pill(p, x, y, 210, $"좋아요 {a.likes.ToString("N0", inv)}", null);
        Pill(p, x + 226, y, 190, $"댓글 {a.commentCount.ToString("N0", inv)}", null);
        Pill(p, x + 432, y, 130, "공유", () => Toast("공유할 수 없습니다"));
        y += 100;

        Txt(p, $"댓글 {a.commentCount.ToString("N0", inv)}", x, y, w, 46, 30, Dark, TextAnchor.MiddleLeft, true);
        y += 66;
        Img(p, "Line", x, y, w, 1, null, Line);
        y += 20;
        foreach (var c in a.comments)
        {
            Txt(p, c.nickname, x, y, w * 0.6f, 36, 24, Dark, TextAnchor.MiddleLeft, true);
            Txt(p, c.time, x, y, w, 36, 20, Gray, TextAnchor.MiddleRight, false);
            y += 44;
            Para(p, c.text, x, y, w, 27, new Color32(50, 48, 60, 255), false, out h, 1.2f);
            y += h + 12;
            Txt(p, $"공감 {c.likes.ToString("N0", inv)}", x, y, w, 30, 20, Gray, TextAnchor.MiddleLeft, false);
            y += 46;
            Img(p, "Line", x, y, w, 1, null, Line);
            y += 22;
        }
        int rest = a.commentCount - a.comments.Count;
        if (rest > 0)
        {
            Pill(p, x, y + 10, w, $"댓글 더보기 ({rest.ToString("N0", inv)})", () => Toast("댓글을 더 불러올 수 없습니다"));
            y += 100;
        }
        return y + 60;
    }

    void Pill(RectTransform p, float x, float y, float w, string label, UnityAction action)
    {
        var pill = Img(p, "Pill", x, y, w, 64, rounded, new Color32(242, 241, 247, 255), action != null);
        Txt(pill.transform, label, 0, 0, w, 64, 24, Dark, TextAnchor.MiddleCenter, false);
        if (action != null) Btn(pill, action);
    }

    // 여러 줄 글: 실제 높이를 재서 그만큼 자리를 잡는다
    Text Para(RectTransform parent, string s, float x, float y, float w, int size, Color color, bool bold,
              out float height, float lineSpacing = 1f)
    {
        var t = Txt(parent, s, x, y, w, 10, size, color, TextAnchor.UpperLeft, bold);
        t.lineSpacing = lineSpacing;
        var gen = t.cachedTextGeneratorForLayout;
        height = Mathf.Ceil(gen.GetPreferredHeight(s, t.GetGenerationSettings(new Vector2(w, 0))) / t.pixelsPerUnit) + 2f;
        Place(t.rectTransform, x, y, w, height);
        return t;
    }

    void AddNavButton(string icon, float x, UnityAction action, bool playTap = true)
    {
        var image = Img(navBar, icon, x, NavY, NavButtonSize, NavButtonSize, Load(icon), Color.white, true);
        Btn(image, action, playTap);

        // Keep the press and drag on the button so a small touch wobble does not cancel the click.
        var drag = image.gameObject.AddComponent<DragScroll>();
        drag.onScroll = OnScreenWheel;
        drag.onDrag = e =>
        {
            float threshold = 12f * canvas.scaleFactor;
            if (e.eligibleForClick && (e.position - e.pressPosition).sqrMagnitude < threshold * threshold) return;
            e.eligibleForClick = false;
            OnScreenDrag(e);
        };
    }

    // 확대 모드 UI: 휴대폰 옆에 떠 있는 돋보기 버튼, 아래쪽 안내 막대
    // (모두 휴대폰 밖에 있어서 휴대폰을 확대해도 크기와 자리가 그대로)
    void BuildMagnifyUI(Transform canvasRoot)
    {
        // 공중에 떠 있는 돋보기 버튼 (휴대폰 오른쪽 위)
        var btnRt = floatBtnRt = NewRect("FloatingMagnifier", canvasRoot);
        btnRt.anchorMin = btnRt.anchorMax = new Vector2(0.5f, 0.5f);
        btnRt.pivot = new Vector2(0.5f, 0.5f);
        btnRt.anchoredPosition = new Vector2(FloatBtnX, FloatBtnY);
        btnRt.sizeDelta = new Vector2(FloatBtnSize, FloatBtnSize + 40);
        floatBtnGroup = btnRt.gameObject.AddComponent<CanvasGroup>();
        Btn(Magnifier(btnRt, 0, 0, FloatBtnSize, Accent), ToggleMagnify);
        floatBtnLabel = Txt(btnRt, "확대하기", -20, FloatBtnSize + 6, FloatBtnSize + 40, 34, 26, Color.white, TextAnchor.MiddleCenter, false);
        floatBtnLabel.horizontalOverflow = HorizontalWrapMode.Overflow;

        var barRt = NewRect("MagnifyBar", canvasRoot);
        barRt.anchorMin = barRt.anchorMax = new Vector2(0.5f, 0f);
        barRt.pivot = new Vector2(0.5f, 0f);
        barRt.anchoredPosition = new Vector2(0, 30);
        barRt.sizeDelta = new Vector2(760, 84);
        var bar = barRt.gameObject.AddComponent<Image>();
        bar.sprite = rounded; bar.type = Image.Type.Sliced;
        bar.color = new Color(0.12f, 0.11f, 0.16f, 0.9f);
        bar.raycastTarget = false;
        magnifyBar = barRt.gameObject;

        Txt(barRt, "화면을 위아래로 끌어서 보기     돋보기 · Esc: 끝내기", 0, 0, 760, 84, 26, Color.white, TextAnchor.MiddleCenter, false);

        SetMagnifyUI(false);
    }

    // 돋보기 아이콘 (동그란 바탕 + 렌즈 테 + 손잡이). 반환한 Image 에 버튼을 붙인다.
    Image Magnifier(Transform parent, float x, float y, float size, Color color)
    {
        var root = Img(parent, "Magnifier", x, y, size, size, circle, color, true);
        float lens = size * 0.46f;
        Img(root.transform, "Lens", size * 0.16f, size * 0.14f, lens, lens, ring, Color.white);
        var handle = NewRect("Handle", root.transform);
        handle.anchorMin = handle.anchorMax = new Vector2(0, 1);
        handle.pivot = new Vector2(0.5f, 0.5f);
        handle.sizeDelta = new Vector2(size * 0.24f, size * 0.09f);
        handle.anchoredPosition = new Vector2(size * 0.66f, -size * 0.64f);
        handle.localRotation = Quaternion.Euler(0, 0, -45f);
        var h = handle.gameObject.AddComponent<Image>();
        h.color = Color.white;
        h.raycastTarget = false;
        return root;
    }

    // ------------------------------------------------------------ 도우미

    GameObject Page(string name)
    {
        var rt = NewRect(name, screen);
        Place(rt, 0, 0, SW, SH);
        rt.SetSiblingIndex(screen.childCount - 1);
        return rt.gameObject;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // 부모의 왼쪽 위를 (0,0)으로 하는 픽셀 좌표로 배치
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

    void Btn(Graphic target, UnityAction action, bool playTap = true)
    {
        target.raycastTarget = true;
        var b = target.gameObject.AddComponent<Button>();
        b.targetGraphic = target;
        b.onClick.AddListener(() =>
        {
            if (playTap && inspectClip != null) uiAudio.PlayOneShot(inspectClip, 0.25f);
            action();
        });
    }

    static void Clear(RectTransform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--) Destroy(parent.GetChild(i).gameObject);
    }

    static Sprite Load(string name)
    {
        var s = Resources.Load<Sprite>(SpriteFolder + name);
        if (s != null) return s;
        // Sprite로 설정이 안 된 이미지라도 쓸 수 있게 직접 Sprite로 만든다
        var tex = Resources.Load<Texture2D>(SpriteFolder + name);
        if (tex != null)
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        Debug.LogError($"[PhoneUI] Resources/PhoneUI/{name}.png 을 찾을 수 없습니다.");
        return null;
    }

    // 둥근 사각형/원 스프라이트를 코드로 만든다 (말풍선, 목록 칸, 프로필 동그라미)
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
                byte a = (byte)(Mathf.Clamp01(radius - dist + 0.5f) * 255);
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        int border = Mathf.Min(radius, size / 2 - 1);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }

    // 가운데가 뚫린 동그라미 (돋보기 렌즈 테두리)
    static Sprite MakeRingSprite(int size, float thickness)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float r = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float outer = Mathf.Clamp01(r - d + 0.5f);
                float inner = Mathf.Clamp01(d - (r - thickness) + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(outer * inner * 255));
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
