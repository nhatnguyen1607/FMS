using Fms.EOffice.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.EOffice.Data;

internal sealed class RequestChanges(NpgsqlDataSource database, IAuditLog audit, INotificationSender messages)
{
    internal const string Table = "requests";

    internal Task<Change> StartAsync(Actor actor, CancellationToken ct) => Change.StartAsync(database, actor, audit, messages, ct);

    internal async Task<Refusal?> RunAsync(Guid id, VersionCheck version, RequestScope scope, Actor actor,
        RequestRule rule, Func<Change, RequestRecord, Task<Refusal?>> write, CancellationToken ct)
    {
        await using var change = await StartAsync(actor, ct);
        var delegation = await DelegationSql.FindAsync(change.Connection, change.Transaction, scope, ct);
        await using (var command = change.CreateCommand($"SELECT r.id FROM requests r WHERE r.id=@id AND ({RequestScope.Visible}) FOR UPDATE"))
        {
            command.Parameters.AddWithValue("id", id);
            scope.Add(command, delegation is not null);
            if (await command.ExecuteScalarAsync(ct) is null) return RequestRules.Missing;
        }

        delegation = await DelegationSql.HoldAsync(change, scope);
        var record = await RequestSql.FindAsync(change.Connection, change.Transaction, id, scope, delegation is not null, ct);
        if (record is null) return RequestRules.Missing;
        if (rule.Permission(record.Facts, scope) is { } denied) return denied;
        if (version.Check(record.Version) is { } stale) return stale;
        if (rule.State(record.Facts, scope) is { } refusal) return refusal;
        if (await write(change, record) is { } failure) return failure;
        await using (var touch = change.CreateCommand("UPDATE requests SET updated_at=clock_timestamp() WHERE id=@id"))
        {
            touch.Parameters.AddWithValue("id", id);
            await touch.ExecuteNonQueryAsync(ct);
        }
        await change.CommitAsync();
        return null;
    }

    internal static async Task SetStatusAsync(Change change, Guid id, string status)
    {
        await using var command = change.CreateCommand("UPDATE requests SET status=@status WHERE id=@id");
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("status", status);
        await command.ExecuteNonQueryAsync(change.Ct);
    }
}
