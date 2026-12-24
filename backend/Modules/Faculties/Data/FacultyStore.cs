using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Faculties.Data;

internal sealed record Faculty(Guid Id, string Name);
internal sealed record FacultySummary(Guid Id, string Name, int DepartmentCount, int UserCount);
internal enum Deletion { Deleted, Missing, InUse }

internal sealed class FacultyStore(NpgsqlDataSource database, IAuditLog audit)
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

    internal async Task<Faculty> CreateAsync(string name, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var insert = new NpgsqlCommand("INSERT INTO faculties (name) VALUES (@name) RETURNING id", connection, transaction);
        insert.Parameters.AddWithValue("name", name);
        var id = (Guid)(await insert.ExecuteScalarAsync(ct))!;

        await audit.RecordAsync(connection, transaction,
            new(actor, "faculty.created", "faculties", id, null, new { name }), ct);
        await transaction.CommitAsync(ct);
        return new(id, name);
    }

    internal async Task<Faculty?> RenameAsync(Guid id, string name, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var find = new NpgsqlCommand("SELECT name FROM faculties WHERE id=@id FOR UPDATE", connection, transaction);
        find.Parameters.AddWithValue("id", id);
        if (await find.ExecuteScalarAsync(ct) is not string oldName) return null;
        if (oldName == name) return new(id, name);

        await using var update = new NpgsqlCommand(
            "UPDATE faculties SET name=@name, updated_at = now() WHERE id=@id", connection, transaction);
        update.Parameters.AddWithValue("id", id);
        update.Parameters.AddWithValue("name", name);
        await update.ExecuteNonQueryAsync(ct);

        await audit.RecordAsync(connection, transaction,
            new(actor, "faculty.renamed", "faculties", id, new { name = oldName }, new { name }), ct);
        await transaction.CommitAsync(ct);
        return new(id, name);
    }

    internal async Task<Deletion> DeleteAsync(Guid id, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var delete = new NpgsqlCommand("DELETE FROM faculties WHERE id=@id RETURNING name", connection, transaction);
        delete.Parameters.AddWithValue("id", id);
        string? name;
        try
        {
            name = (string?)await delete.ExecuteScalarAsync(ct);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return Deletion.InUse;
        }
        if (name is null) return Deletion.Missing;

        await audit.RecordAsync(connection, transaction,
            new(actor, "faculty.deleted", "faculties", id, new { name }, null), ct);
        await transaction.CommitAsync(ct);
        return Deletion.Deleted;
    }
}
