using System.Data;
using Fms.EOffice.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.EOffice.Data;

internal sealed class RequestList(NpgsqlDataSource database)
{
    private const string From = $"""
        FROM requests r {RequestSql.Lookups} {RequestSql.Current}
        WHERE ({RequestScope.Visible})
            AND (NOT @mine OR r.created_by=@person)
            AND (@facultyFilter IS NULL OR r.faculty_id=@facultyFilter)
            AND (@departmentFilter IS NULL OR r.department_id=@departmentFilter)
            AND (@kind IS NULL OR r.kind=@kind)
            AND (@search IS NULL OR r.code ILIKE @search OR r.title ILIKE @search OR author.full_name ILIKE @search)
        """;
    private const string Waiting = $"({RequestRules.MayDecide} OR {RequestRules.MaySettleCancel})";
    private const string Filtered = $"""
        (@status IS NULL OR r.status=@status) AND (NOT @waiting OR {Waiting})
            AND (NOT @overdue OR {RequestSql.Overdue})
        """;

    internal async Task<object> FindAsync(RequestFilter filter, RequestScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var delegation = await DelegationSql.FindAsync(connection, transaction, scope, ct);
        await using var totals = new NpgsqlCommand($"""
            SELECT count(*) FILTER (WHERE {Filtered}),
                count(*) FILTER (WHERE r.status='DRAFT'),count(*) FILTER (WHERE r.status='PENDING'),
                count(*) FILTER (WHERE r.status='APPROVED'),count(*) FILTER (WHERE r.status='REJECTED'),
                count(*) FILTER (WHERE r.status='WITHDRAWN'),count(*) FILTER (WHERE {Waiting}),
                count(*) FILTER (WHERE {RequestSql.Overdue}),count(*) FILTER (WHERE r.status='CANCELLED')
            {From}
            """, connection, transaction);
        Add(totals, filter, scope, delegation is not null);
        var (total, counts) = (await Sql.ReadAllAsync(totals, row => (row.GetInt64(0), new
        {
            draft = row.GetInt64(1), pending = row.GetInt64(2), approved = row.GetInt64(3), rejected = row.GetInt64(4),
            withdrawn = row.GetInt64(5), waiting = row.GetInt64(6), overdue = row.GetInt64(7), cancelled = row.GetInt64(8),
        }), ct)).Single();

        await using var page = new NpgsqlCommand($"""
            SELECT {RequestSql.Item} {From} AND ({Filtered})
            ORDER BY CASE WHEN @overdue THEN s.received_at END, {Waiting} DESC,
                CASE WHEN {Waiting} THEN coalesce(s.received_at,r.cancel_requested_at) END, r.created_at DESC,r.id
            LIMIT @size OFFSET @offset
            """, connection, transaction);
        Add(page, filter, scope, delegation is not null);
        page.Parameters.AddWithValue("size", filter.PageSize);
        page.Parameters.AddWithValue("offset", (long)(filter.Page - 1) * filter.PageSize);
        var items = await Sql.ReadAllAsync(page, RequestSql.ReadItem, ct);
        return new { items, total, filter.Page, filter.PageSize, counts, delegation };
    }

    private static void Add(NpgsqlCommand command, RequestFilter filter, RequestScope scope, bool delegated)
    {
        scope.Add(command, delegated);
        Sql.AddSearch(command, filter.Search);
        Sql.AddId(command, "facultyFilter", filter.Faculty);
        Sql.AddId(command, "departmentFilter", filter.Department);
        Sql.AddText(command, "kind", filter.Kind);
        Sql.AddText(command, "status", filter.Status);
        command.Parameters.AddWithValue("mine", filter.Mine);
        command.Parameters.AddWithValue("waiting", filter.Waiting);
        command.Parameters.AddWithValue("overdue", filter.Overdue);
    }
}
