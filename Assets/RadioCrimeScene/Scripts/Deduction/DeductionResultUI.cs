using System.Collections;
using TMPro;
using UnityEngine;

sealed class DeductionResultUI
{
    readonly TMP_Text verdict, culprit, keyword, causal, final, feedback;
    readonly RectTransform keywordBar, causalBar;
    readonly RectTransform review;

    public DeductionResultUI(DeductionSubmissionUI ui, Transform parent)
    {
        verdict = ui.Label(parent, "", 0.04f, 0.79f, 0.96f, 0.96f, 38);
        culprit = ui.Label(parent, "", 0.04f, 0.71f, 0.96f, 0.79f, 23);
        keyword = ui.Label(parent, "", 0.04f, 0.61f, 0.96f, 0.69f, 22);
        keywordBar = Bar(parent, 0.58f);
        causal = ui.Label(parent, "", 0.04f, 0.49f, 0.96f, 0.57f, 22);
        causalBar = Bar(parent, 0.46f);
        final = ui.Label(parent, "", 0.04f, 0.32f, 0.96f, 0.45f, 34);
        review = DeductionSubmissionUI.FramedBox("Detective feedback", parent, .04f, .169f, .96f, .328f,
            new Color32(43, 45, 43, 255), DeductionSubmissionUI.Rim);
        var speaker = ui.Label(review, "탐정의 말", .022f, .68f, .98f, .97f, 16);
        speaker.color = DeductionSubmissionUI.Accent;
        speaker.fontStyle = FontStyles.Bold;
        feedback = ui.Label(review, "", .022f, .08f, .98f, .66f, 18, TextAlignmentOptions.TopLeft);
        feedback.enableAutoSizing = true;
        feedback.fontSizeMin = 13;
        feedback.fontSizeMax = 18;
    }

    static RectTransform Bar(Transform parent, float y)
    {
        var rail = DeductionSubmissionUI.Box("Progress", parent, 0.04f, y, 0.96f, y + 0.02f,
            new Color32(50, 54, 52, 255));
        return DeductionSubmissionUI.Box("Fill", rail, 0, 0, 0, 1, new Color32(139, 157, 141, 255));
    }

    public IEnumerator Animate(DeductionResult result, string explanation)
    {
        verdict.text = result.Passed ? "사건 종결" : "추가 수사가 필요하다";
        verdict.color = result.Passed ? new Color32(180, 198, 166, 255) : DeductionSubmissionUI.Accent;
        culprit.text = result.CulpritMatches ? "범인 지목 일치" : "범인 지목 불일치";
        feedback.text = explanation;
        review.gameObject.SetActive(!string.IsNullOrEmpty(explanation));
        float elapsed = 0;
        while (elapsed < 0.65f)
        {
            Draw(result, Mathf.SmoothStep(0, 1, elapsed / 0.65f));
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
        Draw(result, 1);
    }

    void Draw(DeductionResult score, float progress)
    {
        keyword.text = $"핵심 키워드 일치율   {score.Keyword * progress:F1}%";
        causal.text = $"인과관계 정확도   {score.Causal * progress:F1}%";
        final.text = $"최종 추리 정확도   {score.Final * progress:F1}%";
        keywordBar.anchorMax = new Vector2((float)score.Keyword * progress / 100f, 1);
        causalBar.anchorMax = new Vector2((float)score.Causal * progress / 100f, 1);
    }
}
