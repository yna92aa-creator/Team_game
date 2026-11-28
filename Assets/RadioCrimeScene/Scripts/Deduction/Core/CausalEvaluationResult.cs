using System;
using System.Collections.Generic;
using System.Linq;

[Serializable]
public sealed class CausalEvaluationResult
{
    public CriterionResult[] criteria;
    public string[] contradictions;
    public string feedback;

    public bool TryValidate(CaseAnswerData data, out Dictionary<string, int> scores)
    {
        scores = new Dictionary<string, int>();
        if (criteria == null || criteria.Length != data.criteria.Length || contradictions == null
            || contradictions.Any(x => x == null) || string.IsNullOrWhiteSpace(feedback)) return false;
        var expected = new HashSet<string>(data.criteria.Select(x => x.id));
        foreach (var item in criteria)
        {
            if (item == null || !expected.Remove(item.id) || !IsScore(item.score)
                || string.IsNullOrWhiteSpace(item.reason)) return false;
            scores.Add(item.id, item.score);
        }
        return true;
    }

    public static bool IsScore(int score) => score == 0 || score == 50 || score == 100;
}

[Serializable]
public sealed class CriterionResult
{
    public string id, reason;
    public int score;
}