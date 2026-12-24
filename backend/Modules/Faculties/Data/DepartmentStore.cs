using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Faculties.Data;

internal sealed record Department(Guid Id, Guid FacultyId, string Name);
internal sealed record DepartmentSummary(Guid Id, Guid FacultyId, string FacultyName, string Name, int UserCount);

internal sealed class DepartmentStore(NpgsqlDataSource database, IAuditLog audit)
{
    internal async Task<List<DepartmentSummary>> ListAsync(Guid? scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            SELECT d.id,d.faculty_id,f.name,d.name,(SELECT count(*)::int FROM users u WHERE u.department_id=d.id)
            FROM departments d JOIN faculties f ON f.id=d.faculty_id
            WHERE @scope IS NULL OR d.faculty_id=@scope ORDER BY f.name,d.name
            """);
        AddScope(command, scope);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var departments = new List<DepartmentSummary>();
        while (await reader.ReadAsync(ct))
            departments.Add(new(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2), reader.GetString(3), reader.GetInt32(4)));
        return departments;
    }

    /// <summary>Returns null when the faculty does not exist.</summary>
    internal async Task<Department?> CreateAsync(Guid facultyId, string name, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var insert = new NpgsqlCommand(
            "INSERT INTO departments (faculty_id, name) VALUES (@faculty, @name) RETURNING id", connection, transaction);
        insert.Parameters.AddWithValue("faculty", facultyId);
        insert.Parameters.AddWithValue("name", name);
        Guid id;
        try
        {
            id = (Guid)(await insert.ExecuteScalarAsync(ct))!;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return null;
        }

        await audit.RecordAsync(connection, transaction,
            new(actor, "department.created", "departments", id, null, new { facultyId, name }), ct);
        await transaction.CommitAsync(ct);
        return new(id, facultyId, name);
    }

    internal async Task<Department?> RenameAsync(Guid id, string name, Guid? scope, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (await FindForChangeAsync(connection, transaction, id, scope, ct) is not { } department) return null;
        if (department.Name == name) return department;

        await using var update = new NpgsqlCommand(
            "UPDATE departments SET name=@name, updated_at = now() WHERE id=@id", connection, transaction);
        update.Parameters.AddWithValue("id", id);
        update.Parameters.AddWithValue("name", name);
        await update.ExecuteNonQueryAsync(ct);

        await audit.RecordAsync(connection, transaction,
            new(actor, "department.renamed", "departments", id, new { name = department.Name }, new { name }), ct);
        await transaction.CommitAsync(ct);
        return department with { Name = name };
    }

    internal async Task<Deletion> DeleteAsync(Guid id, Guid? scope, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (await FindForChangeAsync(connection, transaction, id, scope, ct) is not { } department) return Deletion.Missing;

        await using var delete = new NpgsqlCommand("DELETE FROM departments WHERE id=@id", connection, transaction);
        delete.Parameters.AddWithValue("id", id);
        try
        {
            await delete.ExecuteNonQueryAsync(ct);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return Deletion.InUse;
        }

        await audit.RecordAsync(connection, transaction,
            new(actor, "department.deleted", "departments", id, new { department.FacultyId, department.Name }, null), ct);
        await transaction.CommitAsync(ct);
        return Deletion.Deleted;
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

    private static async Task<Department?> FindForChangeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid id, Guid? scope, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT id,faculty_id,name FROM departments
            WHERE id=@id AND (@scope IS NULL OR faculty_id=@scope) FOR UPDATE
            """, connection, transaction);
        command.Parameters.AddWithValue("id", id);
        AddScope(command, scope);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2)) : null;
    }

    private static void AddScope(NpgsqlCommand command, Guid? scope) =>
        command.Parameters.AddWithValue("scope", NpgsqlDbType.Uuid, (object?)scope ?? DBNull.Value);
}
