using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Shared.Infrastructure;

/// <summary>Finds names with one query for each record type. A query returns the record id, its name and the id that opens it.</summary>
public abstract class SqlRecordNames(NpgsqlDataSource database, Dictionary<string, string> queries) : IRecordNames
{
    public IReadOnlyCollection<string> RecordTypes => queries.Keys;

    public async Task<IReadOnlyDictionary<Guid, RecordName>> FindAsync(string recordType, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        await using var command = database.CreateCommand(queries[recordType]);
        command.Parameters.AddWithValue("ids", ids.ToArray());
        var rows = await Sql.ReadAllAsync(command, row =>
            (Id: row.GetGuid(0), Name: new RecordName(row.GetString(1), row.GetGuid(2))), ct);
        return rows.ToDictionary(row => row.Id, row => row.Name);
    }
}
