using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Npgsql;

namespace Fms.Api.Infrastructure;

internal static class DatabaseMigrator
{
    private const string ResourcePrefix = "Fms.Migrations/";
    private const long LockId = 48011959;

    internal sealed record Migration(string Version, string Name, string Sql, string Checksum);

    internal static Task ApplyAsync(NpgsqlDataSource database) =>
        ApplyAsync(database, LoadMigrations(ReadEmbeddedScripts()));

    internal static async Task ApplyAsync(NpgsqlDataSource database, IReadOnlyList<Migration> migrations)
    {
        await using var connection = await database.OpenConnectionAsync();
        await using var acquire = new NpgsqlCommand("SELECT pg_advisory_lock(@id)", connection) { CommandTimeout = 0 };
        acquire.Parameters.AddWithValue("id", LockId);
        await acquire.ExecuteNonQueryAsync();
        try
        {
            var applied = await ReadHistoryAsync(connection);
            var byVersion = migrations.ToDictionary(migration => migration.Version, StringComparer.Ordinal);
            foreach (var (version, checksum) in applied)
            {
                if (!byVersion.TryGetValue(version, out var migration))
                    throw new InvalidOperationException($"Unknown applied migration version {version}.");
                if (migration.Checksum != checksum)
                    throw new InvalidOperationException($"Checksum mismatch for applied migration '{migration.Name}'.");
            }

            foreach (var migration in migrations)
            {
                if (!applied.ContainsKey(migration.Version))
                    await ApplyMigrationAsync(connection, migration);
            }
        }
        finally
        {
            if (connection.State == ConnectionState.Open)
            {
                await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(@id)", connection);
                release.Parameters.AddWithValue("id", LockId);
                await release.ExecuteNonQueryAsync();
            }
        }
    }

    internal static Migration[] LoadMigrations(IEnumerable<(string Name, string Sql)> scripts)
    {
        var migrations = new SortedDictionary<string, Migration>(StringComparer.Ordinal);
        foreach (var (name, sql) in scripts)
        {
            var match = Regex.Match(name, @"\A([0-9]{12})_[^/\\\r\n]+\.sql\z");
            var version = match.Groups[1].Value;
            if (!match.Success || !DateTime.TryParseExact(version, "yyyyMMddHHmm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out _))
                throw new InvalidOperationException($"Invalid migration file '{name}'. Expected yyyyMMddHHmm_name.sql.");

            if (migrations.TryGetValue(version, out var previous))
                throw new InvalidOperationException($"Duplicate migration version {version} in '{previous.Name}' and '{name}'.");

            var normalized = sql.Replace("\r\n", "\n").Replace('\r', '\n');
            var checksum = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
            migrations.Add(version, new(version, name, sql, checksum));
        }
        return [.. migrations.Values];
    }

    private static IEnumerable<(string Name, string Sql)> ReadEmbeddedScripts()
    {
        var assembly = typeof(DatabaseMigrator).Assembly;
        foreach (var resource in assembly.GetManifestResourceNames())
        {
            if (!resource.StartsWith(ResourcePrefix, StringComparison.Ordinal)) continue;
            var name = resource[(Math.Max(resource.LastIndexOf('/'), resource.LastIndexOf('\\')) + 1)..];
            using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
            yield return (name, reader.ReadToEnd());
        }
    }

    private static async Task<Dictionary<string, string>> ReadHistoryAsync(NpgsqlConnection connection)
    {
        await using var create = new NpgsqlCommand("""
            CREATE SCHEMA IF NOT EXISTS fms_migrations;
            CREATE TABLE IF NOT EXISTS fms_migrations.applied (
                version text PRIMARY KEY,
                name text NOT NULL,
                checksum text NOT NULL,
                applied_at timestamptz NOT NULL DEFAULT now()
            );
            """, connection);
        await create.ExecuteNonQueryAsync();

        var applied = new Dictionary<string, string>(StringComparer.Ordinal);
        await using var select = new NpgsqlCommand("SELECT version, checksum FROM fms_migrations.applied", connection);
        await using var reader = await select.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            applied.Add(reader.GetString(0), reader.GetString(1));
        return applied;
    }

    private static async Task ApplyMigrationAsync(NpgsqlConnection connection, Migration migration)
    {
        try
        {
            await using var transaction = await connection.BeginTransactionAsync();
            await using var script = new NpgsqlCommand(migration.Sql, connection, transaction);
            await script.ExecuteNonQueryAsync();

            await using var insert = new NpgsqlCommand("""
                INSERT INTO fms_migrations.applied(version, name, checksum) VALUES (@version, @name, @checksum)
                """, connection, transaction);
            insert.Parameters.AddWithValue("version", migration.Version);
            insert.Parameters.AddWithValue("name", migration.Name);
            insert.Parameters.AddWithValue("checksum", migration.Checksum);
            await insert.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"Migration '{migration.Name}' failed.", exception);
        }
    }
}
