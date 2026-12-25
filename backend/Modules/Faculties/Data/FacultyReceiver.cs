using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Faculties.Data;

/// <summary>
/// Saves the faculties and departments that the school sent. Codes identify them; a row without a code is found by its name
/// once and then keeps the code. Rows that are no longer sent stay, because people and plans point at them.
/// </summary>
internal sealed class FacultyReceiver(IAuditLog audit)
{
    internal async Task ReceiveAsync(SchoolDelivery delivery, CancellationToken ct)
    {
        foreach (var faculty in delivery.Data.Faculties)
            await SaveAsync(faculty.Origin, () => SaveFacultyAsync(delivery, faculty, ct));
        var problems = new List<string>();
        foreach (var department in delivery.Data.Departments)
            await SaveAsync(department.Origin, () => SaveDepartmentAsync(delivery, department, problems, ct));
        SchoolDataException.ThrowIfAny(problems);
    }

    private static async Task SaveAsync(string origin, Func<Task> save)
    {
        try
        {
            await save();
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new SchoolDataException([$"{origin}: tên này đang thuộc một mã khác."]);
        }
    }

    private async Task SaveFacultyAsync(SchoolDelivery delivery, SchoolFaculty faculty, CancellationToken ct)
    {
        await using var find = delivery.CreateCommand("""
            SELECT id,code,name FROM faculties WHERE code=@code OR (code IS NULL AND lower(name)=lower(@name))
            ORDER BY code NULLS LAST LIMIT 1
            """);
        find.Parameters.AddWithValue("code", faculty.Code);
        find.Parameters.AddWithValue("name", faculty.Name);
        var old = await ReadPlaceAsync(find, ct);
        var sent = new Place(faculty.Code, faculty.Name);
        if (old?.Place == sent) return;

        await using var save = delivery.CreateCommand(old is null
            ? "INSERT INTO faculties (code, name) VALUES (@code, @name) RETURNING id"
            : "UPDATE faculties SET code=@code, name=@name, updated_at = now() WHERE id=@id RETURNING id");
        await SavePlaceAsync(delivery, save, "faculty.received", "faculties", old, sent, ct);
    }

    private async Task SaveDepartmentAsync(SchoolDelivery delivery, SchoolDepartment department, List<string> problems, CancellationToken ct)
    {
        await using var findFaculty = delivery.CreateCommand("SELECT id FROM faculties WHERE code=@code");
        findFaculty.Parameters.AddWithValue("code", department.FacultyCode);
        if (await findFaculty.ExecuteScalarAsync(ct) is not Guid facultyId)
        {
            problems.Add($"{department.Origin}: không có Khoa mang mã {department.FacultyCode}.");
            return;
        }

        await using var find = delivery.CreateCommand("""
            SELECT id,code,name,faculty_id FROM departments
            WHERE code=@code OR (code IS NULL AND faculty_id=@faculty AND lower(name)=lower(@name))
            ORDER BY code NULLS LAST LIMIT 1
            """);
        find.Parameters.AddWithValue("code", department.Code);
        find.Parameters.AddWithValue("name", department.Name);
        find.Parameters.AddWithValue("faculty", facultyId);
        var old = await ReadPlaceAsync(find, ct);
        if (old is { FacultyId: { } current } && current != facultyId)
        {
            problems.Add($"{department.Origin}: Bộ môn {department.Code} đang thuộc Khoa khác. FMS không tự chuyển Bộ môn sang Khoa mới.");
            return;
        }
        var sent = new Place(department.Code, department.Name);
        if (old?.Place == sent) return;

        await using var save = delivery.CreateCommand(old is null
            ? "INSERT INTO departments (faculty_id, code, name) VALUES (@faculty, @code, @name) RETURNING id"
            : "UPDATE departments SET code=@code, name=@name, updated_at = now() WHERE id=@id RETURNING id");
        if (old is null) save.Parameters.AddWithValue("faculty", facultyId);
        await SavePlaceAsync(delivery, save, "department.received", "departments", old, sent, ct);
    }

    private async Task SavePlaceAsync(SchoolDelivery delivery, NpgsqlCommand save, string action, string table, SavedPlace? old,
        Place sent, CancellationToken ct)
    {
        if (old is not null) save.Parameters.AddWithValue("id", old.Id);
        save.Parameters.AddWithValue("code", sent.Code!);
        save.Parameters.AddWithValue("name", sent.Name);
        var id = (Guid)(await save.ExecuteScalarAsync(ct))!;
        await audit.RecordAsync(delivery.Connection, delivery.Transaction, new(Actor.System, action, table, id, old?.Place, sent), ct);
    }

    private sealed record Place(string? Code, string Name);

    private sealed record SavedPlace(Guid Id, Place Place, Guid? FacultyId);

    private static async Task<SavedPlace?> ReadPlaceAsync(NpgsqlCommand find, CancellationToken ct)
    {
        await using var reader = await find.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new(reader.GetGuid(0), new(reader.IsDBNull(1) ? null : reader.GetString(1), reader.GetString(2)),
                reader.FieldCount > 3 ? reader.GetGuid(3) : null)
            : null;
    }
}
