using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

[DisallowMultipleComponent]
public sealed class DeductionManager : MonoBehaviour
{
    static readonly Dictionary<string, DeductionSubmissionUI.Draft> draftsByScene = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDrafts() => draftsByScene.Clear();

    [SerializeField] TextAsset caseFile;
    [SerializeField] GradingSettings settings = new GradingSettings();
    [SerializeField] bool mockMode;
    [SerializeField] int mockScore;
    [SerializeField] MockCriterionScore[] mockOverrides;
    [SerializeField] string endpoint = "http://127.0.0.1:8766/grade";
    [SerializeField] string quizEndpoint = "https://detective-game-llqs.onrender.com/grade";
    [SerializeField, Min(1)] int quizTimeoutSeconds = 120;
    [SerializeField, Min(1)] int timeoutSeconds = 45;

    CaseAnswerData data;
    DeductionQuiz quiz;
    DeductionSubmissionUI ui;
    AudioSource menuClickSource;
    UnityWebRequest pending;
    bool open, busy, mockSession;
    CursorLockMode originalLock;
    bool originalVisibility;

    public bool IsOpen => open;
    public bool IsReportOpen => open && ui.IsReportVisible;
    public bool IsDeductionPageOpen => open && ui.IsDeductionVisible;

    public void Open()
    {
        if (open) return;
        mockSession = Debug.isDebugBuild && mockMode;
        if (ui == null)
        {
            string scenePath = gameObject.scene.path;
            bool radioCase = scenePath == FirstPersonDetective.RadioScenePath;
            var asset = caseFile;
            if (!asset && radioCase)
                asset = Resources.Load<TextAsset>("Deduction/rainy_night_radio_01");
            try { if (asset != null) data = JsonUtility.FromJson<CaseAnswerData>(asset.text); }
            catch (ArgumentException) { data = null; }
            quiz = DeductionQuiz.ForScene(scenePath);
            if (!draftsByScene.TryGetValue(scenePath, out var draft))
            {
                draft = new DeductionSubmissionUI.Draft(quiz?.Questions.Length ?? 3);
                draftsByScene.Add(scenePath, draft);
            }
            ui = quiz != null
                ? new DeductionSubmissionUI(transform, null, Submit, ResumeInvestigation, draft, quiz, SubmitQuiz)
                : new DeductionSubmissionUI(transform, data?.suspects, Submit, ResumeInvestigation, draft);
            var menuClick = Resources.Load<AudioClip>(OpeningSequence.MenuClickPath);
            if (menuClick)
            {
                menuClickSource = gameObject.AddComponent<AudioSource>();
                menuClickSource.playOnAwake = false;
                menuClickSource.clip = menuClick;
                menuClickSource.volume = OpeningSequence.MenuClickVolume;
                TeamGameSoundSettings.Register(menuClickSource);
            }
        }
        ui.SetMockMode(mockSession && quiz == null);
        originalLock = Cursor.lockState;
        originalVisibility = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        open = true;
        ui.Show();
        if (data == null && quiz == null)
            ui.SetSubmissionUnavailable("이 사건의 추리 채점은 아직 제공되지 않습니다.");
    }

    public void ShowReport()
    {
        if (open) ui.ShowReport();
    }

    public void ShowDeduction()
    {
        if (open) ui.ShowDeduction();
    }

    void ResumeInvestigation()
    {
        if (menuClickSource) menuClickSource.Play();
        Close();
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        StopAllCoroutines();
        if (pending != null)
        {
            pending.Abort();
            pending.Dispose();
            pending = null;
        }
        busy = false;
        ui.Hide();
        Cursor.lockState = originalLock;
        Cursor.visible = originalVisibility;
    }

    void Update()
    {
        if (busy) ui.UpdateGradingIndicator();
    }
    void OnDisable() => Close();
    void OnDestroy()
    {
        ui?.Dispose();
        if (menuClickSource) Destroy(menuClickSource);
    }

    void Submit(PlayerAnswer answer)
    {
        if (busy) return;
        if (data == null || !data.IsValid() || settings == null || settings.keywordWeight < 0
            || settings.causalWeight < 0 || settings.keywordWeight + settings.causalWeight <= 0)
        {
            ui.SetStatus("사건 데이터 또는 채점 설정을 확인해 주세요.");
            return;
        }
        if (!data.suspects.Any(x => x.id == answer.suspectId))
        {
            ui.SetStatus("용의자를 한 명 선택해 주세요.");
            return;
        }
        var fields = new[] { answer.motive, answer.evidence, answer.timeline };
        if (fields.Any(string.IsNullOrWhiteSpace))
        {
            ui.SetStatus("세 답안 항목을 모두 작성해 주세요.");
            return;
        }
        if (fields.Any(x => x.Length > PlayerAnswer.FieldLimit) || fields.Sum(x => x.Length) > PlayerAnswer.TotalLimit)
        {
            ui.SetStatus("항목당 2,000자, 전체 5,000자 이내로 작성해 주세요.");
            return;
        }
        answer.caseId = data.caseId;
        busy = true;
        ui.SetBusy(true);
        StopAllCoroutines();
        StartCoroutine(Grade(answer));
    }

    void SubmitQuiz(string suspectId, string[] answers)
    {
        if (busy) return;
        if (!int.TryParse(suspectId, out int suspect) || suspect < 0 || suspect >= quiz.Suspects.Length)
        {
            ui.SetStatus("범인을 한 명 지목해 주세요.");
            return;
        }
        if (!quiz.UsesRadioGrading && answers.Any(string.IsNullOrWhiteSpace))
        {
            ui.SetStatus("모든 문제의 답을 작성해 주세요.");
            return;
        }
        busy = true;
        ui.SetBusy(true);
        StartCoroutine(GradeQuiz(suspect, answers));
    }

    IEnumerator GradeQuiz(int suspect, string[] answers)
    {
        if (string.IsNullOrEmpty(quizEndpoint))
        {
            // 채점 서버 연결을 끊어 둔 동안: 키워드로 채점 (탐정 채점 연출은 잠깐 보여 준다)
            if (quiz.HasKeywords) yield return new WaitForSecondsRealtime(3.5f);
            busy = false;
            ui.SetBusy(false);
            if (!quiz.HasKeywords)
            {
                ui.SetStatus("지금은 채점 서버가 꺼져 있어 채점할 수 없습니다.");
                yield break;
            }
            bool culprit = suspect == quiz.CulpritIndex;
            var ok = new bool[answers.Length];
            for (int i = 0; i < ok.Length; i++) ok[i] = quiz.IsCorrect(i, answers[i]);
            yield return ui.ShowQuizResult(culprit, ok, quiz.HasPassed(culprit, ok), new HashSet<int>());
            yield break;
        }
        var submitted = new Dictionary<int, string> { [1] = quiz.Suspects[suspect] };
        for (int i = 0; i < answers.Length; i++)
            submitted.Add(i + 2, answers[i]);

        UnityWebRequestAsyncOperation operation = null;
        string error = "채점에 실패했습니다. 다시 제출하세요.";
        try
        {
            pending = AICausalEvaluator.CreateQuiz(quizEndpoint, quiz.GradingCaseId, submitted, quizTimeoutSeconds);
            operation = pending.SendWebRequest();
        }
        catch (Exception)
        {
            error = "채점 서버에 연결할 수 없습니다. 인터넷 연결을 확인한 뒤 다시 제출하세요.";
        }

        Dictionary<int, bool> verdicts = null;
        HashSet<int> partialCredit = null;
        if (operation != null)
        {
            yield return operation;
            if (pending.result == UnityWebRequest.Result.Success)
            {
                try { verdicts = AICausalEvaluator.ParseQuiz(pending.downloadHandler.text, submitted, out partialCredit); }
                catch (Newtonsoft.Json.JsonException) { }
            }
            else if (pending.responseCode == 0 && pending.error == "Request timeout")
                error = "채점 시간이 초과됐습니다. 다시 제출하세요.";
            else error = AICausalEvaluator.ErrorMessage(pending);
        }
        pending?.Dispose();
        pending = null;
        busy = false;
        ui.SetBusy(false);
        if (verdicts == null)
        {
            ui.SetStatus(error);
            yield break;
        }

        bool culpritCorrect = verdicts[1];
        var correct = new bool[answers.Length];
        for (int i = 0; i < correct.Length; i++)
            correct[i] = verdicts[i + 2];
        yield return ui.ShowQuizResult(culpritCorrect, correct, quiz.HasPassed(culpritCorrect, correct), partialCredit);
    }

    IEnumerator Grade(PlayerAnswer answer)
    {
        yield return null;
        double keyword = KeywordEvaluator.Evaluate(data, answer, out var matches);
        CausalEvaluationResult causal = null;
        string error = null;
        if (mockSession)
        {
            causal = MockCausalEvaluator.Evaluate(data, mockScore, mockOverrides);
        }
        else
        {
            UnityWebRequestAsyncOperation operation = null;
            try
            {
                pending = AICausalEvaluator.Create(endpoint, answer, timeoutSeconds);
                operation = pending.SendWebRequest();
            }
            catch (Exception)
            {
                error = "채점 서버 주소와 Unity의 HTTP 연결 설정을 확인해 주세요.";
            }
            if (operation != null)
            {
                yield return operation;
                if (pending.result == UnityWebRequest.Result.Success)
                {
                    try { causal = AICausalEvaluator.Parse(pending.downloadHandler.text); }
                    catch (Newtonsoft.Json.JsonException) { }
                    catch (OverflowException) { }
                }
                else error = AICausalEvaluator.ErrorMessage(pending);
            }
            pending?.Dispose();
            pending = null;
        }

        busy = false;
        ui.SetBusy(false);
        if (causal == null || !causal.TryValidate(data, out var scores))
        {
            ui.SetStatus(error ?? "채점 응답 또는 Mock 점수가 올바르지 않습니다. 확인 후 다시 제출하세요.");
            yield break;
        }

        var result = DeductionEvaluator.Evaluate(data, settings, answer, keyword, matches, scores);
        string feedback = result.Passed ? "" : "이 사건을 좀 더 조사하고 오게.";
        yield return ui.ShowResult(result, feedback);
    }
}
