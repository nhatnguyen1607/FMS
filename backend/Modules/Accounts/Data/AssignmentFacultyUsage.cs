using Fms.Faculties.Interfaces;
using Npgsql;

namespace Fms.Accounts.Data;

internal sealed class AssignmentFacultyUsage : IFacultyUsage
{
    public async Task<bool> UsesFacultyAsync(Guid id, NpgsqlTransaction transaction, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM fms_access.assignments WHERE faculty_id=@id)", transaction.Connection, transaction);
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteScalarAsync(ct) is true;
    }
}
