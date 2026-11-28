using System;
using System.Collections.Generic;
using System.Linq;

public sealed class DeductionResult
{
    public double Keyword, Causal, Final;
    public bool CulpritMatches, Passed;
    public Dictionary<string, bool> KeywordMatches;
}

public static class DeductionEvaluator
{
    public static DeductionResult Evaluate(CaseAnswerData data, GradingSettings settings, PlayerAnswer answer,
        double keyword, Dictionary<string, bool> matches, Dictionary<string, int> scores)
    {
        int weight = settings.keywordWeight + settings.causalWeight;
        if (weight <= 0) throw new ArgumentException("채점 반영 비율의 합은 0보다 커야 합니다.");
        double causal = (double)data.criteria.Sum(x => (long)x.weight * scores[x.id])
            / data.criteria.Sum(x => (long)x.weight);
        double final = (keyword * settings.keywordWeight + causal * settings.causalWeight) / weight;
        bool correct = answer.suspectId == data.culpritId;
        bool pass = (!settings.requireCulpritMatch || correct)
            && final >= settings.passScore && causal >= settings.minimumCausal
            && (!settings.useMinimumKeyword || keyword >= settings.minimumKeyword)
            && (!settings.requireMandatoryCriteria
                || data.criteria.All(x => !x.required || scores[x.id] >= settings.requiredCriterionMinimum));
        return new DeductionResult
        {
            Keyword = keyword, Causal = causal, Final = final, CulpritMatches = correct,
            Passed = pass, KeywordMatches = matches
        };
    }
}