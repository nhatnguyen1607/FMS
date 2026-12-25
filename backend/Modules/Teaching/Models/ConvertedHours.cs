using Fms.Lecturers.Interfaces;

namespace Fms.Teaching.Models;

/// <summary>
/// Credits times the hours of one credit, the size coefficient and the language coefficient. The school has to confirm
/// this formula (BR-TEACH-02). No value is built in: without every approved coefficient there are no hours.
/// </summary>
internal sealed record ConvertedHours(decimal SizeCoefficient, decimal LanguageCoefficient, decimal Hours)
{
    internal static ConvertedHours? Calculate(IReadOnlyList<Coefficient> coefficients, short credits, int studentCount, string language)
    {
        if (Find(coefficients, RuleCodes.HoursPerCredit, credits) is not { } perCredit) return null;
        if (Find(coefficients, RuleCodes.ClassSize, studentCount) is not { } size) return null;
        if (Find(coefficients, RuleCodes.LanguagePrefix + language, studentCount) is not { } languageValue) return null;
        return new(size, languageValue, Math.Round(credits * perCredit * size * languageValue, 2, MidpointRounding.AwayFromZero));
    }

    /// <summary>The approved coefficients that a class still needs.</summary>
    internal static IReadOnlyList<string> FindMissing(IReadOnlyList<Coefficient> coefficients, short credits, int studentCount, string language)
    {
        (string Code, decimal Amount)[] needed =
            [(RuleCodes.HoursPerCredit, credits), (RuleCodes.ClassSize, studentCount), (RuleCodes.LanguagePrefix + language, studentCount)];
        return [.. needed.Where(item => Find(coefficients, item.Code, item.Amount) is null).Select(item => item.Code)];
    }

    private static decimal? Find(IReadOnlyList<Coefficient> coefficients, string code, decimal amount) =>
        coefficients.FirstOrDefault(item => item.Code == code && !(item.Min > amount) && !(item.Max < amount))?.Value;
}
