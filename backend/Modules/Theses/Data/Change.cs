using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Theses.Data;

/// <summary>One change that is saved together with its history and messages, or not at all.</summary>
internal sealed class Change(NpgsqlConnection connection, NpgsqlTransaction transaction, Actor actor, IAuditLog audit,
    INotificationSender notifications, CancellationToken ct) : IAsyncDisposable
{
    internal const string DeansOfFaculty = "role='Dean' AND faculty_id=@place";
    internal const string SecretariesOfFaculty = "role='Secretary' AND faculty_id=@place";
    internal const string HeadsOfDepartment = "role='DepartmentHead' AND department_id=@place";

    internal NpgsqlConnection Connection => connection;
    internal NpgsqlTransaction Transaction => transaction;
    internal Actor Actor => actor;
    internal Guid ActorId => actor.UserId!.Value;
    internal CancellationToken Ct => ct;

    internal static async Task<Change> StartAsync(NpgsqlDataSource database, Actor actor, IAuditLog audit,
        INotificationSender notifications, CancellationToken ct)
    {
        var connection = await database.OpenConnectionAsync(ct);
        return new(connection, await connection.BeginTransactionAsync(ct), actor, audit, notifications, ct);
    }

    internal NpgsqlCommand CreateCommand(string sql) => new(sql, connection, transaction);

    internal Task RecordAsync(string action, string table, Guid id, object? old, object? next) =>
        audit.RecordAsync(connection, transaction, new(actor, action, table, id, old, next), ct);

    /// <summary>The person who makes the change gets no message about it.</summary>
    internal Task NotifyAsync(string kind, string table, Guid id, IEnumerable<Guid> people) =>
        notifications.SendAsync(connection, transaction, new([.. people.Where(person => person != actor.UserId).Distinct()], kind, table, id), ct);

    internal async Task<List<Guid>> FindPeopleAsync(string condition, Guid placeId)
    {
        await using var command = CreateCommand($"SELECT DISTINCT user_id FROM assignments WHERE {condition}");
        command.Parameters.AddWithValue("place", placeId);
        return await ThesesSql.ReadAllAsync(command, reader => reader.GetGuid(0), ct);
    }

    /// <summary>Every other change that names the same text waits until this one ends.</summary>
    internal async Task LockTextAsync(string text)
    {
        await using var command = CreateCommand("SELECT pg_advisory_xact_lock(hashtextextended(@text, 0))");
        command.Parameters.AddWithValue("text", text);
        await command.ExecuteNonQueryAsync(ct);
    }

    internal Task CommitAsync() => transaction.CommitAsync(ct);

    public async ValueTask DisposeAsync()
    {
        await transaction.DisposeAsync();
        await connection.DisposeAsync();
    }
}
