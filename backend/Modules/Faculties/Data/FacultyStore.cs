using Fms.Faculties.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Faculties.Data;

internal enum FacultyDeletion { Deleted, Missing, InUse }

internal sealed class FacultyStore(NpgsqlDataSource database, IEnumerable<IFacultyUsage> usageChecks) : IFacultyDirectory
{
    public async Task<Faculty[]> ReadFacultiesAsync(Guid? scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand("SELECT id,name FROM fms_faculties.faculties WHERE (@scope IS NULL OR id=@scope) ORDER BY name");
        command.Parameters.AddWithValue("scope", NpgsqlDbType.Uuid, (object?)scope ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var result = new List<Faculty>();
        while (await reader.ReadAsync(ct)) result.Add(new(reader.GetGuid(0), reader.GetString(1)));
        return [.. result];
    }

    public async Task<Department[]> ReadDepartmentsAsync(Guid facultyId, string? name, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            SELECT id,name,short_name FROM fms_faculties.departments
            WHERE faculty_id=@faculty AND (@name IS NULL OR lower(name)=lower(btrim(@name)))
            ORDER BY name
            """);
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("name", NpgsqlDbType.Text, (object?)name ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var result = new List<Department>();
        while (await reader.ReadAsync(ct)) result.Add(new(reader.GetGuid(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2)));
        return [.. result];
    }

    public async Task<bool> LockFacultyForAssignmentAsync(Guid id, NpgsqlTransaction transaction, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT id FROM fms_faculties.faculties WHERE id=@id FOR KEY SHARE", transaction.Connection, transaction);
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteScalarAsync(ct) is not null;
    }

    internal async Task<Faculty?> SaveFacultyAsync(Guid? id, string name, CancellationToken ct)
    {
        await using var command = database.CreateCommand(id is null
            ? "INSERT INTO fms_faculties.faculties(name) VALUES (@name) RETURNING id,name"
            : "UPDATE fms_faculties.faculties SET name=@name WHERE id=@id RETURNING id,name");
        command.Parameters.AddWithValue("name", name);
        if (id is not null) command.Parameters.AddWithValue("id", id.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new(reader.GetGuid(0), reader.GetString(1)) : null;
    }

    internal async Task<FacultyDeletion> DeleteFacultyAsync(Guid id, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var row = new NpgsqlCommand("SELECT id FROM fms_faculties.faculties WHERE id=@id FOR UPDATE", connection, transaction);
        row.Parameters.AddWithValue("id", id);
        if (await row.ExecuteScalarAsync(ct) is null) return FacultyDeletion.Missing;

        var inUse = false;
        foreach (var check in usageChecks)
            inUse |= await check.UsesFacultyAsync(id, transaction, ct);
        if (inUse) return FacultyDeletion.InUse;

        await using var delete = new NpgsqlCommand("DELETE FROM fms_faculties.faculties WHERE id=@id", connection, transaction);
        delete.Parameters.AddWithValue("id", id);
        try
        {
            await delete.ExecuteNonQueryAsync(ct);
            await transaction.CommitAsync(ct);
            return FacultyDeletion.Deleted;
        }
        catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation)
        {
            return FacultyDeletion.InUse;
        }
    }
}
