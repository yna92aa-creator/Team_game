using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

sealed class DeductionEntryUI
{
    readonly GameObject root;
    readonly Canvas canvas;
    readonly RectTransform area, report, request, notebook;
    readonly TMP_Text label, shortcut;
    readonly AudioClip clickClip;
    readonly AudioSource clickSource;

    public DeductionEntryUI(Transform owner, Action onOpen, Action onReport, Action onRequest, Texture2D folderIcon = null)
    {
        clickClip = Resources.Load<AudioClip>(OpeningSequence.MenuClickPath);
        // Keep the source active when opening a panel hides the folder HUD.
        clickSource = owner.gameObject.AddComponent<AudioSource>();
        clickSource.playOnAwake = false;
        clickSource.spatialBlend = 0f;
        TeamGameSoundSettings.Register(clickSource);
        root = new GameObject("Deduction HUD", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(owner, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;

        area = MakeButton("최종 추리", -116, onOpen, out var deductionLabel);
        label = deductionLabel;
        var key = DeductionSubmissionUI.Rect("F8 key", area, .72f, .72f, .94f, .96f);
        shortcut = key.gameObject.AddComponent<TextMeshProUGUI>();
        shortcut.font = DeductionSubmissionUI.ShortcutFont;
        shortcut.color = new Color32(239, 213, 175, 255);
        shortcut.fontSize = 9;
        shortcut.text = "F8";
        shortcut.alignment = TextAlignmentOptions.Center;
        shortcut.raycastTarget = false;

        report = onReport != null
            ? MakeButton("사건 보고서", -212, onReport, out _)
            : null;
        request = MakeButton("나가기", -20, onRequest, out _);
        if (DetectiveNotebook.IsCase(owner.gameObject.scene.path))
        {
            var journal = owner.gameObject.AddComponent<DetectiveNotebook>();
            notebook = MakeButton("수집 증거", 0, () =>
            {
                journal.Open();
                if (DetectiveNotebook.BlocksInput) root.SetActive(false);
            }, out _);
        }

        if (EventSystem.current == null)
        {
            var events = new GameObject("Deduction HUD Event System", typeof(EventSystem),
                typeof(InputSystemUIInputModule));
            events.transform.SetParent(owner, false);
        }
    }

    RectTransform MakeButton(string title, float right, Action action, out TMP_Text text)
    {
        bool tab = title == "수집 증거";
        var rect = (RectTransform)new GameObject(title, typeof(RectTransform), typeof(RawImage), typeof(Button)).transform;
        rect.SetParent(root.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(right, tab ? -86f : -18f);
        rect.sizeDelta = tab ? new Vector2(126, 34) : new Vector2(88, 58);
        var image = rect.GetComponent<RawImage>();
        image.texture = ButtonArt(title, tab);
        var cleanup = rect.gameObject.AddComponent<DeductionIconTexture>();
        cleanup.Texture = image.texture;
        var caption = DeductionSubmissionUI.Rect("Label", rect, tab ? .31f : .03f,
            tab ? .06f : .04f, .97f, tab ? .94f : .39f);
        text = caption.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = DeductionSubmissionUI.KoreanFont;
        text.text = title;
        text.fontSize = 13f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color32(250, 236, 208, 255);
        text.raycastTarget = false;
        var button = rect.GetComponent<Button>();
        DeductionSubmissionUI.StyleControl(button, image);
        button.onClick.AddListener(() =>
        {
            if (clickClip)
                clickSource.PlayOneShot(clickClip, OpeningSequence.MenuClickVolume);
            action();
        });
        return rect;
    }

    static Texture2D ButtonArt(string title, bool tab)
    {
        int width = tab ? 126 : 88, height = tab ? 34 : 58;
        var texture = new Texture2D(width * 2, height * 2, TextureFormat.RGBA32, false);
        var pixels = new Color32[texture.width * texture.height];
        Vector2 center = tab ? new Vector2(28, 17) : new Vector2(44, 36);
        for (int y = 0; y < texture.height; y++)
        for (int x = 0; x < texture.width; x++)
        {
            var point = new Vector2((x + .5f) / 2, (y + .5f) / 2);
            var q = new Vector2(Mathf.Abs(point.x - width / 2f) - width / 2f + 7,
                Mathf.Abs(point.y - height / 2f) - height / 2f + 7);
            float edge = tab ? Mathf.Max(Mathf.Abs(point.y - 17) - 17, 14 - point.x - (17 - Mathf.Abs(point.y - 17)) * .83f)
                : new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - 7;
            float ink = IconDistance(title, point - center);
            Color color = Color.Lerp(new Color32(73, 49, 35, 250),
                new Color32(250, 236, 208, 255), Mathf.Clamp01(1.5f - ink));
            color.a *= Mathf.Clamp01(.5f - edge);
            pixels[y * texture.width + x] = color;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    static float IconDistance(string title, Vector2 point)
    {
        float Line(float x, float y, float endX, float endY)
        {
            var from = new Vector2(x, y);
            var edge = new Vector2(endX, endY) - from;
            return Vector2.Distance(point, from + edge * Mathf.Clamp01(Vector2.Dot(point - from, edge) / edge.sqrMagnitude));
        }
        if (title == "최종 추리")
            return Mathf.Min(Mathf.Abs((point - new Vector2(-2, 3)).magnitude - 7), Line(3, -2, 10, -9));
        if (title == "나가기")
            return Mathf.Min(Mathf.Min(Line(-9,-9,-9,9), Line(-9,9,2,9)),
                Mathf.Min(Mathf.Min(Line(2,9,2,-9), Line(-9,-9,2,-9)),
                    Mathf.Min(Line(-3,0,11,0), Mathf.Min(Line(7,4,11,0), Line(7,-4,11,0)))));
        if (title == "수집 증거")
        {
            point.x = Mathf.Abs(point.x);
            return Mathf.Min(Mathf.Min(Line(0,-6,0,6), Line(0,6,9,8)),
                Mathf.Min(Line(9,8,9,-4), Line(9,-4,0,-6)));
        }
        return Mathf.Min(Mathf.Min(Line(-8,-10,-8,10), Line(-8,10,8,10)),
            Mathf.Min(Mathf.Min(Line(8,10,8,-10), Line(8,-10,-8,-10)),
                Mathf.Min(Line(-4,4,4,4), Mathf.Min(Line(-4,0,4,0), Line(-4,-4,4,-4)))));
    }

    public void SetVisible(bool visible, bool touch, bool deductionOpen = false)
    {
        if (visible && !label.font)
        {
            label.font = DeductionSubmissionUI.KoreanFont;
            shortcut.font = DeductionSubmissionUI.ShortcutFont;
        }
        canvas.sortingOrder = deductionOpen ? 1201 : 100;
        root.SetActive(visible && !DetectiveNotebook.BlocksInput);
        if (notebook != null) notebook.gameObject.SetActive(!deductionOpen && !DetectiveNotebook.BlocksInput);
        var key = shortcut.gameObject;
        if (key.activeSelf == touch)
            key.SetActive(!touch);
    }

    public bool Contains(Vector2 screenPosition) =>
        root.activeInHierarchy &&
        ((area.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(area, screenPosition)) ||
         (report != null && report.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(report, screenPosition)) ||
         (notebook != null && notebook.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(notebook, screenPosition)) ||
         RectTransformUtility.RectangleContainsScreenPoint(request, screenPosition));
}

sealed class DeductionIconTexture : MonoBehaviour
{
    internal Texture Texture;
    void OnDestroy()
    {
        if (Texture) Destroy(Texture);
    }
}
