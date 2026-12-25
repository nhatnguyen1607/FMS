using Fms.Lecturers.Interfaces;
using Fms.Teaching.Models;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Teaching.Data;

/// <summary>Works out converted hours and yearly loads from the values that the school configured.</summary>
internal sealed class HoursKeeper(ITeachingStandards standards)
{
    /// <summary>Has one entry for each requested lecturer. Counts every plan of the year, whatever its status.</summary>
    internal async Task<Dictionary<Guid, LecturerLoad>> ReadLoadsAsync(NpgsqlConnection connection, Guid[] lecturerIds,
        short academicYear, CancellationToken ct)
    {
        var standings = await standards.ReadStandingsAsync(connection, lecturerIds, academicYear, ct);
        var hours = await ReadYearHoursAsync(connection, lecturerIds, academicYear, ct);
        return standings.ToDictionary(entry => entry.Key,
            entry => new LecturerLoad(entry.Value.TeachingQuota, hours.GetValueOrDefault(entry.Key, 0), entry.Value.MajorIds));
    }

    /// <summary>Calculates the hours of the assigned sections of a plan again and saves those that changed.</summary>
    internal async Task RefreshAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PlanLock plan, CancellationToken ct)
    {
        var coefficients = await standards.ReadCoefficientsAsync(connection, plan.FacultyId, plan.AcademicYear, ct);
        foreach (var (assignmentId, hours) in await CalculateAsync(connection, plan.Id, coefficients, ct))
        {
            await using var update = new NpgsqlCommand("""
                UPDATE teaching_assignments SET k_size=@size, k_lang=@language, converted_hours=@hours, updated_at = now()
                WHERE id=@id AND (k_size,k_lang,converted_hours) IS DISTINCT FROM (@size,@language,@hours)
                """, connection, transaction);
            update.Parameters.AddWithValue("id", assignmentId);
            AddNumber(update, "size", hours?.SizeCoefficient);
            AddNumber(update, "language", hours?.LanguageCoefficient);
            AddNumber(update, "hours", hours?.Hours);
            await update.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task<List<(Guid AssignmentId, ConvertedHours? Hours)>> CalculateAsync(NpgsqlConnection connection, Guid planId,
        IReadOnlyList<Coefficient> coefficients, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT a.id,c.credits,s.student_count,s.language FROM teaching_assignments a
            JOIN course_sections s ON s.id=a.section_id JOIN courses c ON c.id=s.course_id
            WHERE s.plan_id=@plan AND a.teaching_role='MAIN'
            """, connection);
        command.Parameters.AddWithValue("plan", planId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var hours = new List<(Guid, ConvertedHours?)>();
        while (await reader.ReadAsync(ct))
            hours.Add((reader.GetGuid(0),
                ConvertedHours.Calculate(coefficients, reader.GetInt16(1), reader.GetInt32(2), reader.GetString(3))));
        return hours;
    }

    private static async Task<Dictionary<Guid, decimal?>> ReadYearHoursAsync(NpgsqlConnection connection, Guid[] lecturerIds,
        short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT a.lecturer_id,CASE WHEN bool_and(a.converted_hours IS NOT NULL) THEN sum(a.converted_hours) END
            FROM teaching_assignments a JOIN course_sections s ON s.id=a.section_id
            JOIN teaching_plans p ON p.id=s.plan_id JOIN semesters sem ON sem.id=p.semester_id
            WHERE a.lecturer_id=ANY(@lecturers) AND sem.academic_year=@year GROUP BY a.lecturer_id
            """, connection);
        command.Parameters.AddWithValue("lecturers", lecturerIds);
        command.Parameters.AddWithValue("year", academicYear);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var hours = new Dictionary<Guid, decimal?>();
        while (await reader.ReadAsync(ct)) hours.Add(reader.GetGuid(0), TeachingSql.ReadNumber(reader, 1));
        return hours;
    }

    private static void AddNumber(NpgsqlCommand command, string name, decimal? value) =>
        command.Parameters.AddWithValue(name, NpgsqlDbType.Numeric, (object?)value ?? DBNull.Value);
}
