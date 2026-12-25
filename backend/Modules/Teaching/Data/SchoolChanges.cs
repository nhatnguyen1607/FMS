using Fms.Teaching.Models;
using Npgsql;

namespace Fms.Teaching.Data;

/// <summary>Compares plans with the latest sections of the training office.</summary>
internal static class SchoolChanges
{
    private const string Compare = $"""
        WITH own AS (
            SELECT s.plan_id,s.class_code,s.course_id,s.student_count,s.language,s.class_type,({TeachingSql.Sessions})::jsonb AS sessions
            FROM course_sections s WHERE s.plan_id=ANY(@plans)
        ), sent AS (
            SELECT p.id AS plan_id,r.class_code,r.course_id,r.student_count,r.language,r.class_type,r.sessions
            FROM teaching_plans p JOIN received_sections r ON r.semester_id=p.semester_id
            JOIN courses c ON c.id=r.course_id AND c.department_id=p.department_id
            WHERE p.id=ANY(@plans)
        )
        SELECT coalesce(own.plan_id,sent.plan_id),coalesce(own.class_code,sent.class_code),
            CASE WHEN own.class_code IS NULL THEN '{SchoolChange.Added}' WHEN sent.class_code IS NULL THEN '{SchoolChange.Removed}'
                ELSE '{SchoolChange.Changed}' END,
            CASE WHEN own.sessions IS DISTINCT FROM sent.sessions THEN sent.sessions::text END
        FROM own FULL JOIN sent ON sent.plan_id=own.plan_id AND sent.class_code=own.class_code
        WHERE (own.course_id,own.student_count,own.language,own.class_type,own.sessions)
            IS DISTINCT FROM (sent.course_id,sent.student_count,sent.language,sent.class_type,sent.sessions)
        ORDER BY 2
        """;

    internal static async Task<ILookup<Guid, SchoolChange>> FindAsync(NpgsqlConnection connection, Guid[] planIds, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(Compare, connection);
        command.Parameters.AddWithValue("plans", planIds);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var changes = new List<(Guid PlanId, SchoolChange Change)>();
        while (await reader.ReadAsync(ct))
            changes.Add((reader.GetGuid(0), new(reader.GetString(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : TeachingSql.ReadSessions(reader, 3))));
        return changes.ToLookup(entry => entry.PlanId, entry => entry.Change);
    }

    internal static async Task<List<SchoolChange>> FindAsync(NpgsqlConnection connection, Guid planId, CancellationToken ct) =>
        [.. (await FindAsync(connection, [planId], ct))[planId]];
}
