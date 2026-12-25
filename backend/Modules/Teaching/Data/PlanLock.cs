using Fms.Teaching.Models;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Teaching.Data;

/// <summary>A plan that the current transaction has locked. Every change to a plan or its sections starts with this lock.</summary>
internal sealed record PlanLock(Guid Id, string Status, Guid DepartmentId, Guid FacultyId, Guid SemesterId, short AcademicYear)
{
    /// <summary>Returns null when there is no such plan in the scope.</summary>
    internal static Task<PlanLock?> ByPlanAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid planId,
        PlanScope scope, CancellationToken ct) => LockAsync(connection, transaction, "p.id=@id", planId, scope, ct);

    /// <summary>Returns null when there is no such section in the scope.</summary>
    internal static Task<PlanLock?> BySectionAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid sectionId,
        PlanScope scope, CancellationToken ct) =>
        LockAsync(connection, transaction, "p.id=(SELECT plan_id FROM course_sections WHERE id=@id)", sectionId, scope, ct);

    private static async Task<PlanLock?> LockAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string condition,
        Guid id, PlanScope scope, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT p.id,p.status,p.department_id,d.faculty_id,p.semester_id,sem.academic_year
            FROM teaching_plans p JOIN departments d ON d.id=p.department_id JOIN semesters sem ON sem.id=p.semester_id
            WHERE {condition} AND {TeachingSql.PlanInScope} FOR UPDATE OF p
            """, connection, transaction);
        command.Parameters.AddWithValue("id", id);
        TeachingSql.AddScope(command, scope);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new(reader.GetGuid(0), reader.GetString(1), reader.GetGuid(2), reader.GetGuid(3), reader.GetGuid(4), reader.GetInt16(5))
            : null;
    }
}
