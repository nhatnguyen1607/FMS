using Fms.Shared.Interfaces;
using Fms.Teaching.Models;
using Npgsql;

namespace Fms.Teaching.Data;

/// <summary>
/// Copies the latest sections of the training office into a plan that can be edited. A lecturer is never dropped: a section that
/// the office removed stays while it has one, and a new timetable that clashes is left for the department head to solve.
/// </summary>
internal sealed class SectionUpdater(HoursKeeper hours, IAuditLog audit)
{
    private const string Sent = """
        FROM teaching_plans p JOIN received_sections r ON r.semester_id=p.semester_id AND r.class_code=@code WHERE p.id=@plan
        """;

    internal async Task UpdateAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PlanLock plan, Actor actor, CancellationToken ct)
    {
        foreach (var change in await SchoolChanges.FindAsync(connection, plan.Id, ct))
        {
            await (change.Kind switch
            {
                SchoolChange.Added => AddAsync(connection, transaction, plan.Id, change.ClassCode, actor, ct),
                SchoolChange.Changed => ChangeAsync(connection, transaction, plan.Id, change.ClassCode, actor, ct),
                _ => RemoveUnassignedAsync(connection, transaction, plan.Id, change.ClassCode, actor, ct),
            });
        }
        await hours.RefreshAsync(connection, transaction, plan, ct);
    }

    private async Task AddAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid planId, string code, Actor actor,
        CancellationToken ct)
    {
        await RunAsync(connection, transaction, $"""
            INSERT INTO course_sections (plan_id, course_id, class_code, student_count, language, class_type)
            SELECT p.id,r.course_id,r.class_code,r.student_count,r.language,r.class_type {Sent}
            """, planId, code, ct);
        await AddSessionsAsync(connection, transaction, planId, code, ct);
        var (id, content) = await FindAsync(connection, planId, code, ct);
        await RecordAsync(connection, transaction, actor, id, null, content, ct);
    }

    private async Task ChangeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid planId, string code, Actor actor,
        CancellationToken ct)
    {
        var (id, old) = await FindAsync(connection, planId, code, ct);
        await RunAsync(connection, transaction, """
            UPDATE course_sections s SET course_id=r.course_id, student_count=r.student_count, language=r.language,
                class_type=r.class_type, updated_at = now()
            FROM teaching_plans p JOIN received_sections r ON r.semester_id=p.semester_id AND r.class_code=@code
            WHERE p.id=@plan AND s.plan_id=p.id AND s.class_code=@code
            """, planId, code, ct);
        await RunAsync(connection, transaction, """
            DELETE FROM section_sessions WHERE section_id=(SELECT id FROM course_sections WHERE plan_id=@plan AND class_code=@code)
            """, planId, code, ct);
        await AddSessionsAsync(connection, transaction, planId, code, ct);
        await RecordAsync(connection, transaction, actor, id, old, (await FindAsync(connection, planId, code, ct)).Content, ct);
    }

    private async Task RemoveUnassignedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid planId, string code,
        Actor actor, CancellationToken ct)
    {
        const string unassigned = """
            SELECT s.id FROM course_sections s WHERE s.plan_id=@plan AND s.class_code=@code
                AND NOT EXISTS (SELECT 1 FROM teaching_assignments a WHERE a.section_id=s.id)
            """;
        var (id, old) = await FindAsync(connection, planId, code, ct);
        await RunAsync(connection, transaction, $"DELETE FROM section_sessions WHERE section_id IN ({unassigned})", planId, code, ct);
        if (await RunAsync(connection, transaction, $"DELETE FROM course_sections WHERE id IN ({unassigned})", planId, code, ct) > 0)
            await RecordAsync(connection, transaction, actor, id, old, null, ct);
    }

    private static Task AddSessionsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid planId, string code,
        CancellationToken ct) => RunAsync(connection, transaction, """
            INSERT INTO section_sessions (section_id, weekday, first_period, last_period, room)
            SELECT s.id,sent.weekday,sent."firstPeriod",sent."lastPeriod",sent.room
            FROM teaching_plans p JOIN received_sections r ON r.semester_id=p.semester_id AND r.class_code=@code
            JOIN course_sections s ON s.plan_id=p.id AND s.class_code=r.class_code
            CROSS JOIN jsonb_to_recordset(r.sessions) AS sent(weekday smallint, "firstPeriod" smallint, "lastPeriod" smallint, room text)
            WHERE p.id=@plan
            """, planId, code, ct);

    private static async Task<int> RunAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, Guid planId,
        string code, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("plan", planId);
        command.Parameters.AddWithValue("code", code);
        return await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<(Guid Id, SectionContent Content)> FindAsync(NpgsqlConnection connection, Guid planId, string code,
        CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT s.id,s.course_id,s.student_count,s.language,s.class_type,{TeachingSql.Sessions}
            FROM course_sections s WHERE s.plan_id=@plan AND s.class_code=@code
            """, connection);
        command.Parameters.AddWithValue("plan", planId);
        command.Parameters.AddWithValue("code", code);
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return (reader.GetGuid(0), new(reader.GetGuid(1), code, reader.GetInt32(2), reader.GetString(3), reader.GetString(4),
            TeachingSql.ReadSessions(reader, 5)));
    }

    private Task RecordAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Actor actor, Guid id, SectionContent? old,
        SectionContent? content, CancellationToken ct) => audit.RecordAsync(connection, transaction,
            new(actor, content is null ? "course_section.removed" : "course_section.received", "course_sections", id, old, content), ct);
}
