using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 사건별 질문 데이터를 사용하는 문제형 최종 추리 화면.
sealed partial class DeductionSubmissionUI
{
    DeductionQuiz quiz;
    TMP_InputField[] quizInputs;
    TMP_Text quizVerdict, quizSummary, quizFeedback;
    TMP_Text[] quizMarks;
    RectTransform quizFeedbackBox;
    ScrollRect quizScroll;
    Button quizRetry, quizOtherCase, quizHintButton, quizReport;
    TMP_Text quizReportLabel;
    string reportAnswers, reportResult;

    // 채점 오류 신고: 플레이어가 버튼을 누를 때만 구글 폼으로 답변과 채점 결과를 보낸다 (개인정보 없음)
    const string ReportFormUrl = "https://docs.google.com/forms/d/e/1FAIpQLSc71jRkfDeQfvuq4ys2pEDqwzj_9hcyUlt0OevEeJ_b418DKA/formResponse";
    const string ReportCaseField = "entry.260971511", ReportAnswerField = "entry.1004804959", ReportResultField = "entry.49458481";
    RectTransform hintChat, hintChatReturnPage;

    const string RadioPartialCreditHint = "최대한 추론과정을 자세히 쓴다면 부분 점수가 있을 것이다.";

    const float SuspectBlockHeight = 112f;
    const float QuestionBlockHeight = 158f;
    const float QuestionHeaderHeight = 44f;

    (TMP_Text status, Button submit, ToggleGroup suspects, TMP_Text selection, RectTransform resultPage)
        BuildQuiz(DeductionQuiz data, Action<string, string[]> onSubmit, Action onClose)
    {
        quiz = data;

        // 스크롤 영역
        var area = Rect("Quiz scroll", form, .015f, .165f, .985f, .99f);
        quizScroll = area.gameObject.AddComponent<ScrollRect>();
        quizScroll.horizontal = false;
        quizScroll.movementType = ScrollRect.MovementType.Clamped;
        quizScroll.scrollSensitivity = 30f;
        var viewport = Rect("Viewport", area, 0, 0, 1, 1);
        viewport.offsetMax = new Vector2(-18, 0);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        var content = (RectTransform)new GameObject("Content", typeof(RectTransform)).transform;
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 16;
        layout.padding = new RectOffset(2, 2, 2, 8);
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        quizScroll.viewport = viewport;
        quizScroll.content = content;

        var bar = Box("Scrollbar", area, 1, 0, 1, 1, Panel);
        bar.offsetMin = new Vector2(-10, 0);
        var handleArea = Rect("Sliding area", bar, 0, 0, 1, 1);
        var handle = Box("Handle", handleArea, 0, 0, 1, 1, Rim);
        var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handle;
        StyleControl(scrollbar, handle.GetComponent<Image>());
        quizScroll.verticalScrollbar = scrollbar;
        quizScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        if (data.UsesRadioGrading)
        {
            var guidance = Block(content, "Detective guidance", 62f, Panel);
            var hint = Label(guidance, RadioPartialCreditHint, .024f, .08f, .975f, .92f, 19);
            hint.color = Muted;
        }

        // 1. 범인 지목
        var suspectPanel = Block(content, "Suspects", SuspectBlockHeight, Panel);
        var selectionLabel = Label(suspectPanel, data.SuspectTitle, .024f, .56f, .975f, .95f, 21);
        selectionLabel.fontStyle = FontStyles.Bold;
        selectionLabel.color = Accent;
        var group = suspectPanel.gameObject.AddComponent<ToggleGroup>();
        group.allowSwitchOff = true;
        for (int i = 0; i < data.Suspects.Length; i++)
        {
            string name = data.Suspects[i];
            string id = i.ToString();
            float step = 0.95f / data.Suspects.Length;
            float left = 0.025f + i * step;
            var box = FramedBox(name, suspectPanel, left, .1f, left + step - .012f, .52f, Control, Rim);
            var selected = FramedBox("Selected", box, 0, 0, 1, 1, Selection, SelectionRim).GetComponent<Image>();
            selected.raycastTarget = false;
            var label = Label(box, name, .035f, .035f, .965f, .965f, 18, TextAlignmentOptions.Center);
            label.enableAutoSizing = true;
            label.fontSizeMin = 13;
            label.fontSizeMax = 18;
            var toggle = box.gameObject.AddComponent<Toggle>();
            StyleControl(toggle, box.GetComponent<Image>());
            toggle.graphic = selected;
            toggle.SetIsOnWithoutNotify(false);
            toggle.group = group;
            toggle.onValueChanged.AddListener(value =>
            {
                if (!value)
                {
                    if (draft.SuspectId == id)
                    {
                        draft.SuspectId = null;
                        selectionLabel.text = data.SuspectTitle;
                    }
                    return;
                }
                group.allowSwitchOff = false;
                draft.SuspectId = id;
                selectionLabel.text = data.SuspectTitle + " · " + name;
            });
            if (draft.SuspectId == id) toggle.isOn = true;
            ForwardScroll(box.gameObject);
        }

        // 2~5. 서술 문제
        quizInputs = new TMP_InputField[data.Questions.Length];
        for (int i = 0; i < data.Questions.Length; i++)
        {
            quizInputs[i] = QuestionBlock(content, data.Questions[i].Text);
            BindDraftInput(quizInputs[i], i);
        }

        var quizStatus = Label(form, "", .37f, .019f, .70f, .139f, 17);
        quizStatus.color = Muted;
        quizStatus.enableAutoSizing = true;
        quizStatus.fontSizeMin = 12;
        quizStatus.fontSizeMax = 17;
        MakeButton(form, "조사로 돌아가기", .015f, .025f, .225f, .132f, onClose);
        quizHintButton = MakeButton(form, "힌트", .24f, .025f, .35f, .132f, () => OpenHintChat(form));
        var quizSubmit = MakeButton(form, "탐정에게 제출하기", .72f, .025f, .985f, .132f, () =>
        {
            var answers = new string[quizInputs.Length];
            for (int i = 0; i < answers.Length; i++) answers[i] = quizInputs[i].text;
            onSubmit(draft.SuspectId, answers);
        }, primary: true);

        // 결과 화면
        var page = FramedBox("Quiz result", sheet, .039f, .05f, .961f, .857f, Panel, Rim);
        quizVerdict = Label(page, "", .04f, .84f, .96f, .975f, 38, TextAlignmentOptions.BaselineLeft);
        quizSummary = Label(page, "", .04f, .84f, .96f, .975f, 24, TextAlignmentOptions.BaselineLeft);
        quizSummary.color = Muted;
        int rows = data.Questions.Length + 1;
        quizMarks = new TMP_Text[rows];
        for (int i = 0; i < rows; i++)
        {
            float top = .8f - i * .085f;
            string title = i == 0 ? data.SuspectTitle : data.Questions[i - 1].Text;
            var question = Label(page, title, .05f, top - .075f, .8f, top, 19);
            question.enableAutoSizing = true;
            question.fontSizeMin = 13;
            question.fontSizeMax = 19;
            quizMarks[i] = Label(page, "", .82f, top - .075f, .95f, top, 20, TextAlignmentOptions.MidlineRight);
            quizMarks[i].fontStyle = FontStyles.Bold;
        }
        quizFeedbackBox = FramedBox("Detective feedback", page, .04f, .2f, .7f, .3f, new Color32(43, 45, 43, 255), Rim);
        quizFeedback = Label(quizFeedbackBox, "", .03f, .1f, .97f, .9f, 18);
        MakeButton(page, "조사로 돌아가기", .04f, .05f, .33f, .15f, onClose);
        MakeButton(page, "힌트", .355f, .05f, .645f, .15f, () => OpenHintChat(page));
        quizReport = ReportIcon(page);
        quizRetry = MakeButton(page, "다시 추리하기", .67f, .05f, .96f, .15f, ShowQuizForm);
        quizOtherCase = MakeButton(page, "다른 사건 조사하기", .67f, .05f, .96f, .15f, () =>
        {
            onClose();
            OpeningSequence.LoadCaseBriefings();
        });
        page.gameObject.SetActive(false);
        BuildHintChat(data);

        return (quizStatus, quizSubmit, group, selectionLabel, page);
    }

    void BuildHintChat(DeductionQuiz data)
    {
        var topics = data.IsCafeCase
            ? new[] { "범인 지목", "사망 경위", "증거 해석", "지목 근거" }
            : data.UsesRadioGrading
            ? new[] { "범인 지목", "범행 동기", "출입 기록", "청취자 문자", "라디오 방송" }
            : new[] { "범인 지목", "범행 동기", "살해 도구", "사망 시각", "이동 경로" };
        var replies = data.IsCafeCase
            ? new[]
            {
                "먼저 용의자들이 피해자와 어떤 관계였는지 정리해 보게. 누가 어떤 정보를 알고 있었지?",
                "눈에 띄는 정황 하나로 결론을 내리기 전에, 사건 전 기록과 현장에서 확인한 물건을 비교해 보게.",
                "피해자가 직접 올린 사진을 확대해서 현장의 물건과 대조해 보게. 색 말고도 비교할 특징이 있나?",
                "대화에서 직접 말을 건 사람과 같은 내용을 확인할 수 있었던 사람을 구분해 보게.",
            }
            : data.UsesRadioGrading
            ? new[]
            {
                "용의자들이 말한 동선과 출입 기록을 대조해 보게. 피해자와 마주칠 기회가 있었는지도 살펴보고.",
                "편집 전후의 인터뷰 내용을 비교해 보게. 빠진 대목이 공개되면 누가 곤란해질까?",
                "재입실 시각을 용의자의 결제와 복귀 기록 사이에 놓아 보게. 그때 확인할 수 없는 행적이 있나?",
                "발신번호를 다른 전화기의 번호와 대조해 보게. 문자 접수와 방송 멘트 중 어느 쪽이 먼저였는지도 확인하게.",
                "비 소식이 들어온 시각과 날씨 멘트가 나간 시각을 비교해 보게. 진행자가 실제 날씨를 반영했나?",
            }
            : new[]
            {
                "세 용의자와 피해자의 관계를 비교해 보게. 사건 직전에 피해자와 갈등이 있었는지도 살펴보고.",
                "교수의 연구실 책상을 다시 살펴보게. 서로 이어지는 단서가 있지 않나?",
                "사건 보고서를 다시 살펴보게. 거기 나온 물건을 다른 증거에서도 찾아볼 수 있겠나?",
                "시계가 멈춘 시각을 다른 기록과 대조해 보게. 피해자가 살아 있었다는 걸 마지막으로 확인할 수 있는 기록은 뭔가?",
                "복도 CCTV가 어디까지 찍는지 확인해 보게. 카메라에 잡히지 않고 같은 층에 갈 수 있는 길이 있나?",
            };

        hintChat = FramedBox("Detective chat", sheet, .039f, .05f, .961f, .857f, Panel, Rim);
        var title = Label(hintChat, "탐정", .05f, .83f, .72f, .96f, 28);
        title.fontStyle = FontStyles.Bold;
        MakeButton(hintChat, "닫기", .79f, .84f, .95f, .95f, CloseHintChat);

        var questionBubble = FramedBox("Player message", hintChat, .31f, .60f, .95f, .76f, Control, Rim);
        var question = Label(questionBubble, "", .04f, .08f, .96f, .92f, 20);
        questionBubble.gameObject.SetActive(false);
        var replyBubble = FramedBox("Detective message", hintChat, .05f, .32f, .8f, .56f, Paper, Rim);
        var reply = Label(replyBubble, "어느 부분을 같이 살펴볼까?", .04f, .08f, .96f, .92f, 21);
        reply.enableAutoSizing = true;
        reply.fontSizeMin = 14;
        reply.fontSizeMax = 21;

        for (int i = 0; i < topics.Length; i++)
        {
            int index = i;
            float left = .05f + .18f * i;
            MakeButton(hintChat, topics[i], left, .09f, left + .17f, .23f, () =>
            {
                question.text = topics[index] + "에 대해 힌트를 주세요.";
                questionBubble.gameObject.SetActive(true);
                reply.text = replies[index];
            });
        }
        hintChat.gameObject.SetActive(false);
    }

    void OpenHintChat(RectTransform source)
    {
        hintChatReturnPage = source;
        source.gameObject.SetActive(false);
        hintChat.gameObject.SetActive(true);
    }

    void CloseHintChat()
    {
        if (hintChatReturnPage == null) return;
        hintChat.gameObject.SetActive(false);
        hintChatReturnPage.gameObject.SetActive(true);
        hintChatReturnPage = null;
    }

    void ShowQuizForm()
    {
        form.gameObject.SetActive(true);
        resultPage.gameObject.SetActive(false);
        SetBusy(false);
        SetStatus("");
    }

    public IEnumerator ShowQuizResult(bool culpritCorrect, bool[] answersCorrect, bool passed, HashSet<int> partialCredit)
    {
        int total = answersCorrect.Length + 1, score = culpritCorrect ? 1 : 0;
        foreach (bool ok in answersCorrect) if (ok) score++;
        quizVerdict.text = passed ? "사건 종결" : "추가 수사가 필요하다";
        quizVerdict.color = passed ? (Color)new Color32(180, 198, 166, 255) : Accent;
        quizRetry.gameObject.SetActive(!passed);
        quizOtherCase.gameObject.SetActive(passed);
        quizSummary.text = quiz.UsesRadioGrading && partialCredit.Count > 0 ? $"점수 {score + partialCredit.Count * 0.5m:0.#} / {total}" : $"정답 {score} / {total}";
        float verdictWidth = quizVerdict.GetPreferredValues(quizVerdict.text).x;
        quizSummary.rectTransform.offsetMin = new Vector2(verdictWidth + 24f, 0);
        for (int i = 0; i < quizMarks.Length; i++)
        {
            bool ok = i == 0 ? culpritCorrect : answersCorrect[i - 1];
            bool partial = partialCredit.Contains(i + 1);
            quizMarks[i].text = ok ? "정답" : partial ? "보완 필요" : "오답";
            quizMarks[i].color = ok ? (Color)new Color32(180, 198, 166, 255) : partial ? Muted : Accent;
        }
        // 신고용 기록 (버튼을 누를 때만 전송)
        var answerLines = new List<string> { $"[{quiz.SuspectTitle}] {draft.SuspectId}" };
        for (int i = 0; i < quizInputs.Length; i++)
            answerLines.Add($"[{quiz.Questions[i].Text}] {quizInputs[i].text}");
        reportAnswers = string.Join("\n\n", answerLines);
        var resultLines = new List<string> { $"{quizVerdict.text} · {quizSummary.text}" };
        for (int i = 0; i < quizMarks.Length; i++) resultLines.Add($"{i + 1}번: {quizMarks[i].text}");
        reportResult = string.Join("\n", resultLines);
        quizReport.interactable = true;
        quizReportLabel.text = "채점이 잘못됐어요!";
        reportBubble.SetActive(false);

        quizFeedback.text = passed ? "훌륭하군. 사건의 진상을 밝혀냈네."
            : quiz.IsCafeCase ? "결론과 그 결론을 뒷받침하는 근거를 한 번 더 확인해 보게."
            : quiz.UsesRadioGrading ? RadioPartialCreditHint
            : ProfessorHint(culpritCorrect, answersCorrect);
        form.gameObject.SetActive(false);
        resultPage.gameObject.SetActive(true);
        yield break;
    }

    GameObject reportBubble;
    static Sprite circleSprite;

    static Sprite Circle()
    {
        if (circleSprite) return circleSprite;
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        float radius = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Mathf.Sqrt((x + .5f - radius) * (x + .5f - radius) + (y + .5f - radius) * (y + .5f - radius));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(radius - d) * 255));
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return circleSprite = Sprite.Create(texture, new UnityEngine.Rect(0, 0, size, size), new Vector2(.5f, .5f), 100);
    }

    // 결과 화면 오른쪽 위 동그란 신고 아이콘. 마우스를 올리면 말풍선이 뜬다.
    Button ReportIcon(RectTransform page)
    {
        var rim = Rect("Report icon", page, 1, 1, 1, 1);
        rim.pivot = new Vector2(1, 1);
        rim.sizeDelta = new Vector2(46, 46);
        rim.anchoredPosition = new Vector2(-20, -20);
        var rimImage = rim.gameObject.AddComponent<Image>();
        rimImage.sprite = Circle();
        rimImage.color = Rim;
        var fill = Rect("Fill", rim, 0, 0, 1, 1);
        fill.offsetMin = new Vector2(2, 2);
        fill.offsetMax = new Vector2(-2, -2);
        var fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.sprite = Circle();
        fillImage.color = Control;
        var mark = Label(fill, "!", 0, 0, 1, 1, 26, TextAlignmentOptions.Center);
        mark.fontStyle = FontStyles.Bold;
        var button = rim.gameObject.AddComponent<Button>();
        StyleControl(button, fillImage);
        button.onClick.AddListener(SendGradingReport);

        var bubble = Rect("Report bubble", rim, 0, .5f, 0, .5f);
        bubble.pivot = new Vector2(1, .5f);
        bubble.sizeDelta = new Vector2(230, 42);
        bubble.anchoredPosition = new Vector2(-10, 0);
        var bubbleImage = bubble.gameObject.AddComponent<Image>();
        bubbleImage.color = Rim;
        bubbleImage.raycastTarget = false;
        var bubbleFill = Box("Fill", bubble, 0, 0, 1, 1, new Color32(43, 45, 43, 255));
        bubbleFill.offsetMin = new Vector2(1, 1);
        bubbleFill.offsetMax = new Vector2(-1, -1);
        bubbleFill.GetComponent<Image>().raycastTarget = false;
        quizReportLabel = Label(bubbleFill, "채점이 잘못됐어요!", .04f, 0, .96f, 1, 18, TextAlignmentOptions.Center);
        reportBubble = bubble.gameObject;
        reportBubble.SetActive(false);

        var trigger = rim.gameObject.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => reportBubble.SetActive(true));
        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ => { if (quizReport.interactable) reportBubble.SetActive(false); });
        trigger.triggers.Add(enter);
        trigger.triggers.Add(exit);
        return button;
    }

    void SendGradingReport()
    {
        if (!quizReport.interactable) return;
        quizReport.interactable = false;
        quizReportLabel.text = "보내는 중…";
        reportBubble.SetActive(true);
        string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
        string caseName = scene == OpeningSequence.HotelGymScenePath ? "01 카페 살인사건"
            : scene == OpeningSequence.TeamGameScenePath ? "03 교수 살인사건"
            : quiz.UsesRadioGrading ? "02 비 오는 밤의 라디오" : scene;
        var form = new WWWForm();
        form.AddField(ReportCaseField, caseName);
        form.AddField(ReportAnswerField, reportAnswers ?? "");
        form.AddField(ReportResultField, reportResult ?? "");
        var request = UnityEngine.Networking.UnityWebRequest.Post(ReportFormUrl, form);
        request.timeout = 20;
        request.SendWebRequest().completed += _ =>
        {
            bool ok = request.result == UnityEngine.Networking.UnityWebRequest.Result.Success;
            request.Dispose();
            if (quizReportLabel == null) return;
            quizReportLabel.text = ok ? "신고 완료. 고마워요!" : "전송 실패 (다시 누르기)";
            reportBubble.SetActive(true);
            if (!ok) quizReport.interactable = true;
        };
    }

    static string ProfessorHint(bool culpritCorrect, bool[] answersCorrect)
    {
        if (!culpritCorrect) return "용의자들의 진술과 서로의 관계를 다시 살펴보게.";
        if (!answersCorrect[0]) return "피해자와 용의자 사이에 무슨 일이 있었는지 살펴보게.";
        if (!answersCorrect[1]) return "현장에서 확인한 물건들의 특징을 다시 살펴보게.";
        if (!answersCorrect[2]) return "시간을 확인할 수 있는 기록들을 서로 대조해 보게.";
        return "건물 안의 이동 경로와 남아 있는 기록을 다시 확인해 보게.";
    }

    RectTransform Block(RectTransform content, string name, float height, Color fill)
    {
        var block = FramedBox(name, content, 0, 0, 1, 1, fill, Rim);
        var element = block.gameObject.AddComponent<LayoutElement>();
        element.minHeight = element.preferredHeight = height;
        ForwardScroll(block.gameObject);
        return block;
    }

    TMP_InputField QuestionBlock(RectTransform content, string title)
    {
        var section = Block(content, title, QuestionBlockHeight, InputFill);
        var header = Rect("Section header", section, 0, 1, 1, 1);
        header.offsetMin = new Vector2(0, -QuestionHeaderHeight);
        header.gameObject.AddComponent<Image>().color = Header;
        header.GetComponent<Image>().raycastTarget = false;
        var caption = Label(header, title, .018f, 0, .982f, 1, 18);
        caption.fontStyle = FontStyles.Bold;
        caption.enableAutoSizing = true;
        caption.fontSizeMin = 13;
        caption.fontSizeMax = 18;
        var field = Box("Input", section, 0, 0, 1, 1, InputFill);
        field.offsetMax = new Vector2(0, -QuestionHeaderHeight);
        var view = Rect("Text Area", field, .016f, .1f, .984f, .9f);
        view.gameObject.AddComponent<RectMask2D>();
        var text = Label(view, "", 0, 0, 1, 1, 20, TextAlignmentOptions.TopLeft);
        var placeholder = Label(view, "답을 입력하세요", 0, 0, 1, 1, 18, TextAlignmentOptions.TopLeft);
        placeholder.color = new Color32(110, 116, 110, 255);
        var input = field.gameObject.AddComponent<SafeInputField>();
        input.textViewport = view;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.targetGraphic = field.GetComponent<Image>();
        input.lineType = TMP_InputField.LineType.MultiLineNewline;
        input.customCaretColor = true;
        input.caretColor = Ink;
        input.selectionColor = new Color32(120, 142, 124, 170);
        input.richText = false;
        input.characterLimit = PlayerAnswer.FieldLimit;
        ForwardScroll(field.gameObject);
        return input;
    }

    // 입력칸·버튼 위에서 마우스 휠을 굴려도 페이지 전체가 스크롤되게 한다.
    void ForwardScroll(GameObject target) => target.AddComponent<QuizScrollForwarder>().Target = quizScroll;
}

sealed class QuizScrollForwarder : MonoBehaviour, IScrollHandler
{
    public ScrollRect Target;
    public void OnScroll(PointerEventData eventData)
    {
        if (Target) Target.OnScroll(eventData);
    }
}
