using Fms.Lecturers.Interfaces;
using Npgsql;

namespace Fms.Lecturers.Data;

internal sealed class TeachingStandards : ITeachingStandards
{
    public async Task<IReadOnlyList<Coefficient>> ReadCoefficientsAsync(NpgsqlConnection connection, Guid facultyId,
        short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT code,min_value,max_value,value FROM faculty_rules
            WHERE faculty_id=@faculty AND academic_year=@year AND kind='COEFFICIENT' AND approved_at IS NOT NULL
            ORDER BY code,min_value NULLS FIRST
            """, connection);
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("year", academicYear);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var coefficients = new List<Coefficient>();
        while (await reader.ReadAsync(ct))
            coefficients.Add(new(reader.GetString(0), ReadNumber(reader, 1), ReadNumber(reader, 2), reader.GetDecimal(3)));
        return coefficients;
    }

    public async Task<IReadOnlyDictionary<Guid, LecturerStanding>> ReadStandingsAsync(NpgsqlConnection connection,
        IReadOnlyCollection<Guid> lecturerIds, short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT lecturer.id,w.teaching_quota-w.reduction_hours,
                ARRAY(SELECT m.major_id FROM lecturer_majors m WHERE m.user_id=lecturer.id)
            FROM (SELECT DISTINCT unnest(@lecturers) AS id) lecturer
            LEFT JOIN lecturer_workloads w ON w.user_id=lecturer.id AND w.academic_year=@year
            """, connection);
        command.Parameters.AddWithValue("lecturers", lecturerIds.ToArray());
        command.Parameters.AddWithValue("year", academicYear);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var standings = new Dictionary<Guid, LecturerStanding>();
        while (await reader.ReadAsync(ct))
            standings.Add(reader.GetGuid(0), new(ReadNumber(reader, 1), reader.GetFieldValue<Guid[]>(2).ToHashSet()));
        return standings;
    }

    private static decimal? ReadNumber(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetDecimal(index);
}
