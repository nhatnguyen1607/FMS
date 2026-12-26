using System.Globalization;

namespace Fms.Shared.Http;

/// <summary>Readers for the query parameters of paged lists. An empty parameter counts as absent.</summary>
public static class QueryValues
{
    private const int LongestSearch = 100;
    private const int DefaultPageSize = 20;
    private const int LargestPageSize = 100;

    public static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    public static bool TryReadSearch(string? value, out string? search)
    {
        search = NullIfEmpty(value?.Trim());
        return search is null || (search.Length <= LongestSearch && !search.Contains('\0'));
    }

    public static bool TryReadId(string? value, out Guid? id)
    {
        id = Guid.TryParse(value, out var parsed) ? parsed : null;
        return id is not null || string.IsNullOrEmpty(value);
    }

    /// <summary>A flag is sent as "true" or left out.</summary>
    public static bool TryReadFlag(string? value, out bool flag)
    {
        flag = value == "true";
        return flag || string.IsNullOrEmpty(value);
    }

    public static bool TryReadDay(string? value, out DateOnly? day)
    {
        day = DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
        return day is not null || string.IsNullOrEmpty(value);
    }

    public static bool TryReadPage(string? value, out int page) => TryReadNumber(value, 1, int.MaxValue, out page);

    public static bool TryReadPageSize(string? value, out int pageSize) =>
        TryReadNumber(value, DefaultPageSize, LargestPageSize, out pageSize);

    private static bool TryReadNumber(string? value, int fallback, int largest, out int number)
    {
        number = fallback;
        return string.IsNullOrEmpty(value) ||
            (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= 1 && number <= largest);
    }
}
