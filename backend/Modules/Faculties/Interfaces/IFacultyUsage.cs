using Npgsql;

namespace Fms.Faculties.Interfaces;

public interface IFacultyUsage
{
    Task<bool> UsesFacultyAsync(Guid id, NpgsqlTransaction transaction, CancellationToken ct);
}
