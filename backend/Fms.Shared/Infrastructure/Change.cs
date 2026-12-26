using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Shared.Infrastructure;

/// <summary>One change that is saved together with its history and messages, or not at all.</summary>
public sealed class Change(NpgsqlConnection connection, NpgsqlTransaction transaction, Actor actor, IAuditLog audit,
    INotificationSender notifications, CancellationToken ct) : IAsyncDisposable
{
    /// <summary>Everybody who decides for the Dean today, also the Vice Dean who acts in that role.</summary>
    public const string DeansOfFaculty = """
        (role='Dean' OR (role='ViceDean' AND EXISTS (
            SELECT 1 FROM acting_deans WHERE person_id=user_id AND for_faculty=faculty_id))) AND faculty_id=@place
        """;
    public const string DeansInPerson = "role='Dean' AND faculty_id=@place";
    public const string SecretariesOfFaculty = "role='Secretary' AND faculty_id=@place";
    public const string HeadsOfDepartment = "role='DepartmentHead' AND department_id=@place";

    public NpgsqlConnection Connection => connection;
    public NpgsqlTransaction Transaction => transaction;
    public Actor Actor => actor;
    public Guid ActorId => actor.UserId!.Value;
    public CancellationToken Ct => ct;

    public static async Task<Change> StartAsync(NpgsqlDataSource database, Actor actor, IAuditLog audit,
        INotificationSender notifications, CancellationToken ct)
    {
        var connection = await database.OpenConnectionAsync(ct);
        return new(connection, await connection.BeginTransactionAsync(ct), actor, audit, notifications, ct);
    }

    public NpgsqlCommand CreateCommand(string sql) => new(sql, connection, transaction);

    public Task RecordAsync(string action, string table, Guid id, object? old, object? next) =>
        audit.RecordAsync(connection, transaction, new(actor, action, table, id, old, next), ct);

    /// <summary>The person who makes the change gets no message about it.</summary>
    public Task NotifyAsync(string kind, string table, Guid id, IEnumerable<Guid> people) =>
        notifications.SendAsync(connection, transaction, new([.. people.Where(person => person != actor.UserId).Distinct()], kind, table, id), ct);

    public async Task<List<Guid>> FindPeopleAsync(string condition, Guid placeId)
    {
        await using var command = CreateCommand($"SELECT DISTINCT user_id FROM assignments WHERE {condition}");
        command.Parameters.AddWithValue("place", placeId);
        return await Sql.ReadAllAsync(command, reader => reader.GetGuid(0), ct);
    }

    /// <summary>Every other change that names the same text waits until this one ends.</summary>
    public async Task LockTextAsync(string text)
    {
        await using var command = CreateCommand("SELECT pg_advisory_xact_lock(hashtextextended(@text, 0))");
        command.Parameters.AddWithValue("text", text);
        await command.ExecuteNonQueryAsync(ct);
    }

    public Task CommitAsync() => transaction.CommitAsync(ct);

    public async ValueTask DisposeAsync()
    {
        await transaction.DisposeAsync();
        await connection.DisposeAsync();
    }
}
