using System;
using System.Linq;

[Serializable]
public sealed class CaseAnswerData
{
    public string caseId, culpritId, victim, scenario;
    public Suspect[] suspects;
    public KeywordGroup[] keywords;
    public CausalCriterion[] criteria;

    public bool IsValid()
    {
        return !string.IsNullOrWhiteSpace(caseId) && !string.IsNullOrWhiteSpace(scenario)
            && ValidIds(suspects, x => x.id) && suspects.Any(x => x.id == culpritId)
            && suspects.All(x => !string.IsNullOrWhiteSpace(x.name))
            && ValidIds(keywords, x => x.id) && keywords.Sum(x => (long)x.weight) > 0
            && keywords.All(x => x.weight >= 0 && x.aliases != null && x.aliases.Length > 0
                && x.aliases.All(y => !string.IsNullOrWhiteSpace(y)) && x.fields != null
                && x.fields.Length > 0 && x.fields.All(y => y == "motive" || y == "evidence" || y == "timeline"))
            && ValidIds(criteria, x => x.id) && criteria.Sum(x => (long)x.weight) > 0
            && criteria.All(x => x.weight >= 0 && !string.IsNullOrWhiteSpace(x.name)
                && !string.IsNullOrWhiteSpace(x.relationship) && !string.IsNullOrWhiteSpace(x.expected))
            && keywords.All(group => criteria.Any(criterion => criterion.id == group.criterionId))
            && criteria.All(criterion => keywords.Where(group => group.criterionId == criterion.id)
                .Sum(group => (long)group.weight) == criterion.weight);
    }

    static bool ValidIds<T>(T[] items, Func<T, string> id) where T : class =>
        items != null && items.Length > 0 && items.All(x => x != null && !string.IsNullOrWhiteSpace(id(x)))
        && items.Select(id).Distinct().Count() == items.Length;
}

[Serializable] public sealed class Suspect { public string id, name; }
[Serializable] public sealed class KeywordGroup { public string id, criterionId, name; public int weight; public string[] aliases, fields; }
[Serializable] public sealed class CausalCriterion
{
    public string id, name, relationship, expected, alternatives, contradictions, hint;
    public int weight;
    public bool required;
}
