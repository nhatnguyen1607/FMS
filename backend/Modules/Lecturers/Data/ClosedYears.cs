using Fms.Lecturers.Interfaces;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Lecturers.Data;

internal sealed class ClosedYears : IClosedYears
{
    /// <summary>Waits for every change that counts for the year, and keeps new ones waiting until this one ends.</summary>
    internal static Task LockAsync(Change change, short academicYear) => change.LockTextAsync(LockName(academicYear));

    public async Task<bool> IsClosedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, short academicYear, Guid? facultyId,
        IReadOnlyCollection<Guid> lecturerIds, CancellationToken ct)
    {
        await using (var wait = new NpgsqlCommand("SELECT pg_advisory_xact_lock_shared(hashtextextended(@name, 0))", connection, transaction))
        {
            wait.Parameters.AddWithValue("name", LockName(academicYear));
            await wait.ExecuteNonQueryAsync(ct);
        }
        return await FindAsync(connection, academicYear, facultyId, lecturerIds, ct);
    }

    internal static async Task<bool> FindAsync(NpgsqlConnection connection, short academicYear, Guid? facultyId,
        IReadOnlyCollection<Guid> lecturerIds, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT EXISTS (SELECT 1 FROM lecturer_workloads
                WHERE academic_year=@year AND approved_at IS NOT NULL AND (faculty_id=@faculty OR user_id=ANY(@lecturers)))
            """, connection);
        command.Parameters.AddWithValue("year", academicYear);
        Sql.AddId(command, "faculty", facultyId);
        command.Parameters.AddWithValue("lecturers", lecturerIds.ToArray());
        return (bool)(await command.ExecuteScalarAsync(ct))!;
    }

    private static string LockName(short academicYear) => $"workloads:{academicYear}";
}
