using Fms.Catalog.Models;
using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Catalog.Data;

/// <summary>Every method only touches courses inside the scope of the caller.</summary>
internal sealed class CourseStore(NpgsqlDataSource database, IAuditLog audit)
{
    internal const string DuplicateCode = "courses_code_key";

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
        await using var command = database.CreateCommand($"""
            SELECT d.id,d.name,d.faculty_id FROM departments d WHERE {InScope} ORDER BY d.name;
            SELECT m.id,m.name,m.faculty_id FROM majors m WHERE (@scope_faculty IS NULL OR m.faculty_id=@scope_faculty) ORDER BY m.name
            """);
        AddScope(command, scope);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var departments = await ReadOptionsAsync(reader, ct);
        await reader.NextResultAsync(ct);
        return new(departments, await ReadOptionsAsync(reader, ct));
    }

    /// <summary>Returns null when the department is outside the scope or the major belongs to another faculty.</summary>
    internal async Task<Guid?> AddAsync(Guid departmentId, CourseContent content, CourseScope scope, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var insert = new NpgsqlCommand($"""
            INSERT INTO courses (department_id, major_id, code, name, credits)
            SELECT d.id,@major,@code,@name,@credits FROM departments d
            WHERE d.id=@id AND {InScope} AND {MajorFits}
            RETURNING id
            """, connection, transaction);
        insert.Parameters.AddWithValue("id", departmentId);
        AddScope(insert, scope);
        AddContent(insert, content);
        if (await insert.ExecuteScalarAsync(ct) is not Guid id) return null;

        await audit.RecordAsync(connection, transaction, new(actor, "course.created", "courses", id, null, new
        {
            departmentId,
            content.Code,
            content.Name,
            content.Credits,
            content.MajorId,
        }), ct);
        await transaction.CommitAsync(ct);
        return id;
    }

    /// <summary>Returns false when there is no such course in the scope or the major belongs to another faculty.</summary>
    internal async Task<bool> ChangeAsync(Guid id, CourseContent content, CourseScope scope, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (await LockAsync(connection, transaction, id, scope, ct) is not { } old) return false;
        if (old == content) return true;

        await using var update = new NpgsqlCommand($"""
            UPDATE courses c SET code=@code, name=@name, credits=@credits, major_id=@major, updated_at = now()
            FROM departments d WHERE c.id=@id AND d.id=c.department_id AND {MajorFits}
            """, connection, transaction);
        update.Parameters.AddWithValue("id", id);
        AddContent(update, content);
        if (await update.ExecuteNonQueryAsync(ct) == 0) return false;

        await audit.RecordAsync(connection, transaction, new(actor, "course.updated", "courses", id, old, content), ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    /// <summary>Returns false when there is no such course in the scope.</summary>
    internal async Task<bool> DeleteAsync(Guid id, CourseScope scope, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (await LockAsync(connection, transaction, id, scope, ct) is not { } old) return false;

        await using var delete = new NpgsqlCommand("DELETE FROM courses WHERE id=@id", connection, transaction);
        delete.Parameters.AddWithValue("id", id);
        await delete.ExecuteNonQueryAsync(ct);

        await audit.RecordAsync(connection, transaction, new(actor, "course.deleted", "courses", id, old, null), ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private const string MajorFits =
        "(@major IS NULL OR EXISTS (SELECT 1 FROM majors m WHERE m.id=@major AND m.faculty_id=d.faculty_id))";

    private static async Task<CourseContent?> LockAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id,
        CourseScope scope, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT c.code,c.name,c.credits,c.major_id FROM courses c JOIN departments d ON d.id=c.department_id
            WHERE c.id=@id AND {InScope} FOR UPDATE OF c
            """, connection, transaction);
        command.Parameters.AddWithValue("id", id);
        AddScope(command, scope);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new(reader.GetString(0), reader.GetString(1), reader.GetInt16(2), ReadId(reader, 3))
            : null;
    }

    private static async Task<List<PlaceOption>> ReadOptionsAsync(NpgsqlDataReader reader, CancellationToken ct)
    {
        var options = new List<PlaceOption>();
        while (await reader.ReadAsync(ct)) options.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetGuid(2)));
        return options;
    }

    private static void AddScope(NpgsqlCommand command, CourseScope scope)
    {
        AddId(command, "scope_faculty", scope.FacultyId);
        AddId(command, "scope_department", scope.DepartmentId);
    }

    private static void AddContent(NpgsqlCommand command, CourseContent content)
    {
        command.Parameters.AddWithValue("code", content.Code);
        command.Parameters.AddWithValue("name", content.Name);
        command.Parameters.AddWithValue("credits", content.Credits);
        AddId(command, "major", content.MajorId);
    }

    private static void AddId(NpgsqlCommand command, string name, Guid? id) =>
        command.Parameters.AddWithValue(name, NpgsqlDbType.Uuid, (object?)id ?? DBNull.Value);

    private static Guid? ReadId(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetGuid(index);
}
