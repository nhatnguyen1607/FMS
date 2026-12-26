using Npgsql;

namespace Fms.Shared.Infrastructure;

/// <summary>A department to filter a list by.</summary>
public sealed record DepartmentOption(Guid Id, string Name, Guid FacultyId)
{
    /// <summary>The departments of a faculty, or only the given one. Without either it returns those of the whole school.</summary>
    public static async Task<List<DepartmentOption>> ReadAllAsync(NpgsqlConnection connection, Guid? facultyId, Guid? departmentId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT id,name,faculty_id FROM departments
            WHERE (@faculty IS NULL OR faculty_id=@faculty) AND (@department IS NULL OR id=@department) ORDER BY name
            """, connection);
        Sql.AddId(command, "faculty", facultyId);
        Sql.AddId(command, "department", departmentId);
        return await Sql.ReadAllAsync(command, row => new DepartmentOption(row.GetGuid(0), row.GetString(1), row.GetGuid(2)), ct);
    }
}
