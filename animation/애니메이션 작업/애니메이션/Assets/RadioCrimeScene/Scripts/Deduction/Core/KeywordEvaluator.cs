using System.Collections.Generic;
using System.Linq;
using System.Text;

public static class KeywordEvaluator
{
    public static double Evaluate(CaseAnswerData data, PlayerAnswer answer, out Dictionary<string, bool> matches)
    {
        matches = new Dictionary<string, bool>();
        var fields = new Dictionary<string, string>();
        foreach (var name in new[] { "motive", "evidence", "timeline" })
            fields.Add(name, Normalize(answer.Field(name)));
        long earned = 0;
        foreach (var group in data.keywords)
        {
            bool match = group.aliases.Select(Normalize).Any(alias =>
                alias.Length > 0 && group.fields.Any(field => fields[field].Contains(alias)));
            matches.Add(group.id, match);
            if (match) earned += group.weight;
        }
        return 100d * earned / data.keywords.Sum(group => (long)group.weight);
    }

    static string Normalize(string value) => string.Concat((value ?? "").Normalize(NormalizationForm.FormKC)
        .Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
}