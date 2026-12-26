using Fms.EOffice.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.EOffice.Data;

internal static class DelegationSql
{
    internal const string Eligible = """
        EXISTS (SELECT 1 FROM assignments a JOIN users u ON u.id=a.user_id
            WHERE a.user_id=d.vice_dean_id AND a.faculty_id=d.faculty_id AND a.role='ViceDean' AND u.status='ACTIVE')
        """;
    internal const string Open = $"(d.ended_at IS NULL AND d.ends_on >= {VietnamDate.Today})";
    internal const string Valid = $"({Open} AND d.starts_on <= {VietnamDate.Today} AND {Eligible})";

    internal static Task<DelegationDates?> FindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        RequestScope scope, CancellationToken ct) => FindAsync(connection, transaction, scope, "", ct);

    /// <summary>The delegation cannot be ended before the change that relies on it is saved.</summary>
    internal static Task<DelegationDates?> HoldAsync(Change change, RequestScope scope) =>
        FindAsync(change.Connection, change.Transaction, scope, "FOR SHARE OF d", change.Ct);

    private static async Task<DelegationDates?> FindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        RequestScope scope, string rowLock, CancellationToken ct)
    {
        if (scope.Role != "ViceDean") return null;
        await using var command = new NpgsqlCommand($"""
            SELECT starts_on,ends_on FROM delegations d WHERE d.faculty_id=@faculty AND d.vice_dean_id=@person AND {Valid} {rowLock}
            """, connection, transaction);
        scope.Add(command);
        return (await Sql.ReadAllAsync(command, row => new DelegationDates(row.GetFieldValue<DateOnly>(0), row.GetFieldValue<DateOnly>(1)), ct))
            .SingleOrDefault();
    }
}
