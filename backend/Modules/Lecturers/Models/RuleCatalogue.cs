using Fms.Lecturers.Interfaces;

namespace Fms.Lecturers.Models;

/// <summary>What may be entered for a number. The bounds only catch typing mistakes: FMS has no value of its own.</summary>
internal sealed record RuleDefinition(string Code, string Kind, decimal Smallest, decimal Largest, bool IsWhole = false)
{
    internal const string Coefficient = "COEFFICIENT";
    internal const string Limit = "LIMIT";
}

internal static class RuleCatalogue
{
    private const string Weights = "THESIS_WEIGHTS";
    private static readonly string[] WeightCodes = [RuleCodes.SupervisorWeight, RuleCodes.ReviewerWeight, RuleCodes.CouncilWeight];

    private static readonly RuleDefinition[] All =
    [
        new(RuleCodes.HoursPerCredit, RuleDefinition.Coefficient, 0, 100),
        new(RuleCodes.ClassSize, RuleDefinition.Coefficient, 0, 10),
        new(RuleCodes.LanguagePrefix + "VI", RuleDefinition.Coefficient, 0, 10),
        new(RuleCodes.LanguagePrefix + "EN", RuleDefinition.Coefficient, 0, 10),
        new(RuleCodes.ThesisHours, RuleDefinition.Coefficient, 0, 1000),
        new(RuleCodes.IndexedPaperTarget, RuleDefinition.Limit, 1, 10000, IsWhole: true),
        new(RuleCodes.SupervisedTheses, RuleDefinition.Limit, 1, 1000, IsWhole: true),
        .. WeightCodes.Select(code => new RuleDefinition(code, RuleDefinition.Coefficient, 0, 100)),
        new(RuleCodes.PassMark, RuleDefinition.Limit, 0, 10),
        .. new[] { "ISI_Q12", "ISI_Q34", "SCOPUS", "DOMESTIC", "PROJECT", "BOOK" }
            .Select(category => new RuleDefinition(RuleCodes.ResearchHoursPrefix + category, RuleDefinition.Coefficient, 0, 5000)),
        new(RuleCodes.LeadAuthorShare, RuleDefinition.Coefficient, 0, 100),
    ];

    internal static RuleDefinition? Find(string? code) => All.FirstOrDefault(definition => definition.Code == code);

    /// <summary>Numbers that only make sense together lose their approval together.</summary>
    internal static string GroupOf(string code) => WeightCodes.Contains(code) ? Weights : code;

    /// <summary>Returns what is wrong with the weights, or null.</summary>
    internal static string? CheckWeights(IReadOnlyCollection<RuleValue> rules)
    {
        var weights = rules.Where(rule => WeightCodes.Contains(rule.Code)).ToList();
        return weights.Count == 0 || (weights.Count == WeightCodes.Length && weights.Sum(rule => rule.Value) == 100)
            ? null
            : "Hãy nhập đủ ba trọng số điểm khóa luận, tổng đúng 100%.";
    }
}
