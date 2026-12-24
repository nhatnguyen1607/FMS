using System.Globalization;

namespace Fms.Accounts.Models;

/// <summary>The query parameters of the user list, as they arrive.</summary>
internal sealed record UserQuery(string? Search, string? FacultyId, string? DepartmentId, string? Status, string? Role,
    string? Page, string? PageSize);

internal sealed record UserFilter(string? Search, Guid? FacultyId, Guid? DepartmentId, string? Status, string? Role,
    int Page, int PageSize)
{
    private const int LongestSearch = 100;
    private const int DefaultPageSize = 20;
    private const int LargestPageSize = 100;

    /// <summary>Returns null when a parameter is not valid. An empty parameter counts as absent.</summary>
    internal static UserFilter? Read(UserQuery query)
    {
        var search = NullIfEmpty(query.Search?.Trim());
        var status = NullIfEmpty(query.Status);
        var role = NullIfEmpty(query.Role);
        if (search is not null && (search.Length > LongestSearch || search.Contains('\0'))) return null;
        if (status is not (null or "ACTIVE" or "BLOCKED")) return null;
        if (role is not (null or "unassigned") && !RoleNames.All.Contains(role)) return null;
        if (!TryReadId(query.FacultyId, out var facultyId) || !TryReadId(query.DepartmentId, out var departmentId)) return null;
        if (!TryReadNumber(query.Page, 1, int.MaxValue, out var page) ||
            !TryReadNumber(query.PageSize, DefaultPageSize, LargestPageSize, out var pageSize)) return null;
        return new(search, facultyId, departmentId, status, role, page, pageSize);
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    private static bool TryReadId(string? value, out Guid? id)
    {
        id = Guid.TryParse(value, out var parsed) ? parsed : null;
        return id is not null || string.IsNullOrEmpty(value);
    }

    private static bool TryReadNumber(string? value, int fallback, int largest, out int number)
    {
        number = fallback;
        return string.IsNullOrEmpty(value) ||
            (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= 1 && number <= largest);
    }
}
