using System.Globalization;
using static Fms.Shared.Http.QueryValues;

namespace Fms.Research.Models;

/// <summary>The query parameters of the list, as they arrive.</summary>
internal sealed record OutputQuery(string? Search, string? AcademicYear, string? FacultyId, string? DepartmentId, string? Category,
    string? Status, string? Mine, string? Waiting, string? Page, string? PageSize);

internal sealed record OutputFilter(string? Search, short? AcademicYear, Guid? FacultyId, Guid? DepartmentId, string? Category,
    string? Status, bool OnlyOwn, bool Waiting, int Page, int PageSize)
{
    /// <summary>Returns null when a parameter is not valid. An empty parameter counts as absent.</summary>
    internal static OutputFilter? Read(OutputQuery query)
    {
        var (category, status) = (NullIfEmpty(query.Category), NullIfEmpty(query.Status));
        if (category is not (null or "INDEXED") && !Models.Category.All.Contains(category)) return null;
        if (status is not null && !OutputStatus.All.Contains(status)) return null;
        if (!TryReadFlag(query.Mine, out var mine) || !TryReadFlag(query.Waiting, out var waiting)) return null;
        if (!TryReadSearch(query.Search, out var search) || !TryReadYear(query.AcademicYear, out var year)) return null;
        if (!TryReadId(query.FacultyId, out var faculty) || !TryReadId(query.DepartmentId, out var department)) return null;
        if (!TryReadPage(query.Page, out var page) || !TryReadPageSize(query.PageSize, out var pageSize)) return null;
        return new(search, year, faculty, department, category, status, mine, waiting, page, pageSize);
    }

    internal static bool TryReadYear(string? value, out short? year)
    {
        year = short.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
        return year is not null || string.IsNullOrEmpty(value);
    }
}
