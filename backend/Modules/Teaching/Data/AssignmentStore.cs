using Fms.Lecturers.Interfaces;
using Fms.Shared.Interfaces;
using Fms.Teaching.Models;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Teaching.Data;

/// <summary>Gives a section its main lecturer. Callers check the role first.</summary>
internal sealed class AssignmentStore(NpgsqlDataSource database, HoursKeeper hours, SectionUpdater sections, IClosedYears closedYears,
    IAuditLog audit)
{
    /// <summary>An active person u with an academic role in the faculty of the department d.</summary>
    internal const string CanTeach = """
        u.status='ACTIVE' AND EXISTS (SELECT 1 FROM assignments teaching WHERE teaching.user_id=u.id
            AND teaching.role IN ('Dean','ViceDean','DepartmentHead','Lecturer') AND teaching.faculty_id=d.faculty_id)
        """;

    /// <summary>A null content takes the lecturer away.</summary>
    internal async Task<Refusal?> ChangeAsync(Guid sectionId, AssignmentContent? content, PlanScope scope, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (await PlanLock.BySectionAsync(connection, transaction, sectionId, scope, ct) is not { } plan) return Refusal.MissingSection;
        if (!PlanStatus.CanBeEdited(plan.Status)) return Refusal.Locked;
        if (await closedYears.IsClosedAsync(connection, transaction, plan.AcademicYear, plan.FacultyId, content is null ? [] : [content.LecturerId], ct))
            return Refusal.ClosedYear;
        var old = await FindAsync(connection, sectionId, ct);
        if (old == content) return null;

        if (content is not null && await WasRemovedAsync(connection, plan.Id, sectionId, ct)) return Refusal.RemovedSection;
        if (old is not null && old.LecturerId != content?.LecturerId) await RemoveAsync(connection, transaction, sectionId, ct);
        if (content is not null)
        {
            if (!await CanTeachAsync(connection, plan.DepartmentId, content.LecturerId, ct))
                return new(400, "Hãy chọn một giảng viên đang hoạt động trong Khoa.");
            if (await TeachingSql.CheckTimetableAsync(connection, transaction, sectionId, plan.SemesterId, content.LecturerId, ct) is { } clash)
                return clash;
            if (!await SaveAsync(connection, transaction, sectionId, content, ct)) return Refusal.MissingSection;
            await hours.RefreshAsync(connection, transaction, plan, ct);
        }

        await audit.RecordAsync(connection, transaction, new(actor, "course_section.assigned", "course_sections", sectionId, old, content), ct);
        if (content is null) await sections.UpdateAsync(connection, transaction, plan, actor, ct);
        await transaction.CommitAsync(ct);
        return null;
    }

    private static async Task<bool> WasRemovedAsync(NpgsqlConnection connection, Guid planId, Guid sectionId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT class_code FROM course_sections WHERE id=@section", connection);
        command.Parameters.AddWithValue("section", sectionId);
        var code = await command.ExecuteScalarAsync(ct) as string;
        return (await SchoolChanges.FindAsync(connection, planId, ct)).Any(change => change.Kind == SchoolChange.Removed && change.ClassCode == code);
    }

    private static async Task<AssignmentContent?> FindAsync(NpgsqlConnection connection, Guid sectionId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(
            "SELECT lecturer_id,overload_reason FROM teaching_assignments WHERE section_id=@section AND teaching_role='MAIN'", connection);
        command.Parameters.AddWithValue("section", sectionId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new(reader.GetGuid(0), TeachingSql.ReadText(reader, 1)) : null;
    }

    private static async Task<bool> CanTeachAsync(NpgsqlConnection connection, Guid departmentId, Guid lecturerId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT EXISTS (SELECT 1 FROM users u JOIN departments d ON d.id=@department WHERE u.id=@lecturer AND {CanTeach})
            """, connection);
        command.Parameters.AddWithValue("department", departmentId);
        command.Parameters.AddWithValue("lecturer", lecturerId);
        return (bool)(await command.ExecuteScalarAsync(ct))!;
    }

    private static async Task RemoveAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid sectionId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(
            "DELETE FROM teaching_assignments WHERE section_id=@section AND teaching_role='MAIN'", connection, transaction);
        command.Parameters.AddWithValue("section", sectionId);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Returns false when the section was deleted in the meantime.</summary>
    private static async Task<bool> SaveAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid sectionId,
        AssignmentContent content, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO teaching_assignments (section_id, lecturer_id, overload_reason)
            SELECT id,@lecturer,@reason FROM course_sections WHERE id=@section
            ON CONFLICT (section_id, lecturer_id) DO UPDATE SET overload_reason=EXCLUDED.overload_reason, updated_at = now()
            """, connection, transaction);
        command.Parameters.AddWithValue("section", sectionId);
        command.Parameters.AddWithValue("lecturer", content.LecturerId);
        command.Parameters.AddWithValue("reason", NpgsqlDbType.Text, (object?)content.OverloadReason ?? DBNull.Value);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }
}
