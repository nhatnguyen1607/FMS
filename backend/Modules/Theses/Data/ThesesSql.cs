using Fms.Theses.Models;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Theses.Data;

/// <summary>Pieces of SQL that several stores share. Queries call a thesis t, a council c, its department d and a person u.</summary>
internal static class ThesesSql
{
    private const string FacultyInScope = "(@scope_faculty IS NULL OR d.faculty_id=@scope_faculty)";

    private const string SitsIn = "EXISTS (SELECT 1 FROM thesis_council_members own WHERE own.lecturer_id=@scope_person AND own.council_id=";

    internal const string ThesisInScope = $"""
        {FacultyInScope} AND (@scope_person IS NULL OR d.id=@scope_department OR t.supervisor_id=@scope_person
            OR t.reviewer_id=@scope_person OR {SitsIn}t.council_id))
        """;

    internal const string CouncilInScope = $"""
        {FacultyInScope} AND (@scope_person IS NULL OR d.id=@scope_department OR {SitsIn}c.id))
        """;

    /// <summary>An active person u with an academic role in the faculty @faculty.</summary>
    internal const string CanTeach = """
        u.status='ACTIVE' AND EXISTS (SELECT 1 FROM assignments teaching WHERE teaching.user_id=u.id
            AND teaching.role IN ('Dean','ViceDean','DepartmentHead','Lecturer') AND teaching.faculty_id=@faculty)
        """;

    /// <summary>The database runs in another time zone, and a deadline ends with the day in Vietnam.</summary>
    internal const string Today = "(now() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date";

    internal const string HasScores = "(num_nonnulls(t.supervisor_score,t.reviewer_score,t.council_score)>0)";

    internal static void AddScope(NpgsqlCommand command, ThesisScope scope)
    {
        AddId(command, "scope_faculty", scope.FacultyId);
        AddId(command, "scope_department", scope.DepartmentId);
        AddId(command, "scope_person", scope.PersonId);
    }

    internal static void AddId(NpgsqlCommand command, string name, Guid? id) =>
        command.Parameters.AddWithValue(name, NpgsqlDbType.Uuid, (object?)id ?? DBNull.Value);

    internal static void AddText(NpgsqlCommand command, string name, string? text) =>
        command.Parameters.AddWithValue(name, NpgsqlDbType.Text, (object?)text ?? DBNull.Value);

    /// <summary>Finds the text as it was typed, so % and _ have no special meaning.</summary>
    internal static void AddSearch(NpgsqlCommand command, string? search) => AddText(command, "search",
        search is null ? null : $"%{search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%");

    internal static T? ReadValue<T>(NpgsqlDataReader reader, int index) where T : struct =>
        reader.IsDBNull(index) ? null : reader.GetFieldValue<T>(index);

    internal static string? ReadText(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);

    internal static async Task<List<T>> ReadAllAsync<T>(NpgsqlCommand command, Func<NpgsqlDataReader, T> read, CancellationToken ct)
    {
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<T>();
        while (await reader.ReadAsync(ct)) rows.Add(read(reader));
        return rows;
    }
}
