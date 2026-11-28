using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 게임 화면 오른쪽 위에 항상 떠 있는 사건보고서 버튼.
/// 누르면 사건보고서가 화면 가운데에 크게 뜨고, 보고서 바깥을 누르면 원래 화면으로 돌아갑니다.
/// </summary>
public class CaseReportHUD : MonoBehaviour
{
    [SerializeField] Texture2D icon;
    [SerializeField] Texture2D report;
    [SerializeField] float iconSize = 110f;           // 1080p 기준 픽셀
    [SerializeField] Vector2 iconMargin = new Vector2(28f, 28f);
    [SerializeField] float reportScreenFraction = 0.9f;

    public static bool IsOpen { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { IsOpen = false; }

    GameObject viewer;
    FirstPersonWalker walker;
    Canvas controls;

    void Start()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        var root = new GameObject("CaseReportCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 300;
        var sc = root.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;

        // 오른쪽 위 버튼 (항상 표시)
        var btn = NewRect("ReportButton", root.transform);
        btn.anchorMin = btn.anchorMax = btn.pivot = new Vector2(1f, 1f);
        btn.anchoredPosition = new Vector2(-iconMargin.x, -iconMargin.y);
        btn.sizeDelta = new Vector2(iconSize, iconSize * icon.height / Mathf.Max(1f, icon.width));
        var bimg = btn.gameObject.AddComponent<RawImage>(); bimg.texture = icon;
        btn.gameObject.AddComponent<Button>().onClick.AddListener(Open);

        // 보고서 보기 화면
        viewer = NewRect("ReportViewer", root.transform).gameObject;
        var vr = (RectTransform)viewer.transform; vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.offsetMin = vr.offsetMax = Vector2.zero;
        var dim = viewer.AddComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.6f);
        viewer.AddComponent<Button>().onClick.AddListener(Close);   // 바깥(어두운 곳)을 누르면 닫힘

        var page = NewRect("Report", viewer.transform);
        page.anchorMin = page.anchorMax = page.pivot = new Vector2(0.5f, 0.5f);
        var pimg = page.gameObject.AddComponent<RawImage>(); pimg.texture = report;
        pimg.raycastTarget = true;   // 보고서 위를 누르면 닫히지 않음
        var fit = page.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = report.width / (float)report.height;
        page.anchorMin = new Vector2((1f - reportScreenFraction) * 0.5f, (1f - reportScreenFraction) * 0.5f);
        page.anchorMax = new Vector2(1f - (1f - reportScreenFraction) * 0.5f, 1f - (1f - reportScreenFraction) * 0.5f);
        page.offsetMin = page.offsetMax = Vector2.zero;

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
            hb.onClick.AddListener(() => StartCoroutine(PressThenOpen(hot)));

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
    }

    [SerializeField] Texture2D recording;
    [Tooltip("보고서 이미지에서 메모 위치 (0~1 비율, 아래쪽이 0)")]
    [SerializeField] Rect noteArea = new Rect(0.535f, 0.10f, 0.403f, 0.111f);
    GameObject recordingView;

    System.Collections.IEnumerator PressThenOpen(RectTransform hot)
    {
        // 눌린 느낌: 살짝 작아졌다가 돌아온 뒤 열기
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.14f)
        {
            float s = 1f - 0.05f * Mathf.Sin(t * Mathf.PI);
            hot.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        hot.localScale = Vector3.one;
        recordingView.SetActive(true);
    }

    void CloseRecording() { if (recordingView != null) recordingView.SetActive(false); }

    void Update()
    {
        if (!IsOpen || !Input_EscDown()) return;
        if (recordingView != null && recordingView.activeSelf) CloseRecording();
        else Close();
    }

    static bool Input_EscDown()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        return kb != null && kb.escapeKey.wasPressedThisFrame;
    }

    void Open()
    {
        if (IsOpen || MailApp.IsOpen || PhotoViewer.IsShowing || DialogueTarget.IsTalking) return;
        IsOpen = true;
        viewer.SetActive(true);
        walker = FindFirstObjectByType<FirstPersonWalker>(); if (walker != null) walker.enabled = false;
        var joy = FindFirstObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
        controls = joy != null ? joy.GetComponentInParent<Canvas>(true)?.rootCanvas : null;
        if (controls != null) controls.enabled = false;
    }

    void Close()
    {
        if (!IsOpen) return;
        CloseRecording();
        viewer.SetActive(false);
        var look = FindFirstObjectByType<TouchLookArea>(); if (look != null) look.ConsumeDelta();
        if (controls != null) controls.enabled = true;
        if (walker != null) walker.enabled = true;
        IsOpen = false;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }
}
