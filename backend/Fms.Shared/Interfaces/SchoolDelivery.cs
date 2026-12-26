using Npgsql;

namespace Fms.Shared.Interfaces;

/// <summary>Data of the school offices on its way into FMS. Every module saves its own part in the same transaction.</summary>
public sealed record SchoolDelivery(SchoolData Data, NpgsqlConnection Connection, NpgsqlTransaction Transaction)
{
    public async Task<Guid?> FindIdAsync(string table, string code, CancellationToken ct, string column = "code")
    {
        await using var command = CreateCommand($"SELECT id FROM {table} WHERE {column}=@code");
        command.Parameters.AddWithValue("code", code);
        return await command.ExecuteScalarAsync(ct) as Guid?;
    }

    public NpgsqlCommand CreateCommand(string sql) => new(sql, Connection, Transaction);
}
