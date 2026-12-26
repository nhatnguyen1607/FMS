using System.Data;
using Fms.Labs.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Labs.Data;

internal sealed class LabPage(NpgsqlDataSource database)
{
    internal async Task<object> ReadAsync<T>(LabFilter filter, LabScope scope, string totals, string page,
        Func<NpgsqlDataReader, object> readCounts, Func<NpgsqlDataReader, T> readItem, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var (total, counts, items) = await Sql.ReadPageAsync(connection, transaction, totals, page,
            command => filter.Add(command, scope), readCounts, readItem, ct);
        return new { items, total, filter.Page, filter.PageSize, counts };
    }
}
