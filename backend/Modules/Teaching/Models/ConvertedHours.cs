using Fms.Lecturers.Interfaces;

namespace Fms.Teaching.Models;

/// <summary>
/// Credits times the hours of one credit, the size coefficient and the language coefficient. The school has to confirm
/// this formula (BR-TEACH-02). No value is built in: without every approved coefficient there are no hours.
/// </summary>
internal sealed record ConvertedHours(decimal SizeCoefficient, decimal LanguageCoefficient, decimal Hours)
{
    internal const string HoursPerCredit = "HOURS_PER_CREDIT";
    internal const string Size = "K_SIZE";
    internal const string LanguagePrefix = "K_LANG_";

    internal static ConvertedHours? Calculate(IReadOnlyList<Coefficient> coefficients, short credits, int studentCount, string language)
    {
        if (Find(coefficients, HoursPerCredit, credits) is not { } perCredit) return null;
        if (Find(coefficients, Size, studentCount) is not { } size) return null;
        if (Find(coefficients, LanguagePrefix + language, studentCount) is not { } languageValue) return null;
        return new(size, languageValue, Math.Round(credits * perCredit * size * languageValue, 2, MidpointRounding.AwayFromZero));
    }

    private static decimal? Find(IReadOnlyList<Coefficient> coefficients, string code, decimal amount) =>
        coefficients.FirstOrDefault(item => item.Code == code && !(item.Min > amount) && !(item.Max < amount))?.Value;
}
