using System.Globalization;
using Fms.Lecturers.Interfaces;
using Fms.Lecturers.Models;

namespace Fms.Lecturers.Endpoints;

/// <summary>A number that is left out has no value. Every size coefficient names the number of students where it starts.</summary>
internal sealed record RuleInput(string? Code, decimal? Min, decimal? Value);

internal sealed record RuleSheetInput(short AcademicYear, DateTimeOffset? Version, RuleInput[]? Rules)
{
    private const int MostStudents = 1000;

    /// <summary>Returns what is wrong, or null with the numbers.</summary>
    internal string? Read(out List<RuleValue> rules)
    {
        rules = [];
        if (Rules is null || Rules.Any(rule => rule is null)) return "Danh sách hệ số không hợp lệ.";
        foreach (var rule in Rules)
        {
            if (RuleCatalogue.Find(rule.Code) is not { } definition) return "Danh sách hệ số không hợp lệ.";
            if (rule.Value is not { } value || !IsAllowed(value, definition))
                return $"Mỗi số cần nằm trong khoảng cho phép và có tối đa hai chữ số thập phân: {Describe(definition)}.";
            if (definition.Code != RuleCodes.ClassSize) rules.Add(new(definition.Code, null, null, value));
        }
        if (rules.DistinctBy(rule => rule.Code).Count() != rules.Count) return "Mỗi hệ số chỉ nhập một lần.";
        return ReadSizes(rules) ?? RuleCatalogue.CheckWeights(rules);
    }

    /// <summary>Each size ends where the next one starts, so every class has exactly one coefficient.</summary>
    private string? ReadSizes(List<RuleValue> rules)
    {
        var sizes = Rules!.Where(rule => rule.Code == RuleCodes.ClassSize).OrderBy(rule => rule.Min).ToList();
        if (sizes.Count == 0) return null;
        if (sizes[0].Min != 0) return "Bậc sĩ số đầu tiên phải bắt đầu từ 0 sinh viên.";
        if (sizes.Any(size => size.Min > MostStudents || size.Min != decimal.Truncate(size.Min!.Value)))
            return $"Sĩ số bắt đầu của mỗi bậc phải là số nguyên từ 0 đến {MostStudents}.";
        if (sizes.DistinctBy(size => size.Min).Count() != sizes.Count) return "Các bậc sĩ số phải bắt đầu từ những số khác nhau.";
        for (var i = 0; i < sizes.Count; i++)
            rules.Add(new(RuleCodes.ClassSize, sizes[i].Min, i + 1 < sizes.Count ? sizes[i + 1].Min - 1 : null, sizes[i].Value!.Value));
        return null;
    }

    private static bool IsAllowed(decimal value, RuleDefinition definition) =>
        value >= definition.Smallest && value <= definition.Largest && value == Math.Round(value, definition.IsWhole ? 0 : 2);

    private static string Describe(RuleDefinition definition) =>
        string.Create(CultureInfo.GetCultureInfo("vi-VN"),
            $"{definition.Name} từ {definition.Smallest:0.##} đến {definition.Largest:0.##}{(definition.IsWhole ? ", số nguyên" : "")}");
}

internal sealed record YearInput(short AcademicYear, DateTimeOffset? Version);
