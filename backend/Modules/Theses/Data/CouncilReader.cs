using Fms.Shared.Infrastructure;
using Fms.Theses.Models;
using Npgsql;

namespace Fms.Theses.Data;

/// <summary>Reads defence councils.</summary>
internal sealed class CouncilReader(NpgsqlDataSource database)
{
    private const string Overdue = $"(c.status='{CouncilStatus.Proposed}' AND coalesce(submission.created_at < {ReviewSql.Cutoff},false))";

    private static readonly string Councils = $"""
        FROM thesis_councils c JOIN semesters sem ON sem.id=c.semester_id JOIN departments d ON d.id=c.department_id
        JOIN faculties f ON f.id=d.faculty_id LEFT JOIN users reviewer ON reviewer.id=c.reviewed_by
        {ReviewSql.LatestSubmission("thesis_councils", "thesis_council.submitted", "c.id")}
        WHERE {ThesesSql.CouncilInScope}
        """;

    private static readonly string MatchingCouncils = $"""
        {Councils} AND (@semester IS NULL OR c.semester_id=@semester) AND (@faculty IS NULL OR d.faculty_id=@faculty)
        AND (@department IS NULL OR d.id=@department) AND (@status IS NULL OR c.status=@status) AND (NOT @overdue OR {Overdue})
        """;

    private const string SummaryColumns = $"""
        c.id,c.name,c.status,sem.id,sem.code,d.id,d.name,f.name,c.defends_at,c.room,
        (SELECT count(*)::int FROM thesis_council_members m WHERE m.council_id=c.id),(SELECT count(*)::int FROM theses t WHERE t.council_id=c.id),
        submission.created_at,{Overdue}
        """;

    /// <summary>A thesis t of the department that passed the plagiarism check and has no council yet, or is already in @council.</summary>
    internal const string CanJoin = $"""
        t.department_id=@department AND t.semester_id=@semester AND t.status='{ThesisStatus.InProgress}'
        AND (t.council_id IS NULL OR t.council_id=@council)
        AND EXISTS (SELECT 1 FROM thesis_milestones m WHERE m.thesis_id=t.id AND m.step=3 AND m.completed_at IS NOT NULL)
        """;

    private const string ThesisColumns = $"""
        SELECT t.id,st.student_code,st.full_name,t.title_vi,t.status,t.supervisor_id,supervisor.full_name,reviewer.full_name,{ThesesSql.HasScores}
        FROM theses t JOIN students st ON st.id=t.student_id JOIN users supervisor ON supervisor.id=t.supervisor_id
        LEFT JOIN users reviewer ON reviewer.id=t.reviewer_id
        """;

    internal async Task<CouncilPage> FindAsync(CouncilFilter filter, ThesisScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT count(*)::int {MatchingCouncils};
            SELECT {SummaryColumns} {MatchingCouncils}
            ORDER BY CASE WHEN @overdue OR @status='{CouncilStatus.Proposed}' THEN submission.created_at END,
                sem.code DESC,d.name,c.name,c.id LIMIT @size OFFSET @skip
            """);
        ThesesSql.AddScope(command, scope);
        Sql.AddId(command, "semester", filter.SemesterId);
        Sql.AddId(command, "faculty", filter.FacultyId);
        Sql.AddId(command, "department", filter.DepartmentId);
        Sql.AddText(command, "status", filter.Status);
        command.Parameters.AddWithValue("overdue", filter.Overdue);
        command.Parameters.AddWithValue("size", filter.PageSize);
        command.Parameters.AddWithValue("skip", (filter.Page - 1L) * filter.PageSize);
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        var total = reader.GetInt32(0);
        await reader.NextResultAsync(ct);
        var councils = new List<CouncilSummary>();
        while (await reader.ReadAsync(ct)) councils.Add(ReadSummary(reader));
        return new(councils, total, filter.Page, filter.PageSize);
    }

    /// <summary>Returns null when there is no such council in the scope.</summary>
    internal async Task<CouncilDetail?> FindOneAsync(Guid id, ThesisScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand(
            $"SELECT {SummaryColumns},c.updated_at,reviewer.full_name,c.reviewed_at,c.review_note {Councils} AND c.id=@id", connection);
        command.Parameters.AddWithValue("id", id);
        ThesesSql.AddScope(command, scope);
        var found = await Sql.ReadAllAsync(command, reader => new
        {
            Summary = ReadSummary(reader),
            Version = reader.GetFieldValue<DateTimeOffset>(14),
            Reviewer = Sql.ReadText(reader, 15),
            ReviewedAt = Sql.ReadValue<DateTimeOffset>(reader, 16),
            Note = Sql.ReadText(reader, 17),
        }, ct);
        if (found.SingleOrDefault() is not { } council) return null;

        await using var inCouncil = new NpgsqlCommand($"{ThesisColumns} WHERE t.council_id=@id ORDER BY st.student_code", connection);
        inCouncil.Parameters.AddWithValue("id", id);
        var theses = await Sql.ReadAllAsync(inCouncil, ReadThesis, ct);
        return new(council.Summary, council.Version, council.Reviewer, council.ReviewedAt, council.Note,
            await ReadMembersAsync(connection, id, ct), theses, CouncilActions.For(scope, council.Summary, theses));
    }

    /// <summary>The theses that the head may put into a new council, or into the given one.</summary>
    internal async Task<List<CouncilThesis>> FindCandidatesAsync(Guid semesterId, Guid? councilId, ThesisScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"{ThesisColumns} WHERE {CanJoin} ORDER BY st.student_code");
        command.Parameters.AddWithValue("semester", semesterId);
        Sql.AddId(command, "department", scope.DepartmentId);
        Sql.AddId(command, "council", councilId);
        return await Sql.ReadAllAsync(command, ReadThesis, ct);
    }

    internal static async Task<List<CouncilMember>> ReadMembersAsync(NpgsqlConnection connection, Guid councilId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT u.id,u.full_name,m.role FROM thesis_council_members m JOIN users u ON u.id=m.lecturer_id WHERE m.council_id=@id
            ORDER BY array_position(ARRAY['{CouncilRole.Chair}','{CouncilRole.Secretary}','{CouncilRole.Member}'],m.role),u.full_name,u.id
            """, connection);
        command.Parameters.AddWithValue("id", councilId);
        return await Sql.ReadAllAsync(command, reader => new CouncilMember(reader.GetGuid(0), reader.GetString(1), reader.GetString(2)), ct);
    }

    private static CouncilSummary ReadSummary(NpgsqlDataReader reader) => new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
        reader.GetGuid(3), reader.GetString(4), reader.GetGuid(5), reader.GetString(6), reader.GetString(7),
        Sql.ReadValue<DateTimeOffset>(reader, 8), Sql.ReadText(reader, 9), reader.GetInt32(10), reader.GetInt32(11),
        Sql.ReadValue<DateTimeOffset>(reader, 12), reader.GetBoolean(13));

    private static CouncilThesis ReadThesis(NpgsqlDataReader reader) => new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
        reader.GetString(3), reader.GetString(4), reader.GetGuid(5), reader.GetString(6), Sql.ReadText(reader, 7), reader.GetBoolean(8));
}
