using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

sealed partial class DeductionSubmissionUI : IDisposable
{
    static TMP_FontAsset koreanFont;
    internal static TMP_FontAsset KoreanFont => koreanFont != null
        ? koreanFont
        : koreanFont = GameFonts.Korean != null ? TMP_FontAsset.CreateFontAsset(GameFonts.Korean) : TMP_Settings.defaultFontAsset;

    static TMP_FontAsset interfaceFont, shortcutFont;
    internal static TMP_FontAsset InterfaceFont => interfaceFont ? interfaceFont : interfaceFont = LoadFont("Fonts/April16Promise", KoreanFont);
    internal static TMP_FontAsset ShortcutFont => shortcutFont ? shortcutFont : shortcutFont = LoadFont("Fonts/DungGeunMo", InterfaceFont);

    static TMP_FontAsset LoadFont(string path, TMP_FontAsset fallback)
    {
        var source = Resources.Load<Font>(path);
        if (!source) return fallback;
        var asset = TMP_FontAsset.CreateFontAsset(source);
        if (fallback) asset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { fallback };
        return asset;
    }

    readonly GameObject root;
    readonly RectTransform sheet, form, resultPage, reportPage, requestPage;
    readonly TMP_FontAsset font;
    readonly TMP_InputField motive, evidence, timeline;
    readonly TMP_Text status, selection, heading;
    readonly Button submit;
    readonly ToggleGroup suspects;
    readonly DeductionResultUI result;
    RawImage reportPhoto;
    internal static readonly Color Ink = new Color32(238, 235, 224, 255);
    internal static readonly Color Muted = new Color32(173, 180, 169, 255);
    internal static readonly Color Accent = new Color32(218, 174, 133, 255);
    internal static readonly Color HudFill = new Color32(45, 49, 48, 255);
    internal static readonly Color Control = new Color32(53, 57, 58, 255);
    internal static readonly Color Rim = new Color32(93, 101, 96, 255);
    static readonly Color Paper = new Color32(41, 44, 46, 255);
    static readonly Color Panel = new Color32(32, 35, 37, 255);
    static readonly Color Header = new Color32(60, 65, 65, 255);
    static readonly Color InputFill = new Color32(25, 28, 29, 255);
    static readonly Color Selection = new Color32(80, 64, 59, 255);
    static readonly Color SelectionRim = new Color32(189, 123, 98, 255);
    static readonly Color SubmitFill = new Color32(83, 97, 88, 255);
    static readonly Color SubmitRim = new Color32(141, 159, 145, 255);
    string suspectId;
    GameObject ownedEventSystem;
    Action resetRequestSlide;

    public DeductionSubmissionUI(Transform owner, Suspect[] options,
        Action<PlayerAnswer> onSubmit, Action onResumeInvestigation, string scenePath,
        DeductionQuiz quizData = null, Action<string, string[]> onQuizSubmit = null)
    {
        font = InterfaceFont;
        root = new GameObject("Deduction Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(owner, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1200;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;
        var overlay = Box("Overlay", root.transform, 0, 0, 1, 1, new Color32(17, 19, 20, 243));
        sheet = FramedBox("Case sheet", overlay, .05f, .05f, .95f, .95f, Paper, Rim);
        Box("Header accent", sheet, 0, .989f, 1, 1, Accent).GetComponent<Image>().raycastTarget = false;
        heading = Label(sheet, "", .035f, .875f, .55f, .978f, 34);
        heading.fontStyle = FontStyles.Bold;
        heading.color = Ink;
        heading.enableAutoSizing = true;
        heading.fontSizeMin = 16;
        heading.fontSizeMax = 34;
        form = Box("Submission", sheet, .025f, .035f, .975f, .865f, Paper);
        if (quizData != null)
        {
            (status, submit, suspects, selection, resultPage) = BuildQuiz(quizData, onQuizSubmit, onResumeInvestigation);
            reportPage = BuildRadioReport(onResumeInvestigation);
            requestPage = BuildRequestPage(onResumeInvestigation, scenePath);
            root.SetActive(false);
            return;
        }
        var suspectPanel = FramedBox("Suspects", form, .015f, .805f, .985f, .99f, Panel, Rim);
        selection = Label(suspectPanel, "범인 지목", .024f, .55f, .975f, .96f, 21);
        selection.fontStyle = FontStyles.Bold;
        selection.color = Accent;
        suspects = form.gameObject.AddComponent<ToggleGroup>();
        suspects.allowSwitchOff = true;
        var validOptions = options?.Where(x => x != null).ToArray() ?? Array.Empty<Suspect>();
        for (int i = 0; i < validOptions.Length; i++)
        {
            Suspect suspect = validOptions[i];
            float step = 0.95f / validOptions.Length;
            float left = 0.025f + i * step;
            var box = FramedBox(suspect.id, suspectPanel, left, .11f, left + step - .012f, .52f, Control, Rim);
            var selected = FramedBox("Selected", box, 0, 0, 1, 1, Selection, SelectionRim).GetComponent<Image>();
            selected.raycastTarget = false;
            var suspectLabel = Label(box, suspect.name, .035f, .035f, .965f, .965f, 18, TextAlignmentOptions.Center);
            suspectLabel.enableAutoSizing = true;
            suspectLabel.fontSizeMin = 13;
            suspectLabel.fontSizeMax = 18;
            var toggle = box.gameObject.AddComponent<Toggle>();
            StyleControl(toggle, box.GetComponent<Image>());
            toggle.graphic = selected;
            toggle.SetIsOnWithoutNotify(false);
            toggle.group = suspects;
            toggle.onValueChanged.AddListener(value =>
            {
                if (!value)
                {
                    if (suspectId == suspect.id)
                    {
                        suspectId = null;
                        selection.text = "범인 지목";
                    }
                    return;
                }
                suspects.allowSwitchOff = false;
                suspectId = suspect.id;
                selection.text = "범인 지목 · " + suspect.name;
            });
        }
        motive = Input("범행 동기", .595f, .775f);
        evidence = Input("핵심 증거와 그 의미", .385f, .565f);
        timeline = Input("사건의 전말 및 인과관계", .175f, .355f);
        status = Label(form, "", .024f, .019f, .69f, .139f, 17);
        status.color = Muted;
        submit = MakeButton(form, "탐정에게 제출하기", .72f, .025f, .985f, .132f, () =>
            onSubmit(new PlayerAnswer { suspectId = suspectId, motive = motive.text, evidence = evidence.text, timeline = timeline.text }),
            primary: true);
        resultPage = FramedBox("Result", sheet, .039f, .05f, .961f, .857f, Panel, Rim);
        result = new DeductionResultUI(this, resultPage);
        MakeButton(resultPage, "다시 추리하기", 0.73f, 0.05f, 0.96f, 0.15f, Show);
        reportPage = BuildRadioReport(onResumeInvestigation);
        requestPage = BuildRequestPage(onResumeInvestigation, scenePath);
        root.SetActive(false);
    }

    public void Show()
    {
        if (EventSystem.current == null)
            ownedEventSystem = new GameObject("Deduction EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var korean = KoreanFont;
        if (korean)
            foreach (TMP_Text label in root.GetComponentsInChildren<TMP_Text>(true))
                if (!label.font)
                    label.font = korean;
        root.SetActive(true);
        form.gameObject.SetActive(true);
        resultPage.gameObject.SetActive(false);
        ShowDeduction();
        SetBusy(false);
        SetStatus("");
    }

    public void ShowDeduction() => SelectPage(sheet);
    public void ShowReport()
    {
        StudioSceneEvidence.CaptureReportPhoto(reportPhoto);
        SelectPage(reportPage);
    }
    public void ShowRequest()
    {
        resetRequestSlide();
        SelectPage(requestPage);
    }
    public bool IsDeductionVisible => sheet.gameObject.activeSelf;
    public bool IsRequestVisible => requestPage.gameObject.activeSelf;

    public void SetSubmissionUnavailable(string message)
    {
        submit.interactable = false;
        SetStatus(message);
    }

    void SelectPage(RectTransform page)
    {
        sheet.gameObject.SetActive(page == sheet);
        reportPage.gameObject.SetActive(page == reportPage);
        requestPage.gameObject.SetActive(page == requestPage);
    }

    RectTransform BuildRadioReport(Action close)
    {
        var backdrop = Box("Case report", root.transform, 0, 0, 1, 1, new Color32(20, 17, 15, 245));
        var dismiss = backdrop.gameObject.AddComponent<Button>();
        dismiss.transition = Selectable.Transition.None;
        dismiss.onClick.AddListener(() => close());
        var reportArea = Rect("Report area", backdrop, .04f, .055f, .96f, .93f);
        var spread = Rect("Report spread", reportArea, 0, 0, 1, 1);
        var fit = spread.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 1.5f;
        var cover = Rect("Open file folder", spread, 0, 0, 1, 1);
        var coverImage = cover.gameObject.AddComponent<RawImage>();
        coverImage.texture = Resources.Load<Texture2D>("CaseReport");
        var coverClick = cover.gameObject.AddComponent<Button>();
        coverClick.transition = Selectable.Transition.None;
        var paper = new Color32(245, 220, 204, 255);
        var ink = new Color32(46, 33, 25, 255);
        var line = new Color32(152, 126, 103, 255);
        // 기존 표지의 클립, 종이 가장자리, 접힌 부분과 테이프 메모를 살리고 안쪽 자료만 덮는다.
        Box("Left writing area", cover, .074f, .059f, .488f, .821f, paper);
        Box("Right writing area", cover, .521f, .207f, .928f, .908f, new Color32(247, 223, 208, 255));
        var left = Rect("Left page", cover, .072f, .063f, .487f, .925f);
        var right = Rect("Right page", cover, .524f, .063f, .925f, .927f);

        TMP_Text Print(Transform parent, string text, float l, float b, float r, float t, int size,
            bool bold = false, Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var label = Label(parent, text, l, b, r, t, size, align);
            label.font = KoreanFont;
            label.color = color ?? ink;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.enableAutoSizing = true;
            label.fontSizeMin = 10f;
            label.fontSizeMax = size;
            return label;
        }

        void Section(RectTransform page, string text, float top)
        {
            Box("Section marker", page, .065f, top - .035f, .088f, top - .011f, ink);
            Print(page, text, .109f, top - .050f, .945f, top + .005f, 21, true);
            Box("Section rule", page, .065f, top - .054f, .945f, top - .052f, line);
        }

        void Row(RectTransform page, string label, string value, float top)
        {
            Box("Field label fill", page, .066f, top - .055f, .33f, top, new Color32(231, 204, 177, 255));
            Box("Field rule", page, .066f, top - .055f, .945f, top - .053f, line);
            Print(page, label, .08f, top - .053f, .322f, top, 16, true);
            Print(page, value, .354f, top - .053f, .94f, top, 17);
        }

        Print(left, "사건보고서", .136f, .885f, .50f, .955f, 29, true, paper);
        Print(left, "비 오는 밤의 라디오", .51f, .885f, .95f, .955f, 18, false, paper, TextAlignmentOptions.MidlineRight);
        Section(left, "사건 개요", .849f);
        Row(left, "사건 일자", "2026년 11월 24일(화)", .778f);
        Row(left, "발견 장소", "한빛방송 라디오 스튜디오", .723f);
        Row(left, "피해자", "서도윤", .668f);
        Row(left, "직업", "라디오 메인 DJ", .613f);
        Section(left, "발견 경위", .525f);
        Print(left, "21:25 방송이 끝난 뒤에도 서도윤이 나오지 않자 오승재 PD가 마스터키로 문을 열었다. 먼저 들어간 강유찬이 콘솔 옆에 쓰러진 서도윤을 발견했다.",
            .072f, .306f, .933f, .46f, 17, align: TextAlignmentOptions.TopLeft);
        Section(left, "현장 사진", .294f);
        var photoFrame = Box("Photo frame", left, .07f, .046f, .53f, .226f, new Color32(255, 246, 227, 255));
        reportPhoto = Rect("DJ room photo", photoFrame, .042f, .09f, .958f, .94f).gameObject.AddComponent<RawImage>();
        reportPhoto.raycastTarget = false;
        Print(left, "한빛방송 DJ룸\n노란색 표시 · 시신 발견 위치", .57f, .066f, .938f, .21f, 17, true);

        Section(right, "초동 확인 사항", .952f);
        Print(right, "• 발견 시각은 21:25. 사망 시각은 조사 중.\n• 당시 스튜디오 출입 경위를 확인 중.",
            .078f, .752f, .931f, .882f, 17, align: TextAlignmentOptions.TopLeft);
        Section(right, "현장 관계자", .753f);
        Row(right, "강유찬", "전 서브 DJ · 최초 발견자", .683f);
        Row(right, "오승재", "담당 PD · 스튜디오 문 개방", .628f);
        Row(right, "양명진 / 문소희", "프로그램 제작 작가", .573f);
        Section(right, "최초 발견자 진술", .483f);
        FramedBox("Statement", right, .067f, .232f, .943f, .413f, new Color32(251, 238, 219, 255), line);
        Print(right, "“방송 끝날 때까지 주차장에서 기다렸습니다.\n답장이 없어서 올라왔어요.”",
            .095f, .266f, .914f, .383f, 18);
        Section(right, "추가 확인 자료", .201f);
        Print(right, "방송 송출 기록 및 스튜디오 층 출입 기록", .109f, .061f, .909f, .136f, 16, true);
        MakeButton(backdrop, "닫기", .9f, .934f, .98f, .982f, close);
        return backdrop;
    }

    RectTransform BuildRequestPage(Action onResumeInvestigation, string scenePath)
    {
        var backdrop = Box("Case request", root.transform, 0, 0, 1, 1, new Color(.075f, .074f, .078f));
        var page = Rect("Notebook", backdrop, 0, 0, 1, 1);
        var fit = page.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 16f / 9f;
        var notebook = page.gameObject.AddComponent<RawImage>();
        notebook.texture = Resources.Load<Texture2D>(OpeningSequence.CaseNotebookPath);
        notebook.raycastTarget = false;
        if (notebook.texture == null) notebook.enabled = false;

        const float photoBottom = 379f;
        const float photoTop = 717f;
        var photo = Rect("Polaroid", page, .0625f, photoBottom / 900f, .4375f, photoTop / 900f);
        var photograph = photo.gameObject.AddComponent<RawImage>();
        photograph.raycastTarget = false;
        const float captionHeight = OpeningSequence.CasePhotoEntryCaptionHeight;
        const float entryBottom = photoBottom - OpeningSequence.CasePhotoEntryCaptionGap - captionHeight;
        const int fontSize = (int)(OpeningSequence.CasePhotoEntryFontSize * 720f / 900f);
        var photoEntry = Box("Photo entry", page, .0625f, entryBottom / 900f, .4375f, photoTop / 900f, Color.clear);
        var caption = Label(photoEntry, OpeningSequence.CasePhotoEntryLabel, 0, 0, 1,
            captionHeight / (photoTop - entryBottom), fontSize,
            TextAlignmentOptions.Center);
        caption.font = LoadFont(OpeningSequence.CasePhotoEntryFontPath, font);
        caption.color = Color.white;
        caption.enableAutoSizing = true;
        caption.fontSizeMin = 1;
        caption.fontSizeMax = fontSize;
        var photoButton = photoEntry.gameObject.AddComponent<Button>();
        photoButton.targetGraphic = caption;
        var colors = photoButton.colors;
        colors.normalColor = OpeningSequence.CasePhotoEntryInk;
        colors.highlightedColor = Color.black;
        colors.pressedColor = Color.black;
        colors.selectedColor = Color.black;
        photoButton.colors = colors;
        var title = Label(page, "", .5075f, .66f, .94f, .765f, 40);
        title.color = new Color(.99f, .89f, .24f);
        title.fontStyle = FontStyles.Bold;
        var description = Label(page, "", .509f, .35f, .94f, .64f, 23, TextAlignmentOptions.TopLeft);
        var briefings = OpeningSequence.CaseBriefings;
        int currentCase = Array.FindIndex(briefings, item => item.ScenePath == scenePath);
        int slide = Mathf.Max(0, currentCase);
        AsyncOperation sceneLoad = null;

        void ShowSlide()
        {
            var briefing = briefings[slide];
            title.text = briefing.Title;
            description.text = briefing.Description;
            photoEntry.gameObject.SetActive(briefing.ScenePath != null);
            photograph.texture = Resources.Load<Texture2D>(briefing.Photo);
            photograph.color = photograph.texture ? Color.white : new Color(.13f, .13f, .14f);
            const float photoAspect = 600f / 338f;
            float imageAspect = photograph.texture ? (float)photograph.texture.width / photograph.texture.height : photoAspect;
            float width = Mathf.Min(1, photoAspect / imageAspect);
            float height = Mathf.Min(1, imageAspect / photoAspect);
            photograph.uvRect = new Rect((1 - width) / 2, (1 - height) / 2, width, height);
        }

        resetRequestSlide = () =>
        {
            slide = Mathf.Max(0, currentCase);
            ShowSlide();
        };
        photoButton.onClick.AddListener(() =>
        {
            if (sceneLoad != null) return;
            if (slide == currentCase)
                onResumeInvestigation();
            else
                sceneLoad = SceneManager.LoadSceneAsync(briefings[slide].ScenePath);
        });
        MakeButton(page, "다른 사건 보기", .73f, .035f, .875f, .105f, () =>
        {
            if (sceneLoad != null) return;
            slide = (slide + 1) % briefings.Length;
            ShowSlide();
        });
        MakeButton(page, "나가기", .885f, .035f, .98f, .105f, () =>
        {
            if (sceneLoad == null)
                sceneLoad = SceneManager.LoadSceneAsync("Assets/Scenes/OpeningCinematic.unity");
        });
        return backdrop;
    }

    public void Hide() => root.SetActive(false);

    public void Dispose()
    {
        if (reportPhoto && reportPhoto.texture) Object.Destroy(reportPhoto.texture);
        Object.Destroy(root);
        if (ownedEventSystem != null) Object.Destroy(ownedEventSystem);
    }

    public void SetStatus(string text) => status.text = text;

    public void SetMockMode(bool mock) => heading.text = mock ? "최종 추리   ·   개발용 MOCK" : "최종 추리";

    public void SetBusy(bool busy)
    {
        submit.interactable = !busy;
        if (quizInputs != null)
            foreach (var input in quizInputs) input.interactable = !busy;
        else
            motive.interactable = evidence.interactable = timeline.interactable = !busy;
        foreach (var toggle in suspects.GetComponentsInChildren<Toggle>()) toggle.interactable = !busy;
        SetStatus(busy ? "탐정이 답안을 읽고 있습니다…" : "");
    }

    public IEnumerator ShowResult(DeductionResult score, string feedback)
    {
        form.gameObject.SetActive(false);
        resultPage.gameObject.SetActive(true);
        yield return result.Animate(score, feedback);
    }

    TMP_InputField Input(string title, float bottom, float top)
    {
        var section = FramedBox(title, form, .015f, bottom, .985f, top, InputFill, Rim);
        var header = Box("Section header", section, 0, .708f, 1, 1, Header);
        header.GetComponent<Image>().raycastTarget = false;
        var caption = Label(header, title, .018f, 0, .982f, 1, 17);
        caption.fontStyle = FontStyles.Bold;
        var field = Box("Input", section, 0, 0, 1, .708f, InputFill);
        var view = Rect("Text Area", field, .016f, .10f, .984f, .90f);
        view.gameObject.AddComponent<RectMask2D>();
        var text = Label(view, "", 0, 0, 1, 1, 20, TextAlignmentOptions.TopLeft);
        var input = field.gameObject.AddComponent<TMP_InputField>();
        input.textViewport = view;
        input.textComponent = text;
        input.targetGraphic = field.GetComponent<Image>();
        input.lineType = TMP_InputField.LineType.MultiLineNewline;
        input.customCaretColor = true;
        input.caretColor = Ink;
        input.selectionColor = new Color32(120, 142, 124, 170);
        input.richText = false;
        return input;
    }

    Button MakeButton(Transform parent, string title, float l, float b, float r, float t, Action action, bool primary = false)
    {
        var box = FramedBox(title, parent, l, b, r, t, primary ? SubmitFill : Control, primary ? SubmitRim : Rim);
        var label = Label(box, title, .03f, 0, .97f, 1, primary ? 22 : 18, TextAlignmentOptions.Center);
        label.fontStyle = FontStyles.Bold;
        label.enableAutoSizing = true;
        label.fontSizeMin = 13;
        label.fontSizeMax = label.fontSize;
        var button = box.gameObject.AddComponent<Button>();
        StyleControl(button, box.GetComponent<Image>());
        button.onClick.AddListener(() => action());
        return button;
    }

    internal TMP_Text Label(Transform parent, string value, float l, float b, float r, float t,
        int size, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
    {
        var label = Rect("Label", parent, l, b, r, t).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = size;
        label.color = Ink;
        label.alignment = align;
        label.raycastTarget = false;
        label.richText = false;
        label.text = value;
        return label;
    }

    internal static void StyleControl(Selectable control, Graphic graphic)
    {
        control.targetGraphic = graphic;
        control.transition = Selectable.Transition.ColorTint;
        var colors = control.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.10f, 1.10f, 1.10f);
        colors.pressedColor = new Color(.78f, .78f, .78f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(.56f, .56f, .56f);
        colors.fadeDuration = .08f;
        control.colors = colors;
    }

    internal static RectTransform FramedBox(string name, Transform parent, float l, float b, float r, float t,
        Color fill, Color rim)
    {
        var frame = Box(name, parent, l, b, r, t, fill);
        var outline = frame.gameObject.AddComponent<Outline>();
        outline.effectColor = rim;
        outline.effectDistance = new Vector2(1, -1);
        return frame;
    }

    internal static RectTransform Box(string name, Transform parent, float l, float b, float r, float t, Color color)
    {
        var rect = Rect(name, parent, l, b, r, t);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    internal static RectTransform Rect(string name, Transform parent, float l, float b, float r, float t)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(l, b);
        rect.anchorMax = new Vector2(r, t);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }
}
