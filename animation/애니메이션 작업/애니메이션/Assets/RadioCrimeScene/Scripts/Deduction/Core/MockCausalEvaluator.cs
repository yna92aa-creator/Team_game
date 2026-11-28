using System;
using System.Linq;

[Serializable] public sealed class MockCriterionScore { public string id; public int score; }

public static class MockCausalEvaluator
{
    public static CausalEvaluationResult Evaluate(CaseAnswerData data, int defaultScore, MockCriterionScore[] overrides)
    {
        return new CausalEvaluationResult
        {
            criteria = data.criteria.Select(criterion => new CriterionResult
            {
                id = criterion.id,
                score = overrides?.FirstOrDefault(x => x != null && x.id == criterion.id)?.score ?? defaultScore,
                reason = "개발용 설정값"
            }).ToArray(),
            contradictions = Array.Empty<string>(),
            feedback = "개발용 MOCK 결과입니다. Inspector에 지정한 샘플 점수를 표시합니다."
        };
    }
}
