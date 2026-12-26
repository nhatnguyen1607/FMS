using System.Text.Json;
using Fms.Accounts.Models;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Accounts.Data;

/// <summary>What came of every load of the data of the offices. It is kept in the action history.</summary>
internal sealed class DeliveryLog(NpgsqlDataSource database, IAuditLog audit)
{
    /// <summary>A file with a wrong column has the same mistake on every line. The first ones are enough to correct it.</summary>
    internal const int MostProblems = 100;
    private const int Shown = 10;

    internal async Task RecordAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Actor actor, SchoolDataOutcome outcome,
        CancellationToken ct)
    {
        var id = Guid.NewGuid();
        if (outcome.Received is { } received)
            await audit.RecordAsync(connection, transaction, new(actor, "school_data.received", "school_data", id, null, new { received }), ct);
        else
            await audit.RecordAsync(connection, transaction, new(actor, "school_data.refused", "school_data", id, null,
                new { problemCount = outcome.Problems.Count, problems = outcome.Problems.Take(MostProblems) }), ct);
    }

    internal async Task<DeliveryPage> ReadAsync(CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            SELECT l.id,l.created_at,u.full_name,l.new_value FROM audit_logs l LEFT JOIN users u ON u.id=l.user_id
            WHERE l.record_type='school_data' ORDER BY l.created_at DESC,l.id DESC LIMIT @shown
            """);
        command.Parameters.AddWithValue("shown", Shown);
        var items = await Sql.ReadAllAsync(command, row =>
        {
            var saved = JsonSerializer.Deserialize<SavedOutcome>(row.GetString(3), JsonSerializerOptions.Web)!;
            return new Delivery(row.GetGuid(0), row.GetDateTime(1), Sql.ReadText(row, 2), saved.Received, saved.Problems ?? [], saved.ProblemCount);
        }, ct);
        return new(items, await CountAsync(AccountSql.NoLongerReceived, ct), await CountAsync(AccountSql.WaitsForLecturerRole, ct));
    }

    private async Task<int> CountAsync(string condition, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"SELECT count(*)::int FROM users u WHERE {condition}");
        return (int)(await command.ExecuteScalarAsync(ct))!;
    }

    private sealed record SavedOutcome(Dictionary<string, int>? Received, List<string>? Problems, int ProblemCount);
}
