using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Notifications.Data;

internal sealed record NotificationRow(Guid Id, string Kind, string RecordType, Guid RecordId, DateTime CreatedAt, DateTime? ReadAt);
internal sealed record NotificationItem(Guid Id, string Kind, string RecordType, Guid RecordId, string? RecordName,
    Guid OpenId, DateTime CreatedAt, DateTime? ReadAt);
internal sealed record NotificationPage(List<NotificationItem> Items, long Total, int Page, int PageSize, long Unread);

internal sealed class NotificationReader(NpgsqlDataSource source, RecordNameLookup names)
{
    internal async Task<NotificationPage> FindAsync(Guid user, bool unreadOnly, int page, int pageSize, CancellationToken ct)
    {
        await using var command = source.CreateCommand("""
            SELECT count(*), count(*) FILTER (WHERE read_at IS NULL) FROM notifications WHERE user_id=@user;
            SELECT id, kind, record_type, record_id, created_at, read_at
            FROM notifications
            WHERE user_id=@user AND (NOT @unread OR read_at IS NULL)
            ORDER BY created_at DESC, id DESC LIMIT @size OFFSET @offset
            """);
        command.Parameters.AddWithValue("user", user);
        command.Parameters.AddWithValue("unread", unreadOnly);
        command.Parameters.AddWithValue("size", pageSize);
        command.Parameters.AddWithValue("offset", ((long)page - 1) * pageSize);

        long total;
        long unread;
        var rows = new List<NotificationRow>();
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            await reader.ReadAsync(ct);
            total = reader.GetInt64(0);
            unread = reader.GetInt64(1);
            await reader.NextResultAsync(ct);
            while (await reader.ReadAsync(ct))
                rows.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetGuid(3),
                    reader.GetDateTime(4), Sql.ReadValue<DateTime>(reader, 5)));
        }

        var found = await names.FindAsync(rows.Select(row => (row.RecordType, row.RecordId)), ct);
        var items = rows.ConvertAll(row =>
        {
            var name = found.GetValueOrDefault((row.RecordType, row.RecordId));
            return new NotificationItem(row.Id, row.Kind, row.RecordType, row.RecordId, name?.Name,
                name?.OpenId ?? row.RecordId, row.CreatedAt, row.ReadAt);
        });
        return new(items, unreadOnly ? unread : total, page, pageSize, unread);
    }

    internal async Task<long> CountUnreadAsync(Guid user, CancellationToken ct)
    {
        await using var command = source.CreateCommand("SELECT count(*) FROM notifications WHERE user_id=@user AND read_at IS NULL");
        command.Parameters.AddWithValue("user", user);
        return (long)(await command.ExecuteScalarAsync(ct))!;
    }
}
