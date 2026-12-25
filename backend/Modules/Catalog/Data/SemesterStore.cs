using Fms.Catalog.Models;
using Npgsql;

namespace Fms.Catalog.Data;

internal sealed class SemesterStore(NpgsqlDataSource database)
{
    private const string Columns = "id,code,academic_year,starts_on,ends_on";

    internal async Task<List<Semester>> ListAsync(CancellationToken ct)
    {
        await using var command = database.CreateCommand($"SELECT {Columns} FROM semesters ORDER BY code DESC");
        await using var reader = await command.ExecuteReaderAsync(ct);
        var semesters = new List<Semester>();
        while (await reader.ReadAsync(ct)) semesters.Add(ReadSemester(reader));
        return semesters;
    }

    private static Semester ReadSemester(NpgsqlDataReader reader) =>
        new(reader.GetGuid(0), reader.GetString(1), reader.GetInt16(2), reader.GetFieldValue<DateOnly>(3), reader.GetFieldValue<DateOnly>(4));
}
