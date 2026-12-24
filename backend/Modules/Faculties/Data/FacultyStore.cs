using Npgsql;

namespace Fms.Faculties.Data;

internal record Faculty(Guid Id, string Name);
internal enum FacultyDeletion { Deleted, Missing, InUse }

internal sealed class FacultyStore(NpgsqlDataSource database)
{
    internal async Task<Faculty?> SaveFacultyAsync(Guid? id, string name, CancellationToken ct)
    {
        await using var command = database.CreateCommand(id is null
            ? "INSERT INTO faculties (name) VALUES (@name) RETURNING id,name"
            : "UPDATE faculties SET name=@name, updated_at = now() WHERE id=@id RETURNING id,name");
        command.Parameters.AddWithValue("name", name);
        if (id is not null) command.Parameters.AddWithValue("id", id.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new(reader.GetGuid(0), reader.GetString(1)) : null;
    }

    internal async Task<FacultyDeletion> DeleteFacultyAsync(Guid id, CancellationToken ct)
    {
        await using var command = database.CreateCommand("DELETE FROM faculties WHERE id=@id");
        command.Parameters.AddWithValue("id", id);
        try
        {
            return await command.ExecuteNonQueryAsync(ct) == 1 ? FacultyDeletion.Deleted : FacultyDeletion.Missing;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return FacultyDeletion.InUse;
        }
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
