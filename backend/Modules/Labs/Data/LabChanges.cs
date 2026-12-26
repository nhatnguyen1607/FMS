using Fms.Labs.Models;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Labs.Data;

internal sealed class LabChanges(NpgsqlDataSource database, IAuditLog audit, INotificationSender messages)
{
    internal Task<Change> StartAsync(Actor actor, CancellationToken ct) => Change.StartAsync(database, actor, audit, messages, ct);

    internal static async Task<T?> FindAsync<T>(Change change, LabScope scope, Guid id, string sql, Func<NpgsqlDataReader, T> read)
        where T : class
    {
        await using var command = change.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        scope.Add(command);
        return (await Sql.ReadAllAsync(command, read, change.Ct)).SingleOrDefault();
    }

    internal static async Task ExecuteAsync(Change change, string sql, Guid id, params (string Name, object Value)[] parameters)
    {
        await using var command = change.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync(change.Ct);
    }
}
