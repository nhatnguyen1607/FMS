using Npgsql;

namespace Fms.Testing;

internal sealed class TemporaryDatabase : IAsyncDisposable
{
    private readonly string server;
    private readonly string name = $"fms_test_{Guid.NewGuid():N}";

    private TemporaryDatabase(string server) => this.server = server;

    internal string ConnectionString => new NpgsqlConnectionStringBuilder(server) { Database = name }.ConnectionString;

    internal static async Task<TemporaryDatabase> CreateAsync(string server)
    {
        var database = new TemporaryDatabase(server);
        await database.RunOnServerAsync($"CREATE DATABASE {database.name}");
        return database;
    }

    public async ValueTask DisposeAsync() => await RunOnServerAsync($"DROP DATABASE {name} WITH (FORCE)");

    private async Task RunOnServerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(server);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
