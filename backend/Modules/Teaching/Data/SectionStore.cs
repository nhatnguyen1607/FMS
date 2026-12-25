using Fms.Shared.Interfaces;
using Fms.Teaching.Models;
using Npgsql;

namespace Fms.Teaching.Data;

/// <summary>Enters sections with their timetable. Callers check the role first.</summary>
internal sealed class SectionStore(NpgsqlDataSource database, HoursKeeper hours, IAuditLog audit)
{
    internal async Task<(Guid Id, Refusal? Refusal)> AddAsync(Guid planId, SectionContent content, PlanScope scope, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (await PlanLock.ByPlanAsync(connection, transaction, planId, scope, ct) is not { } plan) return (default, Refusal.MissingPlan);
        if (!PlanStatus.CanBeEdited(plan.Status)) return (default, Refusal.Locked);
        if (await CheckContentAsync(connection, transaction, plan, null, content, ct) is { } refusal) return (default, refusal);

        await using var insert = new NpgsqlCommand("""
            INSERT INTO course_sections (plan_id, course_id, class_code, student_count, language, class_type)
            VALUES (@plan, @course, @code, @students, @language, @type) RETURNING id
            """, connection, transaction);
        insert.Parameters.AddWithValue("plan", planId);
        AddContent(insert, content);
        var id = (Guid)(await insert.ExecuteScalarAsync(ct))!;
        await AddSessionsAsync(connection, transaction, id, content.Sessions, ct);

        await audit.RecordAsync(connection, transaction, new(actor, "course_section.created", "course_sections", id, null, content), ct);
        await transaction.CommitAsync(ct);
        return (id, null);
    }

    internal async Task<Refusal?> ChangeAsync(Guid id, SectionContent content, PlanScope scope, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (await PlanLock.BySectionAsync(connection, transaction, id, scope, ct) is not { } plan) return Refusal.MissingSection;
        if (await FindAsync(connection, id, ct) is not { } old) return Refusal.MissingSection;
        if (!PlanStatus.CanBeEdited(plan.Status)) return Refusal.Locked;
        if (await CheckContentAsync(connection, transaction, plan, id, content, ct) is { } refusal) return refusal;

        await using var update = new NpgsqlCommand("""
            UPDATE course_sections SET course_id=@course, class_code=@code, student_count=@students, language=@language,
                class_type=@type, updated_at = now() WHERE id=@id
            """, connection, transaction);
        update.Parameters.AddWithValue("id", id);
        AddContent(update, content);
        await update.ExecuteNonQueryAsync(ct);
        await DeleteRowsAsync(connection, transaction, "DELETE FROM section_sessions WHERE section_id=@id", id, ct);
        await AddSessionsAsync(connection, transaction, id, content.Sessions, ct);

        if (await FindLecturerAsync(connection, id, ct) is { } lecturer &&
            await TeachingSql.CheckTimetableAsync(connection, transaction, id, plan.SemesterId, lecturer, ct) is { } clash) return clash;
        await hours.RefreshAsync(connection, transaction, plan, ct);

        await audit.RecordAsync(connection, transaction, new(actor, "course_section.updated", "course_sections", id, old, content), ct);
        await transaction.CommitAsync(ct);
        return null;
    }

    internal async Task<Refusal?> DeleteAsync(Guid id, PlanScope scope, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (await PlanLock.BySectionAsync(connection, transaction, id, scope, ct) is not { } plan) return Refusal.MissingSection;
        if (await FindAsync(connection, id, ct) is not { } old) return Refusal.MissingSection;
        if (!PlanStatus.CanBeEdited(plan.Status)) return Refusal.Locked;
        var lecturerId = await FindLecturerAsync(connection, id, ct);

        await DeleteRowsAsync(connection, transaction, "DELETE FROM teaching_assignments WHERE section_id=@id", id, ct);
        await DeleteRowsAsync(connection, transaction, "DELETE FROM section_sessions WHERE section_id=@id", id, ct);
        await DeleteRowsAsync(connection, transaction, "DELETE FROM course_sections WHERE id=@id", id, ct);

        await audit.RecordAsync(connection, transaction, new(actor, "course_section.deleted", "course_sections", id,
            new { section = old, lecturerId }, null), ct);
        await transaction.CommitAsync(ct);
        return null;
    }

    private static async Task<Refusal?> CheckContentAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PlanLock plan,
        Guid? sectionId, SectionContent content, CancellationToken ct)
    {
        // The database only keeps a class code unique inside one plan, so other plans of the semester are checked under a lock.
        await TeachingSql.LockTextAsync(connection, transaction, $"teaching/{plan.SemesterId}/class/{content.ClassCode}", ct);
        await using var command = new NpgsqlCommand("""
            SELECT EXISTS (SELECT 1 FROM courses WHERE id=@course AND department_id=@department),
                (SELECT d.name FROM course_sections s JOIN teaching_plans p ON p.id=s.plan_id JOIN departments d ON d.id=p.department_id
                WHERE p.semester_id=@semester AND s.class_code=@code AND s.id IS DISTINCT FROM @section LIMIT 1)
            """, connection, transaction);
        command.Parameters.AddWithValue("course", content.CourseId);
        command.Parameters.AddWithValue("department", plan.DepartmentId);
        command.Parameters.AddWithValue("semester", plan.SemesterId);
        command.Parameters.AddWithValue("code", content.ClassCode);
        TeachingSql.AddId(command, "section", sectionId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        if (!reader.GetBoolean(0)) return new(400, "Hãy chọn một học phần của Bộ môn này.");
        return TeachingSql.ReadText(reader, 1) is { } department
            ? new(409, $"Mã lớp {content.ClassCode} đã có trong học kỳ này, thuộc Bộ môn {department}.")
            : null;
    }

    private static async Task<SectionContent?> FindAsync(NpgsqlConnection connection, Guid id, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT s.course_id,s.class_code,s.student_count,s.language,s.class_type,{TeachingSql.Sessions} FROM course_sections s WHERE s.id=@id
            """, connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new(reader.GetGuid(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3), reader.GetString(4),
                TeachingSql.ReadSessions(reader, 5))
            : null;
    }

    private static async Task<Guid?> FindLecturerAsync(NpgsqlConnection connection, Guid id, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(
            "SELECT lecturer_id FROM teaching_assignments WHERE section_id=@id AND teaching_role='MAIN'", connection);
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteScalarAsync(ct) as Guid?;
    }

    private static async Task AddSessionsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id,
        IReadOnlyList<Session> sessions, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO section_sessions (section_id, weekday, first_period, last_period, room)
            SELECT @id,* FROM unnest(@weekdays,@firsts,@lasts,@rooms)
            """, connection, transaction);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("weekdays", sessions.Select(session => session.Weekday).ToArray());
        command.Parameters.AddWithValue("firsts", sessions.Select(session => session.FirstPeriod).ToArray());
        command.Parameters.AddWithValue("lasts", sessions.Select(session => session.LastPeriod).ToArray());
        command.Parameters.AddWithValue("rooms", sessions.Select(session => session.Room).ToArray());
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task DeleteRowsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, Guid id, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static void AddContent(NpgsqlCommand command, SectionContent content)
    {
        command.Parameters.AddWithValue("course", content.CourseId);
        command.Parameters.AddWithValue("code", content.ClassCode);
        command.Parameters.AddWithValue("students", content.StudentCount);
        command.Parameters.AddWithValue("language", content.Language);
        command.Parameters.AddWithValue("type", content.ClassType);
    }
}
