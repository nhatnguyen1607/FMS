using System.Text.Json;
using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Accounts.Data;

internal sealed class AuditLog : IAuditLog
{
    public async Task RecordAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, AuditEntry entry, CancellationToken ct)
    {
        // The time of the row and not of the transaction, so that two entries of one change stay in order.
        await using var command = new NpgsqlCommand("""
            INSERT INTO audit_logs (user_id, action, record_type, record_id, old_value, new_value, ip_address, created_at)
            VALUES (@user, @action, @type, @record, @old, @new, @ip, clock_timestamp())
            """, connection, transaction);
        command.Parameters.AddWithValue("user", NpgsqlDbType.Uuid, (object?)entry.Actor.UserId ?? DBNull.Value);
        command.Parameters.AddWithValue("action", entry.Action);
        command.Parameters.AddWithValue("type", entry.RecordType);
        command.Parameters.AddWithValue("record", entry.RecordId);
        command.Parameters.AddWithValue("old", NpgsqlDbType.Jsonb, ToJson(entry.OldValue));
        command.Parameters.AddWithValue("new", NpgsqlDbType.Jsonb, ToJson(entry.NewValue));
        command.Parameters.AddWithValue("ip", NpgsqlDbType.Inet, (object?)entry.Actor.IpAddress ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static object ToJson(object? value) =>
        value is null ? DBNull.Value : JsonSerializer.Serialize(value, JsonSerializerOptions.Web);
}
