using Npgsql;
using NpgsqlTypes;

namespace Fms.Faculties.Data;

internal sealed record DepartmentSummary(Guid Id, Guid FacultyId, string FacultyName, string Name, int UserCount);

internal sealed class DepartmentStore(NpgsqlDataSource database)
{
    internal async Task<List<DepartmentSummary>> ListAsync(Guid? scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            SELECT d.id,d.faculty_id,f.name,d.name,(SELECT count(*)::int FROM users u WHERE u.department_id=d.id)
            FROM departments d JOIN faculties f ON f.id=d.faculty_id
            WHERE @scope IS NULL OR d.faculty_id=@scope ORDER BY f.name,d.name
            """);
        command.Parameters.AddWithValue("scope", NpgsqlDbType.Uuid, (object?)scope ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var departments = new List<DepartmentSummary>();
        while (await reader.ReadAsync(ct))
            departments.Add(new(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2), reader.GetString(3), reader.GetInt32(4)));
        return departments;
    }

    internal async Task<Guid> EnsureSampleDepartmentAsync(Guid facultyId)
    {
        const string name = "Bộ môn mẫu";
        await using var insert = database.CreateCommand("""
            INSERT INTO departments (faculty_id, name) VALUES (@faculty, @name)
            ON CONFLICT (faculty_id, lower(name)) DO NOTHING RETURNING id
            """);
        insert.Parameters.AddWithValue("faculty", facultyId);
        insert.Parameters.AddWithValue("name", name);
        if (await insert.ExecuteScalarAsync() is Guid id) return id;

        await using var select = database.CreateCommand(
            "SELECT id FROM departments WHERE faculty_id=@faculty AND lower(name)=lower(@name)");
        select.Parameters.AddWithValue("faculty", facultyId);
        select.Parameters.AddWithValue("name", name);
        return (Guid)(await select.ExecuteScalarAsync())!;
    }
}
