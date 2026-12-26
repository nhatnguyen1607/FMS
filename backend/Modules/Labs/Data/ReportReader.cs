using Fms.Labs.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Labs.Data;

internal sealed class ReportReader(LabPage lists)
{
    private const string From = $"""
        FROM equipment_reports p JOIN lab_equipment e ON e.id=p.equipment_id JOIN lab_rooms r ON r.id=e.room_id
        JOIN users author ON author.id=p.reported_by LEFT JOIN users handler ON handler.id=p.handled_by
        WHERE {LabScope.Reports} AND (@only IS NULL OR p.id=@only) AND (@facultyFilter IS NULL OR r.faculty_id=@facultyFilter) AND (@room IS NULL OR r.id=@room)
            AND (@search IS NULL OR p.description ILIKE @search OR p.outcome ILIKE @search OR e.code ILIKE @search
                OR e.name ILIKE @search OR r.code ILIKE @search OR r.name ILIKE @search OR author.full_name ILIKE @search)
        """;
    private const string Filtered = "(@status IS NULL OR p.status=@status OR (@status='OPEN' AND p.status IN ('NEW','IN_PROGRESS')))";

    internal Task<object> ListAsync(LabFilter filter, LabScope scope, CancellationToken ct) =>
        lists.ReadAsync(filter, scope, $"""
            SELECT count(*) FILTER (WHERE {Filtered}),count(*) FILTER (WHERE p.status='NEW'),
                count(*) FILTER (WHERE p.status='IN_PROGRESS'),count(*) FILTER (WHERE p.status='DONE') {From}
            """, $"""
            SELECT p.id,e.id,e.code,e.name,e.condition,r.id,r.code,r.name,p.description,p.status,
                author.id,author.full_name,handler.id,handler.full_name,p.outcome,p.created_at,p.updated_at
            {From} AND {Filtered}
            ORDER BY CASE WHEN @status='OPEN' THEN p.created_at END,(p.status='DONE'),p.created_at DESC,p.id LIMIT @size OFFSET @offset
            """, row => new { @new = row.GetInt64(1), inProgress = row.GetInt64(2), done = row.GetInt64(3) },
            row => ReadItem(row, scope), ct);

    private static object ReadItem(NpgsqlDataReader row, LabScope scope)
    {
        var status = row.GetString(9);
        var canHandle = LabRules.CanHandle(scope);
        return new
        {
            id = row.GetGuid(0),
            equipment = new { id = row.GetGuid(1), code = row.GetString(2), name = row.GetString(3), condition = row.GetString(4) },
            room = new Coded(row.GetGuid(5), row.GetString(6), row.GetString(7)),
            description = row.GetString(8), status,
            reportedBy = new Named(row.GetGuid(10), row.GetString(11)),
            handledBy = row.IsDBNull(12) ? null : new Named(row.GetGuid(12), row.GetString(13)),
            outcome = Sql.ReadText(row, 14), createdAt = row.GetFieldValue<DateTimeOffset>(15), version = row.GetFieldValue<DateTimeOffset>(16),
            actions = new { canStart = canHandle && LabRules.MayStart(status), canFinish = canHandle && LabRules.MayFinish(status) },
        };
    }
}
