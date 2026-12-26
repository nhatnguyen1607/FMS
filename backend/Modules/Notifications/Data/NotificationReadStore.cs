using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Notifications.Data;

internal sealed class NotificationReadStore(NpgsqlDataSource source)
{
    internal async Task<bool> ReadAsync(Guid user, Guid id, CancellationToken ct)
    {
        await using var command = source.CreateCommand("""
            UPDATE notifications SET read_at=COALESCE(read_at, now()) WHERE user_id=@user AND id=@id
            """);
        command.Parameters.AddWithValue("user", user);
        Sql.AddId(command, "id", id);
        return await command.ExecuteNonQueryAsync(ct) > 0;
    }

    internal async Task ReadAllAsync(Guid user, CancellationToken ct)
    {
        await using var command = source.CreateCommand("""
            UPDATE notifications SET read_at=now() WHERE user_id=@user AND read_at IS NULL
            """);
        command.Parameters.AddWithValue("user", user);
        await command.ExecuteNonQueryAsync(ct);
    }
}
