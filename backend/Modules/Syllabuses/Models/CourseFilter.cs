using static Fms.Shared.Http.QueryValues;

namespace Fms.Syllabuses.Models;

/// <summary>The query parameters of the list, as they arrive.</summary>
internal sealed record CourseQuery(string? Search, string? FacultyId, string? DepartmentId, string? Status, string? Page, string? PageSize);

internal sealed record CourseFilter(string? Search, Guid? FacultyId, Guid? DepartmentId, string? Status, int Page, int PageSize)
{
    /// <summary>Returns null when a parameter is not valid. An empty parameter counts as absent.</summary>
    internal static CourseFilter? Read(CourseQuery query)
    {
        var status = NullIfEmpty(query.Status);
        if (status is not null && !SyllabusStatus.All.Contains(status)) return null;
        if (!TryReadSearch(query.Search, out var search)) return null;
        if (!TryReadId(query.FacultyId, out var faculty) || !TryReadId(query.DepartmentId, out var department)) return null;
        if (!TryReadPage(query.Page, out var page) || !TryReadPageSize(query.PageSize, out var pageSize)) return null;
        return new(search, faculty, department, status, page, pageSize);
    }
}
