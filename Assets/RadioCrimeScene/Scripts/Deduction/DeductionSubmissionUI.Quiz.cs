using System;
using System.Collections;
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
    Button quizRetry, quizOtherCase;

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
                    if (suspectId == id)
                    {
                        suspectId = null;
                        selectionLabel.text = data.SuspectTitle;
                    }
                    return;
                }
                group.allowSwitchOff = false;
                suspectId = id;
                selectionLabel.text = data.SuspectTitle + " · " + name;
            });
            ForwardScroll(box.gameObject);
        }

        // 2~5. 서술 문제
        quizInputs = new TMP_InputField[data.Questions.Length];
        for (int i = 0; i < data.Questions.Length; i++)
            quizInputs[i] = QuestionBlock(content, data.Questions[i].Text);

        var quizStatus = Label(form, "", .245f, .019f, .70f, .139f, 17);
        quizStatus.color = Muted;
        quizStatus.enableAutoSizing = true;
        quizStatus.fontSizeMin = 12;
        quizStatus.fontSizeMax = 17;
        MakeButton(form, "조사로 돌아가기", .015f, .025f, .225f, .132f, onClose);
        var quizSubmit = MakeButton(form, "탐정에게 제출하기", .72f, .025f, .985f, .132f, () =>
        {
            var answers = new string[quizInputs.Length];
            for (int i = 0; i < answers.Length; i++) answers[i] = quizInputs[i].text;
            onSubmit(suspectId, answers);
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
        MakeButton(page, "조사로 돌아가기", .04f, .05f, .265f, .15f, onClose);
        quizRetry = MakeButton(page, "다시 추리하기", .73f, .05f, .96f, .15f, ShowQuizForm);
        quizOtherCase = MakeButton(page, "다른 사건 조사하기", .735f, .05f, .96f, .15f, () =>
        {
            onClose();
            OpeningSequence.LoadCaseBriefings();
        });
        page.gameObject.SetActive(false);

        return (quizStatus, quizSubmit, group, selectionLabel, page);
    }

    void ShowQuizForm()
    {
        form.gameObject.SetActive(true);
        resultPage.gameObject.SetActive(false);
        SetBusy(false);
        SetStatus("");
    }

    public IEnumerator ShowQuizResult(bool culpritCorrect, bool[] answersCorrect, bool passed, bool listenerPartialCredit)
    {
        int total = answersCorrect.Length + 1, score = culpritCorrect ? 1 : 0;
        foreach (bool ok in answersCorrect) if (ok) score++;
        quizVerdict.text = passed ? "사건 종결" : "추가 수사가 필요하다";
        quizVerdict.color = passed ? (Color)new Color32(180, 198, 166, 255) : Accent;
        quizRetry.gameObject.SetActive(!passed);
        quizOtherCase.gameObject.SetActive(passed);
        quizSummary.text = listenerPartialCredit ? $"점수 {score}.5 / {total}" : $"정답 {score} / {total}";
        float verdictWidth = quizVerdict.GetPreferredValues(quizVerdict.text).x;
        quizSummary.rectTransform.offsetMin = new Vector2(verdictWidth + 24f, 0);
        for (int i = 0; i < quizMarks.Length; i++)
        {
            bool ok = i == 0 ? culpritCorrect : answersCorrect[i - 1];
            bool partial = listenerPartialCredit && i == DeductionQuiz.RadioListenerQuestionIndex + 1;
            quizMarks[i].text = ok ? "정답" : partial ? "부분 정답" : "오답";
            quizMarks[i].color = ok ? (Color)new Color32(180, 198, 166, 255) : partial ? Muted : Accent;
        }
        quizFeedback.text = passed ? "훌륭하군. 사건의 진상을 밝혀냈네."
            : quiz.UsesRadioGrading ? "이 사건을 좀 더 조사하고 오게."
            : ProfessorHint(culpritCorrect, answersCorrect);
        form.gameObject.SetActive(false);
        resultPage.gameObject.SetActive(true);
        yield break;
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
        var input = field.gameObject.AddComponent<TMP_InputField>();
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
