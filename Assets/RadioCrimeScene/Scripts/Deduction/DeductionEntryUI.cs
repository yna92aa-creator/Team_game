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
    readonly Texture2D icon;
    readonly AudioClip clickClip;
    readonly AudioSource clickSource;

    public DeductionEntryUI(Transform owner, Action onOpen, Action onReport, Action onRequest, Texture2D folderIcon = null)
    {
        icon = folderIcon ? folderIcon : Resources.Load<Texture2D>("CaseReport_Icon");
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

        area = MakeFolder("최종 추리", -128, new Color32(160, 188, 206, 255), onOpen, out var deductionLabel);
        label = deductionLabel;
        var key = DeductionSubmissionUI.Rect("F8 key", area, .15f, .68f, .85f, .92f);
        shortcut = key.gameObject.AddComponent<TextMeshProUGUI>();
        shortcut.font = DeductionSubmissionUI.ShortcutFont;
        shortcut.color = DeductionSubmissionUI.HudFill;
        shortcut.fontSize = 9;
        shortcut.text = "F8";
        shortcut.alignment = TextAlignmentOptions.Center;
        shortcut.raycastTarget = false;

        report = onReport != null
            ? MakeFolder("사건 보고서", -236, new Color32(225, 185, 124, 255), onReport, out _)
            : null;
        request = MakeFolder("나가기", -20, new Color32(179, 197, 173, 255), onRequest, out _);
        if (DetectiveNotebook.IsCase(owner.gameObject.scene.path))
        {
            var journal = owner.gameObject.AddComponent<DetectiveNotebook>();
            notebook = MakeFolder("수집 증거", -344, new Color32(207, 169, 132, 255), () =>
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

    RectTransform MakeFolder(string title, float right, Color cover, Action action, out TMP_Text text)
    {
        var folder = (RectTransform)new GameObject(title, typeof(RectTransform), typeof(Button)).transform;
        folder.SetParent(root.transform, false);
        folder.anchorMin = folder.anchorMax = folder.pivot = Vector2.one;
        folder.anchoredPosition = new Vector2(right, -20);
        const float width = 65f;
        folder.sizeDelta = new Vector2(width, icon ? width * icon.height / icon.width : width);
        var image = folder.gameObject.AddComponent<RawImage>();
        image.texture = icon;
        image.color = cover;
        var caption = DeductionSubmissionUI.Rect("Label", folder, .04f, .07f, .96f, .26f);
        text = caption.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = DeductionSubmissionUI.KoreanFont;
        text.text = title;
        text.fontSize = 10f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = DeductionSubmissionUI.HudFill;
        text.raycastTarget = false;
        var button = folder.GetComponent<Button>();
        DeductionSubmissionUI.StyleControl(button, image);
        button.onClick.AddListener(() =>
        {
            if (clickClip)
                clickSource.PlayOneShot(clickClip, OpeningSequence.MenuClickVolume);
            action();
        });
        return folder;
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
