using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.EOffice.Data;

/// <summary>A delegation stops by itself after its last day. The entry tells that day, which can be earlier than the time of the entry.</summary>
internal sealed class DelegationExpiry(NpgsqlDataSource database, IAuditLog audit, INotificationSender messages) : ILateHistory
{
    private const string Action = "delegation.expired";
    private const string Unrecorded = $"""
        SELECT d.id,d.vice_dean_id,d.starts_on,d.ends_on FROM delegations d
        WHERE d.ended_at IS NULL AND d.ends_on < {VietnamDate.Today} AND NOT EXISTS (
            SELECT 1 FROM audit_logs l WHERE l.record_type='delegations' AND l.record_id=d.id AND l.action='{Action}')
        ORDER BY d.ends_on,d.id
        """;

    public async Task RecordAsync(CancellationToken ct)
    {
        await using (var check = database.CreateCommand($"SELECT EXISTS ({Unrecorded})"))
            if (!(bool)(await check.ExecuteScalarAsync(ct))!) return;

        await using var change = await Change.StartAsync(database, Actor.System, audit, messages, ct);
        // Two people can read the history at once. The second one then finds nothing left to write.
        await change.LockTextAsync(Action);
        await using var read = change.CreateCommand(Unrecorded);
        var expired = await Sql.ReadAllAsync(read, row => (Id: row.GetGuid(0), ViceDean: row.GetGuid(1),
            StartsOn: row.GetFieldValue<DateOnly>(2), EndsOn: row.GetFieldValue<DateOnly>(3)), ct);
        foreach (var item in expired)
            await change.RecordAsync(Action, "delegations", item.Id, null,
                new { viceDeanId = item.ViceDean, startsOn = item.StartsOn, endsOn = item.EndsOn });
        await change.CommitAsync();
    }
}
