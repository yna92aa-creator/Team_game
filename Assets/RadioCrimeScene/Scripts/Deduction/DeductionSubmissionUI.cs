using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

sealed partial class DeductionSubmissionUI : IDisposable
{
    internal sealed class Draft
    {
        public string SuspectId;
        public readonly string[] Answers;

        public Draft(int answerCount) => Answers = new string[answerCount];
    }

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
    readonly RectTransform sheet, form, resultPage, reportPage;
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
    readonly Draft draft;
    GameObject ownedEventSystem;

    public DeductionSubmissionUI(Transform owner, Suspect[] options,
        Action<PlayerAnswer> onSubmit, Action onResumeInvestigation, Draft draft,
        DeductionQuiz quizData = null, Action<string, string[]> onQuizSubmit = null)
    {
        this.draft = draft;
        bool cafeCase = owner.gameObject.scene.path == OpeningSequence.HotelGymScenePath;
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
            reportPage = BuildReport(onResumeInvestigation, cafeCase);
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
                    if (draft.SuspectId == suspect.id)
                    {
                        draft.SuspectId = null;
                        selection.text = "범인 지목";
                    }
                    return;
                }
                suspects.allowSwitchOff = false;
                draft.SuspectId = suspect.id;
                selection.text = "범인 지목 · " + suspect.name;
            });
            if (draft.SuspectId == suspect.id) toggle.isOn = true;
        }
        motive = Input("범행 동기", .595f, .775f);
        evidence = Input("핵심 증거와 그 의미", .385f, .565f);
        timeline = Input("사건의 전말 및 인과관계", .175f, .355f);
        BindDraftInput(motive, 0);
        BindDraftInput(evidence, 1);
        BindDraftInput(timeline, 2);
        status = Label(form, "", .024f, .019f, .69f, .139f, 17);
        status.color = Muted;
        submit = MakeButton(form, "탐정에게 제출하기", .72f, .025f, .985f, .132f, () =>
            onSubmit(new PlayerAnswer { suspectId = draft.SuspectId, motive = motive.text, evidence = evidence.text, timeline = timeline.text }),
            primary: true);
        resultPage = FramedBox("Result", sheet, .039f, .05f, .961f, .857f, Panel, Rim);
        result = new DeductionResultUI(this, resultPage);
        MakeButton(resultPage, "다시 추리하기", 0.73f, 0.05f, 0.96f, 0.15f, Show);
        reportPage = BuildReport(onResumeInvestigation, cafeCase);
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
        CloseHintChat();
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
    public bool IsDeductionVisible => sheet.gameObject.activeSelf;
    public bool IsReportVisible => reportPage.gameObject.activeSelf;

    public void SetSubmissionUnavailable(string message)
    {
        submit.interactable = false;
        SetStatus(message);
    }

    void SelectPage(RectTransform page)
    {
        sheet.gameObject.SetActive(page == sheet);
        reportPage.gameObject.SetActive(page == reportPage);
    }

    RectTransform BuildReport(Action close, bool cafeCase)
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
        if (cafeCase)
        {
            Print(left, "카페 살인사건", .51f, .885f, .95f, .955f, 18, false, paper, TextAlignmentOptions.MidlineRight);
            Section(left, "사건 개요", .849f);
            Row(left, "발견 장소", "카페 밤구름", .778f);
            Row(left, "피해자", "인근 촬영에 참여한 배우", .723f);
            Section(left, "현장 사진", .588f);
            var frame = Box("Cafe photo frame", left, .07f, .173f, .94f, .511f, new Color32(255, 246, 227, 255));
            var photo = Rect("Cafe exterior photo", frame, .027f, .058f, .973f, .942f);
            var photoImage = photo.gameObject.AddComponent<RawImage>();
            photoImage.texture = Resources.Load<Texture2D>("OpeningCaseImages/HotelGym");
            photoImage.raycastTarget = false;
            if (photoImage.texture)
            {
                var photoFit = photo.gameObject.AddComponent<AspectRatioFitter>();
                photoFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                photoFit.aspectRatio = (float)photoImage.texture.width / photoImage.texture.height;
            }
            Print(left, "카페 밤구름 외관", .071f, .102f, .94f, .158f, 16,
                align: TextAlignmentOptions.Center);

            Section(right, "용의자 범위", .952f);
            var notice = FramedBox("Suspect scope", right, .067f, .711f, .943f, .861f,
                new Color32(251, 238, 219, 255), line);
            Print(notice, "사건 당시 카페에 있었던 사람 전원을 용의자로 본다.",
                .06f, .15f, .94f, .85f, 21, true);
            Section(right, "현장 참고 사항", .637f);
            Print(right, "연예인 서도윤이 카페 밤구름에 다녀간 뒤 인스타그램에 방문 사진을 올렸다. 게시물이 퍼지면서 카페가 한동안 화제가 됐고, 주말마다 가게 앞에 줄이 섰다고 한다.",
                .078f, .241f, .931f, .557f, 18, align: TextAlignmentOptions.TopLeft);
            return backdrop;
        }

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
        return backdrop;
    }

    public void Hide() => root.SetActive(false);

    void BindDraftInput(TMP_InputField input, int index)
    {
        input.restoreOriginalTextOnEscape = false;
        input.SetTextWithoutNotify(draft.Answers[index] ?? string.Empty);
        input.onValueChanged.AddListener(text => draft.Answers[index] = text);
    }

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
        if (quizHintButton != null) quizHintButton.interactable = !busy;
        if (quizInputs != null)
            foreach (var input in quizInputs) input.interactable = !busy;
        else
            motive.interactable = evidence.interactable = timeline.interactable = !busy;
        foreach (var toggle in suspects.GetComponentsInChildren<Toggle>()) toggle.interactable = !busy;
        SetStatus("");
        if (busy)
        {
            if (gradingIndicator == null) BuildGradingIndicator();
            gradingStartedAt = Time.unscaledTime;
            gradingIndicator.gameObject.SetActive(true);
            UpdateGradingIndicator();
        }
        else if (gradingIndicator != null)
        {
            gradingIndicator.gameObject.SetActive(false);
        }
    }

    RectTransform gradingIndicator;
    readonly RawImage[] gradingDots = new RawImage[6];
    static readonly Color GradingCream = new Color32(246, 228, 197, 255);
    static Texture2D gradingDotTexture;

    static Texture2D CreateGradingDotTexture()
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Grading dot";
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[size * size];
        var center = Vector2.one * (size - 1) * .5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float coverage = Mathf.Clamp01(15.25f - Vector2.Distance(new Vector2(x, y), center));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
    float gradingStartedAt;

    void BuildGradingIndicator()
    {
        gradingIndicator = Rect("Grading indicator", status.rectTransform, 0, 0, 1, 1);
        var portraitArea = Rect("Detective area", gradingIndicator, .08f, .06f, .24f, .94f);
        var portrait = Rect("Detective", portraitArea, 0, 0, 1, 1).gameObject.AddComponent<RawImage>();
        portrait.texture = Resources.Load<Texture2D>("Deduction/GradingDetective");
        portrait.color = GradingCream;
        portrait.raycastTarget = false;
        var fit = portrait.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectRatio = 90f / 95f;
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        if (!gradingDotTexture) gradingDotTexture = CreateGradingDotTexture();
        for (int i = 0; i < gradingDots.Length; i++)
        {
            float left = .29f + i * .10f;
            var dotSlot = Rect("Dot slot", gradingIndicator, left, 0, left + .07f, 1);
            var dotRect = Rect("Dot", dotSlot, .5f, .5f, .5f, .5f);
            dotRect.sizeDelta = new Vector2(6f, 6f);
            var dot = dotRect.gameObject.AddComponent<RawImage>();
            dot.texture = gradingDotTexture;
            dot.color = GradingCream;
            dot.raycastTarget = false;
            gradingDots[i] = dot;
        }
    }

    public void UpdateGradingIndicator()
    {
        float elapsed = Time.unscaledTime - gradingStartedAt;
        int visibleCount = Mathf.Min(gradingDots.Length, 1 + Mathf.FloorToInt(elapsed % 1.8f / .22f));
        for (int i = 0; i < gradingDots.Length; i++)
            gradingDots[i].enabled = i < visibleCount;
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
        var input = field.gameObject.AddComponent<SafeInputField>();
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
