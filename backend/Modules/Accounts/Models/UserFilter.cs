using static Fms.Shared.Http.QueryValues;

namespace Fms.Accounts.Models;

/// <summary>The query parameters of the user list, as they arrive.</summary>
internal sealed record UserQuery(string? Search, string? FacultyId, string? DepartmentId, string? Status, string? Role,
    string? Page, string? PageSize);

internal sealed record UserFilter(string? Search, Guid? FacultyId, Guid? DepartmentId, string? Status, string? Role,
    int Page, int PageSize)
{
    /// <summary>People who still have rights although the personnel office no longer sends them.</summary>
    internal const string Missing = "MISSING";

    /// <summary>Returns null when a parameter is not valid. An empty parameter counts as absent.</summary>
    internal static UserFilter? Read(UserQuery query)
    {
        var status = NullIfEmpty(query.Status);
        var role = NullIfEmpty(query.Role);
        if (!TryReadSearch(query.Search, out var search)) return null;
        if (status is not (null or "ACTIVE" or "BLOCKED" or Missing)) return null;
        if (role is not (null or "unassigned") && !RoleNames.All.Contains(role)) return null;
        if (!TryReadId(query.FacultyId, out var facultyId) || !TryReadId(query.DepartmentId, out var departmentId)) return null;
        if (!TryReadPage(query.Page, out var page) || !TryReadPageSize(query.PageSize, out var pageSize)) return null;
        return new(search, facultyId, departmentId, status, role, page, pageSize);
    }
}
