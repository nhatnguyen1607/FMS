using System.Data;
using Fms.Accounts.Models;
using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Accounts.Data;

internal sealed class AccountStore(NpgsqlDataSource database)
{
    private const string AssignmentColumns = "a.id,a.role,a.faculty_id,f.name,a.department_id,d.name,a.portfolio";
    private const string AssignmentJoins = "LEFT JOIN faculties f ON f.id=a.faculty_id LEFT JOIN departments d ON d.id=a.department_id";
    private const string AssignmentOrder = "f.name,a.role,a.id";
    private const string VisibleToDean = """
        NOT EXISTS (SELECT 1 FROM assignments admin WHERE admin.user_id=u.id AND admin.role='Admin')
        AND (
            EXISTS (SELECT 1 FROM assignments own WHERE own.user_id=u.id AND own.faculty_id=@scope)
            OR EXISTS (SELECT 1 FROM departments member WHERE member.id=u.department_id AND member.faculty_id=@scope)
            OR (u.department_id IS NULL AND NOT EXISTS (SELECT 1 FROM assignments any_grant WHERE any_grant.user_id=u.id))
        )
        """;

    internal async Task<AccountSession?> FindSessionAsync(Guid userId, Guid? assignmentId, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT u.full_name,u.email,{AssignmentColumns}
            FROM users u JOIN assignments a ON a.user_id=u.id
            {AssignmentJoins}
            WHERE u.id=@id AND u.status='ACTIVE'
            ORDER BY {AssignmentOrder}
            """);
        command.Parameters.AddWithValue("id", userId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        var name = reader.GetString(0);
        var email = ReadNullable<string>(reader, 1);
        var assignments = new List<Assignment>();
        do
        {
            assignments.Add(ReadAssignment(reader, 2));
        } while (await reader.ReadAsync(ct));

        var active = assignments.Find(assignment => assignment.Id == assignmentId) ?? assignments[0];
        return new(userId, name, email, [.. assignments], active);
    }

    internal async Task<AccountProfile?> FindProfileAsync(Guid userId, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT u.full_name,u.email,u.staff_code,u.google_id IS NOT NULL,u.created_at,
                workplace_faculty.name,workplace.name,{AssignmentColumns},a.created_at,granter.full_name
            FROM users u JOIN assignments a ON a.user_id=u.id
            {AssignmentJoins}
            LEFT JOIN departments workplace ON workplace.id=u.department_id
            LEFT JOIN faculties workplace_faculty ON workplace_faculty.id=workplace.faculty_id
            LEFT JOIN users granter ON granter.id=a.granted_by
            WHERE u.id=@id AND u.status='ACTIVE'
            ORDER BY {AssignmentOrder}
            """);
        command.Parameters.AddWithValue("id", userId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;

        var profile = new AccountProfile(userId, reader.GetString(0), ReadNullable<string>(reader, 1),
            ReadNullable<string>(reader, 2), reader.GetBoolean(3), reader.GetDateTime(4),
            ReadNullable<string>(reader, 5), ReadNullable<string>(reader, 6), []);
        do
        {
            profile.Assignments.Add(new(ReadAssignment(reader, 7), reader.GetDateTime(14), ReadNullable<string>(reader, 15)));
        } while (await reader.ReadAsync(ct));

        return profile;
    }

    internal async Task<AccountSession?> FindSampleSessionAsync(string code, CancellationToken ct)
    {
        await using var command = database.CreateCommand("SELECT id FROM users WHERE staff_code=@code");
        command.Parameters.AddWithValue("code", code);
        return await command.ExecuteScalarAsync(ct) is Guid id ? await FindSessionAsync(id, null, ct) : null;
    }

    internal sealed record GoogleIdentity(Guid Id, bool Blocked);

    internal async Task<GoogleIdentity?> SignInWithGoogleAsync(string subject, string email, string? name, CancellationToken ct)
    {
        email = email.Trim().ToLowerInvariant();
        while (true)
        {
            try
            {
                return await MatchGoogleIdentityAsync(subject, email, string.IsNullOrWhiteSpace(name) ? email : name, ct);
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure ||
                (ex.SqlState == PostgresErrorCodes.UniqueViolation && ex.ConstraintName is "users_email_key" or "users_google_id_key"))
            {
                // A concurrent sign-in changed the identity that the next transaction will read.
            }
        }
    }

    private async Task<GoogleIdentity?> MatchGoogleIdentityAsync(string subject, string email, string name, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await using var find = new NpgsqlCommand("""
            SELECT id,google_id,status FROM users
            WHERE google_id=@subject OR email=@email
            ORDER BY (google_id IS NOT DISTINCT FROM @subject) DESC
            LIMIT 1
            """, connection, transaction);
        find.Parameters.AddWithValue("subject", subject);
        find.Parameters.AddWithValue("email", email);
        Guid? id = null;
        await using (var reader = await find.ExecuteReaderAsync(ct))
        {
            if (await reader.ReadAsync(ct))
            {
                id = reader.GetGuid(0);
                var linked = ReadNullable<string>(reader, 1);
                if (linked is not null && linked != subject) return null;
                var blocked = reader.GetString(2) == "BLOCKED";
                if (blocked || linked is not null) return new(id.Value, blocked);
            }
        }

        await using var write = new NpgsqlCommand(id is null
            ? "INSERT INTO users (email, full_name, google_id) VALUES (@email, @name, @subject) RETURNING id"
            : "UPDATE users SET google_id=@subject, updated_at = now() WHERE id=@id RETURNING id", connection, transaction);
        write.Parameters.AddWithValue("subject", subject);
        if (id is null)
        {
            write.Parameters.AddWithValue("email", email);
            write.Parameters.AddWithValue("name", name);
        }
        else
        {
            write.Parameters.AddWithValue("id", id.Value);
        }

        var userId = (Guid)(await write.ExecuteScalarAsync(ct))!;
        await transaction.CommitAsync(ct);
        return new(userId, false);
    }

    internal sealed record Faculty(Guid Id, string Name);
    internal sealed record Department(Guid Id, Guid FacultyId, string Name);
    internal sealed record Overview(List<Faculty> Faculties, List<Department> Departments, List<ManagedAccount> Accounts);

    internal async Task<Overview> ReadOverviewAsync(Guid? scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT id,name FROM faculties WHERE @scope IS NULL OR id=@scope ORDER BY name;
            SELECT d.id,d.faculty_id,d.name FROM departments d JOIN faculties f ON f.id=d.faculty_id
            WHERE @scope IS NULL OR d.faculty_id=@scope ORDER BY f.name,d.name;
            SELECT u.id,u.full_name,u.email,u.staff_code,u.status,u.department_id,
                EXISTS (SELECT 1 FROM assignments other WHERE other.user_id=u.id AND @scope IS NOT NULL AND other.faculty_id<>@scope),
                {AssignmentColumns}
            FROM users u LEFT JOIN assignments a ON a.user_id=u.id AND (@scope IS NULL OR a.faculty_id=@scope)
            {AssignmentJoins}
            WHERE @scope IS NULL OR ({VisibleToDean})
            ORDER BY u.full_name,u.id,f.name,a.role,a.id
            """);
        command.Parameters.AddWithValue("scope", NpgsqlDbType.Uuid, (object?)scope ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var overview = new Overview([], [], []);
        while (await reader.ReadAsync(ct))
            overview.Faculties.Add(new(reader.GetGuid(0), reader.GetString(1)));

        await reader.NextResultAsync(ct);
        while (await reader.ReadAsync(ct))
            overview.Departments.Add(new(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2)));

        await reader.NextResultAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var id = reader.GetGuid(0);
            if (overview.Accounts.Count == 0 || overview.Accounts[^1].Id != id)
                overview.Accounts.Add(new(id, reader.GetString(1), ReadNullable<string>(reader, 2), ReadNullable<string>(reader, 3),
                    reader.GetString(4), ReadNullable<Guid?>(reader, 5), reader.GetBoolean(6), []));
            if (!reader.IsDBNull(7)) overview.Accounts[^1].Assignments.Add(ReadAssignment(reader, 7));
        }

        return overview;
    }

    internal async Task<int> GrantAsync(GrantRequest grant, Guid grantedBy, Guid? scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            WITH target AS (
                SELECT u.id FROM users u WHERE u.id=@user AND (@scope IS NULL OR ({VisibleToDean}))
            ), valid_faculty AS (
                SELECT 1 WHERE @faculty IS NULL OR EXISTS (SELECT 1 FROM faculties WHERE id=@faculty)
            ), valid_department AS (
                SELECT 1 WHERE @department IS NULL OR EXISTS (
                    SELECT 1 FROM departments WHERE id=@department AND faculty_id=@faculty)
            ), added AS (
                INSERT INTO assignments (user_id, role, faculty_id, department_id, portfolio, granted_by)
                SELECT id,@role,@faculty,@department,@portfolio,@granted_by FROM target,valid_faculty,valid_department
                ON CONFLICT ON CONSTRAINT assignments_once DO NOTHING RETURNING id
            )
            SELECT CASE
                WHEN NOT EXISTS (SELECT 1 FROM target) OR NOT EXISTS (SELECT 1 FROM valid_faculty) THEN 404
                WHEN NOT EXISTS (SELECT 1 FROM valid_department) THEN 400
                WHEN EXISTS (SELECT 1 FROM added) THEN 204
                ELSE 409
            END
            """);
        SetGrantParameters(command, grant.Role!, grant.FacultyId, grant.DepartmentId, grant.Portfolio);
        command.Parameters.AddWithValue("user", grant.UserId);
        command.Parameters.AddWithValue("granted_by", grantedBy);
        command.Parameters.AddWithValue("scope", NpgsqlDbType.Uuid, (object?)scope ?? DBNull.Value);
        try
        {
            return (int)(await command.ExecuteScalarAsync(ct))!;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return ex.ConstraintName == "assignments_department" ? 400 : 404;
        }
    }

    internal async Task<int> RevokeAsync(Guid id, Guid grantedBy, Guid? scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            WITH removed AS (
                DELETE FROM assignments a WHERE a.id=@id AND (
                    (@scope IS NULL AND NOT (a.user_id=@actor AND a.role='Admin'))
                    OR (a.faculty_id=@scope AND a.role IN ('ViceDean','DepartmentHead','Lecturer','Secretary')
                        AND NOT EXISTS (SELECT 1 FROM assignments admin WHERE admin.user_id=a.user_id AND admin.role='Admin'))
                )
                RETURNING id
            )
            SELECT CASE
                WHEN EXISTS (SELECT 1 FROM removed) THEN 204
                WHEN @scope IS NULL AND EXISTS (
                    SELECT 1 FROM assignments WHERE id=@id AND user_id=@actor AND role='Admin') THEN 403
                ELSE 404
            END
            """);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("actor", grantedBy);
        command.Parameters.AddWithValue("scope", NpgsqlDbType.Uuid, (object?)scope ?? DBNull.Value);
        return (int)(await command.ExecuteScalarAsync(ct))!;
    }

    internal static void SetGrantParameters(NpgsqlCommand command, string role, Guid? facultyId, Guid? departmentId, string? portfolio)
    {
        command.Parameters.AddWithValue("role", role);
        command.Parameters.AddWithValue("faculty", NpgsqlDbType.Uuid, (object?)facultyId ?? DBNull.Value);
        command.Parameters.AddWithValue("department", NpgsqlDbType.Uuid, (object?)departmentId ?? DBNull.Value);
        command.Parameters.AddWithValue("portfolio", NpgsqlDbType.Text, (object?)portfolio ?? DBNull.Value);
    }

    private static Assignment ReadAssignment(NpgsqlDataReader reader, int offset) =>
        new(reader.GetGuid(offset), reader.GetString(offset + 1), ReadNullable<Guid?>(reader, offset + 2),
            ReadNullable<string>(reader, offset + 3), ReadNullable<Guid?>(reader, offset + 4),
            ReadNullable<string>(reader, offset + 5), ReadNullable<string>(reader, offset + 6));

    private static T? ReadNullable<T>(NpgsqlDataReader reader, int index) =>
        reader.IsDBNull(index) ? default : reader.GetFieldValue<T>(index);
}
