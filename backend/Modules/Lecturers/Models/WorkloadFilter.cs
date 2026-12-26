using System.Globalization;
using static Fms.Shared.Http.QueryValues;

namespace Fms.Lecturers.Models;

/// <summary>The query parameters of the list, as they arrive.</summary>
internal sealed record WorkloadQuery(short AcademicYear, string? Search, string? DepartmentId, string? State, string? Overloaded, string? Page, string? PageSize);

internal sealed record WorkloadFilter(short AcademicYear, string? Search, Guid? DepartmentId, string? State, bool Overloaded, int Page, int PageSize)
{
    /// <summary>Returns null when a parameter is not valid. An empty parameter counts as absent.</summary>
    internal static WorkloadFilter? Read(WorkloadQuery query)
    {
        if (!TryReadFlag(query.Overloaded, out var overloaded)) return null;
        var state = NullIfEmpty(query.State);
        if (state is not null && !WorkloadState.All.Contains(state)) return null;
        if (!TryReadSearch(query.Search, out var search) || !TryReadId(query.DepartmentId, out var department)) return null;
        if (!TryReadPage(query.Page, out var page) || !TryReadPageSize(query.PageSize, out var pageSize)) return null;
        return new(query.AcademicYear, search, department, state, overloaded, page, pageSize);
    }

    internal bool Matches(WorkloadPerson person) =>
        (DepartmentId is null || person.DepartmentId == DepartmentId) &&
        (Search is null || Contains(person.Name) || (person.StaffCode is not null && Contains(person.StaffCode)));

    private bool Contains(string text) => CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, Search!, CompareOptions.IgnoreCase) >= 0;
}
