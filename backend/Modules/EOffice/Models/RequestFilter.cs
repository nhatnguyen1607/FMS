using Fms.Shared.Http;

namespace Fms.EOffice.Models;

internal sealed record RequestQuery(string? Mine, string? Search, string? Kind, string? Status, string? FacultyId, string? DepartmentId,
    string? Waiting, string? Overdue, string? Page, string? PageSize);

internal sealed record RequestFilter(bool Mine, string? Search, string? Kind, string? Status, Guid? Faculty, Guid? Department, bool Waiting,
    bool Overdue, int Page, int PageSize)
{
    internal static RequestFilter? Read(RequestQuery query) =>
        QueryValues.TryReadFlag(query.Mine, out var mine) && QueryValues.TryReadFlag(query.Waiting, out var waiting) &&
        QueryValues.TryReadFlag(query.Overdue, out var overdue) &&
        QueryValues.TryReadSearch(query.Search, out var search) && QueryValues.TryReadId(query.FacultyId, out var faculty) &&
        QueryValues.TryReadId(query.DepartmentId, out var department) && QueryValues.TryReadPage(query.Page, out var page) &&
        QueryValues.TryReadPageSize(query.PageSize, out var size) &&
        (QueryValues.NullIfEmpty(query.Kind) is null or "LEAVE" or "TRAVEL" or "CLASS_CHANGE" or "REFERRAL" or "PURCHASE") &&
        (QueryValues.NullIfEmpty(query.Status) is null or "DRAFT" or "PENDING" or "APPROVED" or "REJECTED" or "WITHDRAWN")
            ? new(mine, search, QueryValues.NullIfEmpty(query.Kind), QueryValues.NullIfEmpty(query.Status),
                faculty, department, waiting, overdue, page, size)
            : null;
}
