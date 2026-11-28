using System;
using UnityEngine;

[Serializable]
public sealed class GradingSettings
{
    [Range(0, 100)] public int keywordWeight = 40, causalWeight = 60;
    [Range(0, 100)] public int passScore = 80, minimumCausal = 70, minimumKeyword = 0;
    [Range(0, 100)] public int requiredCriterionMinimum = 50;
    public bool requireCulpritMatch = true, requireMandatoryCriteria = true, useMinimumKeyword;
}