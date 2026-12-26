using System.Globalization;

namespace Fms.Shared.Http;

/// <summary>People read "Học kỳ 1, 2026–2027" for the code 20261.</summary>
public static class SemesterLabels
{
    public static string DisplayName(string code) => code.Length > 4 && int.TryParse(code.AsSpan(0, 4), CultureInfo.InvariantCulture, out var year)
        ? $"Học kỳ {code[4..]}, {year}–{year + 1}" : code;

    /// <summary>The same name in a query. The column holds the code.</summary>
    public static string DisplayNameSql(string column) =>
        $"'Học kỳ ' || substr({column},5) || ', ' || left({column},4) || '–' || (left({column},4)::int + 1)";
}
