using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Notifications.Data;

internal sealed class NotificationSender : INotificationSender
{
    public async Task SendAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Notification notification,
        CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO notifications (user_id, kind, record_type, record_id)
            SELECT DISTINCT recipient, @kind, @type, @record FROM unnest(@recipients) recipient
            """, connection, transaction);
        command.Parameters.AddWithValue("recipients", notification.Recipients.ToArray());
        command.Parameters.AddWithValue("kind", notification.Kind);
        command.Parameters.AddWithValue("type", notification.RecordType);
        command.Parameters.AddWithValue("record", notification.RecordId);
        await command.ExecuteNonQueryAsync(ct);
    }
}
