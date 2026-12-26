using static Fms.Shared.Http.QueryValues;

namespace Fms.Teaching.Models;

/// <summary>The query parameters of the plan list, as they arrive.</summary>
internal sealed record PlanQuery(string? SemesterId, string? FacultyId, string? DepartmentId, string? Status, string? Overdue, string? Page, string? PageSize);

internal sealed record PlanFilter(Guid? SemesterId, Guid? FacultyId, Guid? DepartmentId, string? Status, bool Overdue, int Page, int PageSize)
{
    /// <summary>Returns null when a parameter is not valid. An empty parameter counts as absent.</summary>
    internal static PlanFilter? Read(PlanQuery query)
    {
        if (!TryReadFlag(query.Overdue, out var overdue)) return null;
        var status = NullIfEmpty(query.Status);
        if (status is not null && !PlanStatus.All.Contains(status)) return null;
        if (!TryReadId(query.SemesterId, out var semester) || !TryReadId(query.FacultyId, out var faculty) ||
            !TryReadId(query.DepartmentId, out var department)) return null;
        if (!TryReadPage(query.Page, out var page) || !TryReadPageSize(query.PageSize, out var pageSize)) return null;
        return new(semester, faculty, department, status, overdue, page, pageSize);
    }
}
