using Npgsql;

namespace Fms.Faculties.Interfaces;

public interface IFacultyDirectory
{
    Task<Faculty[]> ReadFacultiesAsync(Guid? scope, CancellationToken ct);
    Task<Department[]> ReadDepartmentsAsync(Guid facultyId, string? name, CancellationToken ct);

    // A successful check prevents deletion until the assignment transaction completes.
    Task<bool> LockFacultyForAssignmentAsync(Guid id, NpgsqlTransaction transaction, CancellationToken ct);
}

public sealed record Faculty(Guid Id, string Name);
public sealed record Department(Guid Id, string Name, string? ShortName);
