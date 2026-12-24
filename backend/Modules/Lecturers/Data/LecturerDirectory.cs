using Fms.Lecturers.Models;
using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Lecturers.Data;

/// <summary>Reads lecturers. Queries call the person u, and only look at roles and departments inside the scope.</summary>
internal sealed class LecturerDirectory(NpgsqlDataSource database)
{
    private const string VisibleRoles = """
        FROM assignments held WHERE held.user_id=u.id AND held.role IN ('Dean','ViceDean','DepartmentHead','Lecturer')
            AND (@scope_faculty IS NULL OR held.faculty_id=@scope_faculty)
        """;

    private const string InScope = $"""
        EXISTS (SELECT 1 {VisibleRoles})
        AND (@scope_department IS NULL OR u.department_id=@scope_department
            OR EXISTS (SELECT 1 {VisibleRoles} AND held.department_id=@scope_department))
        """;

    private const string People = """
        FROM users u
        LEFT JOIN lecturer_profiles p ON p.user_id=u.id
        LEFT JOIN departments workplace ON workplace.id=u.department_id
            AND (@scope_faculty IS NULL OR workplace.faculty_id=@scope_faculty)
        """;

    private const string LecturerColumns = $"""
        u.id,u.full_name,u.email,u.staff_code,
        ARRAY(SELECT f.name FROM faculties f WHERE f.id IN (SELECT held.faculty_id {VisibleRoles}) ORDER BY f.name),
        ARRAY(SELECT d.name FROM departments d
            WHERE d.id=workplace.id OR d.id IN (SELECT held.department_id {VisibleRoles}) ORDER BY d.name),
        ARRAY(SELECT DISTINCT held.role {VisibleRoles} ORDER BY held.role),
        p.academic_rank,p.degree
        """;

    private const string MatchingLecturers = $"""
        {People}
        WHERE {InScope}
        AND (@search IS NULL OR strpos(lower(u.full_name),lower(@search))>0
            OR strpos(lower(u.email),lower(@search))>0 OR strpos(lower(u.staff_code),lower(@search))>0)
        AND (@faculty IS NULL OR EXISTS (SELECT 1 {VisibleRoles} AND held.faculty_id=@faculty))
        AND (@department IS NULL OR workplace.id=@department
            OR EXISTS (SELECT 1 {VisibleRoles} AND held.department_id=@department))
        AND (@rank IS NULL OR coalesce(p.academic_rank,'{LecturerFilter.NotFilledIn}')=@rank)
        AND (@degree IS NULL OR coalesce(p.degree,'{LecturerFilter.NotFilledIn}')=@degree)
        """;

    internal async Task<LecturerPage> FindAsync(LecturerFilter filter, LecturerScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT count(*)::int {MatchingLecturers};
            SELECT {LecturerColumns} {MatchingLecturers} ORDER BY u.full_name,u.id LIMIT @size OFFSET @skip
            """);
        AddScope(command, scope);
        command.Parameters.AddWithValue("search", NpgsqlDbType.Text, (object?)filter.Search ?? DBNull.Value);
        command.Parameters.AddWithValue("faculty", NpgsqlDbType.Uuid, (object?)filter.FacultyId ?? DBNull.Value);
        command.Parameters.AddWithValue("department", NpgsqlDbType.Uuid, (object?)filter.DepartmentId ?? DBNull.Value);
        command.Parameters.AddWithValue("rank", NpgsqlDbType.Text, (object?)filter.AcademicRank ?? DBNull.Value);
        command.Parameters.AddWithValue("degree", NpgsqlDbType.Text, (object?)filter.Degree ?? DBNull.Value);
        command.Parameters.AddWithValue("size", filter.PageSize);
        command.Parameters.AddWithValue("skip", (filter.Page - 1L) * filter.PageSize);

        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        var page = new LecturerPage([], reader.GetInt32(0), filter.Page, filter.PageSize);
        await reader.NextResultAsync(ct);
        while (await reader.ReadAsync(ct)) page.Items.Add(ReadLecturer(reader));
        return page;
    }

    internal async Task<List<DepartmentOption>> ListDepartmentsAsync(LecturerScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            SELECT d.id,d.name,f.id,f.name FROM departments d JOIN faculties f ON f.id=d.faculty_id
            WHERE (@scope_faculty IS NULL OR d.faculty_id=@scope_faculty) AND (@scope_department IS NULL OR d.id=@scope_department)
            ORDER BY f.name,d.name
            """);
        AddScope(command, scope);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var departments = new List<DepartmentOption>();
        while (await reader.ReadAsync(ct))
            departments.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetGuid(2), reader.GetString(3)));
        return departments;
    }

    /// <summary>Returns null when the person is not a lecturer or the caller may not see them.</summary>
    internal async Task<LecturerAccess?> FindAccessAsync(Guid userId, ICurrentUser caller, CancellationToken ct)
    {
        var managed = LecturerScope.For(caller.Active) is { } scope && await IsLecturerAsync(userId, scope, ct) ? scope : null;
        var canEditTitles = managed is not null && caller.Active.Role is "Admin" or "Secretary";
        if (userId == caller.Id)
            return await IsLecturerAsync(userId, LecturerScope.WholeSchool, ct)
                ? new(LecturerScope.WholeSchool, CanEdit: true, canEditTitles)
                : null;
        return managed is null ? null : new(managed, CanEdit: canEditTitles, canEditTitles);
    }

    internal async Task<LecturerProfile?> FindProfileAsync(Guid userId, LecturerAccess access, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT {LecturerColumns},p.research_interests {People} WHERE u.id=@user AND {InScope};
            SELECT id,kind,title,field_of_study,issuer,issued_year FROM lecturer_qualifications
            WHERE user_id=@user ORDER BY issued_year DESC,title,id
            """);
        AddScope(command, access.Scope);
        command.Parameters.AddWithValue("user", userId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        var lecturer = ReadLecturer(reader);
        var researchInterests = ReadText(reader, 9);

        var qualifications = new List<Qualification>();
        await reader.NextResultAsync(ct);
        while (await reader.ReadAsync(ct))
            qualifications.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), ReadText(reader, 3),
                reader.GetString(4), reader.GetInt16(5)));
        return new(lecturer, researchInterests, qualifications, access);
    }

    private async Task<bool> IsLecturerAsync(Guid userId, LecturerScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"SELECT EXISTS (SELECT 1 FROM users u WHERE u.id=@user AND {InScope})");
        AddScope(command, scope);
        command.Parameters.AddWithValue("user", userId);
        return (bool)(await command.ExecuteScalarAsync(ct))!;
    }

    private static void AddScope(NpgsqlCommand command, LecturerScope scope)
    {
        command.Parameters.AddWithValue("scope_faculty", NpgsqlDbType.Uuid, (object?)scope.FacultyId ?? DBNull.Value);
        command.Parameters.AddWithValue("scope_department", NpgsqlDbType.Uuid, (object?)scope.DepartmentId ?? DBNull.Value);
    }

    private static Lecturer ReadLecturer(NpgsqlDataReader reader) =>
        new(reader.GetGuid(0), reader.GetString(1), ReadText(reader, 2), ReadText(reader, 3), reader.GetFieldValue<string[]>(4),
            reader.GetFieldValue<string[]>(5), reader.GetFieldValue<string[]>(6), ReadText(reader, 7), ReadText(reader, 8));

    private static string? ReadText(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);
}
