using Fms.Catalog.Interfaces;
using Fms.Catalog.Models;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Catalog.Data;

internal sealed class SemesterStore(NpgsqlDataSource database, ISemesterSource source, IAuditLog audit)
{
    private const string Columns = "id,code,academic_year,starts_on,ends_on";
    private static readonly Actor System = new(null, null);

    internal async Task<List<Semester>> ListAsync(CancellationToken ct)
    {
        await using var command = database.CreateCommand($"SELECT {Columns} FROM semesters ORDER BY code DESC");
        await using var reader = await command.ExecuteReaderAsync(ct);
        var semesters = new List<Semester>();
        while (await reader.ReadAsync(ct)) semesters.Add(ReadSemester(reader));
        return semesters;
    }

    /// <summary>Adds new semesters and corrects changed dates. A semester that the source no longer lists stays.</summary>
    internal async Task ReceiveAsync(CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        foreach (var semester in await source.ReadAsync(ct))
            await SaveAsync(connection, transaction, semester, ct);
        await transaction.CommitAsync(ct);
    }

    private async Task SaveAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, SchoolSemester semester, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO semesters (code, academic_year, starts_on, ends_on)
            VALUES (@code, left(@code, 4)::smallint, @starts, @ends)
            ON CONFLICT (code) DO UPDATE SET starts_on=EXCLUDED.starts_on, ends_on=EXCLUDED.ends_on, updated_at = now()
            WHERE (semesters.starts_on,semesters.ends_on) IS DISTINCT FROM (EXCLUDED.starts_on,EXCLUDED.ends_on)
            RETURNING id
            """, connection, transaction);
        command.Parameters.AddWithValue("code", semester.Code);
        command.Parameters.AddWithValue("starts", semester.StartsOn);
        command.Parameters.AddWithValue("ends", semester.EndsOn);
        if (await command.ExecuteScalarAsync(ct) is Guid id)
            await audit.RecordAsync(connection, transaction, new(System, "semester.received", "semesters", id, null, semester), ct);
    }

    private static Semester ReadSemester(NpgsqlDataReader reader) =>
        new(reader.GetGuid(0), reader.GetString(1), reader.GetInt16(2), reader.GetFieldValue<DateOnly>(3), reader.GetFieldValue<DateOnly>(4));
}
