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
        await using var count = new NpgsqlCommand(totals, connection, transaction);
        filter.Add(count, scope);
        var (total, counts) = (await Sql.ReadAllAsync(count, row => (row.GetInt64(0), readCounts(row)), ct)).Single();
        await using var command = new NpgsqlCommand(page, connection, transaction);
        filter.Add(command, scope);
        var items = await Sql.ReadAllAsync(command, readItem, ct);
        return new { items, total, filter.Page, filter.PageSize, counts };
    }
}
