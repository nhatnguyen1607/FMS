using static Fms.Shared.Http.QueryValues;

namespace Fms.Catalog.Models;

/// <summary>The query parameters of the course list, as they arrive.</summary>
internal sealed record CourseQuery(string? Search, string? FacultyId, string? DepartmentId, string? Page, string? PageSize);

internal sealed record CourseFilter(string? Search, Guid? FacultyId, Guid? DepartmentId, int Page, int PageSize)
{
    /// <summary>Returns null when a parameter is not valid. An empty parameter counts as absent.</summary>
    internal static CourseFilter? Read(CourseQuery query)
    {
        if (!TryReadSearch(query.Search, out var search)) return null;
        if (!TryReadId(query.FacultyId, out var facultyId) || !TryReadId(query.DepartmentId, out var departmentId)) return null;
        if (!TryReadPage(query.Page, out var page) || !TryReadPageSize(query.PageSize, out var pageSize)) return null;
        return new(search, facultyId, departmentId, page, pageSize);
    }
}
