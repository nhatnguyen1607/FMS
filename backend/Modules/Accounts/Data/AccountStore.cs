using System.Data;
using System.Net;
using Fms.Accounts.Models;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;
using static Fms.Accounts.Data.AccountSql;

namespace Fms.Accounts.Data;

internal sealed class AccountStore(NpgsqlDataSource database, IAuditLog audit, IEnumerable<IDelegatedRoles> delegatedRoles)
{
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
        var rows = await Sql.ReadAllAsync(command, row => (Name: row.GetString(0), Email: ReadNullable<string>(row, 1), Assignment: ReadAssignment(row, 2)), ct);
        if (rows.Count == 0) return null;
        var assignments = rows.ConvertAll(row => row.Assignment);

        // Only a Vice Dean can act for somebody, so nobody else pays for the extra query of every request.
        if (assignments.Exists(assignment => assignment.Role == "ViceDean"))
            foreach (var source in delegatedRoles) assignments.AddRange(await source.FindAsync(userId, ct));

        var active = assignments.Find(assignment => assignment.Id == assignmentId) ?? assignments[0];
        return new(userId, rows[0].Name, rows[0].Email, [.. assignments], active);
    }

    internal async Task<AccountProfile?> FindProfileAsync(Guid userId, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT u.full_name,u.email,u.staff_code,workplace_faculty.name,workplace.name,{AssignmentColumns},a.created_at,granter.full_name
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
            ReadNullable<string>(reader, 2), ReadNullable<string>(reader, 3), ReadNullable<string>(reader, 4), []);
        do
        {
            profile.Assignments.Add(new(ReadAssignment(reader, 5), reader.GetDateTime(12), ReadNullable<string>(reader, 13)));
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

    internal async Task<GoogleIdentity?> SignInWithGoogleAsync(string subject, string email, string? name,
        IPAddress? address, CancellationToken ct)
    {
        email = email.Trim().ToLowerInvariant();
        while (true)
        {
            try
            {
                return await MatchGoogleIdentityAsync(subject, email, string.IsNullOrWhiteSpace(name) ? email : name, address, ct);
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure ||
                (ex.SqlState == PostgresErrorCodes.UniqueViolation && ex.ConstraintName is "users_email_key" or "users_google_id_key"))
            {
                // A concurrent sign-in changed the identity that the next transaction will read.
            }
        }
    }

    private async Task<GoogleIdentity?> MatchGoogleIdentityAsync(string subject, string email, string name,
        IPAddress? address, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await using var find = new NpgsqlCommand("""
            SELECT id,google_id,status,full_name FROM users
            WHERE google_id=@subject OR email=@email
            ORDER BY (google_id IS NOT DISTINCT FROM @subject) DESC
            LIMIT 1
            """, connection, transaction);
        find.Parameters.AddWithValue("subject", subject);
        find.Parameters.AddWithValue("email", email);
        Guid? id = null;
        string? oldName = null;
        await using (var reader = await find.ExecuteReaderAsync(ct))
        {
            if (await reader.ReadAsync(ct))
            {
                id = reader.GetGuid(0);
                var linked = ReadNullable<string>(reader, 1);
                if (linked is not null && linked != subject) return null;
                var blocked = reader.GetString(2) == "BLOCKED";
                if (blocked || linked is not null) return new(id.Value, blocked);
                oldName = reader.GetString(3);
            }
        }

        var newName = oldName is null || oldName == email ? name : oldName;
        await using var write = new NpgsqlCommand(id is null
            ? "INSERT INTO users (email, full_name, google_id) VALUES (@email, @name, @subject) RETURNING id"
            : "UPDATE users SET google_id=@subject, full_name=@name, updated_at = now() WHERE id=@id RETURNING id", connection, transaction);
        write.Parameters.AddWithValue("subject", subject);
        write.Parameters.AddWithValue("name", newName);
        if (id is null) write.Parameters.AddWithValue("email", email);
        else write.Parameters.AddWithValue("id", id.Value);

        var userId = (Guid)(await write.ExecuteScalarAsync(ct))!;
        await audit.RecordAsync(connection, transaction, new(new(userId, address), "user.first_sign_in", "users", userId,
            oldName is null ? null : new { name = oldName, email }, new { name = newName, email }), ct);
        await transaction.CommitAsync(ct);
        return new(userId, false);
    }
}
