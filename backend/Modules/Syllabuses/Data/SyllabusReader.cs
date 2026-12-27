using Fms.Files.Interfaces;
using Fms.Shared.Infrastructure;
using Fms.Syllabuses.Models;
using Npgsql;

namespace Fms.Syllabuses.Data;

/// <summary>Every method only reads courses inside the scope of the caller.</summary>
internal sealed class SyllabusReader(NpgsqlDataSource database, IFileStore files)
{
    private static readonly string Matching = $"""
        FROM courses c JOIN departments d ON d.id=c.department_id JOIN faculties f ON f.id=d.faculty_id
        LEFT JOIN LATERAL (SELECT s.id,s.version_no,s.approved_at FROM syllabuses s WHERE s.course_id=c.id AND s.status='{SyllabusStatus.Approved}'
            ORDER BY s.version_no DESC LIMIT 1) approved ON true
        LEFT JOIN syllabuses s ON s.course_id=c.id AND s.status<>'{SyllabusStatus.Approved}'
        WHERE {SyllabusSql.InScope} AND (@faculty IS NULL OR f.id=@faculty) AND (@department IS NULL OR d.id=@department)
        AND (@search IS NULL OR c.code ILIKE @search OR c.name ILIKE @search)
        """;

    private const string CourseStatus = $"""
        (CASE WHEN s.id IS NOT NULL THEN {SyllabusSql.Status} WHEN approved.id IS NOT NULL THEN '{SyllabusStatus.Approved}' ELSE '{SyllabusStatus.None}' END)
        """;

    private const string ReviewSteps = $"('{SyllabusStatus.HeadReview}','{SyllabusStatus.ViceDeanReview}','{SyllabusStatus.DeanReview}')";

    private const string IsOutdated = $"""
        EXISTS (SELECT 1 FROM course_outcomes own JOIN outcome_links link ON link.course_outcome_id=own.id
            JOIN program_outcomes o ON o.id=link.program_outcome_id WHERE own.syllabus_id=approved.id AND NOT {SyllabusSql.IsCurrentOutcome})
        """;

    internal async Task<CoursePage> FindAsync(CourseFilter filter, SyllabusScope scope, CancellationToken ct)
    {
        var listed = $"{Matching} AND (@status IS NULL OR {CourseStatus}=@status)";
        await using var command = database.CreateCommand($"""
            SELECT {string.Join(',', SyllabusStatus.All.Select(status => $"count(*) FILTER (WHERE {CourseStatus}='{status}')::int"))} {Matching};
            SELECT count(*)::int {listed};
            SELECT c.id,c.code,c.name,d.name,f.name,{CourseStatus},approved.version_no,approved.approved_at,{IsOutdated},
                CASE WHEN s.status IN {ReviewSteps} THEN s.updated_at END
            {listed} ORDER BY CASE WHEN @status IN {ReviewSteps} THEN s.updated_at END,c.code LIMIT @size OFFSET @skip
            """);
        SyllabusSql.AddScope(command, scope);
        Sql.AddSearch(command, filter.Search);
        Sql.AddId(command, "faculty", filter.FacultyId);
        Sql.AddId(command, "department", filter.DepartmentId);
        Sql.AddText(command, "status", filter.Status);
        command.Parameters.AddWithValue("size", filter.PageSize);
        command.Parameters.AddWithValue("skip", (filter.Page - 1L) * filter.PageSize);

        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        var counts = SyllabusStatus.All.Select((status, index) => (status, Count: reader.GetInt32(index))).ToDictionary(pair => pair.status, pair => pair.Count);
        await reader.NextResultAsync(ct);
        await reader.ReadAsync(ct);
        var total = reader.GetInt32(0);
        await reader.NextResultAsync(ct);
        var courses = new List<CourseSummary>();
        while (await reader.ReadAsync(ct))
            courses.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5),
                Sql.ReadValue<int>(reader, 6), Sql.ReadValue<DateTimeOffset>(reader, 7), reader.GetBoolean(8), Sql.ReadValue<DateTimeOffset>(reader, 9)));
        return new(courses, total, filter.Page, filter.PageSize, counts);
    }

    /// <summary>The course with all of its versions, the newest first. Returns null when the course is not in the scope.</summary>
    internal async Task<CourseDetail?> FindCourseAsync(Guid courseId, SyllabusScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand($"""
            SELECT c.id,c.code,c.name,c.credits,d.name,f.name FROM courses c JOIN departments d ON d.id=c.department_id
            JOIN faculties f ON f.id=d.faculty_id WHERE c.id=@course AND {SyllabusSql.InScope}
            """, connection);
        command.Parameters.AddWithValue("course", courseId);
        SyllabusSql.AddScope(command, scope);
        var course = (await Sql.ReadAllAsync(command, reader => new Course(reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
            reader.GetInt16(3), reader.GetString(4), reader.GetString(5)), ct)).SingleOrDefault();
        if (course is null) return null;

        var versions = await ReadVersionsAsync(connection, courseId, scope, ct);
        var canCreate = scope.CanWrite && versions.All(version => version.Status == SyllabusStatus.Approved);
        return new(course, canCreate, await ReadProgramsAsync(connection, courseId, ct), versions);
    }

    /// <summary>Returns null when the version is not in the scope or its file is gone.</summary>
    internal async Task<StoredFile?> OpenFileAsync(Guid id, SyllabusScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"SELECT s.file_id {SyllabusSql.Joins} WHERE s.id=@id AND {SyllabusSql.InScope}");
        command.Parameters.AddWithValue("id", id);
        SyllabusSql.AddScope(command, scope);
        return await command.ExecuteScalarAsync(ct) is Guid fileId ? await files.OpenAsync(fileId, ct) : null;
    }

    private static async Task<List<SyllabusVersion>> ReadVersionsAsync(NpgsqlConnection connection, Guid courseId, SyllabusScope scope, CancellationToken ct)
    {
        var outcomes = await ReadOutcomesAsync(connection, courseId, ct);
        var history = await ReadHistoryAsync(connection, courseId, ct);
        await using var command = new NpgsqlCommand($"""
            SELECT {SyllabusSql.FactColumns},s.version_no,s.change_note,document.file_name,writer.full_name,s.return_reason,s.updated_at
            {SyllabusSql.Joins} JOIN files document ON document.id=s.file_id JOIN users writer ON writer.id=s.written_by
            WHERE s.course_id=@course ORDER BY s.version_no DESC
            """, connection);
        command.Parameters.AddWithValue("course", courseId);
        const int more = SyllabusSql.FactWidth;
        return await Sql.ReadAllAsync(command, reader =>
        {
            var facts = SyllabusSql.ReadFacts(reader);
            return new SyllabusVersion(facts.Id, reader.GetInt32(more), facts.Status, Sql.ReadText(reader, more + 1), reader.GetString(more + 2),
                reader.GetString(more + 3), Sql.ReadText(reader, more + 4), reader.GetFieldValue<DateTimeOffset>(more + 5), [.. outcomes[facts.Id]],
                facts.OutdatedLinks, [.. history[facts.Id]], SyllabusActions.For(scope, facts));
        }, ct);
    }

    internal static async Task<ILookup<Guid, CourseOutcome>> ReadOutcomesAsync(NpgsqlConnection connection, Guid courseId,
        CancellationToken ct, Guid? syllabusId = null)
    {
        await using var command = new NpgsqlCommand("""
            SELECT s.id,own.code,own.content,ARRAY(SELECT link.program_outcome_id FROM outcome_links link WHERE link.course_outcome_id=own.id)
            FROM syllabuses s JOIN course_outcomes own ON own.syllabus_id=s.id
            WHERE s.course_id=@course AND (@syllabus IS NULL OR s.id=@syllabus) ORDER BY own.position
            """, connection);
        command.Parameters.AddWithValue("course", courseId);
        Sql.AddId(command, "syllabus", syllabusId);
        var rows = await Sql.ReadAllAsync(command, reader => (Syllabus: reader.GetGuid(0),
            Outcome: new CourseOutcome(reader.GetString(1), reader.GetString(2), reader.GetFieldValue<Guid[]>(3))), ct);
        return rows.ToLookup(row => row.Syllabus, row => row.Outcome);
    }

    private static async Task<ILookup<Guid, HistoryStep>> ReadHistoryAsync(NpgsqlConnection connection, Guid courseId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT s.id,l.action,l.old_value->>'status',person.full_name,l.created_at,l.new_value->>'reason'
            FROM syllabuses s JOIN audit_logs l ON l.record_type='{SyllabusChanges.Table}' AND l.record_id=s.id LEFT JOIN users person ON person.id=l.user_id
            WHERE s.course_id=@course AND l.action<>'syllabus.edited' ORDER BY l.created_at
            """, connection);
        command.Parameters.AddWithValue("course", courseId);
        var rows = await Sql.ReadAllAsync(command, reader => (Syllabus: reader.GetGuid(0),
            Step: new HistoryStep(reader.GetString(1), Sql.ReadText(reader, 2), Sql.ReadText(reader, 3), reader.GetFieldValue<DateTimeOffset>(4),
                Sql.ReadText(reader, 5))), ct);
        return rows.ToLookup(row => row.Syllabus, row => row.Step);
    }

    /// <summary>The outcomes that can be linked now, and the old ones that a version still points at.</summary>
    private static async Task<List<CourseProgram>> ReadProgramsAsync(NpgsqlConnection connection, Guid courseId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT p.id,p.code,p.name,m.name,p.first_cohort,o.id,o.code,o.content,{SyllabusSql.IsCurrentOutcome}
            FROM courses c CROSS JOIN program_outcomes o JOIN programs p ON p.id=o.program_id JOIN majors m ON m.id=p.major_id
            WHERE c.id=@course AND ({SyllabusSql.IsCurrentOutcome} OR o.id IN (SELECT link.program_outcome_id FROM syllabuses s
                JOIN course_outcomes own ON own.syllabus_id=s.id JOIN outcome_links link ON link.course_outcome_id=own.id WHERE s.course_id=@course))
            ORDER BY m.name,p.first_cohort DESC,length(o.code),o.code,o.created_at
            """, connection);
        command.Parameters.AddWithValue("course", courseId);
        var rows = await Sql.ReadAllAsync(command, reader => (
            Program: new CourseProgram(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetInt16(4), []),
            Outcome: new ProgramOutcome(reader.GetGuid(5), reader.GetString(6), reader.GetString(7), reader.GetBoolean(8))), ct);
        return [.. rows.GroupBy(row => row.Program.Id).Select(group => group.First().Program with { Outcomes = [.. group.Select(row => row.Outcome)] })];
    }
}
