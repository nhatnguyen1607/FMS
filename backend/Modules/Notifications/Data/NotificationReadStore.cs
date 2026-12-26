using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Notifications.Data;

internal sealed class NotificationReadStore(NpgsqlDataSource source, NotificationAccess access)
{
    internal async Task<bool> ReadAsync(ICurrentUser user, Guid id, CancellationToken ct)
    {
        await using var command = source.CreateCommand($"""
            UPDATE notifications SET read_at=COALESCE(read_at, now()) WHERE {NotificationAccess.Readable} AND id=@id
            """);
        await access.AddAsync(command, user, ct);
        Sql.AddId(command, "id", id);
        return await command.ExecuteNonQueryAsync(ct) > 0;
    }

    internal async Task ReadAllAsync(ICurrentUser user, CancellationToken ct)
    {
        await using var command = source.CreateCommand($"""
            UPDATE notifications SET read_at=now() WHERE {NotificationAccess.Readable} AND read_at IS NULL
            """);
        await access.AddAsync(command, user, ct);
        await command.ExecuteNonQueryAsync(ct);
    }
}
