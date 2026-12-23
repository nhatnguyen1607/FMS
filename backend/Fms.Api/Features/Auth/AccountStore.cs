using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Fms.Api.Features.Auth;

internal record Account(Guid Id, string Username, string Name, string? Email, string? PasswordHash, bool IsSuperAdmin, bool IsSample);
internal record Faculty(Guid Id, string Name);
internal record Assignment(Guid Id, Guid FacultyId, string FacultyName, string Role, string? Department, string? Portfolio);
internal record AccountSession(Account Account, Assignment[] Assignments, Assignment? Active);
internal record GrantRequest(string? Login, Guid FacultyId, string? Role, string? Department, string? Portfolio);

internal sealed class AccountStore(NpgsqlDataSource database)
{
    internal static readonly HashSet<string> Roles = ["Dean", "ViceDean", "DepartmentHead", "Lecturer", "Secretary", "Admin"];
    internal static readonly HashSet<string> DelegatedRoles = ["ViceDean", "DepartmentHead", "Lecturer", "Secretary"];

    internal async Task InitializeAsync(CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var command = new NpgsqlCommand("""
            SELECT pg_advisory_xact_lock(48011956);
            CREATE SCHEMA IF NOT EXISTS fms_access;
            CREATE TABLE IF NOT EXISTS fms_access.schema_versions (version integer PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS fms_access.faculties (
                id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
                name text NOT NULL CHECK (length(btrim(name)) BETWEEN 2 AND 150)
            );
            CREATE UNIQUE INDEX IF NOT EXISTS faculties_name ON fms_access.faculties (lower(name));
            CREATE TABLE IF NOT EXISTS fms_access.users (
                id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
                username text NOT NULL UNIQUE,
                name text NOT NULL,
                email text UNIQUE,
                password_hash text,
                google_subject text UNIQUE,
                is_super_admin boolean NOT NULL DEFAULT false,
                is_sample boolean NOT NULL DEFAULT false
            );
            CREATE TABLE IF NOT EXISTS fms_access.assignments (
                id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
                user_id uuid NOT NULL REFERENCES fms_access.users(id) ON DELETE CASCADE,
                faculty_id uuid NOT NULL REFERENCES fms_access.faculties(id) ON DELETE RESTRICT,
                role text NOT NULL CHECK (role IN ('Dean','ViceDean','DepartmentHead','Lecturer','Secretary','Admin')),
                department text,
                portfolio text CHECK (portfolio IN ('training','research')),
                UNIQUE (user_id, faculty_id, role)
            );
            CREATE INDEX IF NOT EXISTS assignments_faculty ON fms_access.assignments (faculty_id);
            INSERT INTO fms_access.faculties(name)
            SELECT name FROM (VALUES ('Khoa học máy tính'), ('Kĩ thuật máy tính và điện tử'),
                ('Kinh tế số và thương mại điện tử'), ('Trí tuệ nhân tạo và khoa học dữ liệu')) AS defaults(name)
            WHERE NOT EXISTS (SELECT 1 FROM fms_access.schema_versions WHERE version=1)
            ON CONFLICT DO NOTHING;
            INSERT INTO fms_access.schema_versions(version) VALUES(1) ON CONFLICT DO NOTHING;
            """, connection, transaction);
        await command.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private const string AccountColumns = "u.id,u.username,u.name,u.email,u.password_hash,u.is_super_admin,u.is_sample";
    private const string AssignmentColumns = "a.id,a.faculty_id,f.name,a.role,a.department,a.portfolio";

    internal async Task<Account?> FindLoginAsync(string login, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"SELECT {AccountColumns} FROM fms_access.users u WHERE u.username = @login OR u.email = @login");
        command.Parameters.AddWithValue("login", login.Trim().ToLowerInvariant());
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadAccount(reader) : null;
    }

    internal async Task<AccountSession?> FindSessionAsync(Guid userId, Guid? assignmentId, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT {AccountColumns},{AssignmentColumns} FROM fms_access.users u
            LEFT JOIN fms_access.assignments a ON a.user_id = u.id
            LEFT JOIN fms_access.faculties f ON f.id = a.faculty_id
            WHERE u.id = @id ORDER BY f.name, a.role, a.id
            """);
        command.Parameters.AddWithValue("id", userId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        var account = ReadAccount(reader);
        var grants = new List<Assignment>();
        do
        {
            if (!reader.IsDBNull(7)) grants.Add(ReadAssignment(reader, 7));
        } while (await reader.ReadAsync(ct));

        if (!account.IsSuperAdmin && grants.Count == 0) return null;
        var active = assignmentId is null ? null : grants.Find(grant => grant.Id == assignmentId);
        if (active is null && !account.IsSuperAdmin) active = grants[0];
        return new(account, [.. grants], active);
    }

    internal async Task<Guid?> LinkGoogleAsync(string subject, string email, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            UPDATE fms_access.users AS u SET google_subject = @subject
            WHERE u.id = (
                SELECT id FROM fms_access.users
                WHERE google_subject = @subject OR (google_subject IS NULL AND email = @email)
                ORDER BY (google_subject IS NOT NULL) DESC LIMIT 1
            ) AND (u.google_subject IS NULL OR u.google_subject = @subject)
            AND (u.is_super_admin OR EXISTS (SELECT 1 FROM fms_access.assignments a WHERE a.user_id = u.id))
            RETURNING u.id
            """);
        command.Parameters.AddWithValue("subject", subject);
        command.Parameters.AddWithValue("email", email.ToLowerInvariant());
        try { return await command.ExecuteScalarAsync(ct) as Guid?; }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation) { return null; }
    }

    internal async Task<Faculty[]> ReadFacultiesAsync(Guid? scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand("SELECT id,name FROM fms_access.faculties WHERE (@scope IS NULL OR id=@scope) ORDER BY name");
        command.Parameters.AddWithValue("scope", NpgsqlTypes.NpgsqlDbType.Uuid, (object?)scope ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var result = new List<Faculty>();
        while (await reader.ReadAsync(ct)) result.Add(new(reader.GetGuid(0), reader.GetString(1)));
        return [.. result];
    }

    internal async Task<Faculty?> SaveFacultyAsync(Guid? id, string name, CancellationToken ct)
    {
        await using var command = database.CreateCommand(id is null
            ? "INSERT INTO fms_access.faculties(name) VALUES (@name) RETURNING id,name"
            : "UPDATE fms_access.faculties SET name=@name WHERE id=@id RETURNING id,name");
        command.Parameters.AddWithValue("name", name);
        if (id is not null) command.Parameters.AddWithValue("id", id.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new(reader.GetGuid(0), reader.GetString(1)) : null;
    }

    internal async Task<bool> DeleteFacultyAsync(Guid id, CancellationToken ct)
    {
        await using var command = database.CreateCommand("DELETE FROM fms_access.faculties WHERE id=@id");
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }

    internal record ManagedAccount(Guid Id, string Username, string Name, string? Email, bool IsSuperAdmin, List<Assignment> Assignments);

    internal async Task<ManagedAccount[]> ReadAccountsAsync(Guid? scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT u.id,u.username,u.name,u.email,u.is_super_admin,{AssignmentColumns}
            FROM fms_access.users u LEFT JOIN fms_access.assignments a ON a.user_id=u.id
            LEFT JOIN fms_access.faculties f ON f.id=a.faculty_id
            WHERE @scope IS NULL OR (a.faculty_id=@scope AND NOT u.is_super_admin)
            ORDER BY u.name, u.id, f.name, a.role
            """);
        command.Parameters.AddWithValue("scope", NpgsqlTypes.NpgsqlDbType.Uuid, (object?)scope ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var result = new Dictionary<Guid, ManagedAccount>();
        while (await reader.ReadAsync(ct))
        {
            var id = reader.GetGuid(0);
            if (!result.TryGetValue(id, out var user))
            {
                user = new(id, reader.GetString(1), reader.GetString(2), NullableString(reader, 3), reader.GetBoolean(4), []);
                result.Add(id, user);
            }
            if (!reader.IsDBNull(5)) user.Assignments.Add(ReadAssignment(reader, 5));
        }
        return [.. result.Values];
    }

    internal async Task<Guid> CreateAccountAsync(Account account, GrantRequest grant, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await InsertAccountAsync(connection, transaction, account, ct);
        await InsertAssignmentAsync(connection, transaction, account.Id, grant, ct);
        await transaction.CommitAsync(ct);
        return account.Id;
    }

    internal async Task<bool> GrantAsync(Guid userId, GrantRequest grant, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        return await InsertAssignmentAsync(connection, null, userId, grant, ct);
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

    internal static async Task<bool> InsertAssignmentAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid userId, GrantRequest grant, CancellationToken ct)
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

    private static Assignment ReadAssignment(NpgsqlDataReader reader, int offset) => new(reader.GetGuid(offset), reader.GetGuid(offset + 1),
        reader.GetString(offset + 2), reader.GetString(offset + 3), NullableString(reader, offset + 4), NullableString(reader, offset + 5));

    private static string? NullableString(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);

    internal static IPasswordHasher<Account> CreateHasher() => new PasswordHasher<Account>(
        Microsoft.Extensions.Options.Options.Create(new PasswordHasherOptions { IterationCount = 210_000 }));
}
