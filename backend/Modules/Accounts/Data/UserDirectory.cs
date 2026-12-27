using Fms.Accounts.Models;
using Npgsql;
using NpgsqlTypes;
using static Fms.Accounts.Data.AccountSql;

namespace Fms.Accounts.Data;

internal sealed class UserDirectory(NpgsqlDataSource database)
{
    // A Dean's filters only look at the assignments and departments of the Dean's own faculty.
    private const string MatchingUsers = $"""
        FROM users u
        LEFT JOIN departments workplace ON workplace.id=u.department_id AND (@scope IS NULL OR workplace.faculty_id=@scope)
        WHERE (@scope IS NULL OR ({VisibleToDean}))
        AND (@search IS NULL OR strpos(lower(u.full_name),lower(@search))>0
            OR strpos(lower(u.email),lower(@search))>0 OR strpos(lower(u.staff_code),lower(@search))>0)
        AND (@status IS NULL OR u.status=@status OR (@status='{UserFilter.Missing}' AND {NoLongerReceived}))
        AND (@department IS NULL OR workplace.id=@department OR EXISTS (
            SELECT 1 FROM assignments held WHERE held.user_id=u.id AND held.department_id=@department
                AND (@scope IS NULL OR held.faculty_id=@scope)))
        AND CASE
            WHEN @role='unassigned' THEN
                NOT EXISTS (SELECT 1 FROM assignments held WHERE held.user_id=u.id)
                AND (@faculty IS NULL OR workplace.faculty_id=@faculty)
            WHEN @role IS NOT NULL THEN EXISTS (
                SELECT 1 FROM assignments held WHERE held.user_id=u.id AND held.role=@role
                    AND (@faculty IS NULL OR held.faculty_id=@faculty) AND (@scope IS NULL OR held.faculty_id=@scope))
            ELSE @faculty IS NULL OR workplace.faculty_id=@faculty OR EXISTS (
                SELECT 1 FROM assignments held WHERE held.user_id=u.id AND held.faculty_id=@faculty
                    AND (@scope IS NULL OR held.faculty_id=@scope))
        END
        """;

    internal async Task<UserPage> FindAsync(UserFilter filter, Guid? scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT count(*)::int {MatchingUsers};
            SELECT u.id,u.full_name,u.email,u.staff_code,u.status,u.department_id,
                EXISTS (SELECT 1 FROM assignments other WHERE other.user_id=u.id AND @scope IS NOT NULL AND other.faculty_id<>@scope),
                {NoLongerReceived},
                {AssignmentColumns}
            FROM (SELECT u.* {MatchingUsers} ORDER BY u.full_name,u.id LIMIT @size OFFSET @skip) u
            LEFT JOIN assignments a ON a.user_id=u.id AND (@scope IS NULL OR a.faculty_id=@scope)
            {AssignmentJoins}
            ORDER BY u.full_name,u.id,{AssignmentOrder}
            """);
        command.Parameters.AddWithValue("scope", NpgsqlDbType.Uuid, (object?)scope ?? DBNull.Value);
        command.Parameters.AddWithValue("search", NpgsqlDbType.Text, (object?)filter.Search ?? DBNull.Value);
        command.Parameters.AddWithValue("faculty", NpgsqlDbType.Uuid, (object?)filter.FacultyId ?? DBNull.Value);
        command.Parameters.AddWithValue("department", NpgsqlDbType.Uuid, (object?)filter.DepartmentId ?? DBNull.Value);
        command.Parameters.AddWithValue("status", NpgsqlDbType.Text, (object?)filter.Status ?? DBNull.Value);
        command.Parameters.AddWithValue("role", NpgsqlDbType.Text, (object?)filter.Role ?? DBNull.Value);
        command.Parameters.AddWithValue("size", filter.PageSize);
        command.Parameters.AddWithValue("skip", (filter.Page - 1L) * filter.PageSize);

        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        var page = new UserPage([], reader.GetInt32(0), filter.Page, filter.PageSize);

        await reader.NextResultAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var id = reader.GetGuid(0);
            if (page.Items.Count == 0 || page.Items[^1].Id != id)
                page.Items.Add(new(id, reader.GetString(1), ReadNullable<string>(reader, 2), ReadNullable<string>(reader, 3),
                    reader.GetString(4), ReadNullable<Guid?>(reader, 5), reader.GetBoolean(6), reader.GetBoolean(7), []));
            if (!reader.IsDBNull(8)) page.Items[^1].Assignments.Add(ReadAssignment(reader, 8));
        }
        return page;
    }
}
