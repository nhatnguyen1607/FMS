using Fms.Accounts.Interfaces;
using Fms.Accounts.Models;
using Fms.Faculties.Interfaces;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Fms.Accounts.Data;

internal sealed class AccountStore(NpgsqlDataSource database, IFacultyDirectory faculties) : IAccountDirectory
{
    internal static readonly HashSet<string> Roles = ["Dean", "ViceDean", "DepartmentHead", "Lecturer", "Secretary", "Admin"];
    internal static readonly HashSet<string> DelegatedRoles = ["ViceDean", "DepartmentHead", "Lecturer", "Secretary"];

    private const string AccountColumns = "u.id,u.username,u.name,u.email,u.password_hash,u.is_super_admin,u.is_sample";
    private const string AssignmentColumns = "a.id,a.faculty_id,a.role,a.department,a.portfolio";

    internal async Task<Account?> FindLoginAsync(string login, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"SELECT {AccountColumns} FROM fms_access.users u WHERE u.username = @login OR u.email = @login");
        command.Parameters.AddWithValue("login", login.Trim().ToLowerInvariant());
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadAccount(reader) : null;
    }

    internal async Task<AccountSession?> FindSessionAsync(Guid userId, Guid? assignmentId, CancellationToken ct)
    {
        var directory = await faculties.ReadFacultiesAsync(null, ct);
        var names = directory.ToDictionary(faculty => faculty.Id, faculty => faculty.Name);
        await using var command = database.CreateCommand($"""
            SELECT {AccountColumns},{AssignmentColumns} FROM fms_access.users u
            LEFT JOIN fms_access.assignments a ON a.user_id = u.id AND a.faculty_id = ANY(@faculties)
            WHERE u.id = @id ORDER BY array_position(@faculties, a.faculty_id), a.role, a.id
            """);
        command.Parameters.AddWithValue("id", userId);
        command.Parameters.AddWithValue("faculties", directory.Select(faculty => faculty.Id).ToArray());
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        var account = ReadAccount(reader);
        var grants = new List<Assignment>();
        do
        {
            if (!reader.IsDBNull(7)) grants.Add(ReadAssignment(reader, 7, names));
        } while (await reader.ReadAsync(ct));

        if (!account.IsSuperAdmin && grants.Count == 0) return null;
        var active = assignmentId is null ? null : grants.Find(grant => grant.Id == assignmentId);
        if (active is null && !account.IsSuperAdmin) active = grants[0];
        return new(account, [.. grants], active);
    }

    internal async Task<Guid?> LinkGoogleAsync(string subject, string email, CancellationToken ct)
    {
        var directory = await faculties.ReadFacultiesAsync(null, ct);
        await using var command = database.CreateCommand("""
            UPDATE fms_access.users AS u SET google_subject = @subject
            WHERE u.id = (
                SELECT id FROM fms_access.users
                WHERE google_subject = @subject OR (google_subject IS NULL AND email = @email)
                ORDER BY (google_subject IS NOT NULL) DESC LIMIT 1
            ) AND (u.google_subject IS NULL OR u.google_subject = @subject)
            AND (u.is_super_admin OR EXISTS (
                SELECT 1 FROM fms_access.assignments a WHERE a.user_id = u.id AND a.faculty_id = ANY(@faculties)))
            RETURNING u.id
            """);
        command.Parameters.AddWithValue("subject", subject);
        command.Parameters.AddWithValue("email", email.ToLowerInvariant());
        command.Parameters.AddWithValue("faculties", directory.Select(faculty => faculty.Id).ToArray());
        try { return await command.ExecuteScalarAsync(ct) as Guid?; }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation) { return null; }
    }

    public async Task<IReadOnlyDictionary<Guid, string>> ReadNamesAsync(Guid[] ids, CancellationToken ct)
    {
        var result = new Dictionary<Guid, string>();
        if (ids.Length == 0) return result;
        await using var command = database.CreateCommand("SELECT id,name FROM fms_access.users WHERE id=ANY(@ids)");
        command.Parameters.AddWithValue("ids", ids);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) result.Add(reader.GetGuid(0), reader.GetString(1));
        return result;
    }

    internal record ManagedAccount(Guid Id, string Username, string Name, string? Email, bool IsSuperAdmin, List<Assignment> Assignments);

    internal async Task<ManagedAccount[]> ReadAccountsAsync(Guid? scope, Faculty[] directory, CancellationToken ct)
    {
        var names = directory.ToDictionary(faculty => faculty.Id, faculty => faculty.Name);
        await using var command = database.CreateCommand($"""
            SELECT u.id,u.username,u.name,u.email,u.is_super_admin,{AssignmentColumns}
            FROM fms_access.users u
            LEFT JOIN fms_access.assignments a ON a.user_id=u.id AND a.faculty_id = ANY(@faculties)
            WHERE @scope IS NULL OR (a.faculty_id=@scope AND NOT u.is_super_admin)
            ORDER BY u.name, u.id, array_position(@faculties, a.faculty_id), a.role
            """);
        command.Parameters.AddWithValue("scope", NpgsqlTypes.NpgsqlDbType.Uuid, (object?)scope ?? DBNull.Value);
        command.Parameters.AddWithValue("faculties", directory.Select(faculty => faculty.Id).ToArray());
        await using var reader = await command.ExecuteReaderAsync(ct);
        var result = new List<ManagedAccount>();
        while (await reader.ReadAsync(ct))
        {
            var id = reader.GetGuid(0);
            if (result.Count == 0 || result[^1].Id != id)
            {
                result.Add(new(id, reader.GetString(1), reader.GetString(2), NullableString(reader, 3), reader.GetBoolean(4), []));
            }
            if (!reader.IsDBNull(5)) result[^1].Assignments.Add(ReadAssignment(reader, 5, names));
        }
        return [.. result];
    }

    internal async Task<Guid?> CreateAccountAsync(Account account, GrantRequest grant, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await InsertAccountAsync(connection, transaction, account, ct);
        if (!await faculties.LockFacultyForAssignmentAsync(grant.FacultyId, transaction, ct)) return null;
        await InsertAssignmentAsync(connection, transaction, account.Id, grant, ct);
        await transaction.CommitAsync(ct);
        return account.Id;
    }

    internal async Task<GrantResult> GrantAsync(Guid userId, GrantRequest grant, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await faculties.LockFacultyForAssignmentAsync(grant.FacultyId, transaction, ct)) return GrantResult.FacultyMissing;
        var added = await InsertAssignmentAsync(connection, transaction, userId, grant, ct);
        await transaction.CommitAsync(ct);
        return added ? GrantResult.Added : GrantResult.Duplicate;
    }

    internal async Task<bool> RevokeAsync(Guid id, Guid? scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            DELETE FROM fms_access.assignments a USING fms_access.users u
            WHERE a.id=@id AND u.id=a.user_id AND (@scope IS NULL OR
                (a.faculty_id=@scope AND a.role IN ('ViceDean','DepartmentHead','Lecturer','Secretary') AND NOT u.is_super_admin))
            """);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("scope", NpgsqlTypes.NpgsqlDbType.Uuid, (object?)scope ?? DBNull.Value);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }

    internal static async Task InsertAccountAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Account account, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO fms_access.users(id,username,name,email,password_hash,is_super_admin,is_sample)
            VALUES (@id,@username,@name,@email,@hash,@super,@sample)
            """, connection, transaction);
        command.Parameters.AddWithValue("id", account.Id);
        command.Parameters.AddWithValue("username", account.Username);
        command.Parameters.AddWithValue("name", account.Name);
        command.Parameters.AddWithValue("email", NpgsqlTypes.NpgsqlDbType.Text, (object?)account.Email ?? DBNull.Value);
        command.Parameters.AddWithValue("hash", NpgsqlTypes.NpgsqlDbType.Text, (object?)account.PasswordHash ?? DBNull.Value);
        command.Parameters.AddWithValue("super", account.IsSuperAdmin);
        command.Parameters.AddWithValue("sample", account.IsSample);
        await command.ExecuteNonQueryAsync(ct);
    }

    internal static async Task<bool> InsertAssignmentAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid userId, GrantRequest grant, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO fms_access.assignments(user_id,faculty_id,role,department,portfolio)
            VALUES (@user,@faculty,@role,@department,@portfolio)
            ON CONFLICT (user_id,faculty_id,role) DO NOTHING
            """, connection, transaction);
        command.Parameters.AddWithValue("user", userId);
        command.Parameters.AddWithValue("faculty", grant.FacultyId);
        command.Parameters.AddWithValue("role", grant.Role!);
        command.Parameters.AddWithValue("department", NpgsqlTypes.NpgsqlDbType.Text, (object?)grant.Department ?? DBNull.Value);
        command.Parameters.AddWithValue("portfolio", NpgsqlTypes.NpgsqlDbType.Text, (object?)grant.Portfolio ?? DBNull.Value);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }

    private static Account ReadAccount(NpgsqlDataReader reader) => new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
        NullableString(reader, 3), NullableString(reader, 4), reader.GetBoolean(5), reader.GetBoolean(6));

    private static Assignment ReadAssignment(NpgsqlDataReader reader, int offset, IReadOnlyDictionary<Guid, string> names)
    {
        var facultyId = reader.GetGuid(offset + 1);
        return new(reader.GetGuid(offset), facultyId, names[facultyId], reader.GetString(offset + 2),
            NullableString(reader, offset + 3), NullableString(reader, offset + 4));
    }

    private static string? NullableString(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);

    internal static IPasswordHasher<Account> CreateHasher() => new PasswordHasher<Account>(
        Microsoft.Extensions.Options.Options.Create(new PasswordHasherOptions { IterationCount = 210_000 }));
}
