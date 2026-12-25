using Npgsql;
using NpgsqlTypes;

namespace Fms.Faculties.Data;

internal sealed record FacultySummary(Guid Id, string Name, int DepartmentCount, int UserCount);

internal sealed class FacultyStore(NpgsqlDataSource database)
{
    internal async Task<List<FacultySummary>> ListAsync(Guid? scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            SELECT f.id,f.name,
                (SELECT count(*)::int FROM departments d WHERE d.faculty_id=f.id),
                (SELECT count(DISTINCT a.user_id)::int FROM assignments a WHERE a.faculty_id=f.id)
            FROM faculties f WHERE @scope IS NULL OR f.id=@scope ORDER BY f.name
            """);
        command.Parameters.AddWithValue("scope", NpgsqlDbType.Uuid, (object?)scope ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var faculties = new List<FacultySummary>();
        while (await reader.ReadAsync(ct))
            faculties.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetInt32(2), reader.GetInt32(3)));
        return faculties;
    }
}
