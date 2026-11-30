using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

[DisallowMultipleComponent]
public sealed class DeductionManager : MonoBehaviour
{
    [SerializeField] TextAsset caseFile;
    [SerializeField] GradingSettings settings = new GradingSettings();
    [SerializeField] bool mockMode;
    [SerializeField] int mockScore;
    [SerializeField] MockCriterionScore[] mockOverrides;
    [SerializeField] string endpoint = "http://127.0.0.1:8765/grade";
    [SerializeField, Min(1)] int timeoutSeconds = 45;

    CaseAnswerData data;
    DeductionSubmissionUI ui;
    AudioSource menuClickSource;
    UnityWebRequest pending;
    bool open, busy, mockSession;
    CursorLockMode originalLock;
    bool originalVisibility;

    public bool IsOpen => open;
    public bool IsDeductionPageOpen => open && ui.IsDeductionVisible;
    public bool IsRequestOpen => open && ui.IsRequestVisible;

    public void Open()
    {
        if (open) return;
        mockSession = Debug.isDebugBuild && mockMode;
        if (ui == null)
        {
            bool teamCase = gameObject.scene.path == OpeningSequence.TeamGameScenePath;
            var asset = caseFile;
            if (!asset && !teamCase)
                asset = Resources.Load<TextAsset>("Deduction/rainy_night_radio_01");
            try { if (asset != null) data = JsonUtility.FromJson<CaseAnswerData>(asset.text); }
            catch (ArgumentException) { data = null; }
            ui = new DeductionSubmissionUI(transform, data?.suspects, Submit, ResumeInvestigation,
                teamCase ? OpeningSequence.TeamGameScenePath : FirstPersonDetective.RadioScenePath);
            var menuClick = Resources.Load<AudioClip>(OpeningSequence.MenuClickPath);
            if (menuClick)
            {
                menuClickSource = gameObject.AddComponent<AudioSource>();
                menuClickSource.playOnAwake = false;
                menuClickSource.clip = menuClick;
                menuClickSource.volume = OpeningSequence.MenuClickVolume;
            }
        }
        ui.SetMockMode(mockSession);
        originalLock = Cursor.lockState;
        originalVisibility = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        open = true;
        ui.Show();
        if (data == null && gameObject.scene.path == OpeningSequence.TeamGameScenePath)
            ui.SetSubmissionUnavailable("이 사건의 추리 채점은 아직 제공되지 않습니다.");
    }

    public void ShowReport()
    {
        if (open) ui.ShowReport();
    }

    public void ShowRequest()
    {
        if (open) ui.ShowRequest();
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
                pending = AICausalEvaluator.Create(endpoint, answer, data, timeoutSeconds);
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
        string feedback = mockSession ? causal.feedback : AICausalEvaluator.SafeFeedback(causal.feedback);
        if (!result.Passed && !mockSession)
        {
            var hint = data.criteria.Where(x => scores[x.id] < 100 && !string.IsNullOrWhiteSpace(x.hint))
                .OrderBy(x => scores[x.id]).ThenByDescending(x => x.weight).FirstOrDefault()?.hint;
            if (!string.IsNullOrEmpty(hint) && !feedback.Contains(hint)) feedback += "\n" + hint;
            else if (!result.CulpritMatches) feedback += "\n지목한 용의자를 그 증거가 뒷받침하는지 다시 확인해 보게.";
        }
        yield return ui.ShowResult(result, feedback);
    }
}
