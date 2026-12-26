using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.EOffice.Data;

/// <summary>A Vice Dean whose delegation covers everything can work as the Dean until its last day.</summary>
internal sealed class ActingDeans(NpgsqlDataSource database) : IDelegatedRoles
{
    public async Task<IReadOnlyList<Assignment>> FindAsync(Guid userId, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            SELECT d.delegation_id,d.for_faculty,f.name,d.ends_on FROM acting_deans d JOIN faculties f ON f.id=d.for_faculty
            WHERE d.person_id=@person ORDER BY f.name
            """);
        command.Parameters.AddWithValue("person", userId);
        return await Sql.ReadAllAsync(command, row => new Assignment(row.GetGuid(0), "Dean", row.GetGuid(1), row.GetString(2),
            null, null, null, row.GetFieldValue<DateOnly>(3)), ct);
    }
}
