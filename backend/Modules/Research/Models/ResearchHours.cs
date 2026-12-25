using Fms.Lecturers.Interfaces;

namespace Fms.Research.Models;

/// <summary>
/// Splits the hours of an output between its authors. The lead author gets an approved share and all others, inside or outside
/// the faculty, get equal parts of the rest. No value is built in: without an approved number there are no hours.
/// </summary>
internal sealed record ResearchHours(decimal? Total, decimal? LeadShare, int TotalAuthors, IReadOnlyList<string> Missing)
{
    internal const string CategoryPrefix = "RESEARCH_HOURS_";
    internal const string LeadSharePercent = "LEAD_AUTHOR_SHARE";
    private const decimal Cent = 0.01m;

    internal static ResearchHours Read(IReadOnlyList<Coefficient> coefficients, string category, int totalAuthors)
    {
        var total = Find(coefficients, CategoryPrefix + category);
        // One author gets everything, so the share does not matter.
        var share = totalAuthors == 1 ? 100 : Find(coefficients, LeadSharePercent);
        var missing = new List<string>();
        if (total is null) missing.Add(CategoryPrefix + category);
        if (share is null) missing.Add(LeadSharePercent);
        return new(total, share, totalAuthors, missing);
    }

    /// <summary>
    /// One entry for each linked author, in the same order. Hundredths that do not divide evenly go to the co-authors who come first,
    /// so the parts of all authors together are exactly the total.
    /// </summary>
    internal decimal?[] Split(IReadOnlyList<string> roles)
    {
        if (Total is not { } total || LeadShare is not { } share) return new decimal?[roles.Count];
        var lead = Math.Round(total * share / 100, 2, MidpointRounding.AwayFromZero);
        var others = Math.Max(TotalAuthors - 1, 1);
        var rest = total - lead;
        var part = Math.Floor(rest / others * 100) / 100;
        var extraCents = (int)((rest - part * others) / Cent);
        var coAuthor = 0;
        return [.. roles.Select(role => (decimal?)(role == AuthorRole.Lead ? lead : coAuthor++ < extraCents ? part + Cent : part))];
    }

    private static decimal? Find(IReadOnlyList<Coefficient> coefficients, string code) =>
        coefficients.FirstOrDefault(item => item.Code == code)?.Value;
}
