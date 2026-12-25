using Fms.Lecturers.Interfaces;
using Npgsql;

namespace Fms.Lecturers.Data;

internal sealed class FacultyLimits : IFacultyLimits
{
    public async Task<decimal?> FindAsync(NpgsqlConnection connection, Guid facultyId, short academicYear, string code,
        CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT value FROM faculty_rules
            WHERE faculty_id=@faculty AND academic_year=@year AND kind='LIMIT' AND code=@code AND min_value IS NULL
                AND approved_at IS NOT NULL
            """, connection);
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("year", academicYear);
        command.Parameters.AddWithValue("code", code);
        return await command.ExecuteScalarAsync(ct) as decimal?;
    }
}
