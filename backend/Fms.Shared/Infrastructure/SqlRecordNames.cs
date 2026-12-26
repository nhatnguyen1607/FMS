using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Shared.Infrastructure;

/// <summary>
/// Finds names with one query for each record type. A query lists every record with its id, its name and the id that opens it.
/// People read these names, so they hold the business code at most, never an id.
/// </summary>
public abstract class SqlRecordNames(NpgsqlDataSource database, Dictionary<string, string> queries) : IRecordNames
{
    public IReadOnlyCollection<string> RecordTypes => queries.Keys;

    public async Task<IReadOnlyDictionary<Guid, RecordName>> FindAsync(string recordType, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"SELECT id,name,open_id FROM ({queries[recordType]}) n(id,name,open_id) WHERE id=ANY(@ids)");
        command.Parameters.AddWithValue("ids", ids.ToArray());
        var rows = await Sql.ReadAllAsync(command, row =>
            (Id: row.GetGuid(0), Name: new RecordName(row.GetString(1), row.GetGuid(2))), ct);
        return rows.ToDictionary(row => row.Id, row => row.Name);
    }

    public async Task<IReadOnlyCollection<Guid>> SearchAsync(string recordType, string text, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"SELECT id FROM ({queries[recordType]}) n(id,name,open_id) WHERE name ILIKE @search");
        Sql.AddSearch(command, text);
        return await Sql.ReadAllAsync(command, row => row.GetGuid(0), ct);
    }
}
