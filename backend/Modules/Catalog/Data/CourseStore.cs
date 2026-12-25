using Fms.Catalog.Models;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Catalog.Data;

/// <summary>Every method only reads courses inside the scope of the caller.</summary>
internal sealed class CourseStore(NpgsqlDataSource database)
{
    private const string InScope = """
        (@scope_faculty IS NULL OR d.faculty_id=@scope_faculty) AND (@scope_department IS NULL OR d.id=@scope_department)
        """;

    private const string MatchingCourses = $"""
        FROM courses c JOIN departments d ON d.id=c.department_id JOIN faculties f ON f.id=d.faculty_id
        LEFT JOIN majors m ON m.id=c.major_id
        WHERE {InScope}
        AND (@search IS NULL OR strpos(lower(c.code),lower(@search))>0 OR strpos(lower(c.name),lower(@search))>0)
        AND (@faculty IS NULL OR f.id=@faculty) AND (@department IS NULL OR d.id=@department)
        """;

    internal async Task<CoursePage> FindAsync(CourseFilter filter, CourseScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT count(*)::int {MatchingCourses};
            SELECT c.id,c.code,c.name,c.credits,d.id,d.name,f.id,f.name,m.id,m.name {MatchingCourses}
            ORDER BY c.code LIMIT @size OFFSET @skip
            """);
        AddScope(command, scope);
        command.Parameters.AddWithValue("search", NpgsqlDbType.Text, (object?)filter.Search ?? DBNull.Value);
        AddId(command, "faculty", filter.FacultyId);
        AddId(command, "department", filter.DepartmentId);
        command.Parameters.AddWithValue("size", filter.PageSize);
        command.Parameters.AddWithValue("skip", (filter.Page - 1L) * filter.PageSize);

        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        var page = new CoursePage([], reader.GetInt32(0), filter.Page, filter.PageSize);
        await reader.NextResultAsync(ct);
        while (await reader.ReadAsync(ct))
            page.Items.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetInt16(3), reader.GetGuid(4),
                reader.GetString(5), reader.GetGuid(6), reader.GetString(7), ReadId(reader, 8),
                reader.IsDBNull(9) ? null : reader.GetString(9)));
        return page;
    }

    internal async Task<CourseOptions> ListOptionsAsync(CourseScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand(
            $"SELECT d.id,d.name,d.faculty_id FROM departments d WHERE {InScope} ORDER BY d.name");
        AddScope(command, scope);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var departments = new List<PlaceOption>();
        while (await reader.ReadAsync(ct)) departments.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetGuid(2)));
        return new(departments);
    }

    private static void AddScope(NpgsqlCommand command, CourseScope scope)
    {
        AddId(command, "scope_faculty", scope.FacultyId);
        AddId(command, "scope_department", scope.DepartmentId);
    }

    private static void AddId(NpgsqlCommand command, string name, Guid? id) =>
        command.Parameters.AddWithValue(name, NpgsqlDbType.Uuid, (object?)id ?? DBNull.Value);

    private static Guid? ReadId(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetGuid(index);
}
