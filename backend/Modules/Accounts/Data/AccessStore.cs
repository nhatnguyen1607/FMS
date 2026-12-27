using Fms.Accounts.Models;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;
using static Fms.Accounts.Data.AccountSql;

namespace Fms.Accounts.Data;

internal enum GrantResult { Granted, Forbidden, Missing, DepartmentOutsideFaculty, AlreadyGranted }
internal enum AccessChange { Done, Missing, Forbidden }

internal sealed class AccessStore(NpgsqlDataSource database, IAuditLog audit, IEnumerable<IRoleRevocation> revocations)
{
    internal const long AdminLockId = 48011960;

    internal async Task<GrantResult> GrantAsync(Guid userId, GrantRequest grant, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await IsStillAdminAsync(connection, transaction, actor, ct)) return GrantResult.Forbidden;
        try
        {
            if (await FindGrantTargetAsync(connection, transaction, userId, grant, ct) is not { } target)
                return GrantResult.Missing;
            if (!target.DepartmentFits) return GrantResult.DepartmentOutsideFaculty;

            var workplace = grant.Role switch
            {
                "Lecturer" => grant.DepartmentId,
                "DepartmentHead" when target.DepartmentId is null => grant.DepartmentId,
                _ => null,
            };

            var changesDepartment = workplace is not null && workplace != target.DepartmentId;
            var added = await AddAssignmentAsync(connection, transaction, userId, grant, actor, ct);
            if (!added && !changesDepartment) return GrantResult.AlreadyGranted;
            if (changesDepartment)
                await ChangeDepartmentAsync(connection, transaction, userId, target.DepartmentId, workplace!.Value, actor, ct);
            await transaction.CommitAsync(ct);
            return GrantResult.Granted;
        }
        catch (PostgresException ex) when (ex.ConstraintName == "assignments_faculty_id_fkey")
        {
            return GrantResult.Missing;
        }
        catch (PostgresException ex) when (ex.ConstraintName is "assignments_department" or "users_department_id_fkey")
        {
            return GrantResult.DepartmentOutsideFaculty;
        }
    }

    /// <summary>Gives everybody who waits for it the Lecturer role in the faculty of their department. Null when the caller is no longer an Admin.</summary>
    internal async Task<int?> GrantLecturersAsync(Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await IsStillAdminAsync(connection, transaction, actor, ct)) return null;

        await using var find = new NpgsqlCommand($"""
            SELECT u.id,d.faculty_id FROM users u JOIN departments d ON d.id=u.department_id
            WHERE {WaitsForLecturerRole} ORDER BY u.id FOR NO KEY UPDATE OF u
            """, connection, transaction);
        var people = await Sql.ReadAllAsync(find, row => (Id: row.GetGuid(0), FacultyId: row.GetGuid(1)), ct);
        var granted = 0;
        foreach (var person in people)
            if (await AddAssignmentAsync(connection, transaction, person.Id, new("Lecturer", person.FacultyId, null, null), actor, ct)) granted++;
        await transaction.CommitAsync(ct);
        return granted;
    }

    internal async Task<AccessChange> RevokeAsync(Guid id, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await IsStillAdminAsync(connection, transaction, actor, ct)) return AccessChange.Forbidden;

        Guid userId;
        GrantRequest revoked;
        await using (var find = new NpgsqlCommand("""
            SELECT user_id,role,faculty_id,department_id,portfolio FROM assignments WHERE id=@id FOR UPDATE
            """, connection, transaction))
        {
            find.Parameters.AddWithValue("id", id);
            await using var reader = await find.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) return AccessChange.Missing;
            userId = reader.GetGuid(0);
            revoked = new(reader.GetString(1), ReadNullable<Guid?>(reader, 2), ReadNullable<Guid?>(reader, 3),
                ReadNullable<string>(reader, 4));
        }
        if (revoked.Role == "Admin" && userId == actor.UserId) return AccessChange.Forbidden;

        await using var delete = new NpgsqlCommand("DELETE FROM assignments WHERE id=@id", connection, transaction);
        delete.Parameters.AddWithValue("id", id);
        await delete.ExecuteNonQueryAsync(ct);

        await audit.RecordAsync(connection, transaction,
            new(actor, "assignment.revoked", "assignments", id, DescribeAssignment(userId, revoked), null), ct);
        foreach (var revocation in revocations)
            await revocation.HandleAsync(connection, transaction, actor, new(userId, revoked.Role!, revoked.FacultyId), ct);
        await transaction.CommitAsync(ct);
        return AccessChange.Done;
    }

    internal async Task<AccessChange> SetStatusAsync(Guid userId, string status, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await IsStillAdminAsync(connection, transaction, actor, ct)) return AccessChange.Forbidden;
        if (!await ChangeStatusAsync(connection, transaction, userId, status, actor, ct)) return AccessChange.Missing;
        await transaction.CommitAsync(ct);
        return AccessChange.Done;
    }

    /// <summary>Gives the person with this email the Admin role when nobody in the database has it.</summary>
    internal async Task EnsureFirstAdminAsync(string email, CancellationToken ct = default)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await LockAdminChangesAsync(connection, transaction, ct);
        await using var anyAdmin = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM assignments WHERE role='Admin')", connection, transaction);
        if ((bool)(await anyAdmin.ExecuteScalarAsync(ct))!) return;

        await using var insert = new NpgsqlCommand(
            "INSERT INTO users (email, full_name) VALUES (@email, @email) ON CONFLICT (email) DO NOTHING", connection, transaction);
        insert.Parameters.AddWithValue("email", email);
        await insert.ExecuteNonQueryAsync(ct);
        await using var find = new NpgsqlCommand("SELECT id FROM users WHERE email=@email", connection, transaction);
        find.Parameters.AddWithValue("email", email);
        var userId = (Guid)(await find.ExecuteScalarAsync(ct))!;

        await ChangeStatusAsync(connection, transaction, userId, "ACTIVE", Actor.System, ct);
        await AddAssignmentAsync(connection, transaction, userId, new("Admin", null, null, null), Actor.System, ct);
        await transaction.CommitAsync(ct);
    }

    internal static void SetGrantParameters(NpgsqlCommand command, string role, Guid? facultyId, Guid? departmentId, string? portfolio)
    {
        command.Parameters.AddWithValue("role", role);
        command.Parameters.AddWithValue("faculty", NpgsqlDbType.Uuid, (object?)facultyId ?? DBNull.Value);
        command.Parameters.AddWithValue("department", NpgsqlDbType.Uuid, (object?)departmentId ?? DBNull.Value);
        command.Parameters.AddWithValue("portfolio", NpgsqlDbType.Text, (object?)portfolio ?? DBNull.Value);
    }

    private sealed record GrantTarget(Guid? DepartmentId, bool DepartmentFits);

    private static async Task<GrantTarget?> FindGrantTargetAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid userId, GrantRequest grant, CancellationToken ct)
    {
        // NO KEY: a history row that names this person must not wait, or two people changing each other would deadlock.
        // Lock first: the next statement then reads the department that a parallel grant may have just changed.
        await using var lockUser = new NpgsqlCommand("SELECT 1 FROM users WHERE id=@user FOR NO KEY UPDATE", connection, transaction);
        lockUser.Parameters.AddWithValue("user", userId);
        await lockUser.ExecuteNonQueryAsync(ct);

        await using var find = new NpgsqlCommand("""
            SELECT u.department_id,
                @department IS NULL OR EXISTS (SELECT 1 FROM departments WHERE id=@department AND faculty_id=@faculty)
            FROM users u WHERE u.id=@user AND (@faculty IS NULL OR EXISTS (SELECT 1 FROM faculties WHERE id=@faculty))
            """, connection, transaction);
        find.Parameters.AddWithValue("user", userId);
        find.Parameters.AddWithValue("faculty", NpgsqlDbType.Uuid, (object?)grant.FacultyId ?? DBNull.Value);
        find.Parameters.AddWithValue("department", NpgsqlDbType.Uuid, (object?)grant.DepartmentId ?? DBNull.Value);
        await using var reader = await find.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new(ReadNullable<Guid?>(reader, 0), reader.GetBoolean(1))
            : null;
    }

    private async Task<bool> AddAssignmentAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid userId, GrantRequest grant, Actor actor, CancellationToken ct)
    {
        var assignment = grant.Role == "DepartmentHead" ? grant : grant with { DepartmentId = null };
        await using var insert = new NpgsqlCommand("""
            INSERT INTO assignments (user_id, role, faculty_id, department_id, portfolio, granted_by)
            VALUES (@user, @role, @faculty, @department, @portfolio, @granted_by)
            ON CONFLICT ON CONSTRAINT assignments_once DO NOTHING RETURNING id
            """, connection, transaction);
        SetGrantParameters(insert, assignment.Role!, assignment.FacultyId, assignment.DepartmentId, assignment.Portfolio);
        insert.Parameters.AddWithValue("user", userId);
        insert.Parameters.AddWithValue("granted_by", NpgsqlDbType.Uuid, (object?)actor.UserId ?? DBNull.Value);
        if (await insert.ExecuteScalarAsync(ct) is not Guid id) return false;

        await audit.RecordAsync(connection, transaction,
            new(actor, "assignment.granted", "assignments", id, null, DescribeAssignment(userId, assignment)), ct);
        return true;
    }

    /// <summary>Returns false when the person does not exist. Saves nothing when the status is already right.</summary>
    private async Task<bool> ChangeStatusAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid userId, string status, Actor actor, CancellationToken ct)
    {
        await using var find = new NpgsqlCommand("SELECT status FROM users WHERE id=@id FOR NO KEY UPDATE", connection, transaction);
        find.Parameters.AddWithValue("id", userId);
        if (await find.ExecuteScalarAsync(ct) is not string oldStatus) return false;
        if (oldStatus == status) return true;

        await using var update = new NpgsqlCommand(
            "UPDATE users SET status=@status, updated_at = now() WHERE id=@id", connection, transaction);
        update.Parameters.AddWithValue("id", userId);
        update.Parameters.AddWithValue("status", status);
        await update.ExecuteNonQueryAsync(ct);

        var action = status == "BLOCKED" ? "user.blocked" : "user.unblocked";
        await audit.RecordAsync(connection, transaction,
            new(actor, action, "users", userId, new { status = oldStatus }, new { status }), ct);
        return true;
    }

    private async Task ChangeDepartmentAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid userId, Guid? oldDepartmentId, Guid departmentId, Actor actor, CancellationToken ct)
    {
        await using var update = new NpgsqlCommand(
            "UPDATE users SET department_id=@department, updated_at = now() WHERE id=@id", connection, transaction);
        update.Parameters.AddWithValue("id", userId);
        update.Parameters.AddWithValue("department", departmentId);
        await update.ExecuteNonQueryAsync(ct);

        await audit.RecordAsync(connection, transaction, new(actor, "user.department_changed", "users", userId,
            new { departmentId = oldDepartmentId }, new { departmentId }), ct);
    }

    private static object DescribeAssignment(Guid userId, GrantRequest assignment) =>
        new { userId, assignment.Role, assignment.FacultyId, assignment.DepartmentId, assignment.Portfolio };

    /// <summary>Waits for other changes to Admin rights, then checks that the caller did not lose theirs meanwhile.</summary>
    private static async Task<bool> IsStillAdminAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Actor actor, CancellationToken ct)
    {
        await LockAdminChangesAsync(connection, transaction, ct);
        await using var command = new NpgsqlCommand("""
            SELECT EXISTS (SELECT 1 FROM users u JOIN assignments a ON a.user_id=u.id
                WHERE u.id=@id AND u.status='ACTIVE' AND a.role='Admin')
            """, connection, transaction);
        command.Parameters.AddWithValue("id", NpgsqlDbType.Uuid, (object?)actor.UserId ?? DBNull.Value);
        return (bool)(await command.ExecuteScalarAsync(ct))!;
    }

    private static async Task LockAdminChangesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT pg_advisory_xact_lock(@id)", connection, transaction);
        command.Parameters.AddWithValue("id", AdminLockId);
        await command.ExecuteNonQueryAsync(ct);
    }
}
