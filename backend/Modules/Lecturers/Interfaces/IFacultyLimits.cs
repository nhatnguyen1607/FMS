using Npgsql;

namespace Fms.Lecturers.Interfaces;

/// <summary>The limits that the school approved for a faculty.</summary>
public interface IFacultyLimits
{
    /// <summary>Returns null when the limit is missing or not approved.</summary>
    Task<decimal?> FindAsync(NpgsqlConnection connection, Guid facultyId, short academicYear, string code, CancellationToken ct);
}
