using static Fms.Shared.Http.QueryValues;

namespace Fms.Lecturers.Models;

/// <summary>The query parameters of the lecturer list, as they arrive.</summary>
internal sealed record LecturerQuery(string? Search, string? FacultyId, string? DepartmentId, string? AcademicRank,
    string? Degree, string? Page, string? PageSize);

internal sealed record LecturerFilter(string? Search, Guid? FacultyId, Guid? DepartmentId, string? AcademicRank,
    string? Degree, int Page, int PageSize)
{
    /// <summary>Finds people whose rank or degree is not filled in yet.</summary>
    internal const string NotFilledIn = "none";

    /// <summary>Returns null when a parameter is not valid. An empty parameter counts as absent.</summary>
    internal static LecturerFilter? Read(LecturerQuery query)
    {
        var rank = NullIfEmpty(query.AcademicRank);
        var degree = NullIfEmpty(query.Degree);
        if (!TryReadSearch(query.Search, out var search)) return null;
        if (rank is not (null or NotFilledIn) && !Titles.IsAcademicRank(rank)) return null;
        if (degree is not (null or NotFilledIn) && !Titles.IsDegree(degree)) return null;
        if (!TryReadId(query.FacultyId, out var facultyId) || !TryReadId(query.DepartmentId, out var departmentId)) return null;
        if (!TryReadPage(query.Page, out var page) || !TryReadPageSize(query.PageSize, out var pageSize)) return null;
        return new(search, facultyId, departmentId, rank, degree, page, pageSize);
    }
}
