using Fms.Shared.Interfaces;
using static Fms.Accounts.Data.AccountSql;

namespace Fms.Accounts.Data;

/// <summary>
/// Saves who the lecturers are and where they work. A new person gets no role: only an Admin grants roles. Roles, status and
/// people who are no longer sent stay as they are.
/// </summary>
internal sealed class PeopleReceiver(IAuditLog audit)
{
    private sealed record Person(string? StaffCode, string? Email, string Name, Guid? DepartmentId);

    internal async Task ReceiveAsync(SchoolDelivery delivery, CancellationToken ct)
    {
        var problems = new List<string>();
        foreach (var lecturer in delivery.Data.Lecturers) await SaveAsync(delivery, lecturer, problems, ct);
        SchoolDataException.ThrowIfAny(problems);
        await using var mark = delivery.CreateCommand("UPDATE users SET last_received_at=now() WHERE staff_code=ANY(@codes)");
        mark.Parameters.AddWithValue("codes", delivery.Data.Lecturers.Select(lecturer => lecturer.StaffCode).ToArray());
        await mark.ExecuteNonQueryAsync(ct);
    }

    private async Task SaveAsync(SchoolDelivery delivery, SchoolLecturer lecturer, List<string> problems, CancellationToken ct)
    {
        await using var findDepartment = delivery.CreateCommand("SELECT id FROM departments WHERE code=@code");
        findDepartment.Parameters.AddWithValue("code", lecturer.DepartmentCode);
        if (await findDepartment.ExecuteScalarAsync(ct) is not Guid departmentId)
        {
            problems.Add($"{lecturer.Origin}: không có Bộ môn mang mã {lecturer.DepartmentCode}.");
            return;
        }

        var matches = await FindAsync(delivery, lecturer, ct);
        if (matches.Count > 1 || (matches.Count == 1 && matches[0].Person.StaffCode is { } code && code != lecturer.StaffCode))
        {
            problems.Add($"{lecturer.Origin}: email đang thuộc một người có mã khác trong FMS.");
            return;
        }

        var old = matches.Count == 1 ? matches[0] : default;
        var sent = new Person(lecturer.StaffCode, lecturer.Email, lecturer.Name, departmentId);
        if (old.Person == sent) return;
        await using var save = delivery.CreateCommand(old.Person is null
            ? "INSERT INTO users (staff_code, email, full_name, department_id) VALUES (@code, @email, @name, @department) RETURNING id"
            : """
              UPDATE users SET staff_code=@code, email=@email, full_name=@name, department_id=@department, updated_at = now()
              WHERE id=@id RETURNING id
              """);
        if (old.Person is not null) save.Parameters.AddWithValue("id", old.Id);
        save.Parameters.AddWithValue("code", lecturer.StaffCode);
        save.Parameters.AddWithValue("email", lecturer.Email);
        save.Parameters.AddWithValue("name", lecturer.Name);
        save.Parameters.AddWithValue("department", departmentId);
        var id = (Guid)(await save.ExecuteScalarAsync(ct))!;
        await audit.RecordAsync(delivery.Connection, delivery.Transaction, new(Actor.System, "user.received", "users", id, old.Person, sent), ct);
    }

    private static async Task<List<(Guid Id, Person Person)>> FindAsync(SchoolDelivery delivery, SchoolLecturer lecturer, CancellationToken ct)
    {
        await using var command = delivery.CreateCommand(
            "SELECT id,staff_code,email,full_name,department_id FROM users WHERE staff_code=@code OR email=@email");
        command.Parameters.AddWithValue("code", lecturer.StaffCode);
        command.Parameters.AddWithValue("email", lecturer.Email);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var people = new List<(Guid, Person)>();
        while (await reader.ReadAsync(ct))
            people.Add((reader.GetGuid(0), new(ReadNullable<string>(reader, 1), ReadNullable<string>(reader, 2), reader.GetString(3),
                ReadNullable<Guid?>(reader, 4))));
        return people;
    }
}
