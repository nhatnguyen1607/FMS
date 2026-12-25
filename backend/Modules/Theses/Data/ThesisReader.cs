using Fms.Lecturers.Interfaces;
using Fms.Shared.Infrastructure;
using Fms.Theses.Models;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Theses.Data;

/// <summary>Reads theses and the choices of their forms.</summary>
internal sealed class ThesisReader(NpgsqlDataSource database, IFacultyLimits limits)
{
    private const int MostStudents = 20;

    /// <summary>
    /// The dates of each semester in @faculty. A milestone that is still open has the date that was set last; completed ones may be older.
    /// </summary>
    internal const string SemesterDeadlines = $"""
        SELECT semester_id,array_agg(due_on ORDER BY step) AS dates FROM (
            SELECT DISTINCT ON (t.semester_id,m.step) t.semester_id,m.step,m.due_on
            FROM thesis_milestones m JOIN theses t ON t.id=m.thesis_id JOIN departments d ON d.id=t.department_id
            WHERE d.faculty_id=@faculty
            ORDER BY t.semester_id,m.step,t.status<>'{ThesisStatus.InProgress}',m.completed_at IS NOT NULL,m.updated_at DESC
        ) latest GROUP BY semester_id
        """;

    private const string Theses = $"""
        FROM theses t JOIN students st ON st.id=t.student_id JOIN semesters sem ON sem.id=t.semester_id
        JOIN departments d ON d.id=t.department_id JOIN faculties f ON f.id=d.faculty_id JOIN users supervisor ON supervisor.id=t.supervisor_id
        LEFT JOIN users reviewer ON reviewer.id=t.reviewer_id
        CROSS JOIN LATERAL (SELECT count(m.completed_at)::int AS completed,
            (array_agg(m.due_on ORDER BY m.step) FILTER (WHERE m.completed_at IS NULL))[1] AS next_due
            FROM thesis_milestones m WHERE m.thesis_id=t.id) progress
        WHERE {ThesesSql.ThesisInScope}
        """;

    private const string IsLate = $"(t.status='{ThesisStatus.InProgress}' AND coalesce(progress.next_due<{ThesesSql.Today},false))";

    private const string MatchingTheses = $"""
        {Theses} AND (@semester IS NULL OR t.semester_id=@semester) AND (@faculty IS NULL OR d.faculty_id=@faculty)
        AND (@department IS NULL OR d.id=@department)
        AND (@search IS NULL OR st.full_name ILIKE @search OR st.student_code ILIKE @search OR t.title_vi ILIKE @search
            OR t.title_en ILIKE @search OR supervisor.full_name ILIKE @search)
        """;

    private const string ListedTheses = $"""
        {MatchingTheses} AND (@status IS NULL OR t.status=@status) AND (NOT @late OR {IsLate})
        AND (@step IS NULL OR (t.status='{ThesisStatus.InProgress}' AND progress.completed+1=@step))
        """;

    private const string SummaryColumns = $"""
        t.id,t.status,st.student_code,st.full_name,t.title_vi,sem.id,sem.code,d.id,d.name,f.id,f.name,supervisor.id,supervisor.full_name,
        progress.completed+1,progress.next_due,{IsLate},t.plagiarism_rate,t.final_score
        """;

    private const int SummaryWidth = 18;

    internal async Task<ThesisPage> FindAsync(ThesisFilter filter, ThesisScope scope, CancellationToken ct)
    {
        const string open = $"t.status='{ThesisStatus.InProgress}'";
        await using var command = database.CreateCommand($"""
            SELECT count(*) FILTER (WHERE {open} AND progress.completed=0)::int,count(*) FILTER (WHERE {open} AND progress.completed=1)::int,
                count(*) FILTER (WHERE {open} AND progress.completed=2)::int,count(*) FILTER (WHERE {open} AND progress.completed=3)::int,
                count(*) FILTER (WHERE {open} AND progress.completed=4)::int,count(*) FILTER (WHERE {IsLate})::int,
                count(*) FILTER (WHERE t.status='{ThesisStatus.Passed}')::int,count(*) FILTER (WHERE t.status='{ThesisStatus.Failed}')::int
            {MatchingTheses};
            SELECT count(*)::int {ListedTheses};
            SELECT {SummaryColumns} {ListedTheses}
            ORDER BY sem.code DESC,{IsLate} DESC,progress.next_due NULLS LAST,st.student_code,t.id LIMIT @size OFFSET @skip
            """);
        ThesesSql.AddScope(command, scope);
        Sql.AddSearch(command, filter.Search);
        Sql.AddId(command, "semester", filter.SemesterId);
        Sql.AddId(command, "faculty", filter.FacultyId);
        Sql.AddId(command, "department", filter.DepartmentId);
        Sql.AddText(command, "status", filter.Status);
        command.Parameters.AddWithValue("step", NpgsqlDbType.Integer, (object?)filter.Step ?? DBNull.Value);
        command.Parameters.AddWithValue("late", filter.OnlyLate);
        command.Parameters.AddWithValue("size", filter.PageSize);
        command.Parameters.AddWithValue("skip", (filter.Page - 1L) * filter.PageSize);

        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        var counts = new ThesisCounts([.. Enumerable.Range(0, 4).Select(reader.GetInt32)], reader.GetInt32(4), reader.GetInt32(5),
            reader.GetInt32(6), reader.GetInt32(7));
        await reader.NextResultAsync(ct);
        await reader.ReadAsync(ct);
        var total = reader.GetInt32(0);
        await reader.NextResultAsync(ct);
        var theses = new List<ThesisSummary>();
        while (await reader.ReadAsync(ct)) theses.Add(ReadSummary(reader));
        return new(theses, total, filter.Page, filter.PageSize, counts);
    }

    /// <summary>Returns null when there is no such thesis in the scope.</summary>
    internal async Task<ThesisDetail?> FindOneAsync(Guid id, ThesisScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand($"""
            SELECT {SummaryColumns},t.title_en,t.updated_at,reviewer.id,reviewer.full_name,
                t.supervisor_score,t.reviewer_score,t.council_score,
                t.id,t.status,progress.completed,t.department_id,t.supervisor_id,t.reviewer_id,t.council_id,
                (SELECT c.status FROM thesis_councils c WHERE c.id=t.council_id),
                (SELECT lecturer_id FROM thesis_council_members WHERE council_id=t.council_id AND role='{CouncilRole.Secretary}'),
                {ThesesSql.HasScores},t.final_score IS NOT NULL,t.student_id
            {Theses} AND t.id=@id
            """, connection);
        command.Parameters.AddWithValue("id", id);
        ThesesSql.AddScope(command, scope);
        const int more = SummaryWidth;
        var found = await Sql.ReadAllAsync(command, reader => new
        {
            Summary = ReadSummary(reader),
            TitleEn = reader.GetString(more),
            Version = reader.GetFieldValue<DateTimeOffset>(more + 1),
            Reviewer = reader.IsDBNull(more + 2) ? null : new Person(reader.GetGuid(more + 2), reader.GetString(more + 3)),
            Scores = new Scores(Sql.ReadValue<decimal>(reader, more + 4), Sql.ReadValue<decimal>(reader, more + 5),
                Sql.ReadValue<decimal>(reader, more + 6), Sql.ReadValue<decimal>(reader, 17)),
            Facts = ThesisChanges.ReadFacts(reader, more + 7),
            StudentId = reader.GetGuid(more + 18),
        }, ct);
        if (found.SingleOrDefault() is not { } thesis) return null;

        var council = thesis.Facts.CouncilId is { } councilId ? await ReadCouncilAsync(connection, councilId, ct) : null;
        return new(thesis.Summary, thesis.TitleEn, thesis.Version, thesis.Reviewer, thesis.Scores,
            await ReadMilestonesAsync(connection, thesis.Facts, ct), council, await ReadAttemptsAsync(connection, id, thesis.StudentId, ct),
            ThesisActions.For(scope, thesis.Facts));
    }

    /// <summary>The departments to filter by and the dates that are already set. Without a faculty in the scope there are no dates.</summary>
    internal async Task<ThesisOptions> ReadOptionsAsync(ThesisScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var places = new NpgsqlCommand("""
            SELECT id,name,faculty_id FROM departments
            WHERE (@faculty IS NULL OR faculty_id=@faculty) AND (@department IS NULL OR id=@department) ORDER BY name
            """, connection);
        Sql.AddId(places, "faculty", scope.FacultyId);
        Sql.AddId(places, "department", scope.DepartmentId);
        var departments = await Sql.ReadAllAsync(places, reader => new Place(reader.GetGuid(0), reader.GetString(1), reader.GetGuid(2)), ct);

        await using var dates = new NpgsqlCommand(SemesterDeadlines, connection);
        Sql.AddId(dates, "faculty", scope.FacultyId);
        return new(departments, await Sql.ReadAllAsync(dates,
            reader => new Deadlines(reader.GetGuid(0), reader.GetFieldValue<DateOnly[]>(1)), ct));
    }

    /// <summary>The first students of the faculty that may register in a semester.</summary>
    internal async Task<List<StudentChoice>> FindStudentsAsync(string? search, Guid semesterId, ThesisScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT st.id,st.student_code,st.full_name,failed.code FROM students st JOIN semesters chosen ON chosen.id=@semester
            LEFT JOIN LATERAL (SELECT s.code,s.starts_on FROM theses t JOIN semesters s ON s.id=t.semester_id
                WHERE t.student_id=st.id ORDER BY s.starts_on DESC LIMIT 1) failed ON true
            WHERE st.faculty_id=@faculty AND (@search IS NULL OR st.full_name ILIKE @search OR st.student_code ILIKE @search)
                AND NOT EXISTS (SELECT 1 FROM theses t WHERE t.student_id=st.id AND t.status<>'{ThesisStatus.Failed}')
                AND (failed.starts_on IS NULL OR failed.starts_on<chosen.starts_on)
            ORDER BY st.student_code LIMIT {MostStudents}
            """);
        command.Parameters.AddWithValue("semester", semesterId);
        Sql.AddId(command, "faculty", scope.FacultyId);
        Sql.AddSearch(command, search);
        return await Sql.ReadAllAsync(command, reader => new StudentChoice(reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
            Sql.ReadText(reader, 3)), ct);
    }

    /// <summary>The lecturers of the faculty with the number of theses they supervise in the semester. Null when there is no such semester.</summary>
    internal async Task<LecturerChoices?> FindLecturersAsync(Guid semesterId, ThesisScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var find = new NpgsqlCommand("SELECT academic_year FROM semesters WHERE id=@semester", connection);
        find.Parameters.AddWithValue("semester", semesterId);
        if (await find.ExecuteScalarAsync(ct) is not short year || scope.FacultyId is not { } faculty) return null;

        await using var command = new NpgsqlCommand($"""
            SELECT u.id,u.full_name,own.name,(SELECT count(*)::int FROM theses t
                WHERE t.supervisor_id=u.id AND t.semester_id=@semester AND t.status<>'{ThesisStatus.Failed}')
            FROM users u LEFT JOIN departments own ON own.id=u.department_id WHERE {ThesesSql.CanTeach} ORDER BY u.full_name,u.id
            """, connection);
        command.Parameters.AddWithValue("semester", semesterId);
        command.Parameters.AddWithValue("faculty", faculty);
        var lecturers = await Sql.ReadAllAsync(command, reader => new LecturerChoice(reader.GetGuid(0), reader.GetString(1),
            Sql.ReadText(reader, 2), reader.GetInt32(3)), ct);
        return new((int?)await limits.FindAsync(connection, faculty, year, RuleCodes.SupervisedTheses, ct), lecturers);
    }

    private static ThesisSummary ReadSummary(NpgsqlDataReader reader)
    {
        var rate = Sql.ReadValue<decimal>(reader, 16);
        return new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetGuid(5),
            reader.GetString(6), reader.GetGuid(7), reader.GetString(8), reader.GetGuid(9), reader.GetString(10),
            new(reader.GetGuid(11), reader.GetString(12)), reader.GetInt32(13), Sql.ReadValue<DateOnly>(reader, 14), reader.GetBoolean(15),
            rate, rate > ThesisRules.HighestPlagiarismRate, Sql.ReadValue<decimal>(reader, 17));
    }

    private static async Task<List<Milestone>> ReadMilestonesAsync(NpgsqlConnection connection, ThesisFacts thesis, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT m.step,m.due_on,m.completed_at,person.full_name,
                @open AND m.step=@current AND m.due_on<{ThesesSql.Today},draft.file_name,m.note
            FROM thesis_milestones m LEFT JOIN users person ON person.id=m.completed_by LEFT JOIN files draft ON draft.id=m.file_id
            WHERE m.thesis_id=@id ORDER BY m.step
            """, connection);
        command.Parameters.AddWithValue("id", thesis.Id);
        command.Parameters.AddWithValue("open", thesis.Status == ThesisStatus.InProgress);
        command.Parameters.AddWithValue("current", thesis.CompletedSteps + 1);
        return await Sql.ReadAllAsync(command, reader => new Milestone(reader.GetInt16(0), reader.GetFieldValue<DateOnly>(1),
            Sql.ReadValue<DateTimeOffset>(reader, 2), Sql.ReadText(reader, 3), reader.GetBoolean(4), Sql.ReadText(reader, 5),
            Sql.ReadText(reader, 6)), ct);
    }

    private static async Task<ThesisCouncil> ReadCouncilAsync(NpgsqlConnection connection, Guid councilId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT id,name,status,defends_at,room FROM thesis_councils WHERE id=@id", connection);
        command.Parameters.AddWithValue("id", councilId);
        var members = await CouncilReader.ReadMembersAsync(connection, councilId, ct);
        return (await Sql.ReadAllAsync(command, reader => new ThesisCouncil(reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
            Sql.ReadValue<DateTimeOffset>(reader, 3), Sql.ReadText(reader, 4), members), ct)).Single();
    }

    private static async Task<List<Attempt>> ReadAttemptsAsync(NpgsqlConnection connection, Guid thesisId, Guid studentId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT s.code,t.title_vi,t.status,(SELECT m.note FROM thesis_milestones m WHERE m.thesis_id=t.id AND m.note IS NOT NULL
                ORDER BY m.step DESC LIMIT 1)
            FROM theses t JOIN semesters s ON s.id=t.semester_id WHERE t.student_id=@student AND t.id<>@id ORDER BY s.starts_on
            """, connection);
        command.Parameters.AddWithValue("student", studentId);
        command.Parameters.AddWithValue("id", thesisId);
        return await Sql.ReadAllAsync(command, reader => new Attempt(reader.GetString(0), reader.GetString(1), reader.GetString(2),
            Sql.ReadText(reader, 3)), ct);
    }
}
