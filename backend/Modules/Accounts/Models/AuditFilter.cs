using System.Globalization;
using static Fms.Shared.Http.QueryValues;

namespace Fms.Accounts.Models;

internal sealed record AuditQuery(string? Search, string? RecordType, string? Source, string? From, string? To,
    string? Page, string? PageSize);

internal sealed record AuditFilter(string? Search, string? RecordType, string? Source, DateOnly? From, DateOnly? To,
    int Page, int PageSize)
{
    internal static AuditFilter? Read(AuditQuery query)
    {
        var source = NullIfEmpty(query.Source);
        if (source is not (null or "person" or "system") || !TryReadSearch(query.Search, out var search) ||
            !TryReadDay(query.From, out var from) || !TryReadDay(query.To, out var to) ||
            !TryReadPage(query.Page, out var page) || !TryReadPageSize(query.PageSize, out var pageSize)) return null;
        return new(search, NullIfEmpty(query.RecordType), source, from, to, page, pageSize);
    }

    private static bool TryReadDay(string? value, out DateOnly? day)
    {
        day = DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed : null;
        return day is not null || string.IsNullOrEmpty(value);
    }
}
