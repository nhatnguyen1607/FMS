using System.Globalization;
using static Fms.Shared.Http.QueryValues;

namespace Fms.Theses.Models;

/// <summary>The query parameters of the thesis list, as they arrive.</summary>
internal sealed record ThesisQuery(string? Search, string? SemesterId, string? FacultyId, string? DepartmentId, string? Step,
    string? Status, string? Late, string? Page, string? PageSize);

internal sealed record ThesisFilter(string? Search, Guid? SemesterId, Guid? FacultyId, Guid? DepartmentId, int? Step, string? Status,
    bool OnlyLate, int Page, int PageSize)
{
    private const int StepAfterDefence = Models.Step.Defence + 1;

    /// <summary>Returns null when a parameter is not valid. An empty parameter counts as absent.</summary>
    internal static ThesisFilter? Read(ThesisQuery query)
    {
        if (!TryReadSearch(query.Search, out var search) || !TryReadStep(query.Step, out var step)) return null;
        if (NullIfEmpty(query.Status) is { } status && !ThesisStatus.All.Contains(status)) return null;
        if (!TryReadFlag(query.Late, out var late)) return null;
        if (!TryReadId(query.SemesterId, out var semester) || !TryReadId(query.FacultyId, out var faculty) ||
            !TryReadId(query.DepartmentId, out var department)) return null;
        if (!TryReadPage(query.Page, out var page) || !TryReadPageSize(query.PageSize, out var pageSize)) return null;
        return new(search, semester, faculty, department, step, NullIfEmpty(query.Status), late, page, pageSize);
    }

    private static bool TryReadStep(string? value, out int? step)
    {
        step = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
        return string.IsNullOrEmpty(value) || step is >= Models.Step.Outline and <= StepAfterDefence;
    }
}

/// <summary>The query parameters of the council list, as they arrive.</summary>
internal sealed record CouncilQuery(string? SemesterId, string? FacultyId, string? DepartmentId, string? Status, string? Overdue, string? Page, string? PageSize);

internal sealed record CouncilFilter(Guid? SemesterId, Guid? FacultyId, Guid? DepartmentId, string? Status, bool Overdue, int Page, int PageSize)
{
    /// <summary>Returns null when a parameter is not valid. An empty parameter counts as absent.</summary>
    internal static CouncilFilter? Read(CouncilQuery query)
    {
        if (!TryReadFlag(query.Overdue, out var overdue)) return null;
        var status = NullIfEmpty(query.Status);
        if (status is not null && !CouncilStatus.All.Contains(status)) return null;
        if (!TryReadId(query.SemesterId, out var semester) || !TryReadId(query.FacultyId, out var faculty) ||
            !TryReadId(query.DepartmentId, out var department)) return null;
        if (!TryReadPage(query.Page, out var page) || !TryReadPageSize(query.PageSize, out var pageSize)) return null;
        return new(semester, faculty, department, status, overdue, page, pageSize);
    }
}
