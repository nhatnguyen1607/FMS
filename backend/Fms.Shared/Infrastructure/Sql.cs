using Npgsql;
using NpgsqlTypes;

namespace Fms.Shared.Infrastructure;

/// <summary>Short forms for parameters and columns that may be empty.</summary>
public static class Sql
{
    public static void AddId(NpgsqlCommand command, string name, Guid? id) =>
        command.Parameters.AddWithValue(name, NpgsqlDbType.Uuid, (object?)id ?? DBNull.Value);

    public static void AddText(NpgsqlCommand command, string name, string? text) =>
        command.Parameters.AddWithValue(name, NpgsqlDbType.Text, (object?)text ?? DBNull.Value);

    /// <summary>Finds the text as it was typed, so % and _ have no special meaning.</summary>
    public static void AddSearch(NpgsqlCommand command, string? search) => AddText(command, "search",
        search is null ? null : $"%{search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%");

    public static T? ReadValue<T>(NpgsqlDataReader reader, int index) where T : struct =>
        reader.IsDBNull(index) ? null : reader.GetFieldValue<T>(index);

    public static string? ReadText(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);

    public static async Task<List<T>> ReadAllAsync<T>(NpgsqlCommand command, Func<NpgsqlDataReader, T> read, CancellationToken ct)
    {
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<T>();
        while (await reader.ReadAsync(ct)) rows.Add(read(reader));
        return rows;
    }
}
