using Fms.Teaching.Models;
using Npgsql;

namespace Fms.Teaching.Data;

/// <summary>A plan that the current transaction has locked. Every change to a plan or its sections starts with this lock.</summary>
internal sealed record PlanLock(Guid Id, string Status, Guid DepartmentId, Guid FacultyId, Guid SemesterId, short AcademicYear,
    DateTimeOffset Version)
{
    /// <summary>Returns null when there is no such plan in the scope.</summary>
    internal static async Task<PlanLock?> ByPlanAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid planId,
        PlanScope scope, CancellationToken ct) =>
        (await LockAsync(connection, transaction, "p.id=@id", planId, scope, ct)).SingleOrDefault();

    /// <summary>Returns null when there is no such section in the scope.</summary>
    internal static async Task<PlanLock?> BySectionAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid sectionId,
        PlanScope scope, CancellationToken ct) =>
        (await LockAsync(connection, transaction, "p.id=(SELECT plan_id FROM course_sections WHERE id=@id)", sectionId, scope, ct))
            .SingleOrDefault();

    /// <summary>Every plan of the school that can still be edited.</summary>
    internal static Task<List<PlanLock>> EditableAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken ct) =>
        LockAsync(connection, transaction, $"p.status IN ('{PlanStatus.Draft}','{PlanStatus.Rejected}')", null, PlanScope.WholeSchool, ct);

    private static async Task<List<PlanLock>> LockAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string condition,
        Guid? id, PlanScope scope, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT p.id,p.status,p.department_id,d.faculty_id,p.semester_id,sem.academic_year,p.updated_at
            FROM teaching_plans p JOIN departments d ON d.id=p.department_id JOIN semesters sem ON sem.id=p.semester_id
            WHERE {condition} AND {TeachingSql.PlanInScope} ORDER BY p.id FOR UPDATE OF p
            """, connection, transaction);
        TeachingSql.AddId(command, "id", id);
        TeachingSql.AddScope(command, scope);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var plans = new List<PlanLock>();
        while (await reader.ReadAsync(ct))
            plans.Add(Read(reader));
        return plans;
    }

    internal static PlanLock Read(NpgsqlDataReader reader) =>
        new(reader.GetGuid(0), reader.GetString(1), reader.GetGuid(2), reader.GetGuid(3), reader.GetGuid(4), reader.GetInt16(5),
            reader.GetFieldValue<DateTimeOffset>(6));
}
