using Fms.Lecturers.Interfaces;

namespace Fms.Lecturers.Models;

/// <summary>What may be entered for a number. The bounds only catch typing mistakes: FMS has no value of its own.</summary>
internal sealed record RuleDefinition(string Code, string Name, string Kind, decimal Smallest, decimal Largest, bool IsWhole = false)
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
        new(RuleCodes.HoursPerCredit, "Số giờ cho mỗi tín chỉ", RuleDefinition.Coefficient, 0, 100),
        new(RuleCodes.ClassSize, "Hệ số sĩ số lớp", RuleDefinition.Coefficient, 0.01m, 10),
        new(RuleCodes.LanguagePrefix + "VI", "Hệ số lớp dạy bằng tiếng Việt", RuleDefinition.Coefficient, 0.01m, 10),
        new(RuleCodes.LanguagePrefix + "EN", "Hệ số lớp dạy bằng tiếng Anh", RuleDefinition.Coefficient, 0.01m, 10),
        new(RuleCodes.ThesisHours, "Số giờ cho mỗi khóa luận", RuleDefinition.Coefficient, 0, 1000),
        new(RuleCodes.IndexedPaperTarget, "Chỉ tiêu bài ISI và Scopus trong năm", RuleDefinition.Limit, 1, 10000, IsWhole: true),
        new(RuleCodes.SupervisedTheses, "Số khóa luận tối đa một giảng viên hướng dẫn", RuleDefinition.Limit, 1, 1000, IsWhole: true),
        new(RuleCodes.SupervisorWeight, "Trọng số điểm hướng dẫn", RuleDefinition.Coefficient, 0, 100),
        new(RuleCodes.ReviewerWeight, "Trọng số điểm phản biện", RuleDefinition.Coefficient, 0, 100),
        new(RuleCodes.CouncilWeight, "Trọng số điểm hội đồng", RuleDefinition.Coefficient, 0, 100),
        new(RuleCodes.PassMark, "Mức điểm đạt", RuleDefinition.Limit, 0, 10),
        new(RuleCodes.ResearchHoursPrefix + "ISI_Q12", "Số giờ cho loại Bài báo ISI Q1, Q2", RuleDefinition.Coefficient, 0, 5000),
        new(RuleCodes.ResearchHoursPrefix + "ISI_Q34", "Số giờ cho loại Bài báo ISI Q3, Q4", RuleDefinition.Coefficient, 0, 5000),
        new(RuleCodes.ResearchHoursPrefix + "SCOPUS", "Số giờ cho loại Bài báo Scopus", RuleDefinition.Coefficient, 0, 5000),
        new(RuleCodes.ResearchHoursPrefix + "DOMESTIC", "Số giờ cho loại Bài báo trong nước", RuleDefinition.Coefficient, 0, 5000),
        new(RuleCodes.ResearchHoursPrefix + "PROJECT", "Số giờ cho loại Đề tài", RuleDefinition.Coefficient, 0, 5000),
        new(RuleCodes.ResearchHoursPrefix + "BOOK", "Số giờ cho loại Giáo trình", RuleDefinition.Coefficient, 0, 5000),
        new(RuleCodes.LeadAuthorShare, "Tỷ lệ giờ của tác giả chính", RuleDefinition.Coefficient, 0, 100),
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
