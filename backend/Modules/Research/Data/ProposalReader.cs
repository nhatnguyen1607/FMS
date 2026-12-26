using System.Data;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fms.Research.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Microsoft.AspNetCore.Http;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Research.Data;

internal sealed record ProposalFilter(string? Search, Guid? Faculty, string? State, int Page, int PageSize, bool Waiting,
    Guid? Department = null, short? Year = null, bool Mine = false, bool Overdue = false, DateOnly? From = null, DateOnly? To = null)
{
    internal static ProposalFilter? Read(IQueryCollection query, bool project)
    {
        if (!QueryValues.TryReadSearch(query["search"], out var search) || !QueryValues.TryReadId(query["facultyId"], out var faculty)
            || !QueryValues.TryReadPage(query["page"], out var page) || !QueryValues.TryReadPageSize(query["pageSize"], out var size)) return null;
        if (!QueryValues.TryReadFlag(query["waiting"], out var waiting)) return null;
        var state = QueryValues.NullIfEmpty(query["state"]);
        if (state is not (null or "WAITING" or "RETURNED" or "APPROVING" or "ENDORSING") &&
            !(project ? state is "IN_PROGRESS" or "SUBMITTED" or "FINISHED" or "PASSED" or "FAILED" : state is "APPROVED" or "WITH_PROCEEDINGS")) return null;
        if (project)
        {
            if (!OutputFilter.TryReadYear(query["academicYear"], out var year) || !QueryValues.TryReadId(query["departmentId"], out var department)
                || !QueryValues.TryReadFlag(query["mine"], out var mine) || !QueryValues.TryReadFlag(query["overdue"], out var overdue)) return null;
            return new(search, faculty, state, page, size, waiting, department, year, mine, overdue);
        }
        if (!QueryValues.TryReadDay(query["from"], out var from) || !QueryValues.TryReadDay(query["to"], out var to) || from > to) return null;
        return new(search, faculty, state, page, size, waiting, From: from, To: to);
    }

    internal void Add(NpgsqlCommand command, ResearchScope scope)
    {
        ProposalSql.Add(command, scope);
        Sql.AddSearch(command, Search);
        Sql.AddText(command, "state", State);
        Sql.AddId(command, "faculty", Faculty);
        Sql.AddId(command, "department", Department);
        command.Parameters.AddWithValue("year", NpgsqlDbType.Smallint, (object?)Year ?? DBNull.Value);
        command.Parameters.AddWithValue("waiting", Waiting);
        command.Parameters.AddWithValue("mine", Mine);
        command.Parameters.AddWithValue("overdue", Overdue);
        command.Parameters.AddWithValue("start", NpgsqlDbType.Date, (object?)From ?? DBNull.Value);
        command.Parameters.AddWithValue("end", NpgsqlDbType.Date, (object?)To ?? DBNull.Value);
        command.Parameters.AddWithValue("limit", PageSize);
        command.Parameters.AddWithValue("offset", (long)(Page - 1) * PageSize);
    }
}

internal abstract class ProposalReader(NpgsqlDataSource database, ProposalSql sql)
{
    protected const string Common = $"""
        'waitingSince',CASE WHEN p.state IN ('ENDORSING','APPROVING','SUBMITTED') THEN p.updated_at END,
        'id',p.id,'state',p.state,'mayDecide',{ProposalSql.Decision},'faculty',jsonb_build_object('id',f.id,'name',f.name)
        """;
    private const string Review = """
        'endorsedBy',reviewer.full_name,'endorsedAt',CASE WHEN reviewer.id IS NOT NULL THEN p.endorsed_at END,
        'approvedBy',approver.full_name,'approvedAt',p.approved_at,
        'returnReason',p.return_reason,'version',p.updated_at
        """;

    protected abstract string Item { get; }
    protected abstract string Joins { get; }
    protected abstract string Details { get; }
    protected abstract string Filters { get; }
    protected abstract string Match { get; }
    protected abstract string Order { get; }
    protected abstract string Counts { get; }

    internal async Task<object> PageAsync(ProposalFilter filter, ResearchScope scope, CancellationToken ct)
    {
        var source = $"""
            {sql.Source}
            , filtered AS (SELECT p.* FROM proposals p WHERE (@faculty IS NULL OR p.faculty_id=@faculty) AND ({Filters})
                AND (NOT @waiting OR {ProposalSql.Decision}))
            """;
        var totals = $"""
            {source}
            SELECT count(*) FILTER (WHERE {Match}), jsonb_build_object(
                'waiting',count(*) FILTER (WHERE {ProposalSql.Waiting}),
                'returned',count(*) FILTER (WHERE state='RETURNED'),{Counts}) FROM filtered p
            """;
        var page = $"""
            {source}
            SELECT jsonb_build_object({Common},{Item}) FROM filtered p JOIN faculties f ON f.id=p.faculty_id {Joins}
            WHERE {Match} ORDER BY CASE WHEN @waiting THEN p.updated_at END,
                {ProposalSql.Decision} DESC,{Order},p.id LIMIT @limit OFFSET @offset
            """;
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var (total, counts, items) = await Sql.ReadPageAsync(connection, transaction, totals, page,
            command => filter.Add(command, scope), row => row.GetFieldValue<JsonElement>(1), row => row.GetFieldValue<JsonElement>(0), ct);
        if (sql == ProposalSql.Conferences) return new { items, total, filter.Page, filter.PageSize, counts };
        await using var command = new NpgsqlCommand("SELECT DISTINCT academic_year FROM semesters ORDER BY academic_year DESC", connection, transaction);
        var years = await Sql.ReadAllAsync(command, row => row.GetInt16(0), ct);
        return new { items, total, filter.Page, filter.PageSize, counts, years };
    }

    internal async Task<object?> DetailAsync(Guid id, ResearchScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            {sql.Source}
            SELECT {ProposalSql.Facts},jsonb_build_object({Common},{Item},{Review},{Details})
            FROM proposals p JOIN faculties f ON f.id=p.faculty_id {Joins} {ProposalSql.Reviewers} WHERE p.id=@id
            """);
        ProposalSql.Add(command, scope);
        command.Parameters.AddWithValue("id", id);
        return (await Sql.ReadAllAsync(command, row =>
        {
            var detail = JsonNode.Parse(row.GetString(9))!;
            detail["actions"] = JsonSerializer.SerializeToNode(ProposalSql.Read(row).Actions(scope), JsonSerializerOptions.Web);
            return detail;
        }, ct)).SingleOrDefault();
    }

    protected static string FileName(string column) => $"(SELECT jsonb_build_object('name',file_name) FROM files WHERE id=p.{column})";
}
