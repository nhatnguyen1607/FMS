using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Microsoft.AspNetCore.Http;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Advising.Models;

internal abstract record AdvisingFilter(int Page, int PageSize, string? Search)
{
    internal virtual void Add(NpgsqlCommand command, AdvisingScope scope)
    {
        scope.Add(command);
        Sql.AddSearch(command, Search);
        command.Parameters.AddWithValue("size", PageSize);
        command.Parameters.AddWithValue("offset", ((long)Page - 1) * PageSize);
    }

    internal static bool ReadPage(IQueryCollection query, out int page, out int size, out string? search) =>
        QueryValues.TryReadPage(query["page"], out page) & QueryValues.TryReadPageSize(query["pageSize"], out size)
        & QueryValues.TryReadSearch(query["search"], out search);
}

internal sealed record ClassFilter(int Page, int PageSize, string? Search, Guid? Semester, Guid? Faculty, bool? WithoutAdviser, bool Warned)
    : AdvisingFilter(Page, PageSize, Search)
{
    internal static ClassFilter? Read(IQueryCollection q)
    {
        var without = QueryValues.NullIfEmpty(q["withoutAdviser"]);
        return ReadPage(q, out var page, out var size, out var search)
            && QueryValues.TryReadFlag(q["warned"], out var warned)
            && QueryValues.TryReadId(q["semesterId"], out var semester) && QueryValues.TryReadId(q["facultyId"], out var faculty)
            && without is (null or "true" or "false")
            ? new(page, size, search, semester, faculty, without is null ? null : without == "true", warned) : null;
    }
}

internal sealed record StudentFilter(int Page, int PageSize, string? Search, Guid? Semester, Guid? Class, bool Warned, bool Failed,
    string Status)
    : AdvisingFilter(Page, PageSize, Search)
{
    internal static StudentFilter? Read(IQueryCollection q)
    {
        var status = QueryValues.NullIfEmpty(q["status"]) ?? "STUDYING";
        return status is "STUDYING" or "GRADUATED" or "EXPELLED" or "ALL"
            && ReadPage(q, out var page, out var size, out var search)
            && QueryValues.TryReadId(q["semesterId"], out var semester) && QueryValues.TryReadId(q["classId"], out var classId)
            && QueryValues.TryReadFlag(q["warned"], out var warned) && QueryValues.TryReadFlag(q["failed"], out var failed)
            ? new(page, size, search, semester, classId, warned, failed, status) : null;
    }
}

internal sealed record ScholarshipFilter(int Page, int PageSize, string? Search, Guid? Semester, Guid? Class,
    short? Cohort, string? Rank) : AdvisingFilter(Page, PageSize, Search)
{
    internal static ScholarshipFilter? Read(IQueryCollection q)
    {
        var rank = QueryValues.NullIfEmpty(q["rank"]);
        short? cohort = null;
        if (QueryValues.NullIfEmpty(q["cohort"]) is { } year)
        {
            if (year.Length != 4 || !short.TryParse(year, out var value) || value is < 2000 or > 2100) return null;
            cohort = value;
        }
        return ReadPage(q, out var page, out var size, out var search)
            && QueryValues.TryReadId(q["semesterId"], out var semester) && QueryValues.TryReadId(q["classId"], out var classId)
            && (rank is null || InputText.HasLength(rank, 1, 50))
            ? new(page, size, search, semester, classId, cohort, rank) : null;
    }
}

internal sealed record GradeFilter(int Page, int PageSize, string? Search, Guid? Semester, Guid? Department, bool HighFailure)
    : AdvisingFilter(Page, PageSize, Search)
{
    internal static GradeFilter? Read(IQueryCollection q) =>
        ReadPage(q, out var page, out var size, out var search)
        && QueryValues.TryReadId(q["semesterId"], out var semester) && QueryValues.TryReadId(q["departmentId"], out var department)
        && QueryValues.TryReadFlag(q["highFailure"], out var high) ? new(page, size, search, semester, department, high) : null;
}

internal sealed record EntryFilter(int Page, int PageSize, string? Search, Guid? Class, Guid? Student,
    string? Kind, DateOnly? From, DateOnly? To, Guid? Faculty) : AdvisingFilter(Page, PageSize, Search)
{
    internal static EntryFilter? Read(IQueryCollection q)
    {
        var kind = QueryValues.NullIfEmpty(q["kind"]);
        return ReadPage(q, out var page, out var size, out var search)
            && QueryValues.TryReadId(q["classId"], out var classId) && QueryValues.TryReadId(q["studentId"], out var student)
            && QueryValues.TryReadId(q["facultyId"], out var faculty) && QueryValues.TryReadDay(q["from"], out var from)
            && QueryValues.TryReadDay(q["to"], out var to) && !(from > to)
            && (kind is null || EntryInput.ValidKind(kind))
            ? new(page, size, search, classId, student, kind, from, to, faculty) : null;
    }

    internal override void Add(NpgsqlCommand command, AdvisingScope scope)
    {
        base.Add(command, scope);
        Sql.AddId(command, "class", Class);
        Sql.AddId(command, "student", Student);
        Sql.AddId(command, "filter_faculty", Faculty);
        Sql.AddText(command, "kind", Kind);
        command.Parameters.AddWithValue("from", NpgsqlDbType.Date, (object?)From ?? DBNull.Value);
        command.Parameters.AddWithValue("to", NpgsqlDbType.Date, (object?)To ?? DBNull.Value);
    }
}
