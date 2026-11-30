using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// TeamGame의 사건 메뉴와 사건보고서 뷰어.
/// </summary>
public partial class CaseReportHUD : MonoBehaviour
{
    [SerializeField] Texture2D icon;
    [SerializeField] Texture2D report;
    [SerializeField] float reportScreenFraction = 0.9f;

    static CaseReportHUD activeHud;
    public static bool IsOpen => activeHud && activeHud.isActiveAndEnabled &&
        (activeHud.viewer.activeSelf || activeHud.deduction.IsOpen);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { activeHud = null; }

    internal static bool ContainsFolder(Vector2 position) => activeHud && activeHud.folders?.Contains(position) == true;

    GameObject viewer;
    FirstPersonWalker walker;
    Canvas controls;
    DeductionEntryUI folders;
    DeductionManager deduction;
    bool controlsPaused;

    void Start()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        var root = new GameObject("CaseReportCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 300;
        canvas.pixelPerfect = true;
        var sc = root.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;

        // 보고서 보기 화면
        viewer = NewRect("ReportViewer", root.transform).gameObject;
        var vr = (RectTransform)viewer.transform; vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.offsetMin = vr.offsetMax = Vector2.zero;
        var dim = viewer.AddComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.6f);
        viewer.AddComponent<Button>().onClick.AddListener(Close);   // 바깥(어두운 곳)을 누르면 닫힘

<<<<<<< Updated upstream
        var margins = NewRect("ReportMargins", viewer.transform);
        float margin = (1f - reportScreenFraction) * .5f;
        margins.anchorMin = Vector2.one * margin;
        margins.anchorMax = Vector2.one * (1f - margin);
        margins.offsetMin = margins.offsetMax = Vector2.zero;
        var page = NewRect("Report", margins);
=======
        var reportArea = NewRect("ReportArea", viewer.transform);
        reportArea.anchorMin = new Vector2(0.04f, 0f);
        reportArea.anchorMax = new Vector2(0.60f, 1f);
        reportArea.offsetMin = reportArea.offsetMax = Vector2.zero;

        var page = NewRect("Report", reportArea);
>>>>>>> Stashed changes
        page.anchorMin = page.anchorMax = page.pivot = new Vector2(0.5f, 0.5f);
        var pimg = page.gameObject.AddComponent<RawImage>(); pimg.texture = report;
        pimg.raycastTarget = true;   // 보고서 위를 누르면 닫히지 않음
        var fit = page.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = report.width / (float)report.height;
        BuildReportText(page);

        var discovery = NewRect("DiscoveryRecord", viewer.transform);
        discovery.anchorMin = new Vector2(0.62f, 0.22f);
        discovery.anchorMax = new Vector2(0.96f, 0.78f);
        discovery.offsetMin = discovery.offsetMax = Vector2.zero;
        discovery.gameObject.AddComponent<Image>().color = new Color32(246, 241, 228, 255);

        var discoveryText = NewRect("DiscoveryText", discovery);
        discoveryText.anchorMin = Vector2.zero;
        discoveryText.anchorMax = Vector2.one;
        discoveryText.offsetMin = new Vector2(32f, 28f);
        discoveryText.offsetMax = new Vector2(-32f, -28f);
        var text = discoveryText.gameObject.AddComponent<Text>();
        text.font = PortablePhone.GameFonts.Korean;
        text.color = new Color32(40, 35, 30, 255);
        text.alignment = TextAnchor.MiddleLeft;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 16;
        text.resizeTextMaxSize = 28;
        text.raycastTarget = false;
        text.text = "21:25  스튜디오 최초 발견 경위\n\n" +
            "방송 종료 후에도 서도윤이 나오지 않아 오승재 PD가 마스터키로 스튜디오 문을 열었다. " +
            "복도에서 기다리던 강유찬이 먼저 들어갔고, 오승재는 뒤따라 들어가 콘솔 옆에 쓰러진 서도윤을 확인했다.\n\n" +
            "강유찬 진술\n“방송 끝날 때까지 주차장에서 기다렸습니다. 답장이 없어서 올라왔어요.”";

        // 보고서의 '추가 제출 자료' 메모를 누르면 통화 녹음 화면
        if (recording != null)
        {
            var hot = NewRect("RecordingHotspot", page);
            hot.anchorMin = new Vector2(noteArea.xMin, noteArea.yMin);
            hot.anchorMax = new Vector2(noteArea.xMax, noteArea.yMax);
            hot.offsetMin = hot.offsetMax = Vector2.zero;
            var himg = hot.gameObject.AddComponent<Image>();
            himg.color = Color.white;
            var hb = hot.gameObject.AddComponent<Button>();
            hb.targetGraphic = himg;
            var cb = hb.colors;   // 평소엔 안 보이고, 마우스를 올리면 살짝 밝게, 누르면 살짝 어둡게
            cb.normalColor = new Color(1f, 1f, 1f, 0f);
            cb.highlightedColor = new Color(1f, 0.95f, 0.8f, 0.18f);
            cb.pressedColor = new Color(0.25f, 0.18f, 0.1f, 0.28f);
            cb.selectedColor = cb.normalColor;
            cb.fadeDuration = 0.08f;
            hb.colors = cb;
            hb.onClick.AddListener(() => recordingView.SetActive(true));

            recordingView = NewRect("RecordingViewer", viewer.transform).gameObject;
            var rr = (RectTransform)recordingView.transform; rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            recordingView.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
            recordingView.AddComponent<Button>().onClick.AddListener(CloseRecording);   // 바깥 → 보고서로
            var rec = NewRect("Recording", recordingView.transform);
            var rimg = rec.gameObject.AddComponent<RawImage>(); rimg.texture = recording; rimg.raycastTarget = true;
            var rfit = rec.gameObject.AddComponent<AspectRatioFitter>();
            rfit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            rfit.aspectRatio = recording.width / (float)recording.height;
            rec.anchorMin = new Vector2(0.2f, 0.16f); rec.anchorMax = new Vector2(0.8f, 0.84f);
            rec.offsetMin = rec.offsetMax = Vector2.zero;
            recordingView.SetActive(false);
        }
        viewer.SetActive(false);
        deduction = GetComponent<DeductionManager>() ?? gameObject.AddComponent<DeductionManager>();
        folders = new DeductionEntryUI(transform, ToggleDeduction, Open, ToggleRequest, icon);
        activeHud = this;
    }

    [SerializeField] Texture2D recording;
    [Tooltip("보고서 이미지에서 메모 위치 (0~1 비율, 아래쪽이 0)")]
    [SerializeField] Rect noteArea = new Rect(0.538f, 0.103f, 0.393f, 0.096f);
    GameObject recordingView;

    void CloseRecording() { if (recordingView != null) recordingView.SetActive(false); }

    void Update()
    {
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard?.escapeKey.wasPressedThisFrame == true)
        {
            if (recordingView != null && recordingView.activeSelf) CloseRecording();
            else if (viewer.activeSelf) Close();
            else deduction.Close();
        }
        if (!deduction.IsRequestOpen && keyboard?.f8Key.wasPressedThisFrame == true)
            OpenDeduction();
        RefreshMenu();
    }

    bool CanOpenMenu => !viewer.activeSelf && !MailApp.IsOpen && !PhotoViewer.IsShowing && !DialogueTarget.IsTalking;

    void ToggleDeduction()
    {
        if (deduction.IsDeductionPageOpen)
        {
            deduction.Close();
            RefreshMenu();
        }
        else
            OpenDeduction();
    }

    void OpenDeduction()
    {
        if (!CanOpenMenu) return;
        deduction.Open();
        deduction.ShowDeduction();
        RefreshMenu();
    }

    void ToggleRequest()
    {
        if (!CanOpenMenu) return;
        if (deduction.IsRequestOpen)
            deduction.Close();
        else
        {
            deduction.Open();
            deduction.ShowRequest();
        }
        RefreshMenu();
    }

    void Open()
    {
        if (!CanOpenMenu) return;
        deduction.Close();
        viewer.SetActive(true);
        RefreshMenu();
    }

    void Close()
    {
        CloseRecording();
        viewer.SetActive(false);
        RefreshMenu();
    }

    void RefreshMenu()
    {
        folders.SetVisible(CanOpenMenu, Application.isMobilePlatform, deduction.IsOpen, deduction.IsRequestOpen);
        if (IsOpen == controlsPaused) return;
        if (IsOpen)
        {
            var player = FindFirstObjectByType<FirstPersonWalker>();
            walker = player && player.enabled ? player : null;
            if (walker) walker.enabled = false;
            var joystick = FindFirstObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
            var canvas = joystick ? joystick.GetComponentInParent<Canvas>(true)?.rootCanvas : null;
            controls = canvas && canvas.enabled ? canvas : null;
            if (controls) controls.enabled = false;
            controlsPaused = true;
            return;
        }
        RestoreControls();
    }

    void RestoreControls()
    {
        if (!controlsPaused) return;
        var look = FindFirstObjectByType<TouchLookArea>(); if (look != null) look.ConsumeDelta();
        if (controls != null) controls.enabled = true;
        if (walker != null) walker.enabled = true;
        controlsPaused = false;
    }

    void OnDisable()
    {
        if (viewer) viewer.SetActive(false);
        if (deduction) deduction.Close();
        folders?.SetVisible(false, false);
        RestoreControls();
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }
}
